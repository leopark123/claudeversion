using System.Windows;
using OpcPlcConnector.ViewModels;

namespace OpcPlcConnector.Views
{
    /// <summary>
    /// AnalysisWindow.xaml 的交互逻辑
    /// </summary>
    public partial class AnalysisWindow : Window
    {
        public AnalysisWindow()
        {
            InitializeComponent();

            // 订阅 DataContext 变化以绑定 ViewModel 事件
            DataContextChanged += OnDataContextChanged;
        }

        private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (e.OldValue is AnalysisViewModel oldVm)
            {
                oldVm.PropertyChanged -= ViewModel_PropertyChanged;
            }

            if (e.NewValue is AnalysisViewModel newVm)
            {
                newVm.PropertyChanged += ViewModel_PropertyChanged;
                UpdateCurrentTagText(newVm);
                UpdateHealthBar(newVm);
            }
        }

        private void ViewModel_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (sender is AnalysisViewModel vm)
            {
                switch (e.PropertyName)
                {
                    case nameof(AnalysisViewModel.SelectedTag):
                    case nameof(AnalysisViewModel.SelectedLibPlcTag):
                        UpdateCurrentTagText(vm);
                        break;

                    case nameof(AnalysisViewModel.HealthScore):
                        UpdateHealthBar(vm);
                        break;
                }
            }
        }

        /// <summary>
        /// 更新当前选择的标签显示
        /// </summary>
        private void UpdateCurrentTagText(AnalysisViewModel vm)
        {
            if (vm.SelectedTag != null)
            {
                CurrentTagText.Text = $"[OPC DA] {vm.SelectedTag.TagName}";
                CurrentTagText.Foreground = System.Windows.Media.Brushes.DarkBlue;
            }
            else if (vm.SelectedLibPlcTag != null)
            {
                CurrentTagText.Text = $"[LibPlcTag] {vm.SelectedLibPlcTag.TagName}";
                CurrentTagText.Foreground = System.Windows.Media.Brushes.DarkGreen;
            }
            else
            {
                CurrentTagText.Text = "未选择标签";
                CurrentTagText.Foreground = System.Windows.Media.Brushes.Gray;
            }
        }

        /// <summary>
        /// 更新健康进度条
        /// </summary>
        private void UpdateHealthBar(AnalysisViewModel vm)
        {
            if (double.TryParse(vm.HealthScore, out double score))
            {
                HealthBar.Value = score;
            }
            else
            {
                HealthBar.Value = 0;
            }
        }
    }
}