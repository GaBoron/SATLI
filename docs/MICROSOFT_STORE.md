# Microsoft Store 一键送审

**Actions → 构建并送审 Microsoft Store → Run workflow**，选 `main` 后执行一次。默认从源码构建 x64 MSIX，再提交给微软认证。版本直接取 GUI 项目的 `<Version>`，例如 `4.0.1` 打成 `4.0.1.0`。无需自己打包或上传；普通提交、标签、GitHub Release 和 PR 不会送审。实际过审、上架时间以商店为准。

## 一次性配置

1. 在 GitHub 仓库 **Settings → Environments** 创建 `microsoft-store`，将部署分支限制为 `main`。
2. 在这个环境添加变量 `SATLI_STORE_MANIFEST`，值为现有商店 x64 包的 **AppxManifest.xml** 全文。从原打包目录复制，或用 Windows SDK 的 `MakeAppx unpack` 从旧的 `.msix` 解包取出。如果手上是 `.msixupload`，先解开外层 ZIP 取内部 x64 MSIX。不要用独立版的 `app.manifest`。工作流保留原有包名、Publisher、应用 ID、权限和依赖，只替换版本，并用仓库图标生成常用商店包磁贴图片。若原清单引用未随源码提供的额外文件，需补齐后再发布。
3. 在 Partner Center 关联 Microsoft Entra 租户并添加专用应用，按 [微软发布指南](https://learn.microsoft.com/en-us/windows/apps/publish/msstore-dev-cli/github-actions) 授权。给 `microsoft-store` 添加环境 Secrets：`AZURE_AD_TENANT_ID`、`AZURE_AD_APPLICATION_CLIENT_ID`、`AZURE_AD_APPLICATION_SECRET`、`SELLER_ID`。不要把凭据写入文件、聊天或提交。

首次可取消勾选 `submit`，只构建真实商店包，不登录、不送审。正式执行前确认版本高于商店当前版本，而且没有需要保留的店铺草稿。商店包仅留在当次 runner，不作为公开制品上传。PR 的 Windows 检查使用独立测试包身份，不接触商店凭据或服务。独立安装版发行不受影响。
