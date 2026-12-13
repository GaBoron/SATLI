# Microsoft Store 手动发布

SATLI 的商店产品 ID 为 `9PB7V9S03K80`。此工作流只提交已有的 Store MSIX，不构建独立版 EXE，也不改商店文案或价格。仓库有意排除了本地 `store/` 及打包脚本，继续用原来的本地商店打包流程即可，无需把私有打包配置或包放进公开仓库。

## 一次性配置

1. 在 Partner Center 关联 Microsoft Entra 租户，在 Entra 注册专用应用，再在 Partner Center 的用户管理中添加该应用，并按微软的 [Actions 发布指南](https://learn.microsoft.com/en-us/windows/apps/publish/msstore-dev-cli/github-actions) 授予 Manager 角色。
2. 在仓库 **Settings → Environments** 创建 `microsoft-store`，建议将部署分支限制为 `main`。加入以下环境 secrets：`AZURE_AD_TENANT_ID`、`AZURE_AD_APPLICATION_CLIENT_ID`、`AZURE_AD_APPLICATION_SECRET`、`SELLER_ID`。不要把值贴到聊天、Issue 或提交中。

## 每次发布

1. 在本地生成实际要送审的 `.msixupload` 或 `.msix`，取 SHA-256：`Get-FileHash -Algorithm SHA256 .\SATLI.msixupload`。
2. 将包放在私有存储，在 `microsoft-store` 环境的 `STORE_PACKAGE_URL` secret 中填入短期、只读 HTTPS 下载链接。可使用私有对象存储的预签名链接。链接必须从 GitHub runner 可达，无需额外登录，跑完可撤销。
3. 在 **Actions → Microsoft Store update → Run workflow** 选择 `main`，填 SHA-256、选正确的包类型，先保持 `submit` 不勾选。该次运行只验证文件哈希和容器，不登录、不联系 Microsoft Store。
4. 准备送审时，确认没有需要保留的店铺草稿，再用同样的参数跑一次并勾选 `submit`。这会向微软提交认证，动作成功不代表已经上架。最终状态以合作伙伴中心为准。

普通推送、新标签、GitHub Release 和 PR 均不会触发这个工作流。独立安装版发行流程不变。
