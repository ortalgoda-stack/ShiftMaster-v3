using System;
using System.Collections.Generic;
using MySql.Data.MySqlClient;
using Model;

namespace ShiftMaster.DAL
{
    public class ScheduleAssignmentDal
    {
        private readonly string _connectionString;

        public ScheduleAssignmentDal(string connectionString)
        {
            _connectionString = connectionString;
        }

        public List<ScheduleAssignment> GetAllAssignments()
        {
            var list = new List<ScheduleAssignment>();

            using var conn = new MySqlConnection(_connectionString);
            conn.Open();

            string query = @"SELECT sa.Id AS AssignmentID, sa.UserId AS UserID, sa.ShiftId AS ShiftID, sa.AssignedAt AS ShiftDate, 'Approved' AS Status,
                                    u.FullName AS UserName, s.ShiftType AS ShiftName
                             FROM scheduleassignments sa
                             LEFT JOIN users u ON sa.UserId = u.Id
                             LEFT JOIN shifts s ON sa.ShiftId = s.Id";

            using var cmd = new MySqlCommand(query, conn);
            using var reader = cmd.ExecuteReader();

            while (reader.Read())
            {
                list.Add(new ScheduleAssignment
                {
                    AssignmentID = Convert.ToInt32(reader["AssignmentID"]),
                    UserID = Convert.ToInt32(reader["UserID"]),
                    ShiftID = Convert.ToInt32(reader["ShiftID"]),
                    AssignmentDate = reader["ShiftDate"] != DBNull.Value ? Convert.ToDateTime(reader["ShiftDate"]) : DateTime.Now,
                    Status = "Approved",
                    UserName = reader["UserName"] != DBNull.Value ? reader["UserName"].ToString() : "",
                    ShiftName = reader["ShiftName"] != DBNull.Value ? reader["ShiftName"].ToString() : ""
                });
            }
            return list;
        }

        public bool AddAssignment(ScheduleAssignment assignment)
        {
            using var conn = new MySqlConnection(_connectionString);
            conn.Open();

            string checkQuery = "SELECT COUNT(*) FROM scheduleassignments WHERE UserId = @UserId AND ShiftId = @ShiftId";
            using (var checkCmd = new MySqlCommand(checkQuery, conn))
            {
                checkCmd.Parameters.AddWithValue("@UserId", assignment.UserID);
                checkCmd.Parameters.AddWithValue("@ShiftId", assignment.ShiftID);
                if (Convert.ToInt32(checkCmd.ExecuteScalar()) > 0)
                    return false;
            }

            string query = @"INSERT INTO scheduleassignments (UserId, ShiftId, AssignedAt) 
                             VALUES (@UserId, @ShiftId, @AssignedAt)";

            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@UserId", assignment.UserID);
            cmd.Parameters.AddWithValue("@ShiftId", assignment.ShiftID);
            cmd.Parameters.AddWithValue("@AssignedAt", assignment.AssignmentDate);

            return cmd.ExecuteNonQuery() > 0;
        }

        public bool DeleteAssignment(int assignmentId)
        {
            using var conn = new MySqlConnection(_connectionString);
            conn.Open();

            string query = "DELETE FROM scheduleassignments WHERE Id = @AssignmentID";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@AssignmentID", assignmentId);

            return cmd.ExecuteNonQuery() > 0;
        }
    }
}