using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpcPlcConnector.Models;
using OpcPlcConnector.Services;

namespace OpcPlcConnector.ViewModels
{
    /// <summary>
    /// 分析窗口视图模型 - 使用 CommunityToolkit.Mvvm 优化
    /// </summary>
    public partial class AnalysisViewModel : ObservableObject
    {
        #region 依赖注入的服务

        private readonly DatabaseManager _db;
        private readonly DataAnalyzer _analyzer;

        #endregion

        #region 集合属性

        public ObservableCollection<Device> Devices { get; } = new();
        public ObservableCollection<TagConfiguration> Tags { get; } = new();
        public ObservableCollection<LibPlcTagConfiguration> LibPlcTags { get; } = new();
        public ObservableCollection<string> HealthIssues { get; } = new();

        #endregion

        #region 可观察属性

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasDeviceSelected))]
        private Device _selectedDevice;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasTagSelected))]
        [NotifyCanExecuteChangedFor(nameof(AnalyzeCommand))]
        private TagConfiguration _selectedTag;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasTagSelected))]
        [NotifyCanExecuteChangedFor(nameof(AnalyzeCommand))]
        private LibPlcTagConfiguration _selectedLibPlcTag;

        [ObservableProperty]
        private string _healthScore = "--";

        [ObservableProperty]
        private string _healthStatus = "";

        [ObservableProperty]
        private string _predictionText = "等待分析...";

        #endregion

        #region 计算属性

        public bool HasDeviceSelected => SelectedDevice != null;
        public bool HasTagSelected => SelectedTag != null || SelectedLibPlcTag != null;

        #endregion

        #region 构造函数

        public AnalysisViewModel(DatabaseManager db)
        {
            _db = db ?? throw new System.ArgumentNullException(nameof(db));
            _analyzer = new DataAnalyzer(db);

            LoadDevices();
        }

        #endregion

        #region 命令

        [RelayCommand(CanExecute = nameof(HasTagSelected))]
        private void Analyze()
        {
            HealthIssues.Clear();

            if (SelectedTag != null)
            {
                AnalyzeOpcDaTag();
            }
            else if (SelectedLibPlcTag != null)
            {
                AnalyzeLibPlcTag();
            }
        }

        #endregion

        #region 属性变化处理

        partial void OnSelectedDeviceChanged(Device value)
        {
            LoadTags();
        }

        partial void OnSelectedTagChanged(TagConfiguration value)
        {
            if (value != null)
            {
                SelectedLibPlcTag = null;
            }
        }

        partial void OnSelectedLibPlcTagChanged(LibPlcTagConfiguration value)
        {
            if (value != null)
            {
                SelectedTag = null;
            }
        }

        #endregion

        #region 私有方法

        private void LoadDevices()
        {
            Devices.Clear();
            foreach (var d in _db.GetAllDevices())
            {
                Devices.Add(d);
            }
        }

        private void LoadTags()
        {
            Tags.Clear();
            LibPlcTags.Clear();

            if (SelectedDevice == null) return;

            // 加载 OPC DA 标签
            foreach (var t in _db.GetTagsByDevice(SelectedDevice.DeviceId))
            {
                Tags.Add(t);
            }

            // 加载 LibPlcTag 标签
            foreach (var t in _db.GetLibPlcTags(SelectedDevice.DeviceId))
            {
                LibPlcTags.Add(t);
            }
        }

        private void AnalyzeOpcDaTag()
        {
            var health = _analyzer.CalculateHealthScore(SelectedTag.TagId, SelectedTag);
            HealthScore = health.Score.ToString("F0");
            HealthStatus = health.Status.ToString();

            if (health.Issues != null && health.Issues.Count > 0)
            {
                foreach (var issue in health.Issues)
                {
                    HealthIssues.Add($"⚠️ {issue}");
                }
            }
            else
            {
                HealthIssues.Add("✅ 运行良好");
            }

            var pred = _analyzer.PredictFailure(SelectedTag.TagId, SelectedTag);
            PredictionText = pred.HasSufficientData
                ? $"故障概率: {pred.FailureProbability:P0}\n" +
                  $"剩余寿命: {pred.RemainingUsefulLife:F1}h\n" +
                  $"建议: {pred.RecommendedAction}"
                : "历史数据不足，无法预测";
        }

        private void AnalyzeLibPlcTag()
        {
            var health = _analyzer.CalculateLibPlcTagHealthScore(
                SelectedLibPlcTag.TagId,
                SelectedLibPlcTag);

            HealthScore = health.Score.ToString("F0");
            HealthStatus = health.Status.ToString();

            if (health.Issues != null && health.Issues.Count > 0)
            {
                foreach (var issue in health.Issues)
                {
                    HealthIssues.Add($"⚠️ {issue}");
                }
            }
            else
            {
                HealthIssues.Add("✅ 运行良好");
            }

            var pred = _analyzer.PredictLibPlcTagFailure(
                SelectedLibPlcTag.TagId,
                SelectedLibPlcTag);

            PredictionText = pred.HasSufficientData
                ? $"故障概率: {pred.FailureProbability:P0}\n" +
                  $"剩余寿命: {pred.RemainingUsefulLife:F1}h\n" +
                  $"建议: {pred.RecommendedAction}"
                : "历史数据不足，无法预测";
        }

        #endregion
    }
}