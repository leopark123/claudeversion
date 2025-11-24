using OpcPlcConnector.Models;
using System;
using System.Windows;
using System.Windows.Controls;

namespace OpcPlcConnector.Views.Dialogs
{
    public partial class UserEditDialog : Window
    {
        private readonly User _user;
        private readonly bool _isNewUser;

        public string Password => txtPassword.Password;

        public UserEditDialog(User user, bool isNewUser)
        {
            InitializeComponent();
            _user = user;
            _isNewUser = isNewUser;

            LoadUserData();

            // 如果是编辑现有用户，隐藏密码输入
            if (!isNewUser)
            {
                lblPassword.Visibility = Visibility.Collapsed;
                txtPassword.Visibility = Visibility.Collapsed;
            }
        }

        private void LoadUserData()
        {
            txtUsername.Text = _user.Username ?? "";
            txtFullName.Text = _user.FullName ?? "";
            txtEmail.Text = _user.Email ?? "";
            chkIsActive.IsChecked = _user.IsActive;

            switch (_user.Role)
            {
                case UserRole.Operator:
                    cmbRole.SelectedIndex = 0;
                    break;
                case UserRole.Engineer:
                    cmbRole.SelectedIndex = 1;
                    break;
                case UserRole.Administrator:
                    cmbRole.SelectedIndex = 2;
                    break;
            }

            // 新用户时禁用用户名编辑
            if (_isNewUser)
            {
                txtUsername.Focus();
            }
            else
            {
                txtUsername.IsReadOnly = true;
                txtFullName.Focus();
            }
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            // 验证
            if (string.IsNullOrWhiteSpace(txtUsername.Text))
            {
                MessageBox.Show("请输入用户名", "验证失败",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                txtUsername.Focus();
                return;
            }

            if (_isNewUser && string.IsNullOrWhiteSpace(txtPassword.Password))
            {
                MessageBox.Show("请输入密码", "验证失败",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                txtPassword.Focus();
                return;
            }

            // 保存数据
            _user.Username = txtUsername.Text.Trim();
            _user.FullName = txtFullName.Text.Trim();
            _user.Email = txtEmail.Text.Trim();
            _user.IsActive = chkIsActive.IsChecked == true;

            var selectedRole = (cmbRole.SelectedItem as ComboBoxItem)?.Tag.ToString();
            _user.Role = selectedRole switch
            {
                "Engineer" => UserRole.Engineer,
                "Administrator" => UserRole.Administrator,
                _ => UserRole.Operator
            };

            DialogResult = true;
            Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}