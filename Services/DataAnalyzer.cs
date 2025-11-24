using System;
using System.Collections.Generic;
using System.Linq;
using OpcPlcConnector.Models;

namespace OpcPlcConnector.Services
{
    public class DataAnalyzer
    {
        private DatabaseManager _db;

        public DataAnalyzer(DatabaseManager db)
        {
            _db = db;
        }

        public StatisticsResult CalculateStatistics(List<HistoricalDataPoint> data)
        {
            if (data == null || data.Count == 0) return new StatisticsResult();
            var vals = data.Select(d => d.Value).ToList();
            double avg = vals.Average();
            double sumSq = vals.Sum(v => Math.Pow(v - avg, 2));
            double stdDev = Math.Sqrt(sumSq / vals.Count);

            return new StatisticsResult
            {
                Count = vals.Count,
                Average = avg,
                Min = vals.Min(),
                Max = vals.Max(),
                StandardDeviation = stdDev,
                Range = vals.Max() - vals.Min()
            };
        }

        public TrendResult DetectTrend(List<HistoricalDataPoint> data)
        {
            if (data == null || data.Count < 2)
                return new TrendResult { Trend = TrendType.InsufficientData };

            // 简单线性回归
            double n = data.Count;
            double sumX = data.Select((d, i) => (double)i).Sum();
            double sumY = data.Sum(d => d.Value);
            double sumXY = data.Select((d, i) => i * d.Value).Sum();
            double sumX2 = data.Select((d, i) => (double)i * i).Sum();

            double slope = (n * sumXY - sumX * sumY) / (n * sumX2 - sumX * sumX);

            TrendType trend = Math.Abs(slope) < 0.01
                ? TrendType.Stable
                : (slope > 0 ? TrendType.Rising : TrendType.Falling);

            return new TrendResult { Trend = trend, Slope = slope, Confidence = 85.0 };
        }

        public HealthScore CalculateHealthScore(int tagId, TagConfiguration config)
        {
            var end = DateTime.Now;
            var start = end.AddHours(-24);
            var data = _db.GetHistoricalData(tagId, start, end);

            var score = 100.0;
            var issues = new List<string>();

            if (data.Count == 0)
                return new HealthScore
                {
                    Score = 0,
                    Status = HealthStatus.Unknown,
                    Issues = new List<string> { "没有历史数据" }
                };

            // 1. 越限扣分
            int outOfRange = data.Count(d => d.Value > config.NormalMax || d.Value < config.NormalMin);
            if (outOfRange > 0)
            {
                double ratio = (double)outOfRange / data.Count;
                score -= ratio * 50;
                issues.Add($"数据超出正常范围 ({ratio:P0})");
            }

            // 2. 波动扣分
            var stats = CalculateStatistics(data);
            if (stats.StandardDeviation > (config.NormalMax - config.NormalMin) * 0.1)
            {
                score -= 20;
                issues.Add("数据波动过大");
            }

            score = Math.Max(0, score);

            HealthStatus status = score > 80
                ? HealthStatus.Good
                : (score > 50 ? HealthStatus.Warning : HealthStatus.Critical);

            return new HealthScore
            {
                Score = score,
                Status = status,
                Issues = issues,
                DataPointCount = data.Count
            };
        }

        public FaultPredictionResult PredictFailure(int tagId, TagConfiguration config)
        {
            var health = CalculateHealthScore(tagId, config);
            var prob = (100 - health.Score) / 100.0;

            return new FaultPredictionResult
            {
                HasSufficientData = true,
                FailureProbability = prob,
                RemainingUsefulLife = prob > 0.8 ? 24 : (prob > 0.5 ? 168 : 720),
                RecommendedAction = prob > 0.6 ? "建议安排维护" : "继续监控",
                Message = $"当前健康分 {health.Score:F0}"
            };
        }

        // ------------------------------------------------------------
        // LibPlcTag 健康评分
        // ------------------------------------------------------------
        public HealthScore CalculateLibPlcTagHealthScore(int tagId, LibPlcTagConfiguration config)
        {
            var end = DateTime.Now;
            var start = end.AddHours(-24);
            var data = _db.GetLibPlcTagHistoricalData(tagId, start, end);

            var score = 100.0;
            var issues = new List<string>();

            if (data.Count == 0)
                return new HealthScore
                {
                    Score = 0,
                    Status = HealthStatus.Unknown,
                    Issues = new List<string> { "没有历史数据" }
                };

            // 1. 越限扣分
            int outOfRange = data.Count(d => d.Value > config.NormalMax || d.Value < config.NormalMin);
            if (outOfRange > 0)
            {
                double ratio = (double)outOfRange / data.Count;
                score -= ratio * 50;
                issues.Add($"数据超出正常范围 ({ratio:P0})");
            }

            // 2. 波动扣分
            var stats = CalculateStatistics(data);
            if (stats.StandardDeviation > (config.NormalMax - config.NormalMin) * 0.1)
            {
                score -= 20;
                issues.Add("数据波动过大");
            }

            score = Math.Max(0, score);

            HealthStatus status = score > 80
                ? HealthStatus.Good
                : (score > 50 ? HealthStatus.Warning : HealthStatus.Critical);

            return new HealthScore
            {
                Score = score,
                Status = status,
                Issues = issues,
                DataPointCount = data.Count
            };
        }

        // ------------------------------------------------------------
        // LibPlcTag 故障预测
        // ------------------------------------------------------------
        public FaultPredictionResult PredictLibPlcTagFailure(int tagId, LibPlcTagConfiguration config)
        {
            var health = CalculateLibPlcTagHealthScore(tagId, config);
            var prob = (100 - health.Score) / 100.0;

            return new FaultPredictionResult
            {
                HasSufficientData = true,
                FailureProbability = prob,
                RemainingUsefulLife = prob > 0.8 ? 24 : (prob > 0.5 ? 168 : 720),
                RecommendedAction = prob > 0.6 ? "建议安排维护" : "继续监控",
                Message = $"当前健康分 {health.Score:F0}"
            };
        }
    }
}