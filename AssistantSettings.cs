using Microsoft.Win32;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace NewPrintAssistant
{
    internal sealed class AssistantSettings
    {
        public AssistantSettings()
        {
            Address = "127.0.0.1";
            Port = 17890;
            Projects = new List<PrintProjectConfig>();
        }

        public string Address { get; set; }
        public int Port { get; set; }
        public bool StartWithWindows { get; set; }
        public List<PrintProjectConfig> Projects { get; set; }
    }

    internal sealed class PrintProjectConfig
    {
        public PrintProjectConfig()
        {
            Id = Guid.NewGuid().ToString("N");
            HeaderFields = new List<PrintFieldDefinition>();
            DetailFields = new List<PrintFieldDefinition>();
        }

        public string Id { get; set; }
        public string Category { get; set; }
        public string Name { get; set; }
        public string BillType { get; set; }
        public string ReportName { get; set; }
        public List<PrintFieldDefinition> HeaderFields { get; set; }
        public List<PrintFieldDefinition> DetailFields { get; set; }
        public override string ToString() { return Name ?? string.Empty; }
    }

    internal sealed class PrintFieldDefinition
    {
        public string Name { get; set; }
        public string Key { get; set; }
    }

    internal static class AssistantSettingsStore
    {
        private static readonly string SettingsPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NewPrintAssistant",
            "settings.json");

        public static AssistantSettings Load()
        {
            try
            {
                if (File.Exists(SettingsPath))
                {
                    AssistantSettings settings = JsonConvert.DeserializeObject<AssistantSettings>(File.ReadAllText(SettingsPath));
                    if (settings != null && !string.IsNullOrWhiteSpace(settings.Address) && settings.Port >= 1 && settings.Port <= 65535)
                    {
                        if (settings.Projects == null || settings.Projects.Count == 0)
                            settings.Projects = CreateDefaultProjects();
                        NormalizeProjects(settings.Projects);
                        return settings;
                    }
                }
            }
            catch
            {
                // A malformed settings file falls back to safe local defaults.
            }
            var defaults = new AssistantSettings();
            defaults.Projects = CreateDefaultProjects();
            return defaults;
        }

        public static void Save(AssistantSettings settings)
        {
            string directory = Path.GetDirectoryName(SettingsPath);
            Directory.CreateDirectory(directory);
            string temporaryPath = SettingsPath + ".tmp";
            File.WriteAllText(temporaryPath, JsonConvert.SerializeObject(settings, Formatting.Indented));
            if (File.Exists(SettingsPath))
                File.Replace(temporaryPath, SettingsPath, null);
            else
                File.Move(temporaryPath, SettingsPath);
        }

        public static List<PrintProjectConfig> CreateDefaultProjects()
        {
            return new List<PrintProjectConfig>
            {
                new PrintProjectConfig
                {
                    Id = "retail-bill",
                    Category = "单据类",
                    Name = "零售单",
                    BillType = "RetailBill",
                    ReportName = "零售单",
                    HeaderFields = new List<PrintFieldDefinition>
                    {
                        new PrintFieldDefinition { Name = "客户编号", Key = "CustomerCode" },
                        new PrintFieldDefinition { Name = "客户名称", Key = "CustomerName" },
                        new PrintFieldDefinition { Name = "单据编号", Key = "BillCode" },
                        new PrintFieldDefinition { Name = "仓库编号", Key = "WarehouseCode" },
                        new PrintFieldDefinition { Name = "仓库名称", Key = "WarehouseName" }
                    },
                    DetailFields = new List<PrintFieldDefinition>
                    {
                        new PrintFieldDefinition { Name = "商品编号", Key = "ProductCode" },
                        new PrintFieldDefinition { Name = "商品名称", Key = "ProductName" },
                        new PrintFieldDefinition { Name = "数量", Key = "Quantity" },
                        new PrintFieldDefinition { Name = "单价", Key = "UnitPrice" },
                        new PrintFieldDefinition { Name = "金额", Key = "Amount" },
                        new PrintFieldDefinition { Name = "折后单价", Key = "DiscountedUnitPrice" },
                        new PrintFieldDefinition { Name = "折后金额", Key = "DiscountedAmount" },
                        new PrintFieldDefinition { Name = "单位", Key = "Unit" }
                    }
                },
                new PrintProjectConfig
                {
                    Id = "product-label",
                    Category = "标签类",
                    Name = "商品标签",
                    BillType = "ProductLabel",
                    ReportName = "商品标签"
                },
                new PrintProjectConfig
                {
                    Id = "sales-report",
                    Category = "报表类",
                    Name = "销售报表",
                    BillType = "SalesReport",
                    ReportName = "销售报表"
                }
            };
        }

        private static void NormalizeProjects(List<PrintProjectConfig> projects)
        {
            var normalized = new List<PrintProjectConfig>();
            var indexesById = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (PrintProjectConfig project in projects)
            {
                if (project == null)
                    continue;
                if (string.IsNullOrWhiteSpace(project.Id))
                    project.Id = Guid.NewGuid().ToString("N");
                if (project.HeaderFields == null)
                    project.HeaderFields = new List<PrintFieldDefinition>();
                if (project.DetailFields == null)
                    project.DetailFields = new List<PrintFieldDefinition>();

                int existingIndex;
                if (indexesById.TryGetValue(project.Id, out existingIndex))
                    normalized[existingIndex] = project;
                else
                {
                    indexesById[project.Id] = normalized.Count;
                    normalized.Add(project);
                }
            }

            projects.Clear();
            projects.AddRange(normalized);
        }
    }

    internal static class StartupManager
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "NewPrintAssistant";

        public static bool IsEnabled()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                return key != null && key.GetValue(ValueName) != null;
        }

        public static void SetEnabled(bool enabled)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKeyPath))
            {
                if (key == null)
                    throw new InvalidOperationException("无法打开当前用户的 Windows 启动项。");
                if (enabled)
                {
                    string exePath = Process.GetCurrentProcess().MainModule.FileName;
                    key.SetValue(ValueName, "\"" + exePath + "\"", RegistryValueKind.String);
                }
                else
                {
                    key.DeleteValue(ValueName, false);
                }
            }
        }
    }
}
