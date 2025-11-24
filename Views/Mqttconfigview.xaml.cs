using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using OpcPlcConnector.ViewModels;

namespace OpcPlcConnector.Views
{
    /// <summary>
    /// MqttConfigView.xaml 的交互逻辑
    /// </summary>
    public partial class MqttConfigView : UserControl
    {
        public MqttConfigView()
        {
            InitializeComponent();

            // 同步 PasswordBox 和 ViewModel
            PasswordBox.PasswordChanged += (s, e) =>
            {
                if (DataContext is MqttConfigViewModel vm)
                {
                    vm.Password = PasswordBox.Password;
                }
            };

            DataContextChanged += (s, e) =>
            {
                if (DataContext is MqttConfigViewModel vm)
                {
                    PasswordBox.Password = vm.Password;
                }
            };
        }
    }

    /// <summary>
    /// 布尔值转连接文本转换器
    /// </summary>
    public class BoolToConnectTextConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return (value is bool isConnected && isConnected) ? "🔌 断开连接" : "🔌 连接 Broker";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    /// <summary>
    /// 布尔值转颜色转换器
    /// </summary>
    public class BoolToColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            // 已连接显示红色（断开按钮），未连接显示蓝色（连接按钮）
            if (value is bool isConnected && isConnected)
            {
                return Color.FromRgb(197, 34, 31); // #C5221F - DangerBrush
            }
            return Color.FromRgb(26, 115, 232); // #1A73E8 - AccentBrush
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}