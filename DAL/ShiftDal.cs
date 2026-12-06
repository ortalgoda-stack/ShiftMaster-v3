using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MySql.Data.MySqlClient;
using Model;

namespace DAL
{
    public class ShiftDal
    {
        private readonly string _connectionString;

        public ShiftDal(string connectionString)
        {
            _connectionString = connectionString;
        }

        // 1. שליפת כל המשמרות הפעילות (כולל סניף ועמדת עבודה)
        public async Task<List<Shift>> GetAllShiftsAsync()
        {
            var shifts = new List<Shift>();
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string query = @"SELECT Id, BranchId, Department, ShiftType, ShiftDate, StartTime, EndTime, RequiredWorkers, IsActive 
                             FROM shifts 
                             WHERE IsActive = 1 
                             ORDER BY ShiftDate ASC, StartTime ASC";

            using var cmd = new MySqlCommand(query, conn);
            using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                shifts.Add(new Shift
                {
                    Id = Convert.ToInt32(reader["Id"]),
                    BranchId = reader["BranchId"] != DBNull.Value ? Convert.ToInt32(reader["BranchId"]) : 1,
                    Department = reader["Department"]?.ToString() ?? "כללי",
                    ShiftType = reader["ShiftType"]?.ToString() ?? string.Empty,
                    ShiftDate = Convert.ToDateTime(reader["ShiftDate"]),
                    StartTime = (TimeSpan)reader["StartTime"],
                    EndTime = (TimeSpan)reader["EndTime"],
                    RequiredWorkers = Convert.ToInt32(reader["RequiredWorkers"]),
                    IsActive = reader["IsActive"] != DBNull.Value && Convert.ToBoolean(reader["IsActive"])
                });
            }
            return shifts;
        }

        // 2. יצירת משמרת חדשה במקום עבודה ועמדה ספציפיים
        public async Task<bool> AddShiftAsync(Shift shift)
        {
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string query = @"INSERT INTO shifts (BranchId, Department, ShiftType, ShiftDate, StartTime, EndTime, RequiredWorkers, IsActive) 
                             VALUES (@BranchId, @Department, @ShiftType, @ShiftDate, @StartTime, @EndTime, @RequiredWorkers, 1)";

            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@BranchId", shift.BranchId > 0 ? shift.BranchId : 1);
            cmd.Parameters.AddWithValue("@Department", string.IsNullOrWhiteSpace(shift.Department) ? "כללי" : shift.Department);
            cmd.Parameters.AddWithValue("@ShiftType", shift.ShiftType);
            cmd.Parameters.AddWithValue("@ShiftDate", shift.ShiftDate.Date);
            cmd.Parameters.AddWithValue("@StartTime", shift.StartTime);
            cmd.Parameters.AddWithValue("@EndTime", shift.EndTime);
            cmd.Parameters.AddWithValue("@RequiredWorkers", shift.RequiredWorkers);

            return await cmd.ExecuteNonQueryAsync() > 0;
        }

        // 3. עדכון משמרת קיימת
        public async Task<bool> UpdateShiftAsync(Shift shift)
        {
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string query = @"UPDATE shifts 
                             SET Department = @Department,
                                 ShiftType = @ShiftType, 
                                 ShiftDate = @ShiftDate, 
                                 StartTime = @StartTime, 
                                 EndTime = @EndTime, 
                                 RequiredWorkers = @RequiredWorkers 
                             WHERE Id = @Id";

            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Id", shift.Id);
            cmd.Parameters.AddWithValue("@Department", string.IsNullOrWhiteSpace(shift.Department) ? "כללי" : shift.Department);
            cmd.Parameters.AddWithValue("@ShiftType", shift.ShiftType);
            cmd.Parameters.AddWithValue("@ShiftDate", shift.ShiftDate.Date);
            cmd.Parameters.AddWithValue("@StartTime", shift.StartTime);
            cmd.Parameters.AddWithValue("@EndTime", shift.EndTime);
            cmd.Parameters.AddWithValue("@RequiredWorkers", shift.RequiredWorkers);

            return await cmd.ExecuteNonQueryAsync() > 0;
        }

        // 4. מחיקה לוגית (השבתת משמרת)
        public async Task<bool> DeleteShiftAsync(int id)
        {
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string query = "UPDATE shifts SET IsActive = 0 WHERE Id = @Id";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Id", id);

            return await cmd.ExecuteNonQueryAsync() > 0;
        }
    }
}