using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using OpcPlcConnector.Models;

namespace OpcPlcConnector.Services
{
    /// <summary>
    /// 认证服务实现 - 完整修复版
    /// </summary>
    public class AuthenticationService : IAuthenticationService
    {
        private readonly DatabaseManager _db;
        private User _currentUser;
        private const string RememberTokenFile = "remember.dat";

        #region 构造函数

        public AuthenticationService(DatabaseManager db)
        {
            _db = db ?? throw new ArgumentNullException(nameof(db));
            EnsureDefaultAdmin();
        }

        #endregion

        #region 公共属性

        public User CurrentUser => _currentUser;
        public bool IsAuthenticated => _currentUser != null;

        #endregion

        #region 🆕 事件定义（修复版）

        /// <summary>
        /// 日志消息事件
        /// </summary>
        public event EventHandler<string> LogMessage;

        /// <summary>
        /// 认证状态变化事件（无参数版本）
        /// </summary>
        public event EventHandler AuthenticationChanged;

        /// <summary>
        /// 操作日志记录事件
        /// </summary>
        public event EventHandler<OperationLog> OperationLogged;

        #endregion

        #region 登录/登出

        public (bool Success, string Message) Login(string username, string password, bool rememberMe = false)
        {
            try
            {
                Log($"用户 '{username}' 尝试登录");

                if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
                {
                    return (false, "用户名和密码不能为空");
                }

                var user = GetUserByUsername(username);
                if (user == null)
                {
                    Log($"用户 '{username}' 不存在");
                    LogOperation("登录", $"用户 '{username}' 不存在", false, "用户不存在");
                    return (false, "用户名或密码错误");
                }

                if (!user.IsActive)
                {
                    Log($"用户 '{username}' 已被禁用");
                    LogOperation("登录", $"用户 '{username}' 已被禁用", false, "账户已禁用");
                    return (false, "该账户已被禁用，请联系管理员");
                }

                if (!PasswordHasher.VerifyPassword(password, user.PasswordHash))
                {
                    Log($"用户 '{username}' 密码错误");
                    LogOperation("登录", $"用户 '{username}' 密码错误", false, "密码错误");
                    return (false, "用户名或密码错误");
                }

                _currentUser = user;
                UpdateUserLoginInfo(user.UserId);

                if (rememberMe)
                {
                    string token = PasswordHasher.GenerateRememberToken();
                    DateTime expiry = DateTime.Now.AddDays(7);
                    UpdateRememberToken(user.UserId, token, expiry);
                    SaveRememberToken(username, token);
                
                try
                {
                    Properties.Settings.Default.LastUsername = username;
                    Properties.Settings.Default.Save();
                }
                catch (Exception ex)
                {
                    Log($"保存用户名失败: {ex.Message}");
                }
                }
                else
                {
                    ClearRememberToken();

                    // ✅ 新增：清除用户名
                    try
                    {
                        Properties.Settings.Default.LastUsername = "";
                        Properties.Settings.Default.Save();
                    }
                    catch { }
                }

                string roleText = GetRoleDescription(user.Role);
                Log($"用户 '{username}' ({roleText}) 登录成功");
                LogOperation("登录", $"用户 '{username}' ({roleText}) 登录成功", true);

                OnAuthenticationChanged();

                return (true, "登录成功");
            }
            catch (Exception ex)
            {
                Log($"登录异常: {ex.Message}");
                LogOperation("登录", $"登录异常: {ex.Message}", false, ex.Message);
                return (false, $"登录失败: {ex.Message}");
            }
        }

        public void Logout()
        {
            if (_currentUser != null)
            {
                string username = _currentUser.Username;
                string roleText = GetRoleDescription(_currentUser.Role);

                Log($"用户 '{username}' ({roleText}) 退出登录");
                LogOperation("登出", $"用户 '{username}' ({roleText}) 退出登录", true);

                _currentUser = null;
                ClearRememberToken();

                OnAuthenticationChanged();
            }
        }

        public bool TryAutoLogin()
        {
            try
            {
                var (username, token) = GetSavedRememberToken();
                if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(token))
                {
                    return false;
                }

                var user = GetUserByUsername(username);
                if (user == null || !user.IsActive)
                {
                    ClearRememberToken();
                    return false;
                }

                if (string.IsNullOrEmpty(user.RememberToken) ||
                    user.RememberToken != token ||
                    !user.RememberTokenExpiry.HasValue ||
                    user.RememberTokenExpiry.Value < DateTime.Now)
                {
                    ClearRememberToken();
                    return false;
                }

                _currentUser = user;
                UpdateUserLoginInfo(user.UserId);

                string roleText = GetRoleDescription(user.Role);
                Log($"用户 '{username}' ({roleText}) 自动登录成功");
                LogOperation("自动登录", $"用户 '{username}' ({roleText}) 自动登录成功", true);

                OnAuthenticationChanged();

                return true;
            }
            catch (Exception ex)
            {
                Log($"自动登录失败: {ex.Message}");
                ClearRememberToken();
                return false;
            }
        }

        #endregion

        #region 权限检查

        public bool HasPermission(Permission permission)
        {
            if (!IsAuthenticated)
            {
                return false;
            }

            return _currentUser.HasPermission(permission);
        }

        #endregion

        #region 🆕 密码管理（修复版 - 两个重载）

        /// <summary>
        /// 修改密码（当前用户修改自己的密码 - 两参数版本）
        /// </summary>
        public (bool Success, string Message) ChangePassword(string oldPassword, string newPassword)
        {
            if (!IsAuthenticated)
            {
                return (false, "未登录");
            }

            return ChangePassword(_currentUser.UserId, oldPassword, newPassword);
        }

        /// <summary>
        /// 修改密码（管理员修改指定用户的密码 - 三参数版本）
        /// </summary>
        public (bool Success, string Message) ChangePassword(int userId, string oldPassword, string newPassword)
        {
            try
            {
                var user = GetUserById(userId);
                if (user == null)
                {
                    return (false, "用户不存在");
                }

                if (!PasswordHasher.VerifyPassword(oldPassword, user.PasswordHash))
                {
                    LogOperation("修改密码", $"修改用户 '{user.Username}' 密码失败", false, "旧密码错误");
                    return (false, "旧密码错误");
                }

                var (isValid, errorMsg) = PasswordHasher.ValidatePasswordStrength(newPassword);
                if (!isValid)
                {
                    return (false, errorMsg);
                }

                string newHash = PasswordHasher.HashPassword(newPassword);
                UpdateUserPassword(userId, newHash);

                LogOperation("修改密码", $"成功修改用户 '{user.Username}' 的密码", true);
                Log($"用户 '{user.Username}' 密码已修改");

                return (true, "密码修改成功");
            }
            catch (Exception ex)
            {
                Log($"修改密码异常: {ex.Message}");
                return (false, $"修改密码失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 重置密码（管理员操作）
        /// </summary>
        public (bool Success, string Message) ResetPassword(int userId, string newPassword)
        {
            try
            {
                if (!IsAuthenticated || _currentUser.Role != UserRole.Administrator)
                {
                    return (false, "需要管理员权限");
                }

                var user = GetUserById(userId);
                if (user == null)
                {
                    return (false, "用户不存在");
                }

                var (isValid, errorMsg) = PasswordHasher.ValidatePasswordStrength(newPassword);
                if (!isValid)
                {
                    return (false, errorMsg);
                }

                string newHash = PasswordHasher.HashPassword(newPassword);
                UpdateUserPassword(userId, newHash);

                LogOperation("重置密码", $"管理员重置用户 '{user.Username}' 的密码", true);
                Log($"管理员重置用户 '{user.Username}' 的密码");

                return (true, "密码重置成功");
            }
            catch (Exception ex)
            {
                Log($"重置密码异常: {ex.Message}");
                return (false, $"重置密码失败: {ex.Message}");
            }
        }

        #endregion

        #region 用户管理

        public List<User> GetAllUsers()
        {
            try
            {
                return _db.GetAllUsers();
            }
            catch (Exception ex)
            {
                Log($"获取用户列表异常: {ex.Message}");
                return new List<User>();
            }
        }

        public (bool Success, string Message) AddUser(User user, string password)
        {
            try
            {
                if (!IsAuthenticated || _currentUser.Role != UserRole.Administrator)
                {
                    return (false, "需要管理员权限");
                }

                if (string.IsNullOrWhiteSpace(user.Username))
                {
                    return (false, "用户名不能为空");
                }

                if (GetUserByUsername(user.Username) != null)
                {
                    return (false, "用户名已存在");
                }

                var (isValid, errorMsg) = PasswordHasher.ValidatePasswordStrength(password);
                if (!isValid)
                {
                    return (false, errorMsg);
                }

                user.PasswordHash = PasswordHasher.HashPassword(password);
                user.CreatedAt = DateTime.Now;
                user.IsActive = true;

                int userId = _db.AddUser(user);

                LogOperation("添加用户", $"成功添加用户 '{user.Username}'", true);
                Log($"成功添加用户 '{user.Username}'");

                return (true, "用户添加成功");
            }
            catch (Exception ex)
            {
                Log($"添加用户异常: {ex.Message}");
                return (false, $"添加用户失败: {ex.Message}");
            }
        }

        public (bool Success, string Message) UpdateUser(User user)
        {
            try
            {
                if (!IsAuthenticated || _currentUser.Role != UserRole.Administrator)
                {
                    return (false, "需要管理员权限");
                }

                var existingUser = GetUserById(user.UserId);
                if (existingUser == null)
                {
                    return (false, "用户不存在");
                }

                var duplicateUser = GetUserByUsername(user.Username);
                if (duplicateUser != null && duplicateUser.UserId != user.UserId)
                {
                    return (false, "用户名已存在");
                }

                _db.UpdateUser(user);

                LogOperation("更新用户", $"成功更新用户 '{user.Username}' 的信息", true);
                Log($"成功更新用户 '{user.Username}' 的信息");

                return (true, "用户信息更新成功");
            }
            catch (Exception ex)
            {
                Log($"更新用户异常: {ex.Message}");
                return (false, $"更新用户失败: {ex.Message}");
            }
        }

        public (bool Success, string Message) DeleteUser(int userId)
        {
            try
            {
                if (!IsAuthenticated || _currentUser.Role != UserRole.Administrator)
                {
                    return (false, "需要管理员权限");
                }

                if (userId == _currentUser.UserId)
                {
                    return (false, "不能删除当前登录的用户");
                }

                var user = GetUserById(userId);
                if (user == null)
                {
                    return (false, "用户不存在");
                }

                _db.DeleteUser(userId);

                LogOperation("删除用户", $"成功删除用户 '{user.Username}'", true);
                Log($"成功删除用户 '{user.Username}'");

                return (true, "用户删除成功");
            }
            catch (Exception ex)
            {
                Log($"删除用户异常: {ex.Message}");
                return (false, $"删除用户失败: {ex.Message}");
            }
        }

        public (bool Success, string Message) SetUserActive(int userId, bool isActive)
        {
            try
            {
                if (!IsAuthenticated || _currentUser.Role != UserRole.Administrator)
                {
                    return (false, "需要管理员权限");
                }

                if (userId == _currentUser.UserId)
                {
                    return (false, "不能禁用当前登录的用户");
                }

                var user = GetUserById(userId);
                if (user == null)
                {
                    return (false, "用户不存在");
                }

                user.IsActive = isActive;
                _db.UpdateUser(user);

                string action = isActive ? "启用" : "禁用";
                LogOperation($"{action}用户", $"成功{action}用户 '{user.Username}'", true);
                Log($"成功{action}用户 '{user.Username}'");

                return (true, $"用户{action}成功");
            }
            catch (Exception ex)
            {
                Log($"修改用户状态异常: {ex.Message}");
                return (false, $"修改用户状态失败: {ex.Message}");
            }
        }

        #endregion

        #region 操作日志

        public void LogOperation(string operation, string description, bool isSuccess = true, string errorMessage = null)
        {
            try
            {
                var log = new OperationLog
                {
                    UserId = _currentUser?.UserId ?? 0,
                    Username = _currentUser?.Username ?? "System",
                    Operation = operation,
                    Description = description,
                    IpAddress = GetLocalIpAddress(),
                    IsSuccess = isSuccess,
                    ErrorMessage = errorMessage,
                    CreatedAt = DateTime.Now
                };

                _db.AddOperationLog(log);
                OnOperationLogged(log);
            }
            catch (Exception ex)
            {
                Log($"记录操作日志失败: {ex.Message}");
            }
        }

        public List<OperationLog> GetOperationLogs(int limit = 100)
        {
            try
            {
                return _db.GetOperationLogs(limit);
            }
            catch (Exception ex)
            {
                Log($"获取操作日志异常: {ex.Message}");
                return new List<OperationLog>();
            }
        }

        #endregion

        #region 私有辅助方法

        private void EnsureDefaultAdmin()
        {
            try
            {
                var users = _db.GetAllUsers();
                if (users.Count == 0)
                {
                    var admin = new User
                    {
                        Username = "admin",
                        PasswordHash = PasswordHasher.HashPassword("admin123"),
                        FullName = "系统管理员",
                        Email = "admin@example.com",
                        Role = UserRole.Administrator,
                        IsActive = true,
                        CreatedAt = DateTime.Now
                    };

                    _db.AddUser(admin);
                    Log("已创建默认管理员账户: admin / admin123");
                }
            }
            catch (Exception ex)
            {
                Log($"创建默认管理员失败: {ex.Message}");
            }
        }

        private User GetUserById(int userId)
        {
            return _db.GetUserById(userId);
        }

        private User GetUserByUsername(string username)
        {
            return _db.GetUserByUsername(username);
        }

        private void UpdateUserLoginInfo(int userId)
        {
            try
            {
                _db.UpdateUserLoginInfo(userId, GetLocalIpAddress());
            }
            catch (Exception ex)
            {
                Log($"更新登录信息失败: {ex.Message}");
            }
        }

        private void UpdateUserPassword(int userId, string passwordHash)
        {
            _db.UpdateUserPassword(userId, passwordHash);
        }

        private void UpdateRememberToken(int userId, string token, DateTime expiry)
        {
            try
            {
                var user = GetUserById(userId);
                if (user != null)
                {
                    user.RememberToken = token;
                    user.RememberTokenExpiry = expiry;
                    _db.UpdateUser(user);
                }
            }
            catch (Exception ex)
            {
                Log($"更新记住令牌失败: {ex.Message}");
            }
        }

        private void SaveRememberToken(string username, string token)
        {
            try
            {
                string data = Convert.ToBase64String(
                    System.Text.Encoding.UTF8.GetBytes($"{username}|{token}"));
                File.WriteAllText(RememberTokenFile, data);
            }
            catch (Exception ex)
            {
                Log($"保存记住令牌失败: {ex.Message}");
            }
        }

        private (string Username, string Token) GetSavedRememberToken()
        {
            try
            {
                if (!File.Exists(RememberTokenFile))
                {
                    return (null, null);
                }

                string data = File.ReadAllText(RememberTokenFile);
                string decoded = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(data));
                string[] parts = decoded.Split('|');

                if (parts.Length == 2)
                {
                    return (parts[0], parts[1]);
                }
            }
            catch (Exception ex)
            {
                Log($"读取记住令牌失败: {ex.Message}");
            }

            return (null, null);
        }

        private void ClearRememberToken()
        {
            try
            {
                if (File.Exists(RememberTokenFile))
                {
                    File.Delete(RememberTokenFile);
                }
            }
            catch (Exception ex)
            {
                Log($"清除记住令牌失败: {ex.Message}");
            }
        }

        private string GetLocalIpAddress()
        {
            try
            {
                var host = Dns.GetHostEntry(Dns.GetHostName());
                foreach (var ip in host.AddressList)
                {
                    if (ip.AddressFamily == AddressFamily.InterNetwork)
                    {
                        return ip.ToString();
                    }
                }
            }
            catch { }

            return "127.0.0.1";
        }

        /// <summary>
        /// 🆕 获取角色中文描述（修复版）
        /// </summary>
        private string GetRoleDescription(UserRole role)
        {
            return role switch
            {
                UserRole.Administrator => "管理员",
                UserRole.Engineer => "工程师",
                UserRole.Operator => "操作员",
                _ => "未知"
            };
        }

        /// <summary>
        /// 🆕 触发日志消息事件
        /// </summary>
        private void Log(string message)
        {
            LogMessage?.Invoke(this, message);
        }

        /// <summary>
        /// 🆕 触发认证状态变化事件（无参数版本）
        /// </summary>
        private void OnAuthenticationChanged()
        {
            AuthenticationChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// 触发操作日志记录事件
        /// </summary>
        private void OnOperationLogged(OperationLog log)
        {
            OperationLogged?.Invoke(this, log);
        }

        #endregion
    }
}