# PortTrip 云端经营平台

网页端提供简体中文和英语界面、游戏入口、损益台账、排行榜、市场统计与桌面版下载。服务端根据种子和决策重新计算损益，使用幂等键防止重试造成重复记录。

## 本机准备

使用 Node.js 26、npm、Python 3.12 和 Wrangler 4。先在项目根目录按[游戏说明](../README.md)用 Unity 2022.3.62f2 构建，再运行 `python Tools/Cloud/package_games.py`。仅验证接口时可以暂不构建游戏。

在项目根目录打开 PowerShell，安装依赖并初始化本地数据库。

```powershell
Set-Location cloud/worker
npm.cmd install --no-package-lock
npx.cmd tsc --noEmit
node ../../Tools/Cloud/run_unit_tests.cjs
npx.cmd wrangler d1 execute porttrip-cloud-erp-db --local --file=../schema.sql
npx.cmd wrangler dev --local --ip 127.0.0.1 --port 8787
```

保持该窗口运行，在项目根目录另开窗口执行以下命令。测试会提交本地模拟订单，禁止指向线上服务。未准备下载分块时，下载接口返回 404。

```powershell
python Tools/Cloud/test_api.py http://127.0.0.1:8787
```

按 Ctrl+C 结束本地服务。`sample/porttrip-cloud-sample.sqlite` 是独立示例库。运行 `python Tools/Cloud/generate_sample_sqlite.py` 会重新生成该示例库，请勿用它覆盖正式数据。

## 准备静态资源

以下命令从项目根目录运行。网页构建保留完整的 WebAssembly 文件，部署目录中的文件按十六兆字节分块，接口按顺序传输。桌面版分块清单记录压缩包的长度与摘要。

```powershell
python Tools/Cloud/stage_webgl.py
python Tools/Cloud/split_win64_zip.py "Builds/02-PortTrip-Windows版.zip" cloud/public/downloads
```

生成的 `cloud/public/game` 与 `cloud/public/downloads` 不纳入版本控制。重新启动本地服务后，可运行 `python Tools/Cloud/test_download_win64.py http://127.0.0.1:8787` 验证下载内容。

## 部署到 Cloudflare

配置位于 `worker/wrangler.jsonc`。发布前核对账号、服务名称、数据库标识与绑定名 `DB`。已有实例使用现有数据，仅发布服务代码和静态资源。新建独立实例时，请在控制台新建 D1 数据库，将其标识写入配置，并仅在新空库中执行 `schema.sql`。该表结构已包含辅助驾驶字段，旧库迁移文件仅适用于缺少此字段的早期结构。

在项目根目录执行以下命令。未登录时先用 `npx.cmd wrangler login` 完成授权。不要把凭据写入仓库。

```powershell
Set-Location cloud/worker
npx.cmd wrangler deploy
```

发布前后分别读取[健康状态](https://porttrip-cloud-erp.porttrip-cloud-erp-worker.workers.dev/api/health)，核对版本、数据库连接和会话总数。检查[平台首页](https://porttrip-cloud-erp.porttrip-cloud-erp-worker.workers.dev/)、[游戏](https://porttrip-cloud-erp.porttrip-cloud-erp-worker.workers.dev/game/)、[台账](https://porttrip-cloud-erp.porttrip-cloud-erp-worker.workers.dev/api/ledger)和[排行榜](https://porttrip-cloud-erp.porttrip-cloud-erp-worker.workers.dev/api/leaderboard)。线上验收只用 GET 或 HEAD 请求。
