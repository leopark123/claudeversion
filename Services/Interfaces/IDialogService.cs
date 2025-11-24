using OpcPlcConnector.Models;

namespace OpcPlcConnector.Services
{
    /// <summary>
    /// 对话框服务接口 - 支持 OPC UA
    /// </summary>
    public interface IDialogService
    {
        #region 主功能窗口

        /// <summary>
        /// 显示OPC DA配置窗口
        /// </summary>
        void ShowConfigurationWindow();

        /// <summary>
        /// 显示LibPlcTag配置窗口
        /// </summary>
        void ShowLibPlcTagConfigWindow();

        /// <summary>
        /// 显示OPC UA配置窗口
        /// </summary>
        void ShowOpcUaConfigWindow();

        /// <summary>
        /// 显示智能分析窗口
        /// </summary>
        void ShowAnalysisWindow();

        /// <summary>
        /// 显示用户管理窗口
        /// </summary>
        void ShowUserManagementWindow();

        #endregion

        #region 对话框

        /// <summary>
        /// 显示设备编辑对话框
        /// </summary>
        bool ShowDeviceEditDialog(Device device);

        /// <summary>
        /// 显示OPC DA标签编辑对话框
        /// </summary>
        bool ShowTagEditDialog(TagConfiguration tag, int deviceId, PlcCommunicationManager plc);

        /// <summary>
        /// 显示OPC UA标签编辑对话框
        /// </summary>
        bool ShowOpcUaTagEditDialog(TagConfiguration tag, int deviceId, PlcCommunicationManager plc);

        /// <summary>
        /// 显示输入对话框
        /// </summary>
        string ShowInputDialog(string title, string prompt);

        #endregion

        #region 文件对话框

        /// <summary>
        /// 显示打开文件对话框
        /// </summary>
        string ShowOpenFileDialog(string filter);

        /// <summary>
        /// 显示保存文件对话框
        /// </summary>
        string ShowSaveFileDialog(string filter, string defaultName);

        #endregion

        #region 消息框

        /// <summary>
        /// 显示信息消息框
        /// </summary>
        void ShowMessage(string message, string title);

        /// <summary>
        /// 显示确认对话框
        /// </summary>
        bool ShowConfirm(string message, string title);

        #endregion
    }
}