using System;
using MySql.Data.MySqlClient;

namespace DAL
{
    public abstract class BaseDB
    {
        protected readonly string connectionString;

        public BaseDB(string connectionString)
        {
            this.connectionString = connectionString;
        }
    }

    public class DatabaseInitializer
    {
        private readonly string _connectionString;

        public DatabaseInitializer(string connectionString)
        {
            _connectionString = connectionString;
        }

        public void Initialize()
        {
            var builder = new MySqlConnectionStringBuilder(_connectionString);
            string dbName = builder.Database;
            builder.Database = "";

            using (var conn = new MySqlConnection(builder.ConnectionString))
            {
                Console.WriteLine("[DB] Connecting to the MySQL server...");
                conn.Open();
                Console.WriteLine("[DB] Connected to the server");

                string existsSql = "SELECT COUNT(*) FROM INFORMATION_SCHEMA.SCHEMATA WHERE SCHEMA_NAME = @Name;";
                long existingDb = 0;
                using (var existsCmd = new MySqlCommand(existsSql, conn))
                {
                    existsCmd.Parameters.AddWithValue("@Name", dbName);
                    existingDb = Convert.ToInt64(existsCmd.ExecuteScalar() ?? 0);
                }

                using (var cmd = new MySqlCommand($"CREATE DATABASE IF NOT EXISTS `{dbName}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;", conn))
                {
                    cmd.ExecuteNonQuery();
                }

                Console.WriteLine(existingDb > 0
                    ? $"[DB] Database {dbName} already exists"
                    : $"[DB] Created new database: {dbName}");

                conn.ChangeDatabase(dbName);

                string[] createTablesQueries = new string[]
                {
                    @"CREATE TABLE IF NOT EXISTS Roles (
                        Id INT AUTO_INCREMENT PRIMARY KEY,
                        RoleName VARCHAR(50) NOT NULL UNIQUE
                    );",

                    @"CREATE TABLE IF NOT EXISTS Users (
                        Id INT AUTO_INCREMENT PRIMARY KEY,
                        Username VARCHAR(50) NULL,
                        Password VARCHAR(255) NOT NULL,
                        FullName VARCHAR(100) NOT NULL,
                        Email VARCHAR(100) NOT NULL UNIQUE,
                        Phone VARCHAR(20),
                        RoleId INT NOT NULL DEFAULT 2,
                        BranchId INT NOT NULL DEFAULT 1,
                        IsActive BOOLEAN NOT NULL DEFAULT TRUE,
                        FOREIGN KEY (RoleId) REFERENCES Roles(Id)
                    );",

                    @"CREATE TABLE IF NOT EXISTS Shifts (
                        Id INT AUTO_INCREMENT PRIMARY KEY,
                        BranchId INT NOT NULL DEFAULT 1,
                        Department VARCHAR(100) NULL,
                        ShiftDate DATE NOT NULL,
                        StartTime TIME NOT NULL,
                        EndTime TIME NOT NULL,
                        ShiftType VARCHAR(50) NOT NULL,
                        RequiredWorkers INT NOT NULL DEFAULT 1,
                        IsActive BOOLEAN NOT NULL DEFAULT TRUE
                    );",

                    @"CREATE TABLE IF NOT EXISTS Availability (
                        Id INT AUTO_INCREMENT PRIMARY KEY,
                        UserId INT NOT NULL,
                        AvailableDate DATE NOT NULL,
                        ShiftType VARCHAR(50) NOT NULL,
                        IsAvailable BOOLEAN NOT NULL DEFAULT TRUE,
                        FOREIGN KEY (UserId) REFERENCES Users(Id)
                    );",

                    @"CREATE TABLE IF NOT EXISTS Constraints (
                        Id INT AUTO_INCREMENT PRIMARY KEY,
                        UserId INT NOT NULL,
                        ConstraintDate DATE NOT NULL,
                        Reason VARCHAR(255),
                        Status VARCHAR(50) DEFAULT 'Pending',
                        FOREIGN KEY (UserId) REFERENCES Users(Id)
                    );",

                    @"CREATE TABLE IF NOT EXISTS ScheduleAssignments (
                        Id INT AUTO_INCREMENT PRIMARY KEY,
                        ShiftId INT NOT NULL,
                        UserId INT NOT NULL,
                        AssignedAt DATETIME DEFAULT CURRENT_TIMESTAMP,
                        FOREIGN KEY (ShiftId) REFERENCES Shifts(Id),
                        FOREIGN KEY (UserId) REFERENCES Users(Id)
                    );",

                    // טבלת מחלקות לפי סניף / מקום עבודה
                    @"CREATE TABLE IF NOT EXISTS Departments (
                        Id INT AUTO_INCREMENT PRIMARY KEY,
                        BranchId INT NOT NULL DEFAULT 1,
                        Name VARCHAR(100) NOT NULL,
                        Description VARCHAR(255) NULL,
                        IsActive BOOLEAN NOT NULL DEFAULT TRUE
                    );",

                    // טבלת קישור: אילו מחלקות מותרות לכל עובד
                    @"CREATE TABLE IF NOT EXISTS UserDepartments (
                        UserId INT NOT NULL,
                        DepartmentId INT NOT NULL,
                        PRIMARY KEY (UserId, DepartmentId),
                        FOREIGN KEY (UserId) REFERENCES Users(Id) ON DELETE CASCADE,
                        FOREIGN KEY (DepartmentId) REFERENCES Departments(Id) ON DELETE CASCADE
                    );"
                };

                foreach (var query in createTablesQueries)
                {
                    using (var cmd = new MySqlCommand(query, conn))
                    {
                        cmd.ExecuteNonQuery();
                    }
                }
                Console.WriteLine("[DB] All tables (including Departments & UserDepartments) are ready");

                using (var checkRolesCmd = new MySqlCommand("SELECT COUNT(*) FROM Roles;", conn))
                {
                    long rolesCount = Convert.ToInt64(checkRolesCmd.ExecuteScalar() ?? 0);
                    if (rolesCount == 0)
                    {
                        string insertRolesQuery = "INSERT INTO Roles (Id, RoleName) VALUES (1, 'Admin'), (2, 'Employee'), (3, 'ShiftManager');";
                        using (var roleCmd = new MySqlCommand(insertRolesQuery, conn))
                        {
                            roleCmd.ExecuteNonQuery();
                        }
                    }
                }

                using (var checkCmd = new MySqlCommand("SELECT COUNT(*) FROM Users;", conn))
                {
                    long userCount = Convert.ToInt64(checkCmd.ExecuteScalar() ?? 0);
                    if (userCount == 0)
                    {
                        string insertSeedUser = @"
                            INSERT INTO Users (Username, Password, FullName, Email, RoleId, BranchId, IsActive)
                            VALUES (@Username, @Password, @FullName, @Email, (SELECT Id FROM Roles WHERE RoleName = @RoleName), 1, TRUE);";

                        using (var adminCmd = new MySqlCommand(insertSeedUser, conn))
                        {
                            adminCmd.Parameters.AddWithValue("@Username", "admin");
                            adminCmd.Parameters.AddWithValue("@Password", BCrypt.Net.BCrypt.HashPassword("admin"));
                            adminCmd.Parameters.AddWithValue("@FullName", "מנהל מערכת");
                            adminCmd.Parameters.AddWithValue("@Email", "admin@shiftmaster.local");
                            adminCmd.Parameters.AddWithValue("@RoleName", "Admin");
                            adminCmd.ExecuteNonQuery();
                        }

                        using (var userCmd = new MySqlCommand(insertSeedUser, conn))
                        {
                            userCmd.Parameters.AddWithValue("@Username", "user");
                            userCmd.Parameters.AddWithValue("@Password", BCrypt.Net.BCrypt.HashPassword("user"));
                            userCmd.Parameters.AddWithValue("@FullName", "עובד מערכת");
                            userCmd.Parameters.AddWithValue("@Email", "user@shiftmaster.local");
                            userCmd.Parameters.AddWithValue("@RoleName", "Employee");
                            userCmd.ExecuteNonQuery();
                        }

                        using (var managerCmd = new MySqlCommand(insertSeedUser, conn))
                        {
                            managerCmd.Parameters.AddWithValue("@Username", "manager");
                            managerCmd.Parameters.AddWithValue("@Password", BCrypt.Net.BCrypt.HashPassword("manager"));
                            managerCmd.Parameters.AddWithValue("@FullName", "מנהל משמרת");
                            managerCmd.Parameters.AddWithValue("@Email", "manager@shiftmaster.local");
                            managerCmd.Parameters.AddWithValue("@RoleName", "ShiftManager");
                            managerCmd.ExecuteNonQuery();
                        }
                    }
                }

                Console.WriteLine("[DB] Initialization finished, the server is ready for requests");
            }
        }
    }
}