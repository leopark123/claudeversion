using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media; // 引用

namespace OpcPlcConnector.Converters
{
    /// <summary>
    /// 布尔值反转转换器
    /// </summary>
    public class InverseBooleanConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool boolValue)
            {
                return !boolValue;
            }
            return value;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool boolValue)
            {
                return !boolValue;
            }
            return value;
        }
    }

    /// <summary>
    /// 布尔值转状态文本转换器
    /// </summary>
    public class BoolToStatusTextConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool boolValue)
            {
                return boolValue ? "运行中" : "已停止";
            }
            return "未知";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    /// <summary>
    /// 日志级别颜色转换器（用于日志高亮显示）
    /// </summary>
    public class LogLevelColorConverter : IValueConverter
    {
        /// <summary>
        /// 单例实例
        /// </summary>
        public static readonly LogLevelColorConverter Instance = new LogLevelColorConverter();

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is string logText && parameter is string checkType)
            {
                string upperLog = logText.ToUpper();

                switch (checkType)
                {
                    case "IsError":
                        return upperLog.Contains("错误") ||
                               upperLog.Contains("ERROR") ||
                               upperLog.Contains("失败") ||
                               upperLog.Contains("FAIL") ||
                               upperLog.Contains("❌");

                    case "IsWarning":
                        return upperLog.Contains("警告") ||
                               upperLog.Contains("WARNING") ||
                               upperLog.Contains("⚠");

                    case "IsAlarm":
                        return upperLog.Contains("🚨") ||
                               upperLog.Contains("[CRITICAL]") ||
                               upperLog.Contains("[Critical]") ||
                               upperLog.Contains("报警");

                    default:
                        return false;
                }
            }
            return false;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    /// <summary>
    /// 布尔值转可见性转换器（支持反转）
    /// </summary>
    public class BoolToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool boolValue = value is bool b && b;

            // 支持反转参数
            if (parameter is string param && param.ToLower() == "inverse")
            {
                boolValue = !boolValue;
            }

            return boolValue ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is Visibility visibility)
            {
                bool result = visibility == Visibility.Visible;

                // 支持反转参数
                if (parameter is string param && param.ToLower() == "inverse")
                {
                    result = !result;
                }

                return result;
            }
            return false;
        }
    }

    /// <summary>
    /// 空值转可见性转换器（修复版 - 支持 null 和空字符串）
    /// </summary>
    public class NullToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            // ✅ 修复：检查是否为 null 或空字符串
            bool isEmpty = value == null ||
                          (value is string str && string.IsNullOrWhiteSpace(str));

            // 支持反转参数
            if (parameter is string param && param.ToLower() == "inverse")
            {
                isEmpty = !isEmpty;
            }

            // isEmpty = true 时隐藏，false 时显示
            return isEmpty ? Visibility.Collapsed : Visibility.Visible;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    /// <summary>
    /// 枚举转布尔值转换器（用于 RadioButton 绑定枚举）
    /// </summary>
    public class EnumToBoolConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value == null || parameter == null)
                return false;

            return value.ToString() == parameter.ToString();
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool boolValue && boolValue && parameter != null)
            {
                return Enum.Parse(targetType, parameter.ToString());
            }
            return Binding.DoNothing;
        }
    }

    /// <summary>
    /// 数值比较转布尔值转换器
    /// </summary>
    public class NumberCompareConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value == null)
                return false;

            double numValue = System.Convert.ToDouble(value);

            if (parameter is string paramStr)
            {
                // 支持格式: ">0", ">=10", "<100", "<=50", "==0"
                if (paramStr.StartsWith(">="))
                {
                    return numValue >= double.Parse(paramStr.Substring(2));
                }
                else if (paramStr.StartsWith("<="))
                {
                    return numValue <= double.Parse(paramStr.Substring(2));
                }
                else if (paramStr.StartsWith(">"))
                {
                    return numValue > double.Parse(paramStr.Substring(1));
                }
                else if (paramStr.StartsWith("<"))
                {
                    return numValue < double.Parse(paramStr.Substring(1));
                }
                else if (paramStr.StartsWith("=="))
                {
                    return Math.Abs(numValue - double.Parse(paramStr.Substring(2))) < 0.0001;
                }
            }

            return false;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class BoolToColorConverter : IValueConverter
    {
        public static readonly BoolToColorConverter GreenOrGray = new BoolToColorConverter();

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool b && b)
                // Gemini Green: 更深沉的绿色，在白底上清晰可见
                return Color.FromRgb(20, 108, 46);

            // 灰色
            return Color.FromRgb(189, 193, 198);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotImplementedException();
    }
    /// <summary>
    /// 索引转布尔值转换器（用于 RadioButton 绑定）
    /// </summary>
    public class IndexToBoolConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is int index && parameter is string paramStr && int.TryParse(paramStr, out int targetIndex))
            {
                return index == targetIndex;
            }
            return false;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool isChecked && isChecked && parameter is string paramStr && int.TryParse(paramStr, out int targetIndex))
            {
                return targetIndex;
            }
            return Binding.DoNothing;
        }
    }

    /// <summary>
    /// 索引转可见性转换器
    /// </summary>
    public class IndexToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is int index && parameter is string paramStr && int.TryParse(paramStr, out int targetIndex))
            {
                return index == targetIndex ? Visibility.Visible : Visibility.Collapsed;
            }
            return Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
    // ============================================
    // 以下代码需要添加到 Converters.cs 文件末尾
    // 位置：在 namespace OpcPlcConnector.Converters 的最后一个类之后
    // ============================================

    /// <summary>
    /// 层级转缩进转换器（用于TreeView层级缩进）
    /// </summary>
    public class LevelToIndentConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is int level)
            {
                return new Thickness(level * 20, 0, 0, 0);
            }
            return new Thickness(0);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    /// <summary>
    /// 布尔值转字体粗细转换器
    /// </summary>
    public class BoolToFontWeightConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool isSelected && isSelected)
            {
                return FontWeights.SemiBold;
            }
            return FontWeights.Normal;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    /// <summary>
    /// 布尔值转颜色转换器（选中状态）
    /// </summary>
    public class BoolToSelectionColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool isSelected && isSelected)
            {
                return new SolidColorBrush(Color.FromRgb(26, 115, 232)); // #1A73E8
            }
            return new SolidColorBrush(Color.FromRgb(95, 99, 104)); // #5F6368
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    /// <summary>
    /// 布尔值转展开图标转换器
    /// </summary>
    public class BoolToExpandIconConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool isExpanded && isExpanded)
            {
                return "▼";
            }
            return "▶";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    /// <summary>
    /// 布尔值转绿色/灰色转换器（连接状态）
    /// 注意：已有 BoolToColorConverter.GreenOrGray，这个是Brush版本
    /// </summary>
    public class BoolToGreenOrGrayBrushConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool isConnected && isConnected)
            {
                return new SolidColorBrush(Color.FromRgb(20, 108, 46)); // 绿色
            }
            return new SolidColorBrush(Color.FromRgb(189, 193, 198)); // 灰色
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    // ============================================
    // 添加完成！
    // 记得在文件开头添加必要的 using 语句（如果还没有）：
    // using System.Windows;
    // using System.Windows.Media;
    // ============================================

}