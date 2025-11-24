## OpcPlcConnector

面向中小型工厂的桌面级 PLC 监控与健康分析工具。项目基于 WPF + CommunityToolkit.Mvvm 构建，通过本地 SQLite 数据库管理设备、标签、历史数据与用户权限，实现 OPC DA 与 EtherNet/IP (libplctag) 双协议的采集、报警与预测分析。

### 功能概览
- **用户身份**：登录、自动登录、角色与权限控制（操作员 / 工程师 / 管理员）。
- **设备与标签管理**：新增/编辑/删除设备，分别维护 OPC DA 标签与 libplctag 标签阈值、采样周期。
- **实时通讯**：可切换通讯模式、连接/断开 PLC，支持读写单点、订阅推送。
- **批量采集**：按采样周期分组并发采集，落库历史数据，触发越限报警。
- **健康分析**：对 OPC / libplctag 历史数据求健康分、趋势，输出预测和建议。
- **日志审计**：系统运行日志、操作日志导出与告警记录。

### 核心模块
| 模块 | 说明 |
| --- | --- |
| `Services/DatabaseManager` | 初始化 SQLite、维护设备/标签/用户/报警等 CRUD，并提供历史数据读写。 |
| `Services/PlcCommunicationManager` | 以策略模式封装 OPC DA 与 libplctag 通讯器，负责连接、读写、订阅等操作。 |
| `Services/DataCollectionService` | 管理批量采集任务、数据落库与报警（OPC 走批量读，libplctag 走循环读）。 |
| `Services/DataAnalyzer` | 统计分析、健康分计算与简单的故障概率推断。 |
| `ViewModels/*` | 基于 CommunityToolkit.Mvvm 的 UI 逻辑（Main、Analysis、Config、UserManagement 等）。 |
| `Views/*` | WPF 窗口与样式，整体采用自定义浅色主题。 |

### 数据流简述
1. **登录阶段**：`App.xaml.cs` 启动时初始化服务，尝试自动登录，失败则弹出登录窗口。
2. **通讯建立**：`MainViewModel` 根据 UI 选择切换 `PlcCommunicationManager` 模式并发起连接。
3. **采集执行**：`DataCollectionService.StartOpcDaCollection/StartLibPlcTagCollection` 依据采样频率分组开启任务，调用 PLC 读数后写入 SQLite。
4. **报警与预测**：采集线程中调用 `CheckOpcDaAlarm` / `CheckLibPlcTagAlarm` 产生 `AlarmRecord`；分析窗口通过 `DataAnalyzer` 读取历史数据计算健康分与预测文本。
5. **展示回路**：各 `ViewModel` 通过可观察属性刷新界面，日志与对话框由 `IDialogService` 统一弹出。

### 运行方式
1. 安装 .NET 8 SDK（Windows 10+，需要 x86 OPC 组件时建议使用 x64 运行时）。
2. 在 Visual Studio / Rider 中打开 `OpcPlcConnector.sln`。
3. 确保 `PlcData.db` 可写（首次运行会自动创建表）。
4. 调试/运行后先完成登录，再在主界面配置连接和采集。

### 设计与体验建议
- UI 以苹果设计语言为标杆，保持留白、柔和色彩与一致的圆角，避免过度信息堆叠。
- 关键操作（连接、采集、写入）需二次确认或权限校验，确保初学者也能安全操作。
- 如需图标，可在 `Resources` 中新增 SVG Path，复用同一色板以维持统一感。

### 后续可迭代方向
- 引入 OPC UA / MQTT 等协议适配层，扩展设备覆盖面。
- 健康分析可加入异常检测算法（如 Z-Score、IQR）与更长周期趋势线。
- 采集任务可持久化配置，支持断点恢复与任务热更新。
- 提供 Web 仪表盘（Blazor/WASM），实现跨端查看状态。

