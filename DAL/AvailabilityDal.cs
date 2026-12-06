using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Model;
using MySql.Data.MySqlClient;

namespace ShiftMaster.DAL
{
    public class AvailabilityRecord
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public DateTime AvailableDate { get; set; }
        public string ShiftType { get; set; } = string.Empty;
        public bool IsAvailable { get; set; } = true;
        public string? UserName { get; set; }
    }

    public class AvailabilityDal
    {
        private readonly string _connectionString;

        public AvailabilityDal(string connectionString)
        {
            _connectionString = connectionString;
        }

        // 1. שליפת כל דיווחי הזמינות (אסינכרוני עבור מסכי Blazor)
        public async Task<List<AvailabilityRecord>> GetAllAsync()
        {
            var list = new List<AvailabilityRecord>();

            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string query = @"SELECT a.Id, a.UserId, a.AvailableDate, a.ShiftType, a.IsAvailable,
                                    COALESCE(NULLIF(u.FullName, ''), u.Username) AS UserName
                             FROM Availability a
                             LEFT JOIN Users u ON a.UserId = u.Id;";

            using var cmd = new MySqlCommand(query, conn);
            using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                list.Add(new AvailabilityRecord
                {
                    Id = Convert.ToInt32(reader["Id"]),
                    UserId = Convert.ToInt32(reader["UserId"]),
                    AvailableDate = Convert.ToDateTime(reader["AvailableDate"]),
                    ShiftType = reader["ShiftType"] != DBNull.Value ? reader["ShiftType"].ToString()! : string.Empty,
                    IsAvailable = reader["IsAvailable"] != DBNull.Value && Convert.ToBoolean(reader["IsAvailable"]),
                    UserName = reader["UserName"] != DBNull.Value ? reader["UserName"].ToString() : string.Empty
                });
            }

            return list;
        }

        // 2. שמירת זמינות שבועית מלאה לעובד (מוחק הגשה קודמת לאותו שבוע ושומר מחדש ללא כפילויות)
        public async Task SaveWeekAvailabilityAsync(int userId, DateTime weekStart, List<AvailabilityRecord> items)
        {
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            DateTime weekEnd = weekStart.Date.AddDays(6);

            string deleteQuery = @"DELETE FROM Availability 
                                   WHERE UserId = @UserId 
                                     AND AvailableDate >= @StartDate 
                                     AND AvailableDate <= @EndDate;";

            using (var delCmd = new MySqlCommand(deleteQuery, conn))
            {
                delCmd.Parameters.AddWithValue("@UserId", userId);
                delCmd.Parameters.AddWithValue("@StartDate", weekStart.ToString("yyyy-MM-dd"));
                delCmd.Parameters.AddWithValue("@EndDate", weekEnd.ToString("yyyy-MM-dd"));
                await delCmd.ExecuteNonQueryAsync();
            }

            string insertQuery = @"INSERT INTO Availability (UserId, AvailableDate, ShiftType, IsAvailable)
                                   VALUES (@UserId, @AvailableDate, @ShiftType, @IsAvailable);";

            foreach (var item in items)
            {
                using var insCmd = new MySqlCommand(insertQuery, conn);
                insCmd.Parameters.AddWithValue("@UserId", userId);
                insCmd.Parameters.AddWithValue("@AvailableDate", item.AvailableDate.ToString("yyyy-MM-dd"));
                insCmd.Parameters.AddWithValue("@ShiftType", item.ShiftType);
                insCmd.Parameters.AddWithValue("@IsAvailable", item.IsAvailable);
                await insCmd.ExecuteNonQueryAsync();
            }
        }

        // 3. שמירה על תאימות למתודות הקיימות במערכת
        public List<Availability> GetAllAvailabilities()
        {
            var list = new List<Availability>();

            using var conn = new MySqlConnection(_connectionString);
            conn.Open();

            string query = @"SELECT a.Id, a.UserId, a.AvailableDate, a.ShiftType, a.IsAvailable,
                                    COALESCE(NULLIF(u.FullName, ''), u.Username) AS UserName
                             FROM Availability a
                             LEFT JOIN Users u ON a.UserId = u.Id;";

            using var cmd = new MySqlCommand(query, conn);
            using var reader = cmd.ExecuteReader();

            while (reader.Read())
            {
                list.Add(new Availability
                {
                    AvailabilityID = Convert.ToInt32(reader["Id"]),
                    UserID = Convert.ToInt32(reader["UserId"]),
                    ShiftDate = Convert.ToDateTime(reader["AvailableDate"]),
                    ShiftName = reader["ShiftType"] != DBNull.Value ? reader["ShiftType"].ToString() : "",
                    IsAvailable = reader["IsAvailable"] != DBNull.Value && Convert.ToBoolean(reader["IsAvailable"]),
                    UserName = reader["UserName"] != DBNull.Value ? reader["UserName"].ToString() : ""
                });
            }

            return list;
        }

        public bool AddAvailability(Availability availability)
        {
            using var conn = new MySqlConnection(_connectionString);
            conn.Open();

            string query = @"INSERT INTO Availability (UserId, AvailableDate, ShiftType, IsAvailable) 
                             VALUES (@UserId, @AvailableDate, @ShiftType, @IsAvailable);";

            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@UserId", availability.UserID);
            cmd.Parameters.AddWithValue("@AvailableDate", availability.ShiftDate.ToString("yyyy-MM-dd"));
            cmd.Parameters.AddWithValue("@ShiftType", string.IsNullOrWhiteSpace(availability.ShiftName) ? "בוקר" : availability.ShiftName);
            cmd.Parameters.AddWithValue("@IsAvailable", availability.IsAvailable);

            return cmd.ExecuteNonQuery() > 0;
        }
    }
}