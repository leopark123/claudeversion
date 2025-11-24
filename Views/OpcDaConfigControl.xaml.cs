using System.Windows.Controls;

namespace OpcPlcConnector.Views
{
    /// <summary>
    /// OPC DA 配置控件
    /// </summary>
    public partial class OpcDaConfigControl : UserControl
    {
        public OpcDaConfigControl()
        {
            InitializeComponent();
            System.Diagnostics.Debug.WriteLine("✅ OpcDaConfigControl 已加载");
        }
    }
}