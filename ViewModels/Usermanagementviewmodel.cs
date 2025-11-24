using System;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpcPlcConnector.Models;
using OpcPlcConnector.Services;

namespace OpcPlcConnector.ViewModels
{
    /// <summary>
    /// 用户管理 ViewModel
    /// </summary>
    public partial class UserManagementViewModel : ObservableObject
    {
        private readonly IAuthenticationService _authService;
        private readonly IDialogService _dialogService;

        #region 属性

        /// <summary>
        /// 用户列表
        /// </summary>
        public ObservableCollection<User> Users { get; } = new ObservableCollection<User>();

        /// <summary>
        /// 操作日志列表
        /// </summary>
        public ObservableCollection<OperationLog> Logs { get; } = new ObservableCollection<OperationLog>();

        [ObservableProperty]
        private User _selectedUser;

        [ObservableProperty]
        private string _searchText = "";

        [ObservableProperty]
        private string _statusMessage = "就绪";

        /// <summary>
        /// 当前登录的用户
        /// </summary>
        public User CurrentUser => _authService.CurrentUser;

        /// <summary>
        /// 当前用户信息
        /// </summary>
        public string CurrentUserInfo =>
            $"{CurrentUser.FullName} ({CurrentUser.RoleDescription})";

        #endregion

        #region 构造函数

        public UserManagementViewModel(IAuthenticationService authService, IDialogService dialogService)
        {
            _authService = authService ?? throw new ArgumentNullException(nameof(authService));
            _dialogService = dialogService ?? throw new ArgumentNullException(nameof(dialogService));

            LoadUsers();
            LoadLogs();

            // 订阅操作日志事件
            _authService.OperationLogged += OnOperationLogged;
        }

        #endregion

        #region 命令

        /// <summary>
        /// 添加用户命令
        /// </summary>
        [RelayCommand]
        private void AddUser()
        {
            var newUser = new User
            {
                Username = "",
                FullName = "",
                Email = "",
                Role = UserRole.Operator,
                IsActive = true
            };

            var dialog = new Views.Dialogs.UserEditDialog(newUser, isNewUser: true);
            if (dialog.ShowDialog() == true)
            {
                string password = dialog.Password;
                var (success, message) = _authService.AddUser(newUser, password);

                if (success)
                {
                    LoadUsers();
                    StatusMessage = $"✅ {message}";
                }
                else
                {
                    _dialogService.ShowMessage(message, "添加失败");
                    StatusMessage = $"❌ {message}";
                }
            }
        }

        /// <summary>
        /// 编辑用户命令
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanEditUser))]
        private void EditUser()
        {
            var userToEdit = SelectedUser.Clone();

            var dialog = new Views.Dialogs.UserEditDialog(userToEdit, isNewUser: false);
            if (dialog.ShowDialog() == true)
            {
                var (success, message) = _authService.UpdateUser(userToEdit);

                if (success)
                {
                    LoadUsers();
                    StatusMessage = $"✅ {message}";
                }
                else
                {
                    _dialogService.ShowMessage(message, "更新失败");
                    StatusMessage = $"❌ {message}";
                }
            }
        }

        private bool CanEditUser() => SelectedUser != null;

        /// <summary>
        /// 删除用户命令
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanDeleteUser))]
        private void DeleteUser()
        {
            if (_dialogService.ShowConfirm(
                $"确定要删除用户 '{SelectedUser.Username}' 吗？\n此操作无法撤销。",
                "确认删除"))
            {
                var (success, message) = _authService.DeleteUser(SelectedUser.UserId);

                if (success)
                {
                    LoadUsers();
                    SelectedUser = null;
                    StatusMessage = $"✅ {message}";
                }
                else
                {
                    _dialogService.ShowMessage(message, "删除失败");
                    StatusMessage = $"❌ {message}";
                }
            }
        }

        private bool CanDeleteUser()
        {
            return SelectedUser != null &&
                   SelectedUser.UserId != CurrentUser.UserId;
        }

        /// <summary>
        /// 重置密码命令
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanResetPassword))]
        private void ResetPassword()
        {
            string newPassword = _dialogService.ShowInputDialog(
                "重置密码",
                $"请输入用户 '{SelectedUser.Username}' 的新密码：");

            if (!string.IsNullOrEmpty(newPassword))
            {
                var (success, message) = _authService.ResetPassword(
                    SelectedUser.UserId,
                    newPassword);

                if (success)
                {
                    _dialogService.ShowMessage(
                        $"密码已重置为：{newPassword}\n请告知用户尽快修改密码。",
                        "重置成功");
                    StatusMessage = $"✅ {message}";
                }
                else
                {
                    _dialogService.ShowMessage(message, "重置失败");
                    StatusMessage = $"❌ {message}";
                }
            }
        }

        private bool CanResetPassword() => SelectedUser != null;

        /// <summary>
        /// 启用/禁用用户命令
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanToggleUserActive))]
        private void ToggleUserActive()
        {
            bool newStatus = !SelectedUser.IsActive;
            string action = newStatus ? "启用" : "禁用";

            if (_dialogService.ShowConfirm(
                $"确定要{action}用户 '{SelectedUser.Username}' 吗？",
                $"确认{action}"))
            {
                var (success, message) = _authService.SetUserActive(
                    SelectedUser.UserId,
                    newStatus);

                if (success)
                {
                    LoadUsers();
                    StatusMessage = $"✅ {message}";
                }
                else
                {
                    _dialogService.ShowMessage(message, $"{action}失败");
                    StatusMessage = $"❌ {message}";
                }
            }
        }

        private bool CanToggleUserActive()
        {
            return SelectedUser != null &&
                   SelectedUser.UserId != CurrentUser.UserId;
        }

        /// <summary>
        /// 刷新命令
        /// </summary>
        [RelayCommand]
        private void Refresh()
        {
            LoadUsers();
            LoadLogs();
            StatusMessage = "✅ 已刷新";
        }

        /// <summary>
        /// 搜索命令
        /// </summary>
        [RelayCommand]
        private void Search()
        {
            LoadUsers();
        }

        /// <summary>
        /// 清除搜索命令
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanClearSearch))]
        private void ClearSearch()
        {
            SearchText = "";
            LoadUsers();
        }

        private bool CanClearSearch() => !string.IsNullOrEmpty(SearchText);

        #endregion

        #region 辅助方法

        /// <summary>
        /// 加载用户列表
        /// </summary>
        private void LoadUsers()
        {
            Users.Clear();

            var allUsers = _authService.GetAllUsers();

            // 过滤搜索
            if (!string.IsNullOrWhiteSpace(SearchText))
            {
                allUsers = allUsers.Where(u =>
                    u.Username.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
                    u.FullName.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
                    u.Email.Contains(SearchText, StringComparison.OrdinalIgnoreCase)
                ).ToList();
            }

            foreach (var user in allUsers)
            {
                Users.Add(user);
            }

            StatusMessage = $"共 {Users.Count} 个用户";
        }

        /// <summary>
        /// 加载操作日志
        /// </summary>
        private void LoadLogs()
        {
            Logs.Clear();

            var logs = _authService.GetOperationLogs(50); // 最近50条

            foreach (var log in logs)
            {
                Logs.Add(log);
            }
        }

        /// <summary>
        /// 操作日志记录事件处理
        /// </summary>
        private void OnOperationLogged(object sender, OperationLog log)
        {
            // 在 UI 线程中添加日志
            System.Windows.Application.Current?.Dispatcher?.Invoke(() =>
            {
                Logs.Insert(0, log);

                // 限制日志数量
                while (Logs.Count > 50)
                {
                    Logs.RemoveAt(Logs.Count - 1);
                }
            });
        }

        #endregion
    }
}