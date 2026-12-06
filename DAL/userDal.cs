using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MySql.Data.MySqlClient;
using Model;

namespace DAL
{
    public class userDal
    {
        private readonly string _connectionString;

        public userDal(string connectionString)
        {
            _connectionString = connectionString;
        }

        public async Task<List<User>> GetAllUsersAsync()
        {
            List<User> users = new List<User>();

            using (MySqlConnection conn = new MySqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = "SELECT Id, Username, FullName, Email, Password, RoleId, BranchId, IsActive FROM Users ORDER BY IsActive ASC, Id DESC";
                using (MySqlCommand cmd = new MySqlCommand(query, conn))
                {
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            users.Add(new User
                            {
                                Id = Convert.ToInt32(reader["Id"]),
                                Username = reader["Username"] != DBNull.Value ? reader["Username"].ToString()! : "",
                                FullName = reader["FullName"] != DBNull.Value ? reader["FullName"].ToString()! : "",
                                Email = reader["Email"] != DBNull.Value ? reader["Email"].ToString()! : "",
                                Password = reader["Password"] != DBNull.Value ? reader["Password"].ToString()! : "",
                                RoleId = reader["RoleId"] != DBNull.Value ? Convert.ToInt32(reader["RoleId"]) : 2,
                                BranchId = reader["BranchId"] != DBNull.Value ? Convert.ToInt32(reader["BranchId"]) : 1,
                                IsActive = Convert.ToBoolean(reader["IsActive"])
                            });
                        }
                    }
                }

                // טעינת המחלקות המותרות לכל עובד לאחר סגירת ה-Reader הראשון
                foreach (var u in users)
                {
                    u.AllowedDepartmentIds = await GetUserDepartmentIdsInternalAsync(conn, u.Id);
                }
            }

            Console.WriteLine($"[Users] Read {users.Count} users");
            return users;
        }

        private async Task<List<int>> GetUserDepartmentIdsInternalAsync(MySqlConnection conn, int userId)
        {
            var ids = new List<int>();
            string sql = "SELECT DepartmentId FROM UserDepartments WHERE UserId = @UserId";
            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@UserId", userId);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                ids.Add(Convert.ToInt32(reader["DepartmentId"]));
            }
            return ids;
        }

        public async Task<bool> UpdateUserDepartmentsAsync(int userId, List<int> departmentIds)
        {
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            using (var deleteCmd = new MySqlCommand("DELETE FROM UserDepartments WHERE UserId = @UserId", conn))
            {
                deleteCmd.Parameters.AddWithValue("@UserId", userId);
                await deleteCmd.ExecuteNonQueryAsync();
            }

            if (departmentIds != null)
            {
                foreach (int deptId in departmentIds)
                {
                    using var insertCmd = new MySqlCommand(
                        "INSERT IGNORE INTO UserDepartments (UserId, DepartmentId) VALUES (@UserId, @DeptId)", conn);
                    insertCmd.Parameters.AddWithValue("@UserId", userId);
                    insertCmd.Parameters.AddWithValue("@DeptId", deptId);
                    await insertCmd.ExecuteNonQueryAsync();
                }
            }

            Console.WriteLine($"[Users] Updated departments for user {userId} (count: {departmentIds?.Count ?? 0})");
            return true;
        }

        public async Task<bool> IsEmailExistsAsync(string email)
        {
            using (MySqlConnection conn = new MySqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = "SELECT COUNT(*) FROM Users WHERE Email = @Email";

                using (MySqlCommand cmd = new MySqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@Email", email);
                    long count = Convert.ToInt64(await cmd.ExecuteScalarAsync() ?? 0);
                    return count > 0;
                }
            }
        }

        public async Task<bool> IsUsernameExistsAsync(string username)
        {
            using (MySqlConnection conn = new MySqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = "SELECT COUNT(*) FROM Users WHERE Username = @Username";

                using (MySqlCommand cmd = new MySqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@Username", username);
                    long count = Convert.ToInt64(await cmd.ExecuteScalarAsync() ?? 0);
                    return count > 0;
                }
            }
        }

        public async Task<bool> AddUserAsync(User user)
        {
            using (MySqlConnection conn = new MySqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = @"INSERT INTO Users (Username, FullName, Email, Password, RoleId, BranchId, IsActive) 
                                 VALUES (@Username, @FullName, @Email, @Password, @RoleId, @BranchId, 0);
                                 SELECT LAST_INSERT_ID();";

                using (MySqlCommand cmd = new MySqlCommand(query, conn))
                {
                    int roleId = user.RoleId > 0 ? user.RoleId : 2;
                    int branchId = user.BranchId > 0 ? user.BranchId : 1;

                    cmd.Parameters.AddWithValue("@Username", user.Username);
                    cmd.Parameters.AddWithValue("@FullName", user.FullName);
                    cmd.Parameters.AddWithValue("@Email", user.Email);
                    cmd.Parameters.AddWithValue("@Password", BCrypt.Net.BCrypt.HashPassword(user.Password));
                    cmd.Parameters.AddWithValue("@RoleId", roleId);
                    cmd.Parameters.AddWithValue("@BranchId", branchId);

                    int newId = Convert.ToInt32(await cmd.ExecuteScalarAsync() ?? 0);
                    if (newId > 0)
                    {
                        user.Id = newId;
                        string displayName = !string.IsNullOrWhiteSpace(user.Username) ? user.Username : user.Email;
                        Console.WriteLine($"[Register] New user added (pending approval): {displayName} (id {user.Id}, roleId {roleId}, branchId {branchId})");
                        return true;
                    }
                    return false;
                }
            }
        }

        public async Task<bool> UpdatePasswordAsync(int userId, string newPassword)
        {
            using (MySqlConnection conn = new MySqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = "UPDATE Users SET Password = @Password WHERE Id = @Id";

                using (MySqlCommand cmd = new MySqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@Password", BCrypt.Net.BCrypt.HashPassword(newPassword));
                    cmd.Parameters.AddWithValue("@Id", userId);
                    return await cmd.ExecuteNonQueryAsync() > 0;
                }
            }
        }

        public async Task<User?> LoginAsync(string identifier, string password)
        {
            using (MySqlConnection conn = new MySqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = @"SELECT Id, Username, FullName, Email, Password, RoleId, BranchId, IsActive 
                                 FROM Users 
                                 WHERE (Email = @Identifier OR Username = @Identifier)
                                 LIMIT 1;";

                User? loggedUser = null;

                using (MySqlCommand cmd = new MySqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@Identifier", identifier);

                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        if (!await reader.ReadAsync())
                        {
                            Console.WriteLine($"[Login] Failed, username/email not found: {identifier}");
                            return null;
                        }

                        string storedHash = reader["Password"] != DBNull.Value ? reader["Password"].ToString()! : "";
                        string username = reader["Username"] != DBNull.Value ? reader["Username"].ToString()! : identifier;
                        int roleId = reader["RoleId"] != DBNull.Value ? Convert.ToInt32(reader["RoleId"]) : 2;
                        int branchId = reader["BranchId"] != DBNull.Value ? Convert.ToInt32(reader["BranchId"]) : 1;
                        bool isActive = reader["IsActive"] != DBNull.Value && Convert.ToBoolean(reader["IsActive"]);

                        if (!string.IsNullOrEmpty(storedHash) && BCrypt.Net.BCrypt.Verify(password, storedHash))
                        {
                            loggedUser = new User
                            {
                                Id = Convert.ToInt32(reader["Id"]),
                                Username = username,
                                FullName = reader["FullName"] != DBNull.Value ? reader["FullName"].ToString()! : "",
                                Email = reader["Email"] != DBNull.Value ? reader["Email"].ToString()! : "",
                                Password = storedHash,
                                RoleId = roleId,
                                BranchId = branchId,
                                IsActive = isActive
                            };
                        }
                    }
                }

                if (loggedUser != null)
                {
                    loggedUser.AllowedDepartmentIds = await GetUserDepartmentIdsInternalAsync(conn, loggedUser.Id);
                    Console.WriteLine(loggedUser.IsActive
                        ? $"[Login] Success: {loggedUser.Username} (roleId {loggedUser.RoleId}, branchId {loggedUser.BranchId})"
                        : $"[Login] Blocked, account pending approval: {loggedUser.Username}");
                    return loggedUser;
                }

                Console.WriteLine($"[Login] Failed, wrong password for: {identifier}");
                return null;
            }
        }

        public async Task<bool> DeleteUserAsync(int id)
        {
            using (MySqlConnection conn = new MySqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = "UPDATE Users SET IsActive = 0 WHERE Id = @Id";
                using (MySqlCommand cmd = new MySqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@Id", id);
                    return await cmd.ExecuteNonQueryAsync() > 0;
                }
            }
        }

        public async Task<bool> ActivateUserAsync(int id)
        {
            using (MySqlConnection conn = new MySqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = "UPDATE Users SET IsActive = 1 WHERE Id = @Id";
                using (MySqlCommand cmd = new MySqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@Id", id);
                    return await cmd.ExecuteNonQueryAsync() > 0;
                }
            }
        }

        public async Task<bool> UpdateUserRoleAsync(int id, int newRoleId)
        {
            using (MySqlConnection conn = new MySqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = "UPDATE Users SET RoleId = @RoleId WHERE Id = @Id";
                using (MySqlCommand cmd = new MySqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@RoleId", newRoleId);
                    cmd.Parameters.AddWithValue("@Id", id);
                    return await cmd.ExecuteNonQueryAsync() > 0;
                }
            }
        }

        public async Task<bool> UpdateUserBranchAsync(int id, int newBranchId)
        {
            using (MySqlConnection conn = new MySqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = "UPDATE Users SET BranchId = @BranchId WHERE Id = @Id";
                using (MySqlCommand cmd = new MySqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@BranchId", newBranchId);
                    cmd.Parameters.AddWithValue("@Id", id);
                    return await cmd.ExecuteNonQueryAsync() > 0;
                }
            }
        }
    }
}