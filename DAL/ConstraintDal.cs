using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Model;
using MySql.Data.MySqlClient;

namespace ShiftMaster.DAL
{
    public class ConstraintRecord
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public DateTime ConstraintDate { get; set; }
        public string? Reason { get; set; }
        public string Status { get; set; } = "Pending";
        public string? UserName { get; set; }
    }

    public class ConstraintDal
    {
        private readonly string _connectionString;

        public ConstraintDal(string connectionString)
        {
            _connectionString = connectionString;
        }

        // 1. שליפת כל האילוצים (אסינכרוני עבור מסכי Blazor)
        public async Task<List<ConstraintRecord>> GetAllAsync()
        {
            var list = new List<ConstraintRecord>();

            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string query = @"SELECT c.Id, c.UserId, c.ConstraintDate, c.Reason, c.Status,
                                    COALESCE(NULLIF(u.FullName, ''), u.Username) AS UserName
                             FROM Constraints c
                             LEFT JOIN Users u ON c.UserId = u.Id;";

            using var cmd = new MySqlCommand(query, conn);
            using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                list.Add(new ConstraintRecord
                {
                    Id = Convert.ToInt32(reader["Id"]),
                    UserId = Convert.ToInt32(reader["UserId"]),
                    ConstraintDate = Convert.ToDateTime(reader["ConstraintDate"]),
                    Reason = reader["Reason"] != DBNull.Value ? reader["Reason"].ToString() : string.Empty,
                    Status = reader["Status"] != DBNull.Value ? reader["Status"].ToString()! : "Pending",
                    UserName = reader["UserName"] != DBNull.Value ? reader["UserName"].ToString() : string.Empty
                });
            }

            return list;
        }

        // 2. שמירת אילוצים שבועיים לעובד (מחליף אילוצים קודמים באותו שבוע ללא כפילויות)
        public async Task SaveWeekConstraintsAsync(int userId, DateTime weekStart, List<ConstraintRecord> items)
        {
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            DateTime weekEnd = weekStart.Date.AddDays(6);

            string deleteQuery = @"DELETE FROM Constraints 
                                   WHERE UserId = @UserId 
                                     AND ConstraintDate >= @StartDate 
                                     AND ConstraintDate <= @EndDate;";

            using (var delCmd = new MySqlCommand(deleteQuery, conn))
            {
                delCmd.Parameters.AddWithValue("@UserId", userId);
                delCmd.Parameters.AddWithValue("@StartDate", weekStart.ToString("yyyy-MM-dd"));
                delCmd.Parameters.AddWithValue("@EndDate", weekEnd.ToString("yyyy-MM-dd"));
                await delCmd.ExecuteNonQueryAsync();
            }

            string insertQuery = @"INSERT INTO Constraints (UserId, ConstraintDate, Reason, Status)
                                   VALUES (@UserId, @ConstraintDate, @Reason, @Status);";

            foreach (var item in items)
            {
                using var insCmd = new MySqlCommand(insertQuery, conn);
                insCmd.Parameters.AddWithValue("@UserId", userId);
                insCmd.Parameters.AddWithValue("@ConstraintDate", item.ConstraintDate.ToString("yyyy-MM-dd"));
                insCmd.Parameters.AddWithValue("@Reason", item.Reason ?? "אילוץ אישי");
                insCmd.Parameters.AddWithValue("@Status", string.IsNullOrWhiteSpace(item.Status) ? "Pending" : item.Status);
                await insCmd.ExecuteNonQueryAsync();
            }
        }

        // 3. עדכון סטטוס אילוץ (Approved / Rejected) על ידי מנהל
        public async Task<bool> UpdateStatusAsync(int id, string status)
        {
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string query = "UPDATE Constraints SET Status = @Status WHERE Id = @Id;";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Status", status);
            cmd.Parameters.AddWithValue("@Id", id);

            return await cmd.ExecuteNonQueryAsync() > 0;
        }

        // 4. שמירה על תאימות למתודות הקיימות במערכת
        public List<ConstraintModel> GetAllConstraints()
        {
            var list = new List<ConstraintModel>();

            using var conn = new MySqlConnection(_connectionString);
            conn.Open();

            string query = @"SELECT c.Id, c.UserId, c.ConstraintDate, c.Reason, c.Status,
                                    COALESCE(NULLIF(u.FullName, ''), u.Username) AS UserName
                             FROM Constraints c
                             LEFT JOIN Users u ON c.UserId = u.Id;";

            using var cmd = new MySqlCommand(query, conn);
            using var reader = cmd.ExecuteReader();

            while (reader.Read())
            {
                list.Add(new ConstraintModel
                {
                    ConstraintID = Convert.ToInt32(reader["Id"]),
                    UserID = Convert.ToInt32(reader["UserId"]),
                    CreatedAt = Convert.ToDateTime(reader["ConstraintDate"]),
                    Reason = reader["Reason"] != DBNull.Value ? reader["Reason"].ToString() : "",
                    CreatedByRole = reader["Status"] != DBNull.Value ? reader["Status"].ToString()! : "Pending",
                    UserName = reader["UserName"] != DBNull.Value ? reader["UserName"].ToString() : ""
                });
            }

            return list;
        }

        public bool AddConstraint(ConstraintModel constraint)
        {
            using var conn = new MySqlConnection(_connectionString);
            conn.Open();

            DateTime date = constraint.CreatedAt == default ? DateTime.Today : constraint.CreatedAt;

            string query = @"INSERT INTO Constraints (UserId, ConstraintDate, Reason, Status) 
                             VALUES (@UserId, @ConstraintDate, @Reason, @Status);";

            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@UserId", constraint.UserID);
            cmd.Parameters.AddWithValue("@ConstraintDate", date.ToString("yyyy-MM-dd"));
            cmd.Parameters.AddWithValue("@Reason", constraint.Reason ?? "");
            cmd.Parameters.AddWithValue("@Status", "Pending");

            return cmd.ExecuteNonQuery() > 0;
        }
    }
}