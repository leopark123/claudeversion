using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite; // 或 System.Data.SQLite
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
                    Status TEXT DEFAULT 'Scheduled')"
            };

            foreach (var sql in commands)
            {
                using (var cmd = new SqliteCommand(sql, _connection)) cmd.ExecuteNonQuery();
            }
           
        }

        // --- Device CRUD ---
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
                cmd.Parameters.AddWithValue("@Status", device.Status);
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
                    list.Add(new Device
                    {
                        DeviceId = r.GetInt32(0),
                        DeviceName = r.GetString(1),
                        DeviceType = r.IsDBNull(2) ? "" : r.GetString(2),
                        Location = r.IsDBNull(3) ? "" : r.GetString(3),
                        InstallDate = DateTime.Parse(r.GetString(4)),
                        Status = r.GetString(5)
                    });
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
                cmd.Parameters.AddWithValue("@Status", device.Status);
                cmd.ExecuteNonQuery();
            }
        }

        public void DeleteDevice(int id)
        {
            // 级联删除逻辑
            using (var trans = _connection.BeginTransaction())
            {
                try
                {
                    // 先删标签（会自动触发历史数据删除如果有关联，但这里手动处理更安全）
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

        // --- Tag CRUD ---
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

        // --- History & Alarms ---
        public void InsertHistoricalData(int tagId, double value, string quality)
        {
            string sql = "INSERT INTO HistoricalData (TagId, Value, Quality, Timestamp) VALUES (@Tid, @Val, @Qual, @Time)";
            using (var cmd = new SqliteCommand(sql, _connection))
            {
                cmd.Parameters.AddWithValue("@Tid", tagId);
                cmd.Parameters.AddWithValue("@Val", value);
                cmd.Parameters.AddWithValue("@Qual", quality);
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
                        list.Add(new HistoricalDataPoint
                        {
                            Value = r.GetDouble(0),
                            Quality = r.GetString(1),
                            Timestamp = DateTime.Parse(r.GetString(2))
                        });
                    }
                }
            }
            return list;
        }

        public void InsertAlarm(AlarmRecord alarm)
        {
            string sql = @"INSERT INTO AlarmRecords (TagId, DeviceId, AlarmLevel, Message, Value, Threshold, OccurredAt) 
                           VALUES (@Tid, @Did, @Lvl, @Msg, @Val, @Thr, @Time)";
            using (var cmd = new SqliteCommand(sql, _connection))
            {
                cmd.Parameters.AddWithValue("@Tid", alarm.TagId);
                cmd.Parameters.AddWithValue("@Did", alarm.DeviceId);
                cmd.Parameters.AddWithValue("@Lvl", alarm.AlarmLevel);
                cmd.Parameters.AddWithValue("@Msg", alarm.Message);
                cmd.Parameters.AddWithValue("@Val", alarm.Value);
                cmd.Parameters.AddWithValue("@Thr", alarm.Threshold);
                cmd.Parameters.AddWithValue("@Time", alarm.OccurredAt.ToString("yyyy-MM-dd HH:mm:ss"));
                cmd.ExecuteNonQuery();
            }
        }

        public void AddMaintenanceRecord(MaintenanceRecord rec)
        {
            string sql = "INSERT INTO MaintenanceRecords (DeviceId, MaintenanceType, Description, ScheduledDate) VALUES (@Did, @Type, @Desc, @Date)";
            using (var cmd = new SqliteCommand(sql, _connection))
            {
                cmd.Parameters.AddWithValue("@Did", rec.DeviceId);
                cmd.Parameters.AddWithValue("@Type", rec.MaintenanceType);
                cmd.Parameters.AddWithValue("@Desc", rec.Description);
                cmd.Parameters.AddWithValue("@Date", rec.ScheduledDate.ToString("yyyy-MM-dd HH:mm:ss"));
                cmd.ExecuteNonQuery();
            }
        }


        private void Log(string msg) => LogMessage?.Invoke(this, msg);
        public void Dispose() { _connection?.Close(); _connection?.Dispose(); }
    }
}