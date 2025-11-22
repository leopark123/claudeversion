using System.Windows;
using System.Windows.Controls;
using System.Collections.Generic;
using OpcPlcConnector.Services;

namespace OpcPlcConnector.Views.Dialogs
{
    public partial class BrowseDialog : Window
    {
        private readonly IPlcCommunicator _comm;
        public string SelectedPath { get; private set; }
        private Dictionary<TreeViewItem, string> _map = new Dictionary<TreeViewItem, string>();

        public BrowseDialog(PlcCommunicationManager mgr)
        {
            InitializeComponent();
            // 这里是一个小技巧：通过反射或公开属性获取当前 Communicator
            // 为了简化，假设 PlcCommunicationManager 有方法获取当前 IPlcCommunicator，或者直接在 Manager 中加 Browse
            // 这里演示直接调用 Manager 的 Browse 逻辑
            LoadNodes(null, null);

            // 内部辅助函数
            void LoadNodes(string path, TreeViewItem parent)
            {
                try
                {
                    var nodes = mgr.Browse(path);
                    foreach (var n in nodes)
                    {
                        var item = new TreeViewItem { Header = n.Name };
                        _map[item] = n.FullPath;
                        if (n.HasChildren)
                        {
                            item.Items.Add("Loading...");
                            item.Expanded += (s, e) => {
                                if (item.Items.Count == 1 && item.Items[0] is string)
                                {
                                    item.Items.Clear();
                                    LoadNodes(n.FullPath, item);
                                }
                            };
                        }
                        if (parent == null) treeView.Items.Add(item); else parent.Items.Add(item);
                    }
                }
                catch { }
            }
        }

        private void Tree_SelChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
            if (treeView.SelectedItem is TreeViewItem item && _map.ContainsKey(item))
                SelectedPath = _map[item];
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(SelectedPath)) DialogResult = true;
        }
    }
}