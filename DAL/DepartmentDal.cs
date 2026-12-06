using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MySql.Data.MySqlClient;
using Model;

namespace DAL
{
    public class DepartmentDal
    {
        private readonly string _connectionString;

        public DepartmentDal(string connectionString)
        {
            _connectionString = connectionString;
        }

        public async Task<List<Department>> GetAllDepartmentsAsync()
        {
            var list = new List<Department>();
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string sql = "SELECT Id, BranchId, Name, Description, IsActive FROM Departments WHERE IsActive = 1 ORDER BY Id DESC";
            using var cmd = new MySqlCommand(sql, conn);
            using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                list.Add(new Department
                {
                    Id = Convert.ToInt32(reader["Id"]),
                    BranchId = reader["BranchId"] != DBNull.Value ? Convert.ToInt32(reader["BranchId"]) : 1,
                    Name = reader["Name"]?.ToString() ?? string.Empty,
                    Description = reader["Description"] != DBNull.Value ? reader["Description"].ToString()! : string.Empty,
                    IsActive = reader["IsActive"] != DBNull.Value && Convert.ToBoolean(reader["IsActive"])
                });
            }
            return list;
        }

        public async Task<List<Department>> GetDepartmentsByBranchAsync(int branchId)
        {
            var list = new List<Department>();
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string sql = "SELECT Id, BranchId, Name, Description, IsActive FROM Departments WHERE BranchId = @BranchId AND IsActive = 1 ORDER BY Id DESC";
            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@BranchId", branchId);
            using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                list.Add(new Department
                {
                    Id = Convert.ToInt32(reader["Id"]),
                    BranchId = Convert.ToInt32(reader["BranchId"]),
                    Name = reader["Name"]?.ToString() ?? string.Empty,
                    Description = reader["Description"] != DBNull.Value ? reader["Description"].ToString()! : string.Empty,
                    IsActive = Convert.ToBoolean(reader["IsActive"])
                });
            }
            return list;
        }

        public async Task<Department?> AddDepartmentAsync(Department dept)
        {
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string sql = @"INSERT INTO Departments (BranchId, Name, Description, IsActive)
                           VALUES (@BranchId, @Name, @Description, 1);
                           SELECT LAST_INSERT_ID();";

            using var cmd = new MySqlCommand(sql, conn);
            int branchId = dept.BranchId > 0 ? dept.BranchId : 1;
            cmd.Parameters.AddWithValue("@BranchId", branchId);
            cmd.Parameters.AddWithValue("@Name", dept.Name.Trim());
            cmd.Parameters.AddWithValue("@Description", dept.Description?.Trim() ?? string.Empty);

            int newId = Convert.ToInt32(await cmd.ExecuteScalarAsync() ?? 0);
            if (newId > 0)
            {
                dept.Id = newId;
                dept.BranchId = branchId;
                dept.IsActive = true;
                Console.WriteLine($"[Departments] Created department '{dept.Name}' (id {newId}, branch {branchId})");
                return dept;
            }
            return null;
        }

        public async Task<bool> DeleteDepartmentAsync(int id)
        {
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string sql = "DELETE FROM Departments WHERE Id = @Id";
            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Id", id);
            bool deleted = await cmd.ExecuteNonQueryAsync() > 0;
            if (deleted)
            {
                Console.WriteLine($"[Departments] Deleted department {id}");
            }
            return deleted;
        }
    }
}