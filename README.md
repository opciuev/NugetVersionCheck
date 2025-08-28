# NuGet Version Check

一个用于检查 C# 项目中 NuGet 包版本的 WPF 应用程序。

## 功能特性

- 🔍 **自动扫描项目**: 扫描指定目录下的所有 `.csproj` 文件
- 📦 **版本检查**: 检查每个 NuGet 包的当前版本和最新版本
- 🔄 **批量更新**: 支持选择性批量更新过期的包
- 💾 **备份功能**: 更新前自动创建项目文件备份
- 📊 **报告导出**: 支持导出 HTML 和 JSON 格式的检查报告
- 🎨 **现代界面**: 美观的 WPF 界面，支持深色主题

## 系统要求

- .NET 8.0 或更高版本
- Windows 操作系统
- 网络连接（用于访问 NuGet API）

## 安装和使用

### 从源码构建

1. 克隆仓库:
   ```bash
   git clone https://github.com/opciuev/NugetVersionCheck.git
   cd NugetVersionCheck
   ```

2. 构建项目:
   ```bash
   dotnet build
   ```

3. 运行应用程序:
   ```bash
   dotnet run
   ```

### 使用说明

1. **选择项目目录**: 点击"Browse..."按钮选择包含 C# 项目的根目录
2. **扫描包**: 点击"Check Packages"开始扫描项目中的 NuGet 包
3. **查看结果**: 应用程序会显示所有找到的包及其版本状态
4. **更新包**: 选择需要更新的包，点击"Update Selected"进行批量更新
5. **导出报告**: 点击"Export Report"导出检查结果

## 项目结构

```
NugetVersionCheck/
├── Models/                 # 数据模型
│   └── PackageInfo.cs     # 包信息模型
├── Services/              # 业务逻辑服务
│   ├── NugetApiService.cs # NuGet API 服务
│   ├── PackageChecker.cs  # 包检查服务
│   ├── PackageUpdater.cs  # 包更新服务
│   ├── ProjectParser.cs   # 项目文件解析
│   └── ReportGenerator.cs # 报告生成器
├── MainWindow.xaml        # 主窗口界面
├── MainWindow.xaml.cs     # 主窗口逻辑
└── App.xaml              # 应用程序入口
```

## 功能详解

### 版本状态说明

- **Up to date**: 当前版本是最新稳定版本
- **Outdated**: 有更新的稳定版本可用
- **Prerelease → Stable**: 当前使用预发布版本，有稳定版本可用
- **Prerelease**: 当前使用预发布版本
- **Error**: 无法获取包信息

### 备份功能

应用程序在更新包之前会自动创建项目文件的备份，备份文件命名格式为：
```
原文件名.backup_yyyyMMdd_HHmmss
```

### 报告格式

支持两种报告格式：
- **HTML**: 包含样式的网页报告，便于查看和分享
- **JSON**: 结构化数据，便于程序处理

## 依赖包

- [Newtonsoft.Json](https://www.nuget.org/packages/Newtonsoft.Json/) - JSON 序列化
- [Microsoft.Extensions.Http](https://www.nuget.org/packages/Microsoft.Extensions.Http/) - HTTP 客户端
- [System.Text.Json](https://www.nuget.org/packages/System.Text.Json/) - JSON 处理

## 贡献

欢迎提交 Issue 和 Pull Request！

## 许可证

本项目采用 MIT 许可证。详见 [LICENSE](LICENSE) 文件。

## 更新日志

### v1.0.0
- 初始版本发布
- 基本的包版本检查功能
- 批量更新功能
- 备份和报告导出功能

## 联系方式

如有问题或建议，请通过 GitHub Issues 联系。
