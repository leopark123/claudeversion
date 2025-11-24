using System.Windows;
using OpcPlcConnector.ViewModels;

namespace OpcPlcConnector.Views.Dialogs
{
    /// <summary>
    /// OPC UA 标签编辑对话框
    /// </summary>
    public partial class OpcUaTagEditDialog : Window
    {
        public OpcUaTagEditDialog()
        {
            InitializeComponent();
        }

        private void OnSaveSuccess(object sender, System.EventArgs e)
        {
            DialogResult = true;
            Close();
        }

        protected override void OnContentRendered(System.EventArgs e)
        {
            base.OnContentRendered(e);

            // 订阅保存成功事件
            if (DataContext is OpcUaTagEditViewModel vm)
            {
                vm.SaveSuccess += OnSaveSuccess;
            }
        }
    }
}