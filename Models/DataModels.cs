using System;
using System.Collections.Generic;

namespace OpcPlcConnector.Models
{
    public class Device
    {
        public int DeviceId { get; set; }
        public string DeviceName { get; set; }
        public string DeviceType { get; set; }
        public string Location { get; set; }
        public DateTime InstallDate { get; set; }
        public string Status { get; set; }
        public DateTime? LastMaintenanceDate { get; set; }
    }

    public class TagConfiguration
    {
        public int TagId { get; set; }
        public int DeviceId { get; set; }
        public string TagPath { get; set; }
        public string TagName { get; set; }
        public string DataType { get; set; }
        public string Unit { get; set; }
        public double NormalMin { get; set; }
        public double NormalMax { get; set; }
        public double WarningMin { get; set; }
        public double WarningMax { get; set; }
        public double CriticalMin { get; set; }
        public double CriticalMax { get; set; }
        public bool IsMonitored { get; set; }
        public int SamplingInterval { get; set; }
    }

    public class HistoricalDataPoint
    {
        public double Value { get; set; }
        public string Quality { get; set; }
        public DateTime Timestamp { get; set; }
    }

    public class AlarmRecord
    {
        public int AlarmId { get; set; }
        public int TagId { get; set; }
        public int DeviceId { get; set; }
        public string AlarmLevel { get; set; }
        public string AlarmType { get; set; }
        public string Message { get; set; }
        public double Value { get; set; }
        public double Threshold { get; set; }
        public DateTime OccurredAt { get; set; }
        public string Status { get; set; }
    }

    public class MaintenanceRecord
    {
        public int MaintenanceId { get; set; }
        public int DeviceId { get; set; }
        public string MaintenanceType { get; set; }
        public string Description { get; set; }
        public DateTime ScheduledDate { get; set; }
        public string Status { get; set; }
    }

    public class HealthScore
    {
        public double Score { get; set; }
        public string Status { get; set; }
        public List<string> Issues { get; set; }
    }

    public class FaultPredictionResult
    {
        public bool HasSufficientData { get; set; }
        public double FailureProbability { get; set; }
        public double RemainingUsefulLife { get; set; }
        public string RecommendedAction { get; set; }
        public string Message { get; set; }
    }

    public class TrendResult
    {
        public string Trend { get; set; }
        public double Slope { get; set; }
        public double ChangeRate { get; set; }
        public double Confidence { get; set; }
    }

    public class AnomalyPoint
    {
        public DateTime Timestamp { get; set; }
        public double Value { get; set; }
        public double Deviation { get; set; }
        public double ChangePercent { get; set; }
    }
    public class StatisticsResult
    {
        public int Count { get; set; }
        public double Average { get; set; }
        public double Min { get; set; }
        public double Max { get; set; }
        public double StandardDeviation { get; set; }
        public double Range { get; set; }
    }
}