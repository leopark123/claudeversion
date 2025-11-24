using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using OpcPlcConnector.Services;

namespace OpcPlcConnector.Views.Dialogs
{
    public partial class BrowseDialog : Window
    {
        private readonly PlcCommunicationManager _mgr;
        private Dictionary<TreeViewItem, string> _nodeMap = new Dictionary<TreeViewItem, string>();
        private CancellationTokenSource _cts;

        public string SelectedPath { get; private set; }

        public BrowseDialog(PlcCommunicationManager mgr)
        {
            InitializeComponent();
            _mgr = mgr;

            // 窗口加载完成后开始加载根节点
            Loaded += async (s, e) => await LoadRootNodesAsync();
        }

        /// <summary>
        /// 加载根节点（异步，带超时和进度提示）
        /// </summary>
        private async Task LoadRootNodesAsync()
        {
            try
            {
                // 显示加载提示
                treeView.Items.Clear();
                var loadingItem = new TreeViewItem { Header = "⏳ 正在加载节点，请稍候...", IsEnabled = false };
                treeView.Items.Add(loadingItem);

                // 创建取消令牌（30秒超时）
                _cts = new CancellationTokenSource();
                _cts.CancelAfter(TimeSpan.FromSeconds(30));

                // 异步加载根节点
                var nodes = await Task.Run(() =>
                {
                    try
                    {
                        return _mgr.Browse(null);
                    }
                    catch (Exception ex)
                    {
                        throw new Exception($"浏览失败: {ex.Message}", ex);
                    }
                }, _cts.Token);

                // 清除加载提示
                treeView.Items.Clear();

                // 成功加载，显示节点
                if (nodes != null && nodes.Length > 0)
                {
                    PopulateTreeView(nodes, null);
                }
                else
                {
                    var emptyItem = new TreeViewItem { Header = "❌ 未找到任何节点", IsEnabled = false };
                    treeView.Items.Add(emptyItem);
                    MessageBox.Show(
                        "未找到任何节点\n\n请检查：\n• OPC UA 服务器是否正常运行\n• 连接配置是否正确",
                        "提示",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
            }
            catch (OperationCanceledException)
            {
                treeView.Items.Clear();
                var errorItem = new TreeViewItem { Header = "❌ 加载超时（30秒）", IsEnabled = false };
                treeView.Items.Add(errorItem);

                MessageBox.Show(
                    "加载节点超时（30秒）\n\n" +
                    "建议直接手动输入 NodeId\n\n" +
                    "格式：ns=2;s=通道名.设备名.标签名\n" +
                    "示例：ns=2;s=Sim_Channel.Sim_Device.Ramp_Value",
                    "超时",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                treeView.Items.Clear();
                var errorItem = new TreeViewItem { Header = $"❌ 加载失败", IsEnabled = false };
                treeView.Items.Add(errorItem);

                MessageBox.Show(
                    $"加载节点失败\n\n错误：{ex.Message}\n\n建议直接手动输入 NodeId",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 异步加载子节点（带超时）
        /// </summary>
        private async Task LoadChildNodesAsync(string parentPath, TreeViewItem parentItem)
        {
            // 显示加载提示
            parentItem.Items.Clear();
            var loadingItem = new TreeViewItem { Header = "⏳ 加载中...", IsEnabled = false };
            parentItem.Items.Add(loadingItem);

            try
            {
                // 创建取消令牌（15秒超时）
                _cts = new CancellationTokenSource();
                _cts.CancelAfter(TimeSpan.FromSeconds(15));

                var nodes = await Task.Run(() =>
                {
                    try
                    {
                        return _mgr.Browse(parentPath);
                    }
                    catch (Exception ex)
                    {
                        throw new Exception($"浏览失败: {ex.Message}", ex);
                    }
                }, _cts.Token);

                // 清除加载提示
                parentItem.Items.Clear();

                if (nodes != null && nodes.Length > 0)
                {
                    PopulateTreeView(nodes, parentItem);
                }
                else
                {
                    var emptyItem = new TreeViewItem { Header = "(无子节点)", IsEnabled = false };
                    parentItem.Items.Add(emptyItem);
                }
            }
            catch (OperationCanceledException)
            {
                parentItem.Items.Clear();
                var errorItem = new TreeViewItem { Header = "❌ 加载超时（15秒）", IsEnabled = false };
                parentItem.Items.Add(errorItem);

                MessageBox.Show(
                    "加载子节点超时\n\n节点可能过多或服务器响应慢",
                    "超时",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                parentItem.Items.Clear();
                var errorItem = new TreeViewItem { Header = "❌ 加载失败", IsEnabled = false };
                parentItem.Items.Add(errorItem);

                MessageBox.Show(
                    $"加载子节点失败:\n{ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 填充树形视图
        /// </summary>
        private void PopulateTreeView(BrowseResult[] nodes, TreeViewItem parent)
        {
            foreach (var node in nodes)
            {
                var item = new TreeViewItem();

                // 设置显示文本（带图标）
                if (node.HasChildren)
                {
                    item.Header = $"📁 {node.Name}";
                }
                else if (node.IsReadable)
                {
                    item.Header = $"📊 {node.Name}";
                }
                else
                {
                    item.Header = $"📄 {node.Name}";
                }

                // 保存路径映射
                _nodeMap[item] = node.FullPath;

                // 如果有子节点，添加占位符
                if (node.HasChildren)
                {
                    item.Items.Add("Loading..."); // 占位符
                    item.Expanded += OnItemExpanded; // 展开时加载
                }

                // 添加到树
                if (parent == null)
                {
                    treeView.Items.Add(item);
                }
                else
                {
                    parent.Items.Add(item);
                }
            }
        }

        /// <summary>
        /// 节点展开事件
        /// </summary>
        private async void OnItemExpanded(object sender, RoutedEventArgs e)
        {
            var item = sender as TreeViewItem;
            if (item == null) return;

            // 只有当有占位符时才加载
            if (item.Items.Count == 1 && item.Items[0] is string str && str == "Loading...")
            {
                if (_nodeMap.TryGetValue(item, out string fullPath))
                {
                    await LoadChildNodesAsync(fullPath, item);
                }
            }

            e.Handled = true;
        }

        /// <summary>
        /// 节点选择事件
        /// </summary>
        private void Tree_SelChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
            if (treeView.SelectedItem is TreeViewItem item && _nodeMap.TryGetValue(item, out string path))
            {
                SelectedPath = path;
            }
        }

        /// <summary>
        /// 确定按钮
        /// </summary>
        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(SelectedPath))
            {
                DialogResult = true;
                Close();
            }
            else
            {
                MessageBox.Show("请选择一个节点", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        /// <summary>
        /// 窗口关闭时取消操作
        /// </summary>
        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            _cts?.Cancel();
            base.OnClosing(e);
        }
    }
}