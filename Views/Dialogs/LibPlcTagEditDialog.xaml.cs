using System;
using System.Windows;
using System.Windows.Controls;
using OpcPlcConnector.Models;
using OpcPlcConnector.Services;

namespace OpcPlcConnector.Views.Dialogs
{
    public partial class LibPlcTagEditDialog : Window
    {
        private readonly LibPlcTagConfiguration _tag;
        private readonly PlcCommunicationManager _plc;

        public LibPlcTagEditDialog(LibPlcTagConfiguration tag, PlcCommunicationManager plc)
        {
            InitializeComponent();
            _tag = tag;
            _plc = plc;
            LoadTagData();
            UpdateFullPathPreview();
            txtTagPath.TextChanged += (s, e) => UpdateFullPathPreview();
            txtProgramName.TextChanged += (s, e) => UpdateFullPathPreview();
        }

        private void LoadTagData()
        {
            txtTagName.Text = _tag.TagName ?? "";
            txtDescription.Text = _tag.Description ?? "";
            txtTagPath.Text = _tag.TagPath ?? "";
            cmbScope.SelectedIndex = _tag.Scope == PlcTagScope.Controller ? 0 : 1;
            txtProgramName.Text = _tag.ProgramName ?? "MainProgram";

            switch (_tag.DataType)
            {
                case PlcTagDataType.BOOL: cmbDataType.SelectedIndex = 0; break;
                case PlcTagDataType.SINT: cmbDataType.SelectedIndex = 1; break;
                case PlcTagDataType.INT: cmbDataType.SelectedIndex = 2; break;
                case PlcTagDataType.DINT: cmbDataType.SelectedIndex = 3; break;
                case PlcTagDataType.LINT: cmbDataType.SelectedIndex = 4; break;
                case PlcTagDataType.REAL: cmbDataType.SelectedIndex = 5; break;
                case PlcTagDataType.LREAL: cmbDataType.SelectedIndex = 6; break;
            }

            chkMonitor.IsChecked = _tag.IsMonitored;
            txtSamplingInterval.Text = _tag.SamplingInterval.ToString();
            txtUnit.Text = _tag.Unit ?? "";
            txtNormalMin.Text = _tag.NormalMin.ToString();
            txtNormalMax.Text = _tag.NormalMax.ToString();
            txtWarningMin.Text = _tag.WarningMin.ToString();
            txtWarningMax.Text = _tag.WarningMax.ToString();
            txtCriticalMin.Text = _tag.CriticalMin.ToString();
            txtCriticalMax.Text = _tag.CriticalMax.ToString();
        }

        private void CmbScope_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // 控件未初始化时直接返回
            if (lblProgramName == null || txtProgramName == null || cmbScope == null)
                return;

            if (cmbScope.SelectedItem is ComboBoxItem item)
            {
                bool isProgram = item.Tag?.ToString() == "Program";
                lblProgramName.Visibility = isProgram ? Visibility.Visible : Visibility.Collapsed;
                txtProgramName.Visibility = isProgram ? Visibility.Visible : Visibility.Collapsed;
                UpdateFullPathPreview();
            }
        }

        private void UpdateFullPathPreview()
        {
            if (txtFullPathPreview == null) return;
            string scope = (cmbScope.SelectedItem as ComboBoxItem)?.Tag.ToString() ?? "Controller";
            string path = txtTagPath.Text.Trim();
            string programName = txtProgramName.Text.Trim();

            if (string.IsNullOrEmpty(path))
            {
                txtFullPathPreview.Text = "完整路径: (请输入标签路径)";
                return;
            }

            string fullPath = scope == "Controller" ? path :
                (path.StartsWith("Program:", StringComparison.OrdinalIgnoreCase) ? path :
                (!string.IsNullOrEmpty(programName) ? $"Program:{programName}.{path}" : $"Program:?.{path}"));

            txtFullPathPreview.Text = $"完整路径: {fullPath}";
        }

        private void BtnTestRead_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtTagPath.Text))
            {
                MessageBox.Show("请先填写标签路径", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (!_plc.IsConnected)
            {
                MessageBox.Show("请先连接到PLC", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                SaveToTag();
                string fullPath = _tag.GetFullPath();
                Type dataType = _tag.GetDotNetType();
                var value = _plc.Read(fullPath, dataType);

                MessageBox.Show($"✅ 读取成功!\n\n路径: {fullPath}\n类型: {_tag.DataType}\n值: {value} {_tag.Unit}",
                    "测试成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"❌ 读取失败\n\n{ex.Message}\n\n请检查路径、类型、作用域是否正确",
                    "测试失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtTagName.Text) || string.IsNullOrWhiteSpace(txtTagPath.Text))
            {
                MessageBox.Show("请填写标签名称和路径", "验证失败", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            SaveToTag();
            DialogResult = true;
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }

        private void SaveToTag()
        {
            _tag.TagName = txtTagName.Text.Trim();
            _tag.Description = txtDescription.Text.Trim();
            _tag.TagPath = txtTagPath.Text.Trim();
            _tag.Scope = (cmbScope.SelectedItem as ComboBoxItem)?.Tag.ToString() == "Program" ? PlcTagScope.Program : PlcTagScope.Controller;
            _tag.ProgramName = _tag.Scope == PlcTagScope.Program ? txtProgramName.Text.Trim() : null;
            _tag.DataType = Enum.Parse<PlcTagDataType>((cmbDataType.SelectedItem as ComboBoxItem)?.Tag.ToString() ?? "DINT");
            _tag.IsMonitored = chkMonitor.IsChecked == true;
            _tag.SamplingInterval = int.TryParse(txtSamplingInterval.Text, out int interval) ? interval : 1000;
            _tag.Unit = txtUnit.Text.Trim();
            _tag.NormalMin = double.TryParse(txtNormalMin.Text, out double nMin) ? nMin : 0;
            _tag.NormalMax = double.TryParse(txtNormalMax.Text, out double nMax) ? nMax : 100;
            _tag.WarningMin = double.TryParse(txtWarningMin.Text, out double wMin) ? wMin : 0;
            _tag.WarningMax = double.TryParse(txtWarningMax.Text, out double wMax) ? wMax : 0;
            _tag.CriticalMin = double.TryParse(txtCriticalMin.Text, out double cMin) ? cMin : 0;
            _tag.CriticalMax = double.TryParse(txtCriticalMax.Text, out double cMax) ? cMax : 0;
        }
    }
}
