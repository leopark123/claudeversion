using System.Windows;

namespace OpcPlcConnector.Views
{
    /// <summary>
    /// MqttConfigWindow.xaml 的交互逻辑
    /// MQTT 配置独立窗口
    /// </summary>
    public partial class MqttConfigWindow : Window
    {
        public MqttConfigWindow()
        {
            InitializeComponent();
            this.WindowState = WindowState.Maximized;
        }
        private void Window_StateChanged(object sender, EventArgs e)
        {
            // 如果从最大化状态还原为普通状态，则居中显示
            if (this.WindowState == WindowState.Normal)
            {
                // 计算屏幕中心位置
                double screenWidth = SystemParameters.PrimaryScreenWidth;
                double screenHeight = SystemParameters.PrimaryScreenHeight;

                this.Left = (screenWidth - this.Width) / 2;
                this.Top = (screenHeight - this.Height) / 2;
            }
        }
    }
}