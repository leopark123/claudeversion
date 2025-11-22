using OpcPlcConnector.Models;
using OpcPlcConnector.Services; // 引用 PlcCommunicationManager

namespace OpcPlcConnector.Services
{
    public interface IDialogService
    {
        // 打开主功能窗口
        void ShowConfigurationWindow();
        void ShowAnalysisWindow();

        // 打开对话框 (返回 bool 表示确认/取消)
        bool ShowDeviceEditDialog(Device device);
        bool ShowTagEditDialog(TagConfiguration tag, int deviceId, PlcCommunicationManager plc);
        string ShowInputDialog(string title, string prompt);

        // 基础消息框
        void ShowMessage(string message, string title);
        bool ShowConfirm(string message, string title);
    }
}