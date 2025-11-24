using CommunityToolkit.Mvvm.ComponentModel;
using OpcPlcConnector.Services;

namespace OpcPlcConnector.ViewModels
{
    /// <summary>
    /// 协议配置页面的容器ViewModel
    /// 管理三个协议配置的子ViewModel
    /// </summary>
    public partial class ProtocolConfigViewModel : ObservableObject
    {
        public OpcUaConfigViewModel OpcUaViewModel { get; }
        public LibPlcTagConfigViewModel LibPlcTagViewModel { get; }
        public ConfigurationViewModel OpcDaViewModel { get; }

        public ProtocolConfigViewModel(
            PlcCommunicationManager plcManager,
            DatabaseManager dbManager,
            IDialogService dialogService)
        {
            System.Diagnostics.Debug.WriteLine("🏗️ ProtocolConfigViewModel 构造函数开始");

            // 创建 OPC UA ViewModel (注意参数顺序: dbManager, plcManager, dialogService)
            OpcUaViewModel = new OpcUaConfigViewModel(dbManager, plcManager, dialogService);
            System.Diagnostics.Debug.WriteLine("✅ OpcUaViewModel 创建成功");

            // 创建 LibPlcTag ViewModel (注意参数顺序: dbManager, plcManager, dialogService)
            LibPlcTagViewModel = new LibPlcTagConfigViewModel(dbManager, plcManager, dialogService);
            System.Diagnostics.Debug.WriteLine("✅ LibPlcTagViewModel 创建成功");

            // 创建 OPC DA ViewModel (参数顺序: dbManager, plcManager, dialogService)
            OpcDaViewModel = new ConfigurationViewModel(dbManager, plcManager, dialogService);
            System.Diagnostics.Debug.WriteLine("✅ OpcDaViewModel 创建成功");

            System.Diagnostics.Debug.WriteLine("✅ ProtocolConfigViewModel 初始化完成");
        }
    }
}