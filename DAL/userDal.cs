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

        // 1. שליפת כל המשתמשים הפעילים
        public async Task<List<User>> GetAllUsersAsync()
        {
            List<User> users = new List<User>();

            using (MySqlConnection conn = new MySqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = "SELECT Id, Username, FullName, Email, Password, RoleId, IsActive FROM users WHERE IsActive = 1";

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
                                RoleId = reader["RoleId"] != DBNull.Value ? Convert.ToInt32(reader["RoleId"]) : 1,
                                IsActive = Convert.ToBoolean(reader["IsActive"])
                            });
                        }
                    }
                }
            }

            Console.WriteLine($"[Users] Read {users.Count} users");
            return users;
        }

        // 2. בדיקת כפילות אימייל
        public async Task<bool> IsEmailExistsAsync(string email)
        {
            using (MySqlConnection conn = new MySqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = "SELECT COUNT(*) FROM users WHERE Email = @Email";

                using (MySqlCommand cmd = new MySqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@Email", email);
                    long count = Convert.ToInt64(await cmd.ExecuteScalarAsync() ?? 0);
                    return count > 0;
                }
            }
        }

        // בדיקת כפילות שם משתמש
        public async Task<bool> IsUsernameExistsAsync(string username)
        {
            using (MySqlConnection conn = new MySqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = "SELECT COUNT(*) FROM users WHERE Username = @Username";

                using (MySqlCommand cmd = new MySqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@Username", username);
                    long count = Convert.ToInt64(await cmd.ExecuteScalarAsync() ?? 0);
                    return count > 0;
                }
            }
        }

        // 3. הוספת משתמש חדש - שמירת גיבוב (Hash) של הסיסמה!
        public async Task<bool> AddUserAsync(User user)
        {
            using (MySqlConnection conn = new MySqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = @"INSERT INTO users (Username, FullName, Email, Password, RoleId, IsActive) 
                                 VALUES (@Username, @FullName, @Email, @Password, @RoleId, 1);
                                 SELECT LAST_INSERT_ID();";

                using (MySqlCommand cmd = new MySqlCommand(query, conn))
                {
                    int roleId = user.RoleId > 0 ? user.RoleId : 2;
                    cmd.Parameters.AddWithValue("@Username", user.Username);
                    cmd.Parameters.AddWithValue("@FullName", user.FullName);
                    cmd.Parameters.AddWithValue("@Email", user.Email);
                    cmd.Parameters.AddWithValue("@Password", BCrypt.Net.BCrypt.HashPassword(user.Password));
                    cmd.Parameters.AddWithValue("@RoleId", roleId);

                    int newId = Convert.ToInt32(await cmd.ExecuteScalarAsync() ?? 0);
                    if (newId > 0)
                    {
                        user.Id = newId;
                        string displayName = !string.IsNullOrWhiteSpace(user.Username) ? user.Username : user.Email;
                        Console.WriteLine($"[Register] New user added: {displayName} (id {user.Id}, roleId {roleId})");
                        return true;
                    }
                    return false;
                }
            }
        }

        // עדכון סיסמה - שמירת גיבוב (Hash) של הסיסמה החדשה
        public async Task<bool> UpdatePasswordAsync(int userId, string newPassword)
        {
            using (MySqlConnection conn = new MySqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = "UPDATE users SET Password = @Password WHERE Id = @Id";

                using (MySqlCommand cmd = new MySqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@Password", BCrypt.Net.BCrypt.HashPassword(newPassword));
                    cmd.Parameters.AddWithValue("@Id", userId);
                    bool updated = await cmd.ExecuteNonQueryAsync() > 0;

                    if (updated)
                    {
                        Console.WriteLine($"[Users] Password of user {userId} updated");
                    }
                    else
                    {
                        Console.WriteLine($"[Users] Password update failed: no user with id {userId}");
                    }
                    return updated;
                }
            }
        }

        // 4. אימות התחברות מול הגיבוב השמור בעזרת BCrypt.Verify
        public async Task<User?> LoginAsync(string identifier, string password)
        {
            using (MySqlConnection conn = new MySqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = @"SELECT Id, Username, FullName, Email, Password, RoleId, IsActive 
                                 FROM users 
                                 WHERE (Email = @Identifier OR Username = @Identifier) 
                                   AND IsActive = 1";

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
                        int roleId = reader["RoleId"] != DBNull.Value ? Convert.ToInt32(reader["RoleId"]) : 1;

                        // בדיקת הסיסמה שהוקלדה מול הגיבוב השמור בטבלה
                        if (!string.IsNullOrEmpty(storedHash) && BCrypt.Net.BCrypt.Verify(password, storedHash))
                        {
                            Console.WriteLine($"[Login] Success: {username} (roleId {roleId})");
                            return new User
                            {
                                Id = Convert.ToInt32(reader["Id"]),
                                Username = username,
                                FullName = reader["FullName"] != DBNull.Value ? reader["FullName"].ToString()! : "",
                                Email = reader["Email"] != DBNull.Value ? reader["Email"].ToString()! : "",
                                Password = storedHash,
                                RoleId = roleId,
                                IsActive = Convert.ToBoolean(reader["IsActive"])
                            };
                        }

                        Console.WriteLine($"[Login] Failed, wrong password: {username}");
                        return null;
                    }
                }
            }
        }

        // 5. מחיקה רכה
        public async Task<bool> DeleteUserAsync(int id)
        {
            using (MySqlConnection conn = new MySqlConnection(_connectionString))
            {
                await conn.OpenAsync();
                string query = "UPDATE users SET IsActive = 0 WHERE Id = @Id";

                using (MySqlCommand cmd = new MySqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@Id", id);
                    bool deleted = await cmd.ExecuteNonQueryAsync() > 0;

                    if (deleted)
                    {
                        Console.WriteLine($"[Users] User {id} deleted");
                    }
                    else
                    {
                        Console.WriteLine($"[Users] Delete failed: no user with id {id}");
                    }
                    return deleted;
                }
            }
        }
    }
}