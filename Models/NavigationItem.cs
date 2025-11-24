using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;

namespace OpcPlcConnector.Models
{
    /// <summary>
    /// 导航菜单项模型
    /// </summary>
    public partial class NavigationItem : ObservableObject
    {
        /// <summary>
        /// 唯一标识
        /// </summary>
        [ObservableProperty]
        private string _id;

        /// <summary>
        /// 显示名称
        /// </summary>
        [ObservableProperty]
        private string _displayName;

        /// <summary>
        /// 图标（Emoji或FontAwesome）
        /// </summary>
        [ObservableProperty]
        private string _icon;

        /// <summary>
        /// 对应的页面名称（用于导航）
        /// </summary>
        [ObservableProperty]
        private string _pageName;

        /// <summary>
        /// 子菜单项
        /// </summary>
        [ObservableProperty]
        private ObservableCollection<NavigationItem> _children;

        /// <summary>
        /// 是否展开
        /// </summary>
        [ObservableProperty]
        private bool _isExpanded;

        /// <summary>
        /// 是否选中
        /// </summary>
        [ObservableProperty]
        private bool _isSelected;

        /// <summary>
        /// 父节点
        /// </summary>
        public NavigationItem Parent { get; set; }

        /// <summary>
        /// 层级（0为根节点）
        /// </summary>
        public int Level
        {
            get
            {
                int level = 0;
                var parent = Parent;
                while (parent != null)
                {
                    level++;
                    parent = parent.Parent;
                }
                return level;
            }
        }

        /// <summary>
        /// 是否为叶子节点（没有子节点）
        /// </summary>
        public bool IsLeaf => Children == null || Children.Count == 0;

        /// <summary>
        /// 是否为分组节点（有子节点但没有PageName）
        /// </summary>
        public bool IsGroup => !IsLeaf && string.IsNullOrEmpty(PageName);

        public NavigationItem()
        {
            Children = new ObservableCollection<NavigationItem>();
        }
    }

    /// <summary>
    /// 导航菜单构建器
    /// </summary>
    public static class NavigationMenuBuilder
    {
        /// <summary>
        /// 构建完整的导航菜单树
        /// </summary>
        public static ObservableCollection<NavigationItem> BuildNavigationMenu()
        {
            var menu = new ObservableCollection<NavigationItem>();

            // ========== 数字底座 ==========
            var digitalFoundation = new NavigationItem
            {
                Id = "digital-foundation",
                DisplayName = "数字底座",
                Icon = "🏗️",
                IsExpanded = true
            };

            // 通讯协议
            var protocol = new NavigationItem
            {
                Id = "protocol",
                DisplayName = "通讯协议",
                Icon = "📡",
                Parent = digitalFoundation
            };
            protocol.Children.Add(new NavigationItem
            {
                Id = "protocol-config",
                DisplayName = "协议配置",
                Icon = "⚙️",
                PageName = "ProtocolConfig",
                Parent = protocol
            });
            protocol.Children.Add(new NavigationItem
            {
                Id = "device-management",
                DisplayName = "设备管理",
                Icon = "🔧",
                PageName = "DeviceManagement",
                Parent = protocol
            });
            digitalFoundation.Children.Add(protocol);

            // 数据采集
            var dataCollection = new NavigationItem
            {
                Id = "data-collection",
                DisplayName = "数据采集",
                Icon = "📊",
                Parent = digitalFoundation
            };
            dataCollection.Children.Add(new NavigationItem
            {
                Id = "collection-console",
                DisplayName = "采集控制台",
                Icon = "🎛️",
                PageName = "DataCollection",
                Parent = dataCollection
            });
            digitalFoundation.Children.Add(dataCollection);

            // 数据上报
            var dataReport = new NavigationItem
            {
                Id = "data-report",
                DisplayName = "数据上报",
                Icon = "📡",
                Parent = digitalFoundation
            };
            dataReport.Children.Add(new NavigationItem
            {
                Id = "mqtt-config",
                DisplayName = "MQTT配置",
                Icon = "🔗",
                PageName = "MqttConfig",
                Parent = dataReport
            });
            digitalFoundation.Children.Add(dataReport);

            // 数据分析
            var dataAnalysis = new NavigationItem
            {
                Id = "data-analysis",
                DisplayName = "数据分析",
                Icon = "📈",
                Parent = digitalFoundation
            };
            dataAnalysis.Children.Add(new NavigationItem
            {
                Id = "statistical-analysis",
                DisplayName = "统计分析",
                Icon = "📊",
                PageName = "DataAnalysis",
                Parent = dataAnalysis
            });
            digitalFoundation.Children.Add(dataAnalysis);

            menu.Add(digitalFoundation);

            // ========== 智能模块（未来） ==========
            var intelligentModules = new NavigationItem
            {
                Id = "intelligent-modules",
                DisplayName = "智能模块",
                Icon = "🧠",
                IsExpanded = false
            };

            intelligentModules.Children.Add(new NavigationItem
            {
                Id = "dashboard",
                DisplayName = "实时监控中心",
                Icon = "📊",
                PageName = "Dashboard",
                Parent = intelligentModules
            });
            intelligentModules.Children.Add(new NavigationItem
            {
                Id = "anomaly-detection",
                DisplayName = "异常检测",
                Icon = "🔍",
                PageName = "AnomalyDetection",
                Parent = intelligentModules
            });
            intelligentModules.Children.Add(new NavigationItem
            {
                Id = "predictive-maintenance",
                DisplayName = "预测性维护",
                Icon = "🔧",
                PageName = "PredictiveMaintenance",
                Parent = intelligentModules
            });
            intelligentModules.Children.Add(new NavigationItem
            {
                Id = "model-optimization",
                DisplayName = "模型优化",
                Icon = "⚡",
                PageName = "ModelOptimization",
                Parent = intelligentModules
            });
            intelligentModules.Children.Add(new NavigationItem
            {
                Id = "knowledge-graph",
                DisplayName = "知识图谱",
                Icon = "🕸️",
                PageName = "KnowledgeGraph",
                Parent = intelligentModules
            });

            menu.Add(intelligentModules);

            // ========== 系统设置 ==========
            var systemSettings = new NavigationItem
            {
                Id = "system-settings",
                DisplayName = "系统设置",
                Icon = "⚙️",
                IsExpanded = false
            };

            systemSettings.Children.Add(new NavigationItem
            {
                Id = "user-management",
                DisplayName = "用户管理",
                Icon = "👥",
                PageName = "UserManagement",
                Parent = systemSettings
            });
            systemSettings.Children.Add(new NavigationItem
            {
                Id = "operation-log",
                DisplayName = "操作日志",
                Icon = "📋",
                PageName = "OperationLog",
                Parent = systemSettings
            });
            systemSettings.Children.Add(new NavigationItem
            {
                Id = "system-config",
                DisplayName = "系统配置",
                Icon = "🔧",
                PageName = "SystemConfig",
                Parent = systemSettings
            });

            menu.Add(systemSettings);

            return menu;
        }
    }
}