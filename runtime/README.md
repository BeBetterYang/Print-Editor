# 本地打印运行时

此目录需由使用者从有授权的打印组件安装目录复制运行时文件后使用。运行时文件和本机 `CONFIG.CFG` 不提交到公开仓库。

应用编译时通过 NuGet 还原 Newtonsoft.Json；打印设计和打印功能仍依赖本机提供的 `CPrint.dll`、`BillPrint.dll`、`bprint.ocx`、`midas.dll`、`sqlite3.dll` 及其配套文件。
