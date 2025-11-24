using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using OpcPlcConnector.ViewModels;

namespace OpcPlcConnector.Views
{
    /// <summary>
    /// LoginWindow.xaml 的交互逻辑 - 完整修复版
    /// </summary>
    public partial class LoginWindow : Window
    {
        private LoginViewModel ViewModel => DataContext as LoginViewModel;

        public LoginWindow()
        {
            InitializeComponent();

            // 订阅 DataContext 变化事件
            DataContextChanged += LoginWindow_DataContextChanged;

            // 设置焦点到用户名输入框
            Loaded += LoginWindow_Loaded;

            // 支持回车键登录
            PreviewKeyDown += LoginWindow_PreviewKeyDown;
        }

        private void LoginWindow_Loaded(object sender, RoutedEventArgs e)
        {
            // 设置焦点
            if (string.IsNullOrEmpty(UsernameTextBox.Text))
            {
                UsernameTextBox.Focus();
            }
            else
            {
                PasswordBox.Focus();
            }
        }

        /// <summary>
        /// 当 DataContext 设置时，订阅 ViewModel 的登录完成事件
        /// </summary>
        private void LoginWindow_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (e.NewValue is LoginViewModel viewModel)
            {
                // 订阅登录完成事件
                viewModel.LoginCompleted += ViewModel_LoginCompleted;

                // 订阅属性变化，用于清空密码框
                viewModel.PropertyChanged += ViewModel_PropertyChanged;

                System.Diagnostics.Debug.WriteLine("✅ LoginViewModel 已绑定");
            }

            if (e.OldValue is LoginViewModel oldViewModel)
            {
                // 取消订阅旧的 ViewModel
                oldViewModel.LoginCompleted -= ViewModel_LoginCompleted;
                oldViewModel.PropertyChanged -= ViewModel_PropertyChanged;
            }
        }

        /// <summary>
        /// 监听ViewModel属性变化，用于清空密码框
        /// </summary>
        private void ViewModel_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            // 当Password属性设置为空字符串时，清空PasswordBox
            if (e.PropertyName == nameof(LoginViewModel.Password))
            {
                if (ViewModel != null && string.IsNullOrEmpty(ViewModel.Password))
                {
                    PasswordBox.Clear();
                    System.Diagnostics.Debug.WriteLine("密码框已清空");
                }
            }
        }

        /// <summary>
        /// 处理登录完成事件
        /// </summary>
        private void ViewModel_LoginCompleted(object sender, bool success)
        {
            System.Diagnostics.Debug.WriteLine($"登录完成: {success}");
            DialogResult = success;
            Close();
        }

        /// <summary>
        /// 标题栏拖动
        /// </summary>
        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 1)
            {
                try
                {
                    DragMove();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"拖动窗口异常: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// 关闭按钮点击
        /// </summary>
        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            System.Diagnostics.Debug.WriteLine("关闭按钮被点击");
            DialogResult = false;
            Close();
        }

        /// <summary>
        /// 支持回车键登录 - 使用 PreviewKeyDown 优先捕获
        /// </summary>
        private void LoginWindow_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                System.Diagnostics.Debug.WriteLine("检测到回车键");
                ExecuteLogin();
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                System.Diagnostics.Debug.WriteLine("检测到ESC键");
                DialogResult = false;
                Close();
                e.Handled = true;
            }
        }

        /// <summary>
        /// 执行登录操作
        /// </summary>
        private void ExecuteLogin()
        {
            if (ViewModel != null)
            {
                System.Diagnostics.Debug.WriteLine($"尝试登录 - 用户名: {ViewModel.Username}, 密码长度: {PasswordBox.Password.Length}");

                try
                {
                    // 直接调用 LoginCommand，传入 PasswordBox
                    if (ViewModel.LoginCommand.CanExecute(PasswordBox))
                    {
                        System.Diagnostics.Debug.WriteLine("执行登录命令");
                        ViewModel.LoginCommand.Execute(PasswordBox);
                    }
                    else
                    {
                        System.Diagnostics.Debug.WriteLine("⚠️ 登录命令无法执行 (CanExecute = false)");
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"❌ 登录异常: {ex.Message}");
                    MessageBox.Show($"登录时发生错误:\n{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            else
            {
                System.Diagnostics.Debug.WriteLine("⚠️ ViewModel 为 null");
            }
        }

        /// <summary>
        /// 窗口关闭时清理资源
        /// </summary>
        protected override void OnClosed(EventArgs e)
        {
            if (ViewModel != null)
            {
                ViewModel.LoginCompleted -= ViewModel_LoginCompleted;
                ViewModel.PropertyChanged -= ViewModel_PropertyChanged;
            }

            base.OnClosed(e);
        }
    }
}