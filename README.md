# 新打印助手

独立目录中的 x86 WPF 打印助手原型，复用现有打印组件的样式读取、打印设计器、预览和打印入口。页面按 Arco Design Vue 的 List、Tabs、Button、Input 和 Card 组件规范整理；WPF 原生控件按 Arco 的标准尺寸和色彩呈现。

## 打印样式

- 分类：单据类、标签类、报表类。
- 分类使用线型标签，分类下直接列出打印项目；每个项目有「字段映射」和「打印设计」操作。
- 字段映射从项目行进入二级页面，项目列表不展开字段内容；映射页只显示字段列表，移除样式读取、预览和打印操作。
- 映射页右上角「接口数据实例」按钮弹出当前项目的 JSON 示例。
- JSON 示例使用代码窗口显示，并可一键复制。
- 右上角可新增打印项目，设置项目名称、分类、单据类型标识和模板名称。
- 字段映射中可新增或删除表头、表体字段；每项由显示名称和接口字段标识组成。
- 项目和字段配置保存在 `%LOCALAPPDATA%\NewPrintAssistant\settings.json`。
- 窗口默认尺寸为 648×592；高度较上一版增加三分之一。窗口标题栏只保留产品名和图标操作，设置齿轮位于最小化按钮左侧。
- 滚动条使用 6px 轨道和 Arco 中性色滑块，悬停时加深。
- 黑白打印图标位于 `Assets`，用于应用窗口、可执行文件和系统托盘。
- 接口数据示例按当前项目字段实时生成。
- 零售单预设表头：客户编号 `CustomerCode`、客户名称 `CustomerName`、单据编号 `BillCode`、仓库编号 `WarehouseCode`、仓库名称 `WarehouseName`。
- 零售单预设表体：商品编号 `ProductCode`、商品名称 `ProductName`、数量 `Quantity`、单价 `UnitPrice`、金额 `Amount`、折后单价 `DiscountedUnitPrice`、折后金额 `DiscountedAmount`、单位 `Unit`。

## 系统托盘

- 程序运行时显示系统托盘图标。
- 最小化或点击窗口关闭按钮时，主窗口隐藏到托盘，打印服务继续运行。
- 双击托盘图标或选择「打开打印助手」可还原窗口；通过托盘菜单「退出」结束程序。

## 本机接口

默认接口根地址为 `http://127.0.0.1:17890/api/`：

- `GET /health`：检查服务状态。
- `GET /styles?reportName=零售单`：读取样式名称。
- `POST /preview`：加载请求数据并打开预览。
- `POST /print`：加载请求数据并调用无对话框打印。

表头和表体字段键会映射到打印组件的 `masterFields`、`detailFields` 和 `detailData.itemList`。外部项目应使用设置页中配置的相同字段标识传入值。

## 运行

- Release 构建输出：`bin\PrintAssistant\NewPrintAssistant.exe`。
- 项目目标为 .NET Framework 4.8、x86。
- Newtonsoft.Json 由 NuGet 还原。
- 打印设计和打印功能依赖本机授权提供的运行时文件，放在 `runtime` 子目录；该目录内容和本机 `CONFIG.CFG` 不提交到公开仓库，详见 `runtime/README.md`。
- 随 Windows 登录启动的选项写入当前用户 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`；默认不勾选。

## 验证范围

- 本机缺少 .NET Framework 4.8 目标引用程序集，编译时使用 4.5.2 引用程序集兼容构建；项目目标仍为 .NET Framework 4.8。
- 本机打印组件运行时和配置不属于公开仓库内容。
- 实际打印机输出未在本轮执行。
