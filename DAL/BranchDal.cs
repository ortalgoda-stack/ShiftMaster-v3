using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MySql.Data.MySqlClient;
using Model;

namespace DAL
{
    public class BranchDal
    {
        private readonly string _connectionString;

        public BranchDal(string connectionString)
        {
            _connectionString = connectionString;
        }

        public async Task<List<Branch>> GetAllActiveBranchesAsync()
        {
            var branches = new List<Branch>();
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string query = "SELECT Id, Name, Location, JoinCode, IsActive FROM branches WHERE IsActive = 1 ORDER BY Name ASC";
            using var cmd = new MySqlCommand(query, conn);
            using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                branches.Add(new Branch
                {
                    Id = Convert.ToInt32(reader["Id"]),
                    Name = reader["Name"] != DBNull.Value ? reader["Name"].ToString()! : string.Empty,
                    Location = reader["Location"] != DBNull.Value ? reader["Location"].ToString()! : string.Empty,
                    JoinCode = reader["JoinCode"] != DBNull.Value ? reader["JoinCode"].ToString()! : string.Empty,
                    IsActive = reader["IsActive"] != DBNull.Value && Convert.ToBoolean(reader["IsActive"])
                });
            }
            return branches;
        }

        public async Task<List<Branch>> GetAllBranchesAsync()
        {
            var branches = new List<Branch>();
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string query = "SELECT Id, Name, Location, JoinCode, IsActive FROM branches ORDER BY Id ASC";
            using var cmd = new MySqlCommand(query, conn);
            using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                branches.Add(new Branch
                {
                    Id = Convert.ToInt32(reader["Id"]),
                    Name = reader["Name"] != DBNull.Value ? reader["Name"].ToString()! : string.Empty,
                    Location = reader["Location"] != DBNull.Value ? reader["Location"].ToString()! : string.Empty,
                    JoinCode = reader["JoinCode"] != DBNull.Value ? reader["JoinCode"].ToString()! : string.Empty,
                    IsActive = reader["IsActive"] != DBNull.Value && Convert.ToBoolean(reader["IsActive"])
                });
            }
            return branches;
        }

        public async Task<Branch?> AddBranchAsync(Branch branch)
        {
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string query = @"INSERT INTO branches (Name, Location, JoinCode, IsActive)
                             VALUES (@Name, @Location, @JoinCode, 1);
                             SELECT LAST_INSERT_ID();";

            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Name", branch.Name.Trim());
            cmd.Parameters.AddWithValue("@Location", branch.Location?.Trim() ?? string.Empty);
            cmd.Parameters.AddWithValue("@JoinCode", branch.JoinCode.Trim().ToUpper());

            int newId = Convert.ToInt32(await cmd.ExecuteScalarAsync() ?? 0);
            if (newId > 0)
            {
                branch.Id = newId;
                branch.Name = branch.Name.Trim();
                branch.Location = branch.Location?.Trim() ?? string.Empty;
                branch.JoinCode = branch.JoinCode.Trim().ToUpper();
                branch.IsActive = true;
                return branch;
            }
            return null;
        }

        public async Task<bool> ToggleBranchStatusAsync(int id)
        {
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string query = "UPDATE branches SET IsActive = NOT IsActive WHERE Id = @Id";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Id", id);

            return await cmd.ExecuteNonQueryAsync() > 0;
        }
        public async Task<Branch?> GetBranchByJoinCodeAsync(string joinCode)
        {
            if (string.IsNullOrWhiteSpace(joinCode))
                return null;

            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string query = "SELECT Id, Name, Location, JoinCode, IsActive FROM branches WHERE UPPER(JoinCode) = @JoinCode AND IsActive = 1 LIMIT 1";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@JoinCode", joinCode.Trim().ToUpper());

            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return new Branch
                {
                    Id = Convert.ToInt32(reader["Id"]),
                    Name = reader["Name"] != DBNull.Value ? reader["Name"].ToString()! : string.Empty,
                    Location = reader["Location"] != DBNull.Value ? reader["Location"].ToString()! : string.Empty,
                    JoinCode = reader["JoinCode"] != DBNull.Value ? reader["JoinCode"].ToString()! : string.Empty,
                    IsActive = reader["IsActive"] != DBNull.Value && Convert.ToBoolean(reader["IsActive"])
                };
            }
            return null;
        }

    }
}