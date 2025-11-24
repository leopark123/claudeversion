using System;
using System.Threading.Tasks;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpcPlcConnector.Services;

namespace OpcPlcConnector.ViewModels
{
    /// <summary>
    /// 登录窗口 ViewModel - 完整修复版
    /// 修复：1. 登录成功后延迟显示消息 2. 确保错误消息显示
    /// </summary>
    public partial class LoginViewModel : ObservableObject
    {
        private readonly IAuthenticationService _authService;
        private readonly IDialogService _dialogService;

        #region 属性

        [ObservableProperty]
        private string _username = "";

        [ObservableProperty]
        private string _statusMessage = "";  // 初始为空，避免显示初始提示

        [ObservableProperty]
        private bool _rememberMe = false;

        [ObservableProperty]
        private bool _isLoading = false;

        /// <summary>
        /// 密码（不使用 ObservableProperty，因为需要从 PasswordBox 获取）
        /// </summary>
        public string Password { get; set; }

        #endregion

        #region 构造函数

        public LoginViewModel(IAuthenticationService authService, IDialogService dialogService)
        {
            _authService = authService ?? throw new ArgumentNullException(nameof(authService));
            _dialogService = dialogService ?? throw new ArgumentNullException(nameof(dialogService));

            // 尝试加载上次登录的用户名
            LoadLastUsername();

            System.Diagnostics.Debug.WriteLine("✅ LoginViewModel 已创建");
        }

        #endregion

        #region 命令

        /// <summary>
        /// 登录命令 - 完整修复版
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanLogin))]
        private async void Login(object parameter)
        {
            System.Diagnostics.Debug.WriteLine($"🔐 Login 方法被调用");

            // parameter 是 PasswordBox，从中获取密码
            string password = GetPasswordFromParameter(parameter);

            System.Diagnostics.Debug.WriteLine($"用户名: '{Username}', 密码长度: {password?.Length ?? 0}");

            // 验证输入
            if (string.IsNullOrWhiteSpace(Username))
            {
                const string msg = "请输入用户名";
                StatusMessage = $"❌ {msg}";
                _dialogService.ShowMessage(msg, "登录提示");
                //System.Diagnostics.Debug.WriteLine("⚠️ 用户名为空");
                return;
            }

            if (string.IsNullOrWhiteSpace(password))
            {
                const string msg = "请输入密码";
                StatusMessage = $"❌ {msg}";
                _dialogService.ShowMessage(msg, "登录提示");
                //System.Diagnostics.Debug.WriteLine("⚠️ 密码为空");
                return;
            }

            // 开始登录
            IsLoading = true;
            StatusMessage = "正在登录...";
            //System.Diagnostics.Debug.WriteLine($"🔄 开始登录验证...");

            try
            {
                // 执行登录
                var (success, message) = _authService.Login(Username, password, RememberMe);

                System.Diagnostics.Debug.WriteLine($"登录结果: {success}, 消息: {message}");

                if (success)
                {
                    // ✅ 登录成功
                    StatusMessage = $"✅ {message}";
                    //System.Diagnostics.Debug.WriteLine("🎉 登录成功");

                    // 保存用户名（用于下次自动填充）
                    SaveLastUsername(Username);

                    // ✨ 关键修复：延迟1秒显示成功消息，让用户看到
                    await Task.Delay(1000);

                    // 关闭登录窗口，返回成功
                    //System.Diagnostics.Debug.WriteLine("准备关闭登录窗口");
                    CloseWindow(true);
                }
                else
                {
                    // ❌ 登录失败
                    StatusMessage = $"❌ {message}";
                   // System.Diagnostics.Debug.WriteLine($"❌ 登录失败: {message}");

                    // 使用对话框给出更明显的反馈
                    _dialogService.ShowMessage(message, "登录失败");

                    // 清空密码框（通过通知UI更新）
                    Password = "";

                    // 确保消息显示足够长时间
                    await Task.Delay(100);
                }
            }
            catch (Exception ex)
            {
                StatusMessage = $"❌ 登录失败：{ex.Message}";
               // System.Diagnostics.Debug.WriteLine($"❌ 登录异常: {ex.Message}\n{ex.StackTrace}");
            }
            finally
            {
                IsLoading = false;
               // System.Diagnostics.Debug.WriteLine("登录流程结束");
            }
        }

        /// <summary>
        /// 检查是否可以执行登录命令
        /// </summary>
        private bool CanLogin(object parameter)
        {
            bool canExecute = !IsLoading;
            return canExecute;
        }

        /// <summary>
        /// 取消命令
        /// </summary>
        [RelayCommand]
        private void Cancel()
        {
            System.Diagnostics.Debug.WriteLine("取消登录");
            CloseWindow(false);
        }

        /// <summary>
        /// 忘记密码命令
        /// </summary>
        [RelayCommand]
        private void ForgotPassword()
        {
            _dialogService.ShowMessage(
                "请联系管理员重置密码。\n\n" +
                "如果您是管理员且忘记了密码，可以：\n" +
                "1. 删除数据库文件 PlcData.db\n" +
                "2. 重新启动程序，将自动创建默认管理员账户\n" +
                "   用户名：admin\n" +
                "   密码：admin123",
                "忘记密码");
        }

        #endregion

        #region 辅助方法

        /// <summary>
        /// 从参数中获取密码
        /// </summary>
        private string GetPasswordFromParameter(object parameter)
        {
            if (parameter is System.Windows.Controls.PasswordBox passwordBox)
            {
                string pwd = passwordBox.Password;
                System.Diagnostics.Debug.WriteLine($"从 PasswordBox 获取密码，长度: {pwd?.Length ?? 0}");
                return pwd;
            }

            System.Diagnostics.Debug.WriteLine($"⚠️ 参数不是 PasswordBox: {parameter?.GetType().Name ?? "null"}");
            return Password ?? "";
        }

        /// <summary>
        /// 关闭窗口
        /// </summary>
        private void CloseWindow(bool dialogResult)
        {
            
            // 通过事件通知 View 关闭窗口
            LoginCompleted?.Invoke(this, dialogResult);
        }

        /// <summary>
        /// 保存最后登录的用户名
        /// </summary>
        private void SaveLastUsername(string username)
        {
            try
            {
                Properties.Settings.Default.LastUsername = username;
                Properties.Settings.Default.Save();
               
            }
            catch (Exception ex)
            {
               
            }
        }

        /// <summary>
        /// 加载最后登录的用户名
        /// </summary>
        private void LoadLastUsername()
        {
            try
            {
                Username = Properties.Settings.Default.LastUsername ?? "";
                if (!string.IsNullOrWhiteSpace(Username))
                {
                    RememberMe = true;
                }
            }
            catch (Exception ex)
            {
                Username = "";
                RememberMe = false;
               
            }
        }

        #endregion

        #region 事件

        /// <summary>
        /// 登录完成事件（用于通知 View 关闭窗口）
        /// </summary>
        public event EventHandler<bool> LoginCompleted;

        #endregion
    }
}