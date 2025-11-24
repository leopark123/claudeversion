using System.Windows.Controls;

namespace OpcPlcConnector.Views
{
    /// <summary>
    /// OPC UA 配置控件
    /// </summary>
    public partial class OpcUaConfigControl : UserControl
    {
        public OpcUaConfigControl()
        {
            InitializeComponent();
            System.Diagnostics.Debug.WriteLine("✅ OpcUaConfigControl 已加载");
        }
    }
}