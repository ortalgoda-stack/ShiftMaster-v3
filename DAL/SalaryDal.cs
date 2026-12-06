using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Model;
using MySql.Data.MySqlClient;

namespace DAL
{
    public class SalaryDal
    {
        private readonly string _connectionString;
        private static bool _tablesInitialized = false;

        public SalaryDal(string connectionString)
        {
            _connectionString = connectionString;
        }

        private async Task EnsureTablesAsync(MySqlConnection conn)
        {
            if (_tablesInitialized) return;

            string[] queries =
            {
                @"CREATE TABLE IF NOT EXISTS EmployeeSalarySettings (
                    UserId INT PRIMARY KEY,
                    HourlyRate DECIMAL(10,2) NOT NULL DEFAULT 35.00,
                    TravelMode VARCHAR(20) NOT NULL DEFAULT 'Daily',
                    TravelAmount DECIMAL(10,2) NOT NULL DEFAULT 15.00,
                    HolidayMultiplierPercent INT NOT NULL DEFAULT 150,
                    OvertimeMultiplierPercent INT NOT NULL DEFAULT 125,
                    MonthlyBonus DECIMAL(10,2) NOT NULL DEFAULT 0.00,
                    FOREIGN KEY (UserId) REFERENCES Users(Id) ON DELETE CASCADE
                );",

                @"CREATE TABLE IF NOT EXISTS WorkHourLogs (
                    Id INT AUTO_INCREMENT PRIMARY KEY,
                    UserId INT NOT NULL,
                    ShiftId INT NULL,
                    WorkDate DATE NOT NULL,
                    Department VARCHAR(100) NULL,
                    StartTime TIME NOT NULL,
                    EndTime TIME NOT NULL,
                    IsHolidayOrShabbat TINYINT(1) NOT NULL DEFAULT 0,
                    ShiftBonus DECIMAL(10,2) NOT NULL DEFAULT 0.00,
                    Notes VARCHAR(255) NULL,
                    FOREIGN KEY (UserId) REFERENCES Users(Id) ON DELETE CASCADE
                );"
            };

            foreach (var sql in queries)
            {
                using var cmd = new MySqlCommand(sql, conn);
                await cmd.ExecuteNonQueryAsync();
            }

            _tablesInitialized = true;
        }

        public async Task<EmployeeSalarySettings> GetSettingsAsync(int userId)
        {
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();
            await EnsureTablesAsync(conn);

            string sql = @"SELECT UserId, HourlyRate, TravelMode, TravelAmount, 
                                  HolidayMultiplierPercent, OvertimeMultiplierPercent, MonthlyBonus
                           FROM EmployeeSalarySettings
                           WHERE UserId = @UserId;";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@UserId", userId);

            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return new EmployeeSalarySettings
                {
                    UserId = Convert.ToInt32(reader["UserId"]),
                    HourlyRate = Convert.ToDecimal(reader["HourlyRate"]),
                    TravelMode = reader["TravelMode"]?.ToString() ?? "Daily",
                    TravelAmount = Convert.ToDecimal(reader["TravelAmount"]),
                    HolidayMultiplierPercent = Convert.ToInt32(reader["HolidayMultiplierPercent"]),
                    OvertimeMultiplierPercent = Convert.ToInt32(reader["OvertimeMultiplierPercent"]),
                    MonthlyBonus = Convert.ToDecimal(reader["MonthlyBonus"])
                };
            }

            return new EmployeeSalarySettings { UserId = userId };
        }

        public async Task<bool> SaveSettingsAsync(EmployeeSalarySettings settings)
        {
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();
            await EnsureTablesAsync(conn);

            string sql = @"INSERT INTO EmployeeSalarySettings 
                               (UserId, HourlyRate, TravelMode, TravelAmount, HolidayMultiplierPercent, OvertimeMultiplierPercent, MonthlyBonus)
                           VALUES 
                               (@UserId, @HourlyRate, @TravelMode, @TravelAmount, @HolidayMultiplierPercent, @OvertimeMultiplierPercent, @MonthlyBonus)
                           ON DUPLICATE KEY UPDATE
                               HourlyRate = @HourlyRate,
                               TravelMode = @TravelMode,
                               TravelAmount = @TravelAmount,
                               HolidayMultiplierPercent = @HolidayMultiplierPercent,
                               OvertimeMultiplierPercent = @OvertimeMultiplierPercent,
                               MonthlyBonus = @MonthlyBonus;";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@UserId", settings.UserId);
            cmd.Parameters.AddWithValue("@HourlyRate", settings.HourlyRate);
            cmd.Parameters.AddWithValue("@TravelMode", string.IsNullOrWhiteSpace(settings.TravelMode) ? "Daily" : settings.TravelMode);
            cmd.Parameters.AddWithValue("@TravelAmount", settings.TravelAmount);
            cmd.Parameters.AddWithValue("@HolidayMultiplierPercent", settings.HolidayMultiplierPercent);
            cmd.Parameters.AddWithValue("@OvertimeMultiplierPercent", settings.OvertimeMultiplierPercent);
            cmd.Parameters.AddWithValue("@MonthlyBonus", settings.MonthlyBonus);

            return await cmd.ExecuteNonQueryAsync() > 0;
        }

        public async Task<List<WorkHourLog>> GetLogsByMonthAsync(int userId, int year, int month)
        {
            var list = new List<WorkHourLog>();
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();
            await EnsureTablesAsync(conn);

            string sql = @"SELECT Id, UserId, ShiftId, WorkDate, Department, StartTime, EndTime, 
                                  IsHolidayOrShabbat, ShiftBonus, Notes
                           FROM WorkHourLogs
                           WHERE UserId = @UserId
                             AND YEAR(WorkDate) = @Year
                             AND MONTH(WorkDate) = @Month
                           ORDER BY WorkDate ASC, StartTime ASC;";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@UserId", userId);
            cmd.Parameters.AddWithValue("@Year", year);
            cmd.Parameters.AddWithValue("@Month", month);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new WorkHourLog
                {
                    Id = Convert.ToInt32(reader["Id"]),
                    UserId = Convert.ToInt32(reader["UserId"]),
                    ShiftId = reader["ShiftId"] != DBNull.Value ? Convert.ToInt32(reader["ShiftId"]) : null,
                    WorkDate = Convert.ToDateTime(reader["WorkDate"]),
                    Department = reader["Department"] != DBNull.Value ? reader["Department"].ToString()! : string.Empty,
                    StartTime = (TimeSpan)reader["StartTime"],
                    EndTime = (TimeSpan)reader["EndTime"],
                    IsHolidayOrShabbat = Convert.ToBoolean(reader["IsHolidayOrShabbat"]),
                    ShiftBonus = Convert.ToDecimal(reader["ShiftBonus"]),
                    Notes = reader["Notes"] != DBNull.Value ? reader["Notes"].ToString() : null
                });
            }

            return list;
        }

        public async Task<bool> SaveLogAsync(WorkHourLog log)
        {
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();
            await EnsureTablesAsync(conn);

            if (log.Id > 0)
            {
                string updateSql = @"UPDATE WorkHourLogs
                                     SET WorkDate = @WorkDate,
                                         Department = @Department,
                                         StartTime = @StartTime,
                                         EndTime = @EndTime,
                                         IsHolidayOrShabbat = @IsHolidayOrShabbat,
                                         ShiftBonus = @ShiftBonus,
                                         Notes = @Notes
                                     WHERE Id = @Id AND UserId = @UserId;";

                using var cmd = new MySqlCommand(updateSql, conn);
                cmd.Parameters.AddWithValue("@Id", log.Id);
                cmd.Parameters.AddWithValue("@UserId", log.UserId);
                cmd.Parameters.AddWithValue("@WorkDate", log.WorkDate.ToString("yyyy-MM-dd"));
                cmd.Parameters.AddWithValue("@Department", log.Department ?? string.Empty);
                cmd.Parameters.AddWithValue("@StartTime", log.StartTime);
                cmd.Parameters.AddWithValue("@EndTime", log.EndTime);
                cmd.Parameters.AddWithValue("@IsHolidayOrShabbat", log.IsHolidayOrShabbat ? 1 : 0);
                cmd.Parameters.AddWithValue("@ShiftBonus", log.ShiftBonus);
                cmd.Parameters.AddWithValue("@Notes", (object?)log.Notes ?? DBNull.Value);

                return await cmd.ExecuteNonQueryAsync() > 0;
            }
            else
            {
                string insertSql = @"INSERT INTO WorkHourLogs 
                                         (UserId, ShiftId, WorkDate, Department, StartTime, EndTime, IsHolidayOrShabbat, ShiftBonus, Notes)
                                     VALUES 
                                         (@UserId, @ShiftId, @WorkDate, @Department, @StartTime, @EndTime, @IsHolidayOrShabbat, @ShiftBonus, @Notes);";

                using var cmd = new MySqlCommand(insertSql, conn);
                cmd.Parameters.AddWithValue("@UserId", log.UserId);
                cmd.Parameters.AddWithValue("@ShiftId", (object?)log.ShiftId ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@WorkDate", log.WorkDate.ToString("yyyy-MM-dd"));
                cmd.Parameters.AddWithValue("@Department", log.Department ?? string.Empty);
                cmd.Parameters.AddWithValue("@StartTime", log.StartTime);
                cmd.Parameters.AddWithValue("@EndTime", log.EndTime);
                cmd.Parameters.AddWithValue("@IsHolidayOrShabbat", log.IsHolidayOrShabbat ? 1 : 0);
                cmd.Parameters.AddWithValue("@ShiftBonus", log.ShiftBonus);
                cmd.Parameters.AddWithValue("@Notes", (object?)log.Notes ?? DBNull.Value);

                return await cmd.ExecuteNonQueryAsync() > 0;
            }
        }

        public async Task<bool> DeleteLogAsync(int id)
        {
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();
            await EnsureTablesAsync(conn);

            string sql = "DELETE FROM WorkHourLogs WHERE Id = @Id;";
            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Id", id);

            return await cmd.ExecuteNonQueryAsync() > 0;
        }

        // מייבא אוטומטית את כל המשמרות שהעובד שובץ אליהן בחודש הנבחר (ללא כפילויות)
        public async Task<int> ImportAssignedShiftsAsync(int userId, int year, int month)
        {
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();
            await EnsureTablesAsync(conn);

            var shiftsToImport = new List<(int ShiftId, DateTime ShiftDate, string Dept, TimeSpan Start, TimeSpan End, string ShiftType)>();

            string selectSql = @"SELECT s.Id, s.ShiftDate, s.Department, s.StartTime, s.EndTime, s.ShiftType
                                 FROM ScheduleAssignments sa
                                 INNER JOIN Shifts s ON sa.ShiftId = s.Id
                                 WHERE sa.UserId = @UserId
                                   AND YEAR(s.ShiftDate) = @Year
                                   AND MONTH(s.ShiftDate) = @Month
                                   AND s.Id NOT IN (
                                       SELECT ShiftId FROM WorkHourLogs 
                                       WHERE UserId = @UserId AND ShiftId IS NOT NULL
                                   );";

            using (var cmd = new MySqlCommand(selectSql, conn))
            {
                cmd.Parameters.AddWithValue("@UserId", userId);
                cmd.Parameters.AddWithValue("@Year", year);
                cmd.Parameters.AddWithValue("@Month", month);

                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    shiftsToImport.Add((
                        Convert.ToInt32(reader["Id"]),
                        Convert.ToDateTime(reader["ShiftDate"]),
                        reader["Department"] != DBNull.Value ? reader["Department"].ToString()! : "כללי",
                        (TimeSpan)reader["StartTime"],
                        (TimeSpan)reader["EndTime"],
                        reader["ShiftType"] != DBNull.Value ? reader["ShiftType"].ToString()! : string.Empty
                    ));
                }
            }

            int inserted = 0;
            foreach (var item in shiftsToImport)
            {
                bool isShabbat = item.ShiftDate.DayOfWeek == DayOfWeek.Saturday;
                string insertSql = @"INSERT INTO WorkHourLogs 
                                         (UserId, ShiftId, WorkDate, Department, StartTime, EndTime, IsHolidayOrShabbat, ShiftBonus, Notes)
                                     VALUES 
                                         (@UserId, @ShiftId, @WorkDate, @Department, @StartTime, @EndTime, @IsHolidayOrShabbat, 0, @Notes);";

                using var insCmd = new MySqlCommand(insertSql, conn);
                insCmd.Parameters.AddWithValue("@UserId", userId);
                insCmd.Parameters.AddWithValue("@ShiftId", item.ShiftId);
                insCmd.Parameters.AddWithValue("@WorkDate", item.ShiftDate.ToString("yyyy-MM-dd"));
                insCmd.Parameters.AddWithValue("@Department", item.Dept);
                insCmd.Parameters.AddWithValue("@StartTime", item.Start);
                insCmd.Parameters.AddWithValue("@EndTime", item.End);
                insCmd.Parameters.AddWithValue("@IsHolidayOrShabbat", isShabbat ? 1 : 0);
                insCmd.Parameters.AddWithValue("@Notes", $"יובא ממשמרת {item.ShiftType}");

                if (await insCmd.ExecuteNonQueryAsync() > 0)
                    inserted++;
            }

            return inserted;
        }
    }
}