# 新打印助手

## 功能

- 按单据类、标签类、报表类管理打印项目，可新增自定义项目。
- 为项目维护表头和表体字段映射；零售单含客户、单据、仓库和商品明细预设字段。
- 调用本机打印组件进行打印设计、预览和打印。
- 显示当前项目的接口 JSON 示例，并支持复制。
- 设置本机服务地址和端口、启停服务及登录启动；窗口可收纳到系统托盘。

## 接口

默认地址：`http://127.0.0.1:17890/api/`

| 方法 | 路径 | 用途 |
| --- | --- | --- |
| GET | `/health` | 查询服务状态 |
| GET | `/styles?reportName=零售单` | 查询打印样式 |
| POST | `/preview` | 打开打印预览 |
| POST | `/print` | 直接打印 |

`/preview` 和 `/print` 使用相同 JSON 请求：

```json
{
  "BillType": "RetailBill",
  "ReportName": "零售单",
  "PrintStyleId": "0",
  "Header": {
    "CustomerCode": "C001",
    "CustomerName": "示例客户"
  },
  "HeaderLabels": {
    "CustomerCode": "客户编号",
    "CustomerName": "客户名称"
  },
  "Details": [
    {
      "ProductCode": "P001",
      "ProductName": "示例商品",
      "Quantity": "1"
    }
  ],
  "DetailLabels": {
    "ProductCode": "商品编号",
    "ProductName": "商品名称",
    "Quantity": "数量"
  }
}
```

请求须使用 `Content-Type: application/json`；成功受理返回 HTTP 202。

## 运行方式

1. 使用 x86 和 .NET Framework 4.8 构建环境，并准备本机授权的打印组件运行文件及 `CONFIG.CFG`，放入 `runtime` 目录。
2. 还原依赖并编译：

```powershell
MSBuild.exe .\NewPrintAssistant.csproj /t:Restore /p:Configuration=Release /p:Platform=x86
MSBuild.exe .\NewPrintAssistant.csproj /t:Build /p:Configuration=Release /p:Platform=x86
```

3. 运行 `bin\PrintAssistant\NewPrintAssistant.exe`。
