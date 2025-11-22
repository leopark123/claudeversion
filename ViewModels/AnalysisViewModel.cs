using System.Collections.ObjectModel;
using OpcPlcConnector.Core;
using OpcPlcConnector.Models;
using OpcPlcConnector.Services;

namespace OpcPlcConnector.ViewModels
{
    public class AnalysisViewModel : ObservableObject
    {
        private readonly DatabaseManager _db;
        private readonly DataAnalyzer _analyzer;

        public ObservableCollection<Device> Devices { get; } = new ObservableCollection<Device>();
        public ObservableCollection<TagConfiguration> Tags { get; } = new ObservableCollection<TagConfiguration>();
        public ObservableCollection<string> HealthIssues { get; } = new ObservableCollection<string>();

        private Device _selectedDevice;
        public Device SelectedDevice
        {
            get => _selectedDevice;
            set
            {
                if (SetProperty(ref _selectedDevice, value)) LoadTags();
            }
        }

        private TagConfiguration _selectedTag;
        public TagConfiguration SelectedTag
        {
            get => _selectedTag;
            set
            {
                if (SetProperty(ref _selectedTag, value)) AnalyzeCommand.RaiseCanExecuteChanged();
            }
        }

        private string _healthScore = "--";
        public string HealthScore { get => _healthScore; set => SetProperty(ref _healthScore, value); }

        private string _healthStatus = "";
        public string HealthStatus { get => _healthStatus; set => SetProperty(ref _healthStatus, value); }

        private string _predictionText = "等待分析...";
        public string PredictionText { get => _predictionText; set => SetProperty(ref _predictionText, value); }

        public RelayCommand AnalyzeCommand { get; }

        public AnalysisViewModel(DatabaseManager db)
        {
            _db = db;
            _analyzer = new DataAnalyzer(db);
            AnalyzeCommand = new RelayCommand(ExecuteAnalyze, _ => SelectedTag != null);
            LoadDevices();
        }

        private void LoadDevices()
        {
            Devices.Clear();
            foreach (var d in _db.GetAllDevices()) Devices.Add(d);
        }

        private void LoadTags()
        {
            Tags.Clear();
            if (SelectedDevice == null) return;
            foreach (var t in _db.GetTagsByDevice(SelectedDevice.DeviceId)) Tags.Add(t);
        }

        private void ExecuteAnalyze(object obj)
        {
            if (SelectedTag == null) return;
            HealthIssues.Clear();

            // 1. 健康评分
            var health = _analyzer.CalculateHealthScore(SelectedTag.TagId, SelectedTag);
            HealthScore = health.Score.ToString("F0");
            HealthStatus = health.Status;

            if (health.Issues != null)
                foreach (var issue in health.Issues) HealthIssues.Add($"⚠️ {issue}");
            else
                HealthIssues.Add("✅ 运行良好");

            // 2. 预测
            var pred = _analyzer.PredictFailure(SelectedTag.TagId, SelectedTag);
            PredictionText = pred.HasSufficientData
                ? $"故障概率: {pred.FailureProbability:P0}\n剩余寿命: {pred.RemainingUsefulLife:F1}h\n建议: {pred.RecommendedAction}"
                : "历史数据不足，无法预测";
        }
    }
}