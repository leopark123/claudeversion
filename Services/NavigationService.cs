using System;
using System.Collections.Generic;
using System.Windows.Controls;

namespace OpcPlcConnector.Services
{
    /// <summary>
    /// 导航服务 - 负责页面导航和管理
    /// </summary>
    public class NavigationService
    {
        private Frame _mainFrame;
        private readonly Dictionary<Type, Page> _pageCache = new Dictionary<Type, Page>();
        private readonly Stack<string> _navigationHistory = new Stack<string>();

        /// <summary>
        /// 当前页面名称
        /// </summary>
        public string CurrentPageName { get; private set; }

        /// <summary>
        /// 导航完成事件
        /// </summary>
        public event EventHandler<string> Navigated;

        /// <summary>
        /// 初始化导航服务
        /// </summary>
        /// <param name="mainFrame">主窗口的Frame控件</param>
        public void Initialize(Frame mainFrame)
        {
            _mainFrame = mainFrame ?? throw new ArgumentNullException(nameof(mainFrame));
            _mainFrame.NavigationUIVisibility = System.Windows.Navigation.NavigationUIVisibility.Hidden;

            System.Diagnostics.Debug.WriteLine("✅ NavigationService 已初始化");
        }

        /// <summary>
        /// 导航到指定页面（泛型方法）
        /// </summary>
        public void NavigateTo<TPage>(object parameter = null) where TPage : Page, new()
        {
            if (_mainFrame == null)
            {
                throw new InvalidOperationException("NavigationService 未初始化，请先调用 Initialize 方法");
            }

            try
            {
                var pageType = typeof(TPage);

                // 从缓存获取或创建新页面
                if (!_pageCache.ContainsKey(pageType))
                {
                    _pageCache[pageType] = new TPage();
                    System.Diagnostics.Debug.WriteLine($"📄 创建新页面: {pageType.Name}");
                }

                var page = _pageCache[pageType];

                // 如果有参数，设置DataContext
                if (parameter != null && page.DataContext == null)
                {
                    page.DataContext = parameter;
                }

                // 导航
                _mainFrame.Navigate(page);

                CurrentPageName = pageType.Name.Replace("Page", "");
                _navigationHistory.Push(CurrentPageName);

                Navigated?.Invoke(this, CurrentPageName);

                System.Diagnostics.Debug.WriteLine($"✅ 导航到: {CurrentPageName}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 导航失败: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// 导航到指定页面（字符串方法）
        /// </summary>
        public void NavigateTo(string pageName, object parameter = null)
        {
            if (_mainFrame == null)
            {
                throw new InvalidOperationException("NavigationService 未初始化");
            }

            try
            {
                // 根据页面名称创建对应的页面类型
                var pageTypeName = $"OpcPlcConnector.Views.{pageName}Page";
                var pageType = Type.GetType(pageTypeName);

                if (pageType == null)
                {
                    System.Diagnostics.Debug.WriteLine($"⚠️ 未找到页面类型: {pageTypeName}");
                    return;
                }

                // 从缓存获取或创建新页面
                if (!_pageCache.ContainsKey(pageType))
                {
                    _pageCache[pageType] = (Page)Activator.CreateInstance(pageType);
                    System.Diagnostics.Debug.WriteLine($"📄 创建新页面: {pageType.Name}");
                }

                var page = _pageCache[pageType];

                // 如果有参数，设置DataContext
                if (parameter != null && page.DataContext == null)
                {
                    page.DataContext = parameter;
                }

                // 导航
                _mainFrame.Navigate(page);

                CurrentPageName = pageName;
                _navigationHistory.Push(CurrentPageName);

                Navigated?.Invoke(this, CurrentPageName);

                System.Diagnostics.Debug.WriteLine($"✅ 导航到: {CurrentPageName}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 导航失败: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// 返回上一页
        /// </summary>
        public void GoBack()
        {
            if (_mainFrame?.CanGoBack == true)
            {
                _mainFrame.GoBack();

                if (_navigationHistory.Count > 0)
                {
                    _navigationHistory.Pop();
                }

                if (_navigationHistory.Count > 0)
                {
                    CurrentPageName = _navigationHistory.Peek();
                    Navigated?.Invoke(this, CurrentPageName);
                }
            }
        }

        /// <summary>
        /// 前进到下一页
        /// </summary>
        public void GoForward()
        {
            if (_mainFrame?.CanGoForward == true)
            {
                _mainFrame.GoForward();
            }
        }

        /// <summary>
        /// 清空导航历史
        /// </summary>
        public void ClearHistory()
        {
            _navigationHistory.Clear();
            _mainFrame?.RemoveBackEntry();
        }

        /// <summary>
        /// 清空页面缓存
        /// </summary>
        public void ClearCache()
        {
            _pageCache.Clear();
            System.Diagnostics.Debug.WriteLine("🗑️ 页面缓存已清空");
        }

        /// <summary>
        /// 判断是否可以返回
        /// </summary>
        public bool CanGoBack => _mainFrame?.CanGoBack == true;

        /// <summary>
        /// 判断是否可以前进
        /// </summary>
        public bool CanGoForward => _mainFrame?.CanGoForward == true;
    }
}