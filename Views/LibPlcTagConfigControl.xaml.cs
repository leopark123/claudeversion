using System.Windows.Controls;

namespace OpcPlcConnector.Views
{
    /// <summary>
    /// EtherNet/IP (LibPlcTag) 配置控件
    /// </summary>
    public partial class LibPlcTagConfigControl : UserControl
    {
        public LibPlcTagConfigControl()
        {
            InitializeComponent();
            System.Diagnostics.Debug.WriteLine("✅ LibPlcTagConfigControl 已加载");
        }
    }
}