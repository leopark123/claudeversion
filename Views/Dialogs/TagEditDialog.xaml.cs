using System;
using System.Windows;
using OpcPlcConnector.Models;
using OpcPlcConnector.Services;

namespace OpcPlcConnector.Views.Dialogs
{
    public partial class TagEditDialog : Window
    {
        private readonly TagConfiguration _tag;
        private readonly PlcCommunicationManager _plc;

        public TagEditDialog(TagConfiguration tag, int deviceId, PlcCommunicationManager plc)
        {
            InitializeComponent();
            _tag = tag;
            _plc = plc;

            // 加载数据到 UI
            txtName.Text = tag.TagName ?? "";
            txtPath.Text = tag.TagPath ?? "";
            cmbType.Text = tag.DataType ?? "Int32";
            txtUnit.Text = tag.Unit ?? "";
            txtInterval.Text = tag.SamplingInterval.ToString();
            txtMin.Text = tag.NormalMin.ToString();
            txtMax.Text = tag.NormalMax.ToString();
            chkMonitor.IsChecked = tag.IsMonitored;
        }

        private void BtnBrowse_Click(object sender, RoutedEventArgs e)
        {
            // 浏览需要连接状态
            if (!_plc.IsConnected)
            {
                MessageBox.Show("请先在主界面连接到 OPC Server", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var dlg = new BrowseDialog(_plc);
            if (dlg.ShowDialog() == true)
            {
                txtPath.Text = dlg.SelectedPath;
                // 自动填充名称（如果为空）
                if (string.IsNullOrWhiteSpace(txtName.Text))
                {
                    txtName.Text = dlg.SelectedPath;
                }
            }
        }

        // 新增：测试读取逻辑
        private void BtnTestRead_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtPath.Text))
            {
                MessageBox.Show("请先填写 OPC 路径", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!_plc.IsConnected)
            {
                MessageBox.Show("请先在主界面连接到 OPC Server", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                // 临时保存数据用于测试
                SaveToModel();

                // 执行读取
                Type type = GetTypeFromString(cmbType.Text);
                var value = _plc.Read(_tag.TagPath, type);

                MessageBox.Show($"✅ 读取成功!\n\n路径: {_tag.TagPath}\n类型: {_tag.DataType}\n值: {value} {_tag.Unit}",
                    "测试成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"❌ 读取失败\n\n{ex.Message}", "测试失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }


        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtName.Text) || string.IsNullOrWhiteSpace(txtPath.Text))
            {
                MessageBox.Show("标签名称和路径不能为空", "验证失败", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            SaveToModel();
            DialogResult = true;
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }

        private void SaveToModel()
        {
            _tag.TagName = txtName.Text.Trim();
            _tag.TagPath = txtPath.Text.Trim();
            _tag.DataType = cmbType.Text;
            _tag.Unit = txtUnit.Text.Trim();
            _tag.IsMonitored = chkMonitor.IsChecked == true;

            if (int.TryParse(txtInterval.Text, out int interval)) _tag.SamplingInterval = interval;
            if (double.TryParse(txtMin.Text, out double min)) _tag.NormalMin = min;
            if (double.TryParse(txtMax.Text, out double max)) _tag.NormalMax = max;
        }

        private Type GetTypeFromString(string typeStr)
        {
            return typeStr switch
            {
                "Float" => typeof(float),
                "Double" => typeof(double),
                "Bool" => typeof(bool),
                "String" => typeof(string),
                "Int16" => typeof(short),
                _ => typeof(int)
            };
        }
    }
}