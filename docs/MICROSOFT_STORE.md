# Microsoft Store 构建与送审

在 **Actions → 构建并送审 Microsoft Store → Run workflow** 中选择 `main`。默认只构建并检查真实商店包，不登录 Partner Center。勾选 `submit` 才会提交认证。推送、标签、GitHub Release 和 PR 都不会自动送审。

## 一次性配置

1. 启用仓库 Actions，在 **Settings → Environments** 创建 `microsoft-store`，将部署分支限制为 `main`。可在此设置送审审批人。环境审批也会应用于手动构建。
2. 将现有 SATLI x64 商店包的 `AppxManifest.xml` 全文存入该环境的 **Secret** `SATLI_STORE_MANIFEST`。可从打包目录复制或用 Windows SDK 的 MakeAppx 解包获取。请使用自包含版本的清单，保留包名、Publisher、应用 ID、权限及图标路径。独立版的 `app.manifest` 不能用于商店。
3. 按[微软提交 API 指南](https://learn.microsoft.com/en-us/windows/uwp/monetize/create-and-manage-submissions-using-windows-store-services)关联 Microsoft Entra 租户并授权专用应用。将租户 ID、应用客户端 ID 和密钥值分别存入环境 Secrets `AZURE_AD_TENANT_ID`、`AZURE_AD_APPLICATION_CLIENT_ID`、`AZURE_AD_APPLICATION_SECRET`。只构建时无需这三项。

## 正式送审

- 先完成同一发行提交的独立安装包和商店包构建。独立版依赖系统运行库，商店包自带 .NET 和 Windows App SDK。公开版本使用三段数字，例如 `4.0.1` 对应商店包版本 `4.0.1.0`。
- 确认所选提交与正式版标签指向同一提交，GitHub Release 仅附带对应的 `SATLI-Setup-vX.Y.Z.exe`。工作流不发布 GitHub Release，也不公开上传 MSIX 或校验文件。若 main 已有后续提交，请使用原发行包在 Partner Center 手动处理，或等待下一次正式发行。
- 先按默认选项验证打包。确认要送审后，重新运行并勾选 `submit`。该次运行重新构建并校验包，核对产品 `9PB7V9S03K80`、包身份、发布者和线上版本。仅支持更新已有的单个 x64 包，新版本必须高于线上版本。遇到待处理提交、无法保留的定价或不符合要求的包会停止。
- 工作流只更新本次新建的提交。若失败、中断或超时，先到 Partner Center 核对状态。已有草稿不会被自动删除，需由维护者决定保留或处理。流程成功表示提交已进入商店处理流程，认证及上架结果以 Partner Center 为准。

## 验证范围

PR 检查使用独立的测试身份，不访问商店。它会运行离线提交测试，从源码构建 WinUI x64 MSIX，并检查资源索引、多尺寸图标、运行库、版本和许可文件。真实商店包和测试包都只留在当次运行器上。
