using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace NewPrintAssistant
{
    public partial class MainWindow : Window
    {
        private NativePrintEngine _engine;
        private LocalPrintApi _api;
        private AssistantSettings _settings;
        private PrintProjectConfig _mappingProject;
        private string _activeCategory = "单据类";
        private bool _initializingSettings;
        private bool _exitRequested;
        private System.Windows.Forms.NotifyIcon _trayIcon;
        private System.Drawing.Icon _trayIconAsset;
        private DispatcherTimer _copyFeedbackTimer;

        public MainWindow()
        {
            InitializeComponent();
            _settings = AssistantSettingsStore.Load();
            if (_settings.Projects == null)
                _settings.Projects = AssistantSettingsStore.CreateDefaultProjects();

            _api = new LocalPrintApi(Dispatcher, reportName => Engine.GetStyleNames(reportName), ExecuteApiRequest);
            AddressBox.Text = _settings.Address;
            PortBox.Text = _settings.Port.ToString();
            _initializingSettings = true;
            StartupCheckBox.IsChecked = StartupManager.IsEnabled();
            _initializingSettings = false;

            InitializeTrayIcon();
            Loaded += MainWindow_Loaded;
            Closed += MainWindow_Closed;
            ShowCategory("单据类");
        }

        private void InitializeTrayIcon()
        {
            var menu = new System.Windows.Forms.ContextMenuStrip();
            var openItem = new System.Windows.Forms.ToolStripMenuItem("打开打印助手");
            openItem.Click += (sender, args) => Dispatcher.BeginInvoke(new Action(RestoreFromTray));
            var exitItem = new System.Windows.Forms.ToolStripMenuItem("退出");
            exitItem.Click += (sender, args) => Dispatcher.BeginInvoke(new Action(ExitApplication));
            menu.Items.Add(openItem);
            menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            menu.Items.Add(exitItem);

            var iconResource = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/print-assistant-icon.ico", UriKind.Absolute));
            using (iconResource.Stream)
            using (var sourceIcon = new System.Drawing.Icon(iconResource.Stream))
                _trayIconAsset = (System.Drawing.Icon)sourceIcon.Clone();

            _trayIcon = new System.Windows.Forms.NotifyIcon
            {
                Icon = _trayIconAsset,
                Text = "新打印助手",
                ContextMenuStrip = menu,
                Visible = true
            };
            _trayIcon.DoubleClick += (sender, args) => Dispatcher.BeginInvoke(new Action(RestoreFromTray));
        }

        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                StartService();
                StatusText.Text = "打印服务已启动：" + EndpointBase + "api/health";
            }
            catch (Exception ex)
            {
                StatusText.Text = "打印服务启动失败：" + ex.Message;
            }
        }

        private void Window_StateChanged(object sender, EventArgs e)
        {
            if (MaximizeButton != null)
            {
                MaximizeButton.Content = WindowState == WindowState.Maximized ? "\uE923" : "\uE922";
                MaximizeButton.ToolTip = WindowState == WindowState.Maximized ? "还原" : "最大化";
            }
            if (WindowState == WindowState.Minimized)
            {
                Hide();
                if (_trayIcon != null)
                    _trayIcon.Visible = true;
            }
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (_exitRequested)
                return;

            e.Cancel = true;
            Hide();
            if (_trayIcon != null)
                _trayIcon.Visible = true;
        }

        private void RestoreFromTray()
        {
            Show();
            WindowState = WindowState.Normal;
            Activate();
            Topmost = true;
            Topmost = false;
            Focus();
        }

        private void ExitApplication()
        {
            _exitRequested = true;
            if (_trayIcon != null)
                _trayIcon.Visible = false;
            Close();
        }

        private void StylesNav_Click(object sender, RoutedEventArgs e)
        {
            StylesPage.Visibility = Visibility.Visible;
            MappingPage.Visibility = Visibility.Collapsed;
            SettingsPage.Visibility = Visibility.Collapsed;
            SettingsIconButton.ToolTip = "设置";
        }

        private void SettingsNav_Click(object sender, RoutedEventArgs e)
        {
            StylesPage.Visibility = Visibility.Collapsed;
            MappingPage.Visibility = Visibility.Collapsed;
            SettingsPage.Visibility = Visibility.Visible;
            SettingsIconButton.ToolTip = "打印样式";
            AddressBox.Text = _settings.Address;
            PortBox.Text = _settings.Port.ToString();
        }

        private void SettingsToggle_Click(object sender, RoutedEventArgs e)
        {
            if (SettingsPage.Visibility == Visibility.Visible)
                StylesNav_Click(sender, e);
            else
                SettingsNav_Click(sender, e);
        }

        private void WindowMinimize_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void WindowMaximizeRestore_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }

        private void WindowClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left)
                return;
            if (e.ClickCount == 2)
            {
                WindowMaximizeRestore_Click(sender, e);
                return;
            }
            if (e.LeftButton == MouseButtonState.Pressed)
                DragMove();
        }

        private void Category_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            if (button != null)
                ShowCategory(button.Tag as string);
        }

        private void ShowCategory(string category)
        {
            if (string.IsNullOrWhiteSpace(category))
                return;

            _activeCategory = category;
            StyleCategoryButton(DocumentsCategoryButton, category == "单据类");
            StyleCategoryButton(LabelsCategoryButton, category == "标签类");
            StyleCategoryButton(ReportsCategoryButton, category == "报表类");

            List<PrintProjectConfig> projects = _settings.Projects
                .Where(project => string.Equals(project.Category, category, StringComparison.Ordinal))
                .ToList();
            ProjectList.ItemsSource = projects;
            ProjectList.SelectedItem = null;
            EmptyProjectsText.Visibility = projects.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private static void StyleCategoryButton(Button button, bool selected)
        {
            button.Background = Brushes.Transparent;
            button.Foreground = selected ? new SolidColorBrush(Color.FromRgb(22, 93, 255)) : new SolidColorBrush(Color.FromRgb(78, 89, 105));
            button.BorderBrush = selected ? new SolidColorBrush(Color.FromRgb(22, 93, 255)) : Brushes.Transparent;
        }

        private void UpdateMappingPanel()
        {
            if (_mappingProject == null)
            {
                HeaderFieldsList.ItemsSource = null;
                DetailFieldsList.ItemsSource = null;
                PayloadExampleBox.Text = string.Empty;
                return;
            }

            ProjectTitleText.Text = _mappingProject.Name;
            HeaderFieldsList.ItemsSource = null;
            HeaderFieldsList.ItemsSource = _mappingProject.HeaderFields;
            DetailFieldsList.ItemsSource = null;
            DetailFieldsList.ItemsSource = _mappingProject.DetailFields;
            HeaderEmptyText.Visibility = _mappingProject.HeaderFields.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            DetailEmptyText.Visibility = _mappingProject.DetailFields.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            StyleCombo.Items.Clear();
            UpdatePayloadPreview();
        }

        private void BackFromMapping_Click(object sender, RoutedEventArgs e)
        {
            PayloadPopup.IsOpen = false;
            MappingPage.Visibility = Visibility.Collapsed;
            StylesPage.Visibility = Visibility.Visible;
        }

        private void PayloadExample_Click(object sender, RoutedEventArgs e)
        {
            UpdatePayloadPreview();
        }

        private void CopyPayload_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Clipboard.SetText(PayloadExampleBox.Text ?? string.Empty);
                PayloadCopyButton.Content = "已复制";
                if (_copyFeedbackTimer == null)
                {
                    _copyFeedbackTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
                    _copyFeedbackTimer.Tick += (timerSender, timerArgs) =>
                    {
                        PayloadCopyButton.Content = "复制";
                        _copyFeedbackTimer.Stop();
                    };
                }
                else
                    _copyFeedbackTimer.Stop();
                _copyFeedbackTimer.Start();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "复制失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ProjectAction_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            var project = button == null ? null : button.DataContext as PrintProjectConfig;
            if (project == null)
                return;

            ProjectList.SelectedItem = project;
            if (string.Equals(button.Tag as string, "Map", StringComparison.Ordinal))
            {
                _mappingProject = project;
                UpdateMappingPanel();
                StylesPage.Visibility = Visibility.Collapsed;
                SettingsPage.Visibility = Visibility.Collapsed;
                MappingPage.Visibility = Visibility.Visible;
            }
            else if (string.Equals(button.Tag as string, "Design", StringComparison.Ordinal))
                DesignProject(project);
        }

        private void AddProject_Click(object sender, RoutedEventArgs e)
        {
            PrintProjectConfig project = ShowAddProjectDialog();
            if (project == null)
                return;

            bool duplicate = _settings.Projects.Any(existing =>
                string.Equals(existing.Category, project.Category, StringComparison.Ordinal) &&
                string.Equals(existing.Name, project.Name, StringComparison.OrdinalIgnoreCase));
            if (duplicate)
            {
                MessageBox.Show("当前分类中已有同名打印项目。", "项目名称重复", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            _settings.Projects.Add(project);
            SaveSettings();
            ShowCategory(project.Category);
            ProjectList.SelectedItem = project;
            StatusText.Text = "已新增打印项目：" + project.Name;
        }

        private void AddField_Click(object sender, RoutedEventArgs e)
        {
            PrintProjectConfig project = _mappingProject;
            var button = sender as Button;
            if (project == null || button == null)
                return;

            bool isHeader = string.Equals(button.Tag as string, "Header", StringComparison.Ordinal);
            PrintFieldDefinition field = ShowAddFieldDialog(isHeader ? "表头字段" : "表体字段");
            if (field == null)
                return;

            bool duplicate = project.HeaderFields.Concat(project.DetailFields)
                .Any(existing => string.Equals(existing.Key, field.Key, StringComparison.OrdinalIgnoreCase));
            if (duplicate)
            {
                MessageBox.Show("该接口字段标识已存在于当前项目。", "字段标识重复", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (isHeader)
                project.HeaderFields.Add(field);
            else
                project.DetailFields.Add(field);
            SaveSettings();
            UpdateMappingPanel();
            StatusText.Text = "已添加字段：" + field.Name;
        }

        private void RemoveField_Click(object sender, RoutedEventArgs e)
        {
            PrintProjectConfig project = _mappingProject;
            var button = sender as Button;
            var field = button == null ? null : button.Tag as PrintFieldDefinition;
            if (project == null || field == null)
                return;

            bool removed = project.HeaderFields.Remove(field) || project.DetailFields.Remove(field);
            if (removed)
            {
                SaveSettings();
                UpdateMappingPanel();
                StatusText.Text = "已移除字段：" + field.Name;
            }
        }

        private void ReadStyles_Click(object sender, RoutedEventArgs e)
        {
            PrintProjectConfig project = ActiveProject;
            if (project == null)
                return;

            RunAction(() =>
            {
                string raw = Engine.GetStyleNames(project.ReportName);
                StyleCombo.Items.Clear();
                int defaultId = 0;
                foreach (string entry in raw.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int separator = entry.IndexOf(':');
                    StyleCombo.Items.Add(separator >= 0
                        ? (object)new StyleItem { Id = entry.Substring(0, separator), Name = entry.Substring(separator + 1) }
                        : new StyleItem { Id = defaultId.ToString(), Name = entry });
                    defaultId++;
                }
                if (StyleCombo.Items.Count > 0)
                    StyleCombo.SelectedIndex = 0;
                StatusText.Text = StyleCombo.Items.Count == 0
                    ? "未读取到打印样式。"
                    : "读取到 " + StyleCombo.Items.Count + " 个打印样式。";
            });
        }

        private void Preview_Click(object sender, RoutedEventArgs e)
        {
            PrintProjectConfig project = ActiveProject;
            if (project == null)
                return;
            RunAction(() =>
            {
                ExternalPrintRequest request = CreateRequest(project);
                LoadPayloadAndTemplate(request);
                Engine.Invoke("Preview", string.Empty);
                StatusText.Text = "预览已返回。";
            });
        }

        private void Print_Click(object sender, RoutedEventArgs e)
        {
            PrintProjectConfig project = ActiveProject;
            if (project == null)
                return;
            MessageBoxResult answer = MessageBox.Show("请确认当前默认打印机和模板。", "确认打印", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes)
                return;
            RunAction(() =>
            {
                ExternalPrintRequest request = CreateRequest(project);
                LoadPayloadAndTemplate(request);
                Engine.Invoke("SetCurStyleIndex", request.PrintStyleId);
                Engine.Invoke("Print", string.Empty);
                StatusText.Text = "打印流程已返回。";
            });
        }

        private void DesignProject(PrintProjectConfig project)
        {
            RunAction(() =>
            {
                ExternalPrintRequest request = CreateRequest(project);
                LoadPayloadAndTemplate(request);
                Engine.Invoke("Design", string.Empty);
                StatusText.Text = "设计器已返回。";
            });
        }

        private void ApplyEndpoint_Click(object sender, RoutedEventArgs e)
        {
            string address = AddressBox.Text.Trim();
            int port;
            if (!IsValidAddress(address))
            {
                MessageBox.Show("监听地址请输入 localhost 或 IPv4 地址。", "地址无效", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (!int.TryParse(PortBox.Text.Trim(), out port) || port < 1 || port > 65535)
            {
                MessageBox.Show("端口必须是 1 到 65535 之间的整数。", "端口无效", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            bool wasRunning = _api.IsRunning;
            try
            {
                if (wasRunning)
                    _api.Stop();
                _settings.Address = address;
                _settings.Port = port;
                SaveSettings();
                if (wasRunning)
                    StartService();
                else
                    UpdateServiceUi();
                StatusText.Text = "服务地址设置已保存：" + EndpointBase;
            }
            catch (Exception ex)
            {
                UpdateServiceUi();
                StatusText.Text = "应用服务地址失败：" + ex.Message;
                MessageBox.Show(ex.Message, "服务启动失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ServiceToggle_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_api.IsRunning)
                {
                    _api.Stop();
                    UpdateServiceUi();
                    StatusText.Text = "打印服务已关闭。";
                }
                else
                {
                    StartService();
                    StatusText.Text = "打印服务已启动：" + EndpointBase + "api/health";
                }
            }
            catch (Exception ex)
            {
                StatusText.Text = "打印服务操作失败：" + ex.Message;
                MessageBox.Show(ex.Message, "打印服务", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void StartupCheckBox_Click(object sender, RoutedEventArgs e)
        {
            if (_initializingSettings)
                return;

            bool enabled = StartupCheckBox.IsChecked == true;
            try
            {
                StartupManager.SetEnabled(enabled);
                _settings.StartWithWindows = enabled;
                SaveSettings();
                StatusText.Text = enabled ? "已设置随 Windows 登录启动。" : "已取消 Windows 登录启动。";
            }
            catch (Exception ex)
            {
                _initializingSettings = true;
                StartupCheckBox.IsChecked = StartupManager.IsEnabled();
                _initializingSettings = false;
                StatusText.Text = "启动设置失败：" + ex.Message;
                MessageBox.Show(ex.Message, "Windows 启动设置", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void StartService()
        {
            _api.Start(_settings.Address, _settings.Port);
            UpdateServiceUi();
        }

        private void UpdateServiceUi()
        {
            bool running = _api != null && _api.IsRunning;
            string state = running ? "服务运行中" : "服务已关闭";
            ServiceStatusText.Text = state;
            ServiceToggleButton.Content = running ? "关闭打印服务" : "开启打印服务";
            ServiceStatusDot.Fill = running ? new SolidColorBrush(Color.FromRgb(26, 174, 57)) : new SolidColorBrush(Color.FromRgb(163, 158, 152));
            EndpointSummaryText.Text = EndpointBase + "api/";
        }

        private void LoadPayloadAndTemplate(ExternalPrintRequest request)
        {
            string payload = PrintPayloadBuilder.Build(request);
            PayloadExampleBox.Text = payload;
            Engine.Invoke("LoadDataFromJson", payload);
            Engine.Invoke("SetTemplateName", request.ReportName);
        }

        private ExternalPrintRequest CreateRequest(PrintProjectConfig project)
        {
            var request = new ExternalPrintRequest
            {
                BillType = project.BillType,
                ReportName = project.ReportName,
                PrintStyleId = GetSelectedStyleId(),
                Header = new Dictionary<string, string>(),
                HeaderLabels = ToLabelMap(project.HeaderFields),
                Details = new List<Dictionary<string, string>>(),
                DetailLabels = ToLabelMap(project.DetailFields)
            };

            foreach (PrintFieldDefinition field in project.HeaderFields)
                request.Header[field.Key] = DefaultSampleValue(field.Key);

            if (project.DetailFields.Count > 0)
            {
                var detail = new Dictionary<string, string>();
                foreach (PrintFieldDefinition field in project.DetailFields)
                    detail[field.Key] = DefaultSampleValue(field.Key);
                request.Details.Add(detail);
            }
            return request;
        }

        private string GetSelectedStyleId()
        {
            var selected = StyleCombo.SelectedItem as StyleItem;
            return selected == null ? "0" : selected.Id;
        }

        private void ExecuteApiRequest(ExternalPrintRequest request, bool printDirectly)
        {
            LoadPayloadAndTemplate(request);
            if (!string.IsNullOrWhiteSpace(request.PrintStyleId))
                Engine.Invoke("SetCurStyleIndex", request.PrintStyleId);
            Engine.Invoke(printDirectly ? "PrintWithoutDialog" : "Preview", string.Empty);
            StatusText.Text = printDirectly ? "已通过本机 API 提交打印。" : "已通过本机 API 打开预览。";
        }

        private NativePrintEngine Engine
        {
            get
            {
                if (_engine == null)
                {
                    string runtimeDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "runtime");
                    _engine = new NativePrintEngine(runtimeDirectory);
                }
                return _engine;
            }
        }

        private PrintProjectConfig CurrentProject { get { return ProjectList.SelectedItem as PrintProjectConfig; } }

        private PrintProjectConfig ActiveProject { get { return _mappingProject ?? CurrentProject; } }

        private string EndpointBase { get { return "http://" + _settings.Address + ":" + _settings.Port + "/"; } }

        private void RunAction(Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Exception detail = ex is System.Reflection.TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;
                StatusText.Text = "调用失败：" + detail.Message;
                MessageBox.Show(detail.ToString(), "打印组件调用失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void UpdatePayloadPreview()
        {
            PrintProjectConfig project = ActiveProject;
            if (PayloadExampleBox != null)
                PayloadExampleBox.Text = project == null ? string.Empty : PrintPayloadBuilder.Build(CreateRequest(project));
        }

        private void SaveSettings()
        {
            try
            {
                AssistantSettingsStore.Save(_settings);
            }
            catch (Exception ex)
            {
                MessageBox.Show("保存设置失败：" + ex.Message, "设置保存", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private PrintProjectConfig ShowAddProjectDialog()
        {
            var dialog = CreateDialogWindow("新增打印项目", 430, 420);
            var content = new StackPanel { Margin = new Thickness(24) };
            var nameBox = new TextBox { Padding = new Thickness(8, 6, 8, 6) };
            var billTypeBox = new TextBox { Padding = new Thickness(8, 6, 8, 6), Text = "CustomBill" };
            var reportNameBox = new TextBox { Padding = new Thickness(8, 6, 8, 6) };
            var categoryBox = new ComboBox { Padding = new Thickness(7, 5, 7, 5), ItemsSource = new[] { "单据类", "标签类", "报表类" }, SelectedItem = _activeCategory };
            AddDialogInput(content, "打印项目名称", nameBox);
            AddDialogInput(content, "所属分类", categoryBox);
            AddDialogInput(content, "单据类型标识", billTypeBox);
            AddDialogInput(content, "模板名称", reportNameBox);

            PrintProjectConfig result = null;
            AddDialogButtons(content, dialog, () =>
            {
                if (string.IsNullOrWhiteSpace(nameBox.Text) || string.IsNullOrWhiteSpace(billTypeBox.Text) || string.IsNullOrWhiteSpace(reportNameBox.Text))
                {
                    MessageBox.Show("请填写项目名称、单据类型标识和模板名称。", "信息不完整", MessageBoxButton.OK, MessageBoxImage.Information);
                    return false;
                }
                result = new PrintProjectConfig
                {
                    Id = Guid.NewGuid().ToString("N"),
                    Name = nameBox.Text.Trim(),
                    Category = categoryBox.SelectedItem as string,
                    BillType = billTypeBox.Text.Trim(),
                    ReportName = reportNameBox.Text.Trim(),
                    HeaderFields = new List<PrintFieldDefinition>(),
                    DetailFields = new List<PrintFieldDefinition>()
                };
                return true;
            });
            dialog.Content = content;
            return dialog.ShowDialog() == true ? result : null;
        }

        private PrintFieldDefinition ShowAddFieldDialog(string fieldGroup)
        {
            var dialog = CreateDialogWindow("添加" + fieldGroup, 400, 275);
            var content = new StackPanel { Margin = new Thickness(24) };
            var nameBox = new TextBox { Padding = new Thickness(8, 6, 8, 6) };
            var keyBox = new TextBox { Padding = new Thickness(8, 6, 8, 6) };
            AddDialogInput(content, "显示名称", nameBox);
            AddDialogInput(content, "接口字段标识", keyBox);

            PrintFieldDefinition result = null;
            AddDialogButtons(content, dialog, () =>
            {
                if (string.IsNullOrWhiteSpace(nameBox.Text) || string.IsNullOrWhiteSpace(keyBox.Text) || keyBox.Text.Any(char.IsWhiteSpace))
                {
                    MessageBox.Show("请填写名称和字段标识；字段标识不能包含空格。", "信息不完整", MessageBoxButton.OK, MessageBoxImage.Information);
                    return false;
                }
                result = new PrintFieldDefinition { Name = nameBox.Text.Trim(), Key = keyBox.Text.Trim() };
                return true;
            });
            dialog.Content = content;
            return dialog.ShowDialog() == true ? result : null;
        }

        private Window CreateDialogWindow(string title, double width, double height)
        {
            return new Window
            {
                Owner = this,
                Title = title,
                Width = width,
                Height = height,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Background = Brushes.White,
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                FontSize = 14
            };
        }

        private static void AddDialogInput(Panel panel, string label, Control input)
        {
            var group = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            group.Children.Add(new TextBlock { Text = label, Foreground = new SolidColorBrush(Color.FromRgb(78, 89, 105)), Margin = new Thickness(0, 0, 0, 6), FontSize = 14 });
            if (input is TextBox)
            {
                var textBox = (TextBox)input;
                textBox.Height = 32;
                textBox.Padding = new Thickness(8, 4, 8, 4);
                textBox.BorderBrush = new SolidColorBrush(Color.FromRgb(201, 205, 212));
                textBox.BorderThickness = new Thickness(1);
            }
            else if (input is ComboBox)
            {
                var comboBox = (ComboBox)input;
                comboBox.Height = 32;
                comboBox.Padding = new Thickness(8, 4, 8, 4);
            }
            group.Children.Add(input);
            panel.Children.Add(group);
        }

        private static void AddDialogButtons(Panel panel, Window dialog, Func<bool> validate)
        {
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
            var cancel = new Button { Content = "取消", Height = 32, MinWidth = 72, Padding = new Thickness(12, 0, 12, 0), Margin = new Thickness(0, 0, 8, 0), Background = Brushes.White, Foreground = new SolidColorBrush(Color.FromRgb(29, 33, 41)), BorderBrush = new SolidColorBrush(Color.FromRgb(201, 205, 212)), BorderThickness = new Thickness(1), FontSize = 14 };
            cancel.Click += (sender, args) => dialog.DialogResult = false;
            var save = new Button { Content = "添加", Height = 32, MinWidth = 72, Padding = new Thickness(12, 0, 12, 0), Background = new SolidColorBrush(Color.FromRgb(22, 93, 255)), Foreground = Brushes.White, BorderBrush = new SolidColorBrush(Color.FromRgb(22, 93, 255)), BorderThickness = new Thickness(1), FontSize = 14 };
            save.Click += (sender, args) =>
            {
                if (validate())
                    dialog.DialogResult = true;
            };
            buttons.Children.Add(cancel);
            buttons.Children.Add(save);
            panel.Children.Add(buttons);
        }

        private static Dictionary<string, string> ToLabelMap(IEnumerable<PrintFieldDefinition> fields)
        {
            var result = new Dictionary<string, string>();
            foreach (PrintFieldDefinition field in fields)
                result[field.Key] = field.Name;
            return result;
        }

        private static string DefaultSampleValue(string key)
        {
            switch (key)
            {
                case "CustomerCode": return "C0001";
                case "CustomerName": return "示例客户";
                case "BillCode": return "LS-2026-0001";
                case "WarehouseCode": return "CK001";
                case "WarehouseName": return "默认仓库";
                case "ProductCode": return "SP001";
                case "ProductName": return "示例商品";
                case "Quantity": return "2";
                case "UnitPrice": return "18.00";
                case "Amount": return "36.00";
                case "DiscountedUnitPrice": return "16.00";
                case "DiscountedAmount": return "32.00";
                case "Unit": return "件";
                default: return string.Empty;
            }
        }

        private static bool IsValidAddress(string address)
        {
            if (string.Equals(address, "localhost", StringComparison.OrdinalIgnoreCase))
                return true;
            IPAddress parsed;
            return IPAddress.TryParse(address, out parsed) && parsed.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork;
        }

        private void MainWindow_Closed(object sender, EventArgs e)
        {
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
            if (_trayIconAsset != null)
                _trayIconAsset.Dispose();
            if (_api != null)
                _api.Dispose();
            if (_engine != null)
                _engine.Dispose();
        }

        private sealed class StyleItem
        {
            public string Id { get; set; }
            public string Name { get; set; }
        }
    }
}
