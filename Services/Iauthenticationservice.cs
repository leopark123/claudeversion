using System;
using System.Collections.Generic;
using OpcPlcConnector.Models;

namespace OpcPlcConnector.Services
{
    /// <summary>
    /// 认证服务接口 - 修复版
    /// </summary>
    public interface IAuthenticationService
    {
        /// <summary>
        /// 当前登录的用户
        /// </summary>
        User CurrentUser { get; }

        /// <summary>
        /// 是否已登录
        /// </summary>
        bool IsAuthenticated { get; }

        /// <summary>
        /// 登录
        /// </summary>
        /// <param name="username">用户名</param>
        /// <param name="password">密码</param>
        /// <param name="rememberMe">是否记住登录</param>
        /// <returns>登录结果</returns>
        (bool Success, string Message) Login(string username, string password, bool rememberMe = false);

        /// <summary>
        /// 登出
        /// </summary>
        void Logout();

        /// <summary>
        /// 尝试自动登录（使用记住的令牌）
        /// </summary>
        bool TryAutoLogin();

        /// <summary>
        /// 检查当前用户是否有指定权限
        /// </summary>
        bool HasPermission(Permission permission);

        /// <summary>
        /// 修改密码（当前用户修改自己的密码）
        /// </summary>
        /// <param name="oldPassword">旧密码</param>
        /// <param name="newPassword">新密码</param>
        (bool Success, string Message) ChangePassword(string oldPassword, string newPassword);

        /// <summary>
        /// 修改密码（管理员修改指定用户的密码）
        /// </summary>
        /// <param name="userId">用户ID</param>
        /// <param name="oldPassword">旧密码</param>
        /// <param name="newPassword">新密码</param>
        (bool Success, string Message) ChangePassword(int userId, string oldPassword, string newPassword);

        /// <summary>
        /// 重置密码（管理员操作）
        /// </summary>
        (bool Success, string Message) ResetPassword(int userId, string newPassword);

        /// <summary>
        /// 获取所有用户
        /// </summary>
        List<User> GetAllUsers();

        /// <summary>
        /// 添加用户
        /// </summary>
        (bool Success, string Message) AddUser(User user, string password);

        /// <summary>
        /// 更新用户信息
        /// </summary>
        (bool Success, string Message) UpdateUser(User user);

        /// <summary>
        /// 删除用户
        /// </summary>
        (bool Success, string Message) DeleteUser(int userId);

        /// <summary>
        /// 启用/禁用用户
        /// </summary>
        (bool Success, string Message) SetUserActive(int userId, bool isActive);

        /// <summary>
        /// 记录操作日志
        /// </summary>
        void LogOperation(string operation, string description, bool isSuccess = true, string errorMessage = null);

        /// <summary>
        /// 获取操作日志
        /// </summary>
        List<OperationLog> GetOperationLogs(int limit = 100);

        /// <summary>
        /// 🆕 日志消息事件（用于输出到UI）
        /// </summary>
        event EventHandler<string> LogMessage;

        /// <summary>
        /// 当用户登录状态变化时触发
        /// </summary>
        event EventHandler AuthenticationChanged;

        /// <summary>
        /// 当操作日志记录时触发
        /// </summary>
        event EventHandler<OperationLog> OperationLogged;
    }
}