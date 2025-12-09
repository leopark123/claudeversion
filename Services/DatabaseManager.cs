using System;
using System.Collections.Generic;
using System.Data;
using Microsoft.Data.Sqlite;
using System.IO;
using OpcPlcConnector.Models;

namespace OpcPlcConnector.Services
{
    public class DatabaseManager : IDisposable
    {
        private SqliteConnection _connection;
        private readonly string _connectionString;
        public event EventHandler<string> LogMessage;

        public DatabaseManager(string dbPath = "PlcData.db")
        {
            _connectionString = $"Data Source={dbPath}";
            InitializeDatabase();
        }

        private void InitializeDatabase()
        {
            try
            {
                string dbFile = _connectionString.Replace("Data Source=", "");
                bool dbExists = File.Exists(dbFile);

                _connection = new SqliteConnection(_connectionString);
                _connection.Open();

                CreateTables();
                if (!dbExists) Log("已创建新数据库");
            }
            catch (Exception ex)
            {
                Log($"数据库初始化失败: {ex.Message}");
                throw;
            }
        }

        private void CreateTables()
        {
            var commands = new[]
            {
                @"CREATE TABLE IF NOT EXISTS Devices (
                    DeviceId INTEGER PRIMARY KEY AUTOINCREMENT,
                    DeviceName TEXT NOT NULL,
                    DeviceType TEXT,
                    Location TEXT,
                    InstallDate TEXT,
                    Status TEXT DEFAULT 'Normal',
                    LastMaintenanceDate TEXT,
                    CreatedAt TEXT DEFAULT CURRENT_TIMESTAMP)",

                @"CREATE TABLE IF NOT EXISTS TagConfigurations (
                    TagId INTEGER PRIMARY KEY AUTOINCREMENT,
                    DeviceId INTEGER,
                    TagPath TEXT NOT NULL,
                    TagName TEXT,
                    DataType TEXT,
                    Unit TEXT,
                    NormalMin REAL, NormalMax REAL,
                    WarningMin REAL, WarningMax REAL,
                    CriticalMin REAL, CriticalMax REAL,
                    IsMonitored INTEGER DEFAULT 1,
                    SamplingInterval INTEGER DEFAULT 1000,
                    FOREIGN KEY (DeviceId) REFERENCES Devices(DeviceId) ON DELETE CASCADE)",

                @"CREATE TABLE IF NOT EXISTS HistoricalData (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    TagId INTEGER,
                    Value REAL,
                    Quality TEXT,
                    Timestamp TEXT DEFAULT CURRENT_TIMESTAMP,
                    FOREIGN KEY (TagId) REFERENCES TagConfigurations(TagId) ON DELETE CASCADE)",

                @"CREATE TABLE IF NOT EXISTS AlarmRecords (
                    AlarmId INTEGER PRIMARY KEY AUTOINCREMENT,
                    TagId INTEGER,
                    DeviceId INTEGER,
                    AlarmLevel TEXT,
                    AlarmType TEXT,
                    Message TEXT,
                    Value REAL,
                    Threshold REAL,
                    OccurredAt TEXT,
                    Status TEXT DEFAULT 'Active')",

                @"CREATE TABLE IF NOT EXISTS MaintenanceRecords (
                    MaintenanceId INTEGER PRIMARY KEY AUTOINCREMENT,
                    DeviceId INTEGER,
                    MaintenanceType TEXT,
                    Description TEXT,
                    ScheduledDate TEXT,
                    Status TEXT DEFAULT 'Scheduled')",

    @"CREATE TABLE IF NOT EXISTS Users (
    UserId INTEGER PRIMARY KEY AUTOINCREMENT,
    Username TEXT NOT NULL UNIQUE,
    PasswordHash TEXT NOT NULL,
    FullName TEXT,
    Email TEXT,
    Role TEXT DEFAULT 'Operator',
    IsActive INTEGER DEFAULT 1,
    CreatedAt TEXT DEFAULT CURRENT_TIMESTAMP,
    LastLoginAt TEXT,
    LastLoginIp TEXT,
    RememberToken TEXT,
    RememberTokenExpiry TEXT)",

    @"CREATE TABLE IF NOT EXISTS OperationLogs (
    LogId INTEGER PRIMARY KEY AUTOINCREMENT,
    UserId INTEGER,
    Username TEXT,
    Operation TEXT NOT NULL,
    Description TEXT,
    IpAddress TEXT,
    IsSuccess INTEGER DEFAULT 1,
    ErrorMessage TEXT,
    CreatedAt TEXT DEFAULT CURRENT_TIMESTAMP,
    FOREIGN KEY (UserId) REFERENCES Users(UserId) ON DELETE SET NULL)"


            };

            foreach (var sql in commands)
            {
                using (var cmd = new SqliteCommand(sql, _connection)) cmd.ExecuteNonQuery();
            }
            CreateLibPlcTagTable();
        }

        private void CreateLibPlcTagTable()
        {
            // LibPlcTag 标签配置表
            string sql = @"CREATE TABLE IF NOT EXISTS LibPlcTagConfigurations (
                TagId INTEGER PRIMARY KEY AUTOINCREMENT,
                DeviceId INTEGER,
                TagName TEXT NOT NULL,
                TagPath TEXT NOT NULL,
                Scope INTEGER DEFAULT 0,
                ProgramName TEXT,
                DataType INTEGER DEFAULT 3,
                Unit TEXT,
                NormalMin REAL DEFAULT 0,
                NormalMax REAL DEFAULT 100,
                WarningMin REAL DEFAULT 0,
                WarningMax REAL DEFAULT 0,
                CriticalMin REAL DEFAULT 0,
                CriticalMax REAL DEFAULT 0,
                IsMonitored INTEGER DEFAULT 1,
                SamplingInterval INTEGER DEFAULT 1000,
                Description TEXT,
                CreatedAt TEXT DEFAULT CURRENT_TIMESTAMP,
                LastTestedAt TEXT,
                TestSuccess INTEGER DEFAULT 0,
                FOREIGN KEY (DeviceId) REFERENCES Devices(DeviceId) ON DELETE CASCADE
            )";
            using (var cmd = new SqliteCommand(sql, _connection)) cmd.ExecuteNonQuery();

            // LibPlcTag 专用历史数据表（独立于 OPC DA 的历史数据）
            string histSql = @"CREATE TABLE IF NOT EXISTS LibPlcTagHistoricalData (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                TagId INTEGER,
                Value REAL,
                Quality TEXT,
                Timestamp TEXT DEFAULT CURRENT_TIMESTAMP,
                FOREIGN KEY (TagId) REFERENCES LibPlcTagConfigurations(TagId) ON DELETE CASCADE
            )";
            using (var cmd = new SqliteCommand(histSql, _connection)) cmd.ExecuteNonQuery();

            // 创建索引以提高查询性能
            string indexSql = @"CREATE INDEX IF NOT EXISTS idx_libplctag_hist_tagid_time 
                ON LibPlcTagHistoricalData(TagId, Timestamp)";
            using (var cmd = new SqliteCommand(indexSql, _connection)) cmd.ExecuteNonQuery();
        }

        #region 用户管理

        /// <summary>
        /// 创建用户相关表
        /// </summary>
        private void CreateUserTables()
        {
            var commands = new[]
            {
                @"CREATE TABLE IF NOT EXISTS Users (
                    UserId INTEGER PRIMARY KEY AUTOINCREMENT,
                    Username TEXT NOT NULL UNIQUE,
                    PasswordHash TEXT NOT NULL,
                    FullName TEXT,
                    Email TEXT,
                    Role TEXT NOT NULL DEFAULT 'Operator',
                    IsActive INTEGER DEFAULT 1,
                    CreatedAt TEXT DEFAULT CURRENT_TIMESTAMP,
                    LastLoginAt TEXT,
                    LastLoginIp TEXT,
                    RememberToken TEXT,
                    RememberTokenExpiry TEXT
                )",

                @"CREATE TABLE IF NOT EXISTS OperationLogs (
                    LogId INTEGER PRIMARY KEY AUTOINCREMENT,
                    UserId INTEGER DEFAULT 0,
                    Username TEXT,
                    Operation TEXT NOT NULL,
                    Description TEXT,
                    IpAddress TEXT,
                    IsSuccess INTEGER DEFAULT 1,
                    ErrorMessage TEXT,
                    CreatedAt TEXT DEFAULT CURRENT_TIMESTAMP
                )",

                @"CREATE INDEX IF NOT EXISTS idx_users_username ON Users(Username)",
                @"CREATE INDEX IF NOT EXISTS idx_logs_userid ON OperationLogs(UserId)",
                @"CREATE INDEX IF NOT EXISTS idx_logs_created ON OperationLogs(CreatedAt DESC)"
            };

            foreach (var sql in commands)
            {
                using (var cmd = new SqliteCommand(sql, _connection))
                    cmd.ExecuteNonQuery();
            }
        }

        /// <summary>
        /// 获取所有用户
        /// </summary>
        public List<User> GetAllUsers()
        {
            var list = new List<User>();
            string sql = "SELECT * FROM Users ORDER BY CreatedAt DESC";

            using (var cmd = new SqliteCommand(sql, _connection))
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    list.Add(ReadUserFromDataReader(r));
                }
            }

            return list;
        }

        /// <summary>
        /// 根据ID获取用户
        /// </summary>
        public User GetUserById(int userId)
        {
            string sql = "SELECT * FROM Users WHERE UserId = @Id";

            using (var cmd = new SqliteCommand(sql, _connection))
            {
                cmd.Parameters.AddWithValue("@Id", userId);
                using (var r = cmd.ExecuteReader())
                {
                    if (r.Read())
                    {
                        return ReadUserFromDataReader(r);
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// 根据用户名获取用户
        /// </summary>
        public User GetUserByUsername(string username)
        {
            string sql = "SELECT * FROM Users WHERE Username = @Username COLLATE NOCASE";

            using (var cmd = new SqliteCommand(sql, _connection))
            {
                cmd.Parameters.AddWithValue("@Username", username);
                using (var r = cmd.ExecuteReader())
                {
                    if (r.Read())
                    {
                        return ReadUserFromDataReader(r);
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// 添加用户
        /// </summary>
        public int AddUser(User user)
        {
            string sql = @"INSERT INTO Users 
                (Username, PasswordHash, FullName, Email, Role, IsActive, CreatedAt)
                VALUES (@Username, @PasswordHash, @FullName, @Email, @Role, @IsActive, @CreatedAt);
                SELECT last_insert_rowid();";

            using (var cmd = new SqliteCommand(sql, _connection))
            {
                cmd.Parameters.AddWithValue("@Username", user.Username);
                cmd.Parameters.AddWithValue("@PasswordHash", user.PasswordHash);
                cmd.Parameters.AddWithValue("@FullName", user.FullName ?? "");
                cmd.Parameters.AddWithValue("@Email", user.Email ?? "");
                cmd.Parameters.AddWithValue("@Role", user.Role.ToString());
                cmd.Parameters.AddWithValue("@IsActive", user.IsActive ? 1 : 0);
                cmd.Parameters.AddWithValue("@CreatedAt", user.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss"));

                user.UserId = Convert.ToInt32(cmd.ExecuteScalar());
                return user.UserId;
            }
        }

        /// <summary>
        /// 更新用户信息
        /// </summary>
        public void UpdateUser(User user)
        {
            string sql = @"UPDATE Users SET 
                Username = @Username,
                FullName = @FullName,
                Email = @Email,
                Role = @Role,
                IsActive = @IsActive
                WHERE UserId = @Id";

            using (var cmd = new SqliteCommand(sql, _connection))
            {
                cmd.Parameters.AddWithValue("@Id", user.UserId);
                cmd.Parameters.AddWithValue("@Username", user.Username);
                cmd.Parameters.AddWithValue("@FullName", user.FullName ?? "");
                cmd.Parameters.AddWithValue("@Email", user.Email ?? "");
                cmd.Parameters.AddWithValue("@Role", user.Role.ToString());
                cmd.Parameters.AddWithValue("@IsActive", user.IsActive ? 1 : 0);

                cmd.ExecuteNonQuery();
            }
        }

        /// <summary>
        /// 更新用户登录信息
        /// </summary>
        public void UpdateUserLoginInfo(int userId,string ipAddress)
        {
            string sql = @"UPDATE Users SET 
                LastLoginAt = @LastLoginAt,
                LastLoginIp = @LastLoginIp
                WHERE UserId = @Id";

            using (var cmd = new SqliteCommand(sql, _connection))
            {
                cmd.Parameters.AddWithValue("@Id", userId);
                cmd.Parameters.AddWithValue("@LastLoginAt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                cmd.Parameters.AddWithValue("@LastLoginIp", ipAddress ?? "");
                cmd.ExecuteNonQuery();
            }
        }

        /// <summary>
        /// 更新用户密码
        /// </summary>
        public void UpdateUserPassword(int userId, string passwordHash)
        {
            string sql = "UPDATE Users SET PasswordHash = @PasswordHash WHERE UserId = @Id";

            using (var cmd = new SqliteCommand(sql, _connection))
            {
                cmd.Parameters.AddWithValue("@Id", userId);
                cmd.Parameters.AddWithValue("@PasswordHash", passwordHash);
                cmd.ExecuteNonQuery();
            }
        }

        /// <summary>
        /// 删除用户
        /// </summary>
        public void DeleteUser(int userId)
        {
            string sql = "DELETE FROM Users WHERE UserId = @Id";

            using (var cmd = new SqliteCommand(sql, _connection))
            {
                cmd.Parameters.AddWithValue("@Id", userId);
                cmd.ExecuteNonQuery();
            }
        }

        /// <summary>
        /// 从 DataReader 读取用户对象
        /// </summary>
        private User ReadUserFromDataReader(SqliteDataReader r)
        {
            var user = new User
            {
                UserId = r.GetInt32(0),
                Username = r.GetString(1),
                PasswordHash = r.GetString(2),
                FullName = r.IsDBNull(3) ? "" : r.GetString(3),
                Email = r.IsDBNull(4) ? "" : r.GetString(4),
                IsActive = r.GetInt32(6) == 1,
                CreatedAt = DateTime.Parse(r.GetString(7))
            };

            user.RoleString = r.GetString(5);

            if (!r.IsDBNull(8))
                user.LastLoginAt = DateTime.Parse(r.GetString(8));

            if (!r.IsDBNull(9))
                user.LastLoginIp = r.GetString(9);

            if (!r.IsDBNull(10))
                user.RememberToken = r.GetString(10);

            if (!r.IsDBNull(11))
                user.RememberTokenExpiry = DateTime.Parse(r.GetString(11));

            return user;
        }

        #endregion

        #region 操作日志

        /// <summary>
        /// 添加操作日志
        /// </summary>
        public void AddOperationLog(OperationLog log)
        {
            string sql = @"INSERT INTO OperationLogs 
                (UserId, Username, Operation, Description, IpAddress, IsSuccess, ErrorMessage, CreatedAt)
                VALUES (@UserId, @Username, @Operation, @Description, @IpAddress, @IsSuccess, @ErrorMessage, @CreatedAt)";

            using (var cmd = new SqliteCommand(sql, _connection))
            {
                cmd.Parameters.AddWithValue("@UserId", log.UserId);
                cmd.Parameters.AddWithValue("@Username", log.Username);
                cmd.Parameters.AddWithValue("@Operation", log.Operation);
                cmd.Parameters.AddWithValue("@Description", log.Description ?? "");
                cmd.Parameters.AddWithValue("@IpAddress", log.IpAddress ?? "");
                cmd.Parameters.AddWithValue("@IsSuccess", log.IsSuccess ? 1 : 0);
                cmd.Parameters.AddWithValue("@ErrorMessage", log.ErrorMessage ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@CreatedAt", log.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss"));

                cmd.ExecuteNonQuery();
            }
        }

        /// <summary>
        /// 获取操作日志
        /// </summary>
        public List<OperationLog> GetOperationLogs(int limit = 100)
        {
            var list = new List<OperationLog>();
            string sql = $"SELECT * FROM OperationLogs ORDER BY CreatedAt DESC LIMIT {limit}";

            using (var cmd = new SqliteCommand(sql, _connection))
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    list.Add(new OperationLog
                    {
                        LogId = r.GetInt32(0),
                        UserId = r.GetInt32(1),
                        Username = r.GetString(2),
                        Operation = r.GetString(3),
                        Description = r.IsDBNull(4) ? "" : r.GetString(4),
                        IpAddress = r.IsDBNull(5) ? "" : r.GetString(5),
                        IsSuccess = r.GetInt32(6) == 1,
                        ErrorMessage = r.IsDBNull(7) ? null : r.GetString(7),
                        CreatedAt = DateTime.Parse(r.GetString(8))
                    });
                }
            }

            return list;
        }

        #endregion
        #region Device CRUD

        public int AddDevice(Device device)
        {
            string sql = @"INSERT INTO Devices (DeviceName, DeviceType, Location, InstallDate, Status) 
                           VALUES (@Name, @Type, @Loc, @Date, @Status); SELECT last_insert_rowid();";
            using (var cmd = new SqliteCommand(sql, _connection))
            {
                cmd.Parameters.AddWithValue("@Name", device.DeviceName);
                cmd.Parameters.AddWithValue("@Type", device.DeviceType ?? "");
                cmd.Parameters.AddWithValue("@Loc", device.Location ?? "");
                cmd.Parameters.AddWithValue("@Date", device.InstallDate.ToString("yyyy-MM-dd HH:mm:ss"));
                cmd.Parameters.AddWithValue("@Status", device.Status.ToString());
                return Convert.ToInt32(cmd.ExecuteScalar());
            }
        }

        public List<Device> GetAllDevices()
        {
            var list = new List<Device>();
            using (var cmd = new SqliteCommand("SELECT * FROM Devices", _connection))
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    var device = new Device
                    {
                        DeviceId = r.GetInt32(0),
                        DeviceName = r.GetString(1),
                        DeviceType = r.IsDBNull(2) ? "" : r.GetString(2),
                        Location = r.IsDBNull(3) ? "" : r.GetString(3),
                        InstallDate = DateTime.Parse(r.GetString(4))
                    };
                    device.StatusString = r.GetString(5);
                    list.Add(device);
                }
            }
            return list;
        }

        public void UpdateDevice(Device device)
        {
            string sql = "UPDATE Devices SET DeviceName=@Name, DeviceType=@Type, Location=@Loc, Status=@Status WHERE DeviceId=@Id";
            using (var cmd = new SqliteCommand(sql, _connection))
            {
                cmd.Parameters.AddWithValue("@Id", device.DeviceId);
                cmd.Parameters.AddWithValue("@Name", device.DeviceName);
                cmd.Parameters.AddWithValue("@Type", device.DeviceType ?? "");
                cmd.Parameters.AddWithValue("@Loc", device.Location ?? "");
                cmd.Parameters.AddWithValue("@Status", device.Status.ToString());
                cmd.ExecuteNonQuery();
            }
        }

        public void DeleteDevice(int id)
        {
            using (var trans = _connection.BeginTransaction())
            {
                try
                {
                    var tagCmd = new SqliteCommand("DELETE FROM TagConfigurations WHERE DeviceId=@Id", _connection, trans);
                    tagCmd.Parameters.AddWithValue("@Id", id);
                    tagCmd.ExecuteNonQuery();

                    var devCmd = new SqliteCommand("DELETE FROM Devices WHERE DeviceId=@Id", _connection, trans);
                    devCmd.Parameters.AddWithValue("@Id", id);
                    devCmd.ExecuteNonQuery();

                    trans.Commit();
                }
                catch { trans.Rollback(); throw; }
            }
        }

        #endregion

        #region Tag CRUD

        public int AddTagConfiguration(TagConfiguration tag)
        {
            string sql = @"INSERT INTO TagConfigurations (DeviceId, TagPath, TagName, DataType, Unit, NormalMin, NormalMax, WarningMin, WarningMax, CriticalMin, CriticalMax, IsMonitored, SamplingInterval)
                           VALUES (@Did, @Path, @Name, @Type, @Unit, @NMin, @NMax, @WMin, @WMax, @CMin, @CMax, @Mon, @Int); SELECT last_insert_rowid();";
            using (var cmd = new SqliteCommand(sql, _connection))
            {
                cmd.Parameters.AddWithValue("@Did", tag.DeviceId);
                cmd.Parameters.AddWithValue("@Path", tag.TagPath);
                cmd.Parameters.AddWithValue("@Name", tag.TagName ?? "");
                cmd.Parameters.AddWithValue("@Type", tag.DataType ?? "Int32");
                cmd.Parameters.AddWithValue("@Unit", tag.Unit ?? "");
                cmd.Parameters.AddWithValue("@NMin", tag.NormalMin);
                cmd.Parameters.AddWithValue("@NMax", tag.NormalMax);
                cmd.Parameters.AddWithValue("@WMin", tag.WarningMin);
                cmd.Parameters.AddWithValue("@WMax", tag.WarningMax);
                cmd.Parameters.AddWithValue("@CMin", tag.CriticalMin);
                cmd.Parameters.AddWithValue("@CMax", tag.CriticalMax);
                cmd.Parameters.AddWithValue("@Mon", tag.IsMonitored ? 1 : 0);
                cmd.Parameters.AddWithValue("@Int", tag.SamplingInterval);
                return Convert.ToInt32(cmd.ExecuteScalar());
            }
        }

        public List<TagConfiguration> GetTagsByDevice(int deviceId)
        {
            var list = new List<TagConfiguration>();
            using (var cmd = new SqliteCommand("SELECT * FROM TagConfigurations WHERE DeviceId=@Id", _connection))
            {
                cmd.Parameters.AddWithValue("@Id", deviceId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        list.Add(new TagConfiguration
                        {
                            TagId = r.GetInt32(0),
                            DeviceId = r.GetInt32(1),
                            TagPath = r.GetString(2),
                            TagName = r.GetString(3),
                            DataType = r.GetString(4),
                            Unit = r.GetString(5),
                            NormalMin = r.GetDouble(6),
                            NormalMax = r.GetDouble(7),
                            WarningMin = r.GetDouble(8),
                            WarningMax = r.GetDouble(9),
                            CriticalMin = r.GetDouble(10),
                            CriticalMax = r.GetDouble(11),
                            IsMonitored = r.GetInt32(12) == 1,
                            SamplingInterval = r.GetInt32(13)
                        });
                    }
                }
            }
            return list;
        }
        /// <summary>
        /// 获取所有 OPC DA/UA 标签配置
        /// </summary>
        public List<TagConfiguration> GetAllTagConfigurations()
        {
            var list = new List<TagConfiguration>();
            using (var cmd = new SqliteCommand("SELECT * FROM TagConfigurations ORDER BY DeviceId, TagName", _connection))
            {
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        list.Add(new TagConfiguration
                        {
                            TagId = r.GetInt32(0),
                            DeviceId = r.GetInt32(1),
                            TagPath = r.GetString(2),
                            TagName = r.GetString(3),
                            DataType = r.GetString(4),
                            Unit = r.GetString(5),
                            NormalMin = r.GetDouble(6),
                            NormalMax = r.GetDouble(7),
                            WarningMin = r.GetDouble(8),
                            WarningMax = r.GetDouble(9),
                            CriticalMin = r.GetDouble(10),
                            CriticalMax = r.GetDouble(11),
                            IsMonitored = r.GetInt32(12) == 1,
                            SamplingInterval = r.GetInt32(13)
                        });
                    }
                }
            }
            return list;
        }
        public void UpdateTagConfiguration(TagConfiguration tag)
        {
            string sql = @"UPDATE TagConfigurations SET TagPath=@Path, TagName=@Name, DataType=@Type, Unit=@Unit, 
                           NormalMin=@NMin, NormalMax=@NMax, WarningMin=@WMin, WarningMax=@WMax, 
                           CriticalMin=@CMin, CriticalMax=@CMax, IsMonitored=@Mon, SamplingInterval=@Int 
                           WHERE TagId=@Id";
            using (var cmd = new SqliteCommand(sql, _connection))
            {
                cmd.Parameters.AddWithValue("@Id", tag.TagId);
                cmd.Parameters.AddWithValue("@Path", tag.TagPath);
                cmd.Parameters.AddWithValue("@Name", tag.TagName);
                cmd.Parameters.AddWithValue("@Type", tag.DataType);
                cmd.Parameters.AddWithValue("@Unit", tag.Unit);
                cmd.Parameters.AddWithValue("@NMin", tag.NormalMin);
                cmd.Parameters.AddWithValue("@NMax", tag.NormalMax);
                cmd.Parameters.AddWithValue("@WMin", tag.WarningMin);
                cmd.Parameters.AddWithValue("@WMax", tag.WarningMax);
                cmd.Parameters.AddWithValue("@CMin", tag.CriticalMin);
                cmd.Parameters.AddWithValue("@CMax", tag.CriticalMax);
                cmd.Parameters.AddWithValue("@Mon", tag.IsMonitored ? 1 : 0);
                cmd.Parameters.AddWithValue("@Int", tag.SamplingInterval);
                cmd.ExecuteNonQuery();
            }
        }

        public void DeleteTag(int tagId)
        {
            using (var cmd = new SqliteCommand("DELETE FROM TagConfigurations WHERE TagId=@Id", _connection))
            {
                cmd.Parameters.AddWithValue("@Id", tagId);
                cmd.ExecuteNonQuery();
            }
        }

        #endregion

        #region LibPlcTag CRUD

        public int AddLibPlcTag(LibPlcTagConfiguration tag)
        {
            string sql = @"INSERT INTO LibPlcTagConfigurations 
                (DeviceId, TagName, TagPath, Scope, ProgramName, DataType, Unit,
                 NormalMin, NormalMax, WarningMin, WarningMax, CriticalMin, CriticalMax,
                 IsMonitored, SamplingInterval, Description, CreatedAt)
                VALUES (@DevId, @Name, @Path, @Scope, @ProgName, @DataType, @Unit,
                        @NMin, @NMax, @WMin, @WMax, @CMin, @CMax,
                        @Mon, @Interval, @Desc, @Created);
                SELECT last_insert_rowid();";

            using (var cmd = new SqliteCommand(sql, _connection))
            {
                cmd.Parameters.AddWithValue("@DevId", tag.DeviceId);
                cmd.Parameters.AddWithValue("@Name", tag.TagName);
                cmd.Parameters.AddWithValue("@Path", tag.TagPath);
                cmd.Parameters.AddWithValue("@Scope", (int)tag.Scope);
                cmd.Parameters.AddWithValue("@ProgName", tag.ProgramName ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@DataType", (int)tag.DataType);
                cmd.Parameters.AddWithValue("@Unit", tag.Unit ?? "");
                cmd.Parameters.AddWithValue("@NMin", tag.NormalMin);
                cmd.Parameters.AddWithValue("@NMax", tag.NormalMax);
                cmd.Parameters.AddWithValue("@WMin", tag.WarningMin);
                cmd.Parameters.AddWithValue("@WMax", tag.WarningMax);
                cmd.Parameters.AddWithValue("@CMin", tag.CriticalMin);
                cmd.Parameters.AddWithValue("@CMax", tag.CriticalMax);
                cmd.Parameters.AddWithValue("@Mon", tag.IsMonitored ? 1 : 0);
                cmd.Parameters.AddWithValue("@Interval", tag.SamplingInterval);
                cmd.Parameters.AddWithValue("@Desc", tag.Description ?? "");
                cmd.Parameters.AddWithValue("@Created", tag.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss"));
                return Convert.ToInt32(cmd.ExecuteScalar());
            }
        }

        public List<LibPlcTagConfiguration> GetLibPlcTags(int deviceId)
        {
            var list = new List<LibPlcTagConfiguration>();
            string sql = "SELECT * FROM LibPlcTagConfigurations WHERE DeviceId=@Id ORDER BY TagName";

            using (var cmd = new SqliteCommand(sql, _connection))
            {
                cmd.Parameters.AddWithValue("@Id", deviceId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        list.Add(new LibPlcTagConfiguration
                        {
                            TagId = r.GetInt32(0),
                            DeviceId = r.GetInt32(1),
                            TagName = r.GetString(2),
                            TagPath = r.GetString(3),
                            Scope = (PlcTagScope)r.GetInt32(4),
                            ProgramName = r.IsDBNull(5) ? null : r.GetString(5),
                            DataType = (PlcTagDataType)r.GetInt32(6),
                            Unit = r.IsDBNull(7) ? "" : r.GetString(7),
                            NormalMin = r.GetDouble(8),
                            NormalMax = r.GetDouble(9),
                            WarningMin = r.GetDouble(10),
                            WarningMax = r.GetDouble(11),
                            CriticalMin = r.GetDouble(12),
                            CriticalMax = r.GetDouble(13),
                            IsMonitored = r.GetInt32(14) == 1,
                            SamplingInterval = r.GetInt32(15),
                            Description = r.IsDBNull(16) ? "" : r.GetString(16),
                            CreatedAt = DateTime.Parse(r.GetString(17)),
                            LastTestedAt = r.IsDBNull(18) ? null : (DateTime?)DateTime.Parse(r.GetString(18)),
                            TestSuccess = r.GetInt32(19) == 1
                        });
                    }
                }
            }
            return list;
        }
        /// <summary>
        /// 获取所有 LibPlcTag 标签配置
        /// </summary>
        public List<LibPlcTagConfiguration> GetAllLibPlcTagConfigurations()
        {
            var list = new List<LibPlcTagConfiguration>();
            string sql = "SELECT * FROM LibPlcTagConfigurations ORDER BY DeviceId, TagName";

            using (var cmd = new SqliteCommand(sql, _connection))
            {
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        list.Add(new LibPlcTagConfiguration
                        {
                            TagId = r.GetInt32(0),
                            DeviceId = r.GetInt32(1),
                            TagName = r.GetString(2),
                            TagPath = r.GetString(3),
                            Scope = (PlcTagScope)r.GetInt32(4),
                            ProgramName = r.IsDBNull(5) ? null : r.GetString(5),
                            DataType = (PlcTagDataType)r.GetInt32(6),
                            Unit = r.IsDBNull(7) ? "" : r.GetString(7),
                            NormalMin = r.GetDouble(8),
                            NormalMax = r.GetDouble(9),
                            WarningMin = r.GetDouble(10),
                            WarningMax = r.GetDouble(11),
                            CriticalMin = r.GetDouble(12),
                            CriticalMax = r.GetDouble(13),
                            IsMonitored = r.GetInt32(14) == 1,
                            SamplingInterval = r.GetInt32(15),
                            Description = r.IsDBNull(16) ? "" : r.GetString(16),
                            CreatedAt = DateTime.Parse(r.GetString(17)),
                            LastTestedAt = r.IsDBNull(18) ? null : (DateTime?)DateTime.Parse(r.GetString(18)),
                            TestSuccess = r.GetInt32(19) == 1
                        });
                    }
                }
            }
            return list;
        }
        public void UpdateLibPlcTag(LibPlcTagConfiguration tag)
        {
            string sql = @"UPDATE LibPlcTagConfigurations SET
                TagName=@Name, TagPath=@Path, Scope=@Scope, ProgramName=@ProgName,
                DataType=@DataType, Unit=@Unit,
                NormalMin=@NMin, NormalMax=@NMax, WarningMin=@WMin, WarningMax=@WMax,
                CriticalMin=@CMin, CriticalMax=@CMax,
                IsMonitored=@Mon, SamplingInterval=@Interval, Description=@Desc,
                LastTestedAt=@Tested, TestSuccess=@Success
                WHERE TagId=@Id";

            using (var cmd = new SqliteCommand(sql, _connection))
            {
                cmd.Parameters.AddWithValue("@Id", tag.TagId);
                cmd.Parameters.AddWithValue("@Name", tag.TagName);
                cmd.Parameters.AddWithValue("@Path", tag.TagPath);
                cmd.Parameters.AddWithValue("@Scope", (int)tag.Scope);
                cmd.Parameters.AddWithValue("@ProgName", tag.ProgramName ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@DataType", (int)tag.DataType);
                cmd.Parameters.AddWithValue("@Unit", tag.Unit ?? "");
                cmd.Parameters.AddWithValue("@NMin", tag.NormalMin);
                cmd.Parameters.AddWithValue("@NMax", tag.NormalMax);
                cmd.Parameters.AddWithValue("@WMin", tag.WarningMin);
                cmd.Parameters.AddWithValue("@WMax", tag.WarningMax);
                cmd.Parameters.AddWithValue("@CMin", tag.CriticalMin);
                cmd.Parameters.AddWithValue("@CMax", tag.CriticalMax);
                cmd.Parameters.AddWithValue("@Mon", tag.IsMonitored ? 1 : 0);
                cmd.Parameters.AddWithValue("@Interval", tag.SamplingInterval);
                cmd.Parameters.AddWithValue("@Desc", tag.Description ?? "");
                cmd.Parameters.AddWithValue("@Tested", tag.LastTestedAt?.ToString("yyyy-MM-dd HH:mm:ss") ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@Success", tag.TestSuccess ? 1 : 0);
                cmd.ExecuteNonQuery();
            }
        }

        public void DeleteLibPlcTag(int tagId)
        {
            using (var cmd = new SqliteCommand("DELETE FROM LibPlcTagConfigurations WHERE TagId=@Id", _connection))
            {
                cmd.Parameters.AddWithValue("@Id", tagId);
                cmd.ExecuteNonQuery();
            }
        }

        public List<LibPlcTagConfiguration> GetMonitoredLibPlcTags()
        {
            var list = new List<LibPlcTagConfiguration>();
            string sql = "SELECT * FROM LibPlcTagConfigurations WHERE IsMonitored=1";

            using (var cmd = new SqliteCommand(sql, _connection))
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    list.Add(new LibPlcTagConfiguration
                    {
                        TagId = r.GetInt32(0),
                        DeviceId = r.GetInt32(1),
                        TagName = r.GetString(2),
                        TagPath = r.GetString(3),
                        Scope = (PlcTagScope)r.GetInt32(4),
                        ProgramName = r.IsDBNull(5) ? null : r.GetString(5),
                        DataType = (PlcTagDataType)r.GetInt32(6),
                        Unit = r.IsDBNull(7) ? "" : r.GetString(7),
                        NormalMin = r.GetDouble(8),
                        NormalMax = r.GetDouble(9),
                        WarningMin = r.GetDouble(10),
                        WarningMax = r.GetDouble(11),
                        CriticalMin = r.GetDouble(12),
                        CriticalMax = r.GetDouble(13),
                        IsMonitored = true,
                        SamplingInterval = r.GetInt32(15),
                        Description = r.IsDBNull(16) ? "" : r.GetString(16),
                        CreatedAt = DateTime.Parse(r.GetString(17))
                    });
                }
            }
            return list;
        }

        #endregion

        #region History & Alarms

        public void InsertHistoricalData(int tagId, double value, DataQuality quality)
        {
            string sql = "INSERT INTO HistoricalData (TagId, Value, Quality, Timestamp) VALUES (@Tid, @Val, @Qual, @Time)";
            using (var cmd = new SqliteCommand(sql, _connection))
            {
                cmd.Parameters.AddWithValue("@Tid", tagId);
                cmd.Parameters.AddWithValue("@Val", value);
                cmd.Parameters.AddWithValue("@Qual", quality.ToString());
                cmd.Parameters.AddWithValue("@Time", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                cmd.ExecuteNonQuery();
            }
        }

        public List<HistoricalDataPoint> GetHistoricalData(int tagId, DateTime start, DateTime end)
        {
            var list = new List<HistoricalDataPoint>();
            string sql = "SELECT Value, Quality, Timestamp FROM HistoricalData WHERE TagId=@Tid AND Timestamp BETWEEN @Start AND @End";
            using (var cmd = new SqliteCommand(sql, _connection))
            {
                cmd.Parameters.AddWithValue("@Tid", tagId);
                cmd.Parameters.AddWithValue("@Start", start.ToString("yyyy-MM-dd HH:mm:ss"));
                cmd.Parameters.AddWithValue("@End", end.ToString("yyyy-MM-dd HH:mm:ss"));
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        var point = new HistoricalDataPoint
                        {
                            Value = r.GetDouble(0),
                            Timestamp = DateTime.Parse(r.GetString(2))
                        };
                        point.QualityString = r.GetString(1);
                        list.Add(point);
                    }
                }
            }
            return list;
        }

        public void InsertAlarm(AlarmRecord alarm)
        {
            string sql = @"INSERT INTO AlarmRecords (TagId, DeviceId, AlarmLevel, AlarmType, Message, Value, Threshold, OccurredAt, Status) 
                           VALUES (@Tid, @Did, @Lvl, @Type, @Msg, @Val, @Thr, @Time, @Status)";
            using (var cmd = new SqliteCommand(sql, _connection))
            {
                cmd.Parameters.AddWithValue("@Tid", alarm.TagId);
                cmd.Parameters.AddWithValue("@Did", alarm.DeviceId);
                cmd.Parameters.AddWithValue("@Lvl", alarm.AlarmLevel.ToString());
                cmd.Parameters.AddWithValue("@Type", alarm.AlarmType.ToString());
                cmd.Parameters.AddWithValue("@Msg", alarm.Message);
                cmd.Parameters.AddWithValue("@Val", alarm.Value);
                cmd.Parameters.AddWithValue("@Thr", alarm.Threshold);
                cmd.Parameters.AddWithValue("@Time", alarm.OccurredAt.ToString("yyyy-MM-dd HH:mm:ss"));
                cmd.Parameters.AddWithValue("@Status", alarm.Status.ToString());
                cmd.ExecuteNonQuery();
            }
        }

        public void AddMaintenanceRecord(MaintenanceRecord rec)
        {
            string sql = "INSERT INTO MaintenanceRecords (DeviceId, MaintenanceType, Description, ScheduledDate, Status) VALUES (@Did, @Type, @Desc, @Date, @Status)";
            using (var cmd = new SqliteCommand(sql, _connection))
            {
                cmd.Parameters.AddWithValue("@Did", rec.DeviceId);
                cmd.Parameters.AddWithValue("@Type", rec.MaintenanceType.ToString());
                cmd.Parameters.AddWithValue("@Desc", rec.Description);
                cmd.Parameters.AddWithValue("@Date", rec.ScheduledDate.ToString("yyyy-MM-dd HH:mm:ss"));
                cmd.Parameters.AddWithValue("@Status", rec.Status.ToString());
                cmd.ExecuteNonQuery();
            }
        }

        public void InsertLibPlcTagHistoricalData(int tagId, double value, DataQuality quality)
        {
            // 使用 LibPlcTag 专用历史数据表（不再使用偏移量）
            string sql = "INSERT INTO LibPlcTagHistoricalData (TagId, Value, Quality, Timestamp) VALUES (@Tid, @Val, @Qual, @Time)";
            using (var cmd = new SqliteCommand(sql, _connection))
            {
                cmd.Parameters.AddWithValue("@Tid", tagId);
                cmd.Parameters.AddWithValue("@Val", value);
                cmd.Parameters.AddWithValue("@Qual", quality.ToString());
                cmd.Parameters.AddWithValue("@Time", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                cmd.ExecuteNonQuery();
            }
        }

        public List<HistoricalDataPoint> GetLibPlcTagHistoricalData(int tagId, DateTime start, DateTime end)
        {
            var list = new List<HistoricalDataPoint>();
            // 使用 LibPlcTag 专用历史数据表
            string sql = "SELECT Value, Quality, Timestamp FROM LibPlcTagHistoricalData WHERE TagId=@Tid AND Timestamp BETWEEN @Start AND @End ORDER BY Timestamp";
            using (var cmd = new SqliteCommand(sql, _connection))
            {
                cmd.Parameters.AddWithValue("@Tid", tagId);
                cmd.Parameters.AddWithValue("@Start", start.ToString("yyyy-MM-dd HH:mm:ss"));
                cmd.Parameters.AddWithValue("@End", end.ToString("yyyy-MM-dd HH:mm:ss"));
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        var point = new HistoricalDataPoint
                        {
                            Value = r.GetDouble(0),
                            Timestamp = DateTime.Parse(r.GetString(2))
                        };
                        point.QualityString = r.GetString(1);
                        list.Add(point);
                    }
                }
            }
            return list;
        }

        #endregion

        private void Log(string msg) => LogMessage?.Invoke(this, msg);

        private bool _disposed = false;

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (_disposed) return;

            if (disposing)
            {
              
                    try
                {
                    if (_connection != null)
                    {
                        if (_connection.State != System.Data.ConnectionState.Closed)
                        {
                            _connection.Close();
                        }
                        _connection.Dispose();
                        _connection = null;
                    }
                }
                catch (Exception ex)
                {
                    // 记录错误但不抛出，确保资源被释放
                    System.Diagnostics.Debug.WriteLine($"Dispose error: {ex.Message}");
                }
            }

            _disposed = true;
        }
    }
}