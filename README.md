# PortTrip 国际冷链外贸模拟

从出口总部签约出发，驾驶冷藏半挂车完成融资、采购、包装、报关和交货。结算页按美元列出月度损益。默认语言为简体中文，点击 EN 可切换到英语。

- [云端经营平台](https://porttrip-cloud-erp.porttrip-cloud-erp-worker.workers.dev/)
- [直接进入游戏](https://porttrip-cloud-erp.porttrip-cloud-erp-worker.workers.dev/game/)
- [桌面版下载](https://porttrip-cloud-erp.porttrip-cloud-erp-worker.workers.dev/api/download/win64)

## 打开项目

使用 Unity Hub 安装 Unity 2022.3.62f2 和 WebGL 构建支持。在 Windows 上将本目录作为项目打开，首次导入需联网获取依赖。打开唯一的构建场景 `Assets/_Project/Scenes/PortTripR7.unity`，点击播放。项目自带简体中文字体子集、距离场字体、码头模型和音效。

用 WASD 或方向键驾驶，空格制动。按 G 切换自动驾驶，手动输入可随时接管。按 M 查看地图，按 E 重开站点，按 Esc 暂停。车头和挂车都要进入指定车位。

## 运行核心测试

在项目根目录打开 PowerShell。下列命令使用编辑器自带的编译器、参考程序集和运行时，无需另装开发套件。若编辑器位于其他目录，请修改第一行。

```powershell
$ed = "$env:LOCALAPPDATA\Unity\Hub\Editor\2022.3.62f2\Editor"
$ref = "$ed\Data\MonoBleedingEdge\lib\mono\4.7.2-api"
$refs = 'mscorlib','System','System.Core' | ForEach-Object { "/r:$ref\$_.dll" }
New-Item -ItemType Directory -Force Builds | Out-Null
& "$ed\Data\NetCoreRuntime\dotnet.exe" "$ed\Data\DotNetSdkRoslyn\csc.dll" /nologo /nostdlib /langversion:9 /warnaserror /out:Builds/PortTripTests.exe $refs Assets/_Project/Scripts/PortTrip/Core/*.cs Tools/PortTripTests/Program.cs
if ($LASTEXITCODE) { throw "编译失败" }
& "$ed\Data\MonoBleedingEdge\bin\mono.exe" Builds/PortTripTests.exe
```

测试涵盖车辆与挂车几何、转弯、信号灯、自动驾驶、交付时限、损益、操作指南、历史记录和离线队列。通过时输出 `failed=0`。

## 构建正式版

关闭此项目的编辑器窗口。沿用上面的变量和输出目录，逐个执行下列命令。每个构建都会检查内置字体字符表，构建失败时请先检查对应日志。

```powershell
foreach ($target in 'Win64','WebGL') {
    $method = "Game.EditorTools.PortTrip.PortTripBuildScripts.Build${target}CleanCli"
    & "$ed\Unity.exe" -batchmode --burst-disable-compilation -nographics -quit -projectPath "$pwd" -buildTarget $target -executeMethod $method -logFile "$pwd\Builds\$target.log" | Out-Null
    if ($LASTEXITCODE) { throw "构建失败" }
}
python Tools/Cloud/package_games.py
```

使用 Python 3.12 打包。桌面版程序位于 `Builds/Win64/PortTrip.exe`，加 `-cloud-offline` 参数可离线启动。网页版位于 `Builds/PortTrip_WebGL`，请通过本地网页服务访问。两个游戏压缩包生成在 `Builds`，内含启动脚本、操作指南和第三方许可。

## 云端部署

先运行本地数据库与接口测试，再准备网页和下载分块。具体步骤见[云端部署说明](cloud/README.md)。示例数据库仅供离线查看，不要导入正式数据库。
