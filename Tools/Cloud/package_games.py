#!/usr/bin/env python3
"""按白名单打包正式构建，排除调试输出和部署分块。"""
from pathlib import Path
import sys
from zipfile import ZipFile, ZipInfo, ZIP_DEFLATED

ROOT = Path(__file__).resolve().parents[2]
BUILD = ROOT / "Builds"
URL = "https://porttrip-cloud-erp.porttrip-cloud-erp-worker.workers.dev/"
LICENSES = ["Resources/Audio/SFX/KENNEY-CC0-LICENSE.txt", "Fonts/NOTO-CJK-LICENSE.txt", "Fonts/OFL.txt"]
CONTROLS = """
操作指南
默认语言为简体中文。点击 EN 切换至英语，点击“中文”切回。
在总部签约后依次前往银行、产区、包装中心、海关及合同指定的口岸。
用 WASD 或方向键驾驶，空格键制动。将挂车停入发光区域后办理业务。
[G] 开关自动驾驶。手动加速、制动或转向即可接管并恢复正常倍速。
[M] 打开或关闭地图。[E] 重新打开当前站点窗口。[Esc] 关闭地图或暂停。
[R] 脱困。[F11] 切换全屏。触屏设备可使用屏幕按钮。

云端经营平台
""" + URL + "\n"
WIN = """PortTrip 国际冷链外贸模拟 · 桌面版

建议使用支持三维图形加速的 64 位 Windows 10 或 11 电脑。
请先完整解压，保留所有程序、运行库和数据目录的相对位置。
双击“在线模式启动.bat”连接云端经营平台，结算时提交运输结果。
双击“离线模式启动.bat”可断网游玩。本次运行不发送网络请求。
离线结果会进入本机待同步队列，后续在线启动时可能自动补传。请勿填写敏感信息。
""" + CONTROLS
WEB = """PortTrip 国际冷链外贸模拟 · 网页版

在线运行
在 Windows、macOS、华为设备或鸿蒙 HarmonyOS NEXT 的浏览器中访问
""" + URL + """game/
也可打开下方云端经营平台进入游戏。请启用硬件加速，使用支持 WebGL 2 和
WebAssembly 的浏览器。触屏设备建议横屏操作。如内存不足或浏览器不支持，
请改用兼容的桌面浏览器。在线版可同步运输结果。

本地运行
请完整解压，安装可从命令行运行的 Python 3，确保本机端口 8765 空闲。
Windows 用户双击“Windows本地启动WebGL.bat”。
macOS 用户双击“macOS本地启动WebGL.command”。若解压工具未保留执行权限，
可在终端输入 bash 和一个空格，将该文件拖入终端，再按回车。
脚本仅在本机启动网页服务，并自动打开浏览器。如页面尚未就绪，请刷新
http://127.0.0.1:8765/ 。本地网页仅保存本机记录，请勿直接双击网页文件。
关闭游戏后，在服务窗口按 Ctrl+C 停止服务。
""" + CONTROLS
BAT = '@echo off\nchcp 65001 >nul\ncd /d "%~dp0"\n'
WEB_BAT = BAT + '''setlocal
set "PY=python"
python -c "import sys;sys.exit(sys.version_info.major!=3)" >nul 2>&1
if errorlevel 1 set "PY=py -3"
%PY% --version >nul 2>&1
if errorlevel 1 (
    echo 请先安装 Python 3 并加入系统路径。
    pause
    exit /b 1
)
echo 正在启动本地网页，按 Ctrl+C 可停止服务。
start "" /b %PY% -c "import time,webbrowser;time.sleep(2);webbrowser.open('http://127.0.0.1:8765/')"
%PY% -m http.server 8765 --bind 127.0.0.1
if errorlevel 1 pause
'''
MAC = '''#!/bin/bash
cd "$(dirname "$0")" || exit 1
if ! command -v python3 >/dev/null 2>&1; then
    echo "请先安装 Python 3。"
    exit 1
fi
echo "正在启动本地网页，按 Ctrl+C 可停止服务。"
(sleep 2 && open "http://127.0.0.1:8765/") &
exec python3 -m http.server 8765 --bind 127.0.0.1
'''


def package(output, source, entries, texts):
    with ZipFile(output, "w", compression=ZIP_DEFLATED, compresslevel=9) as archive:
        for name in entries:
            entry = source / name
            for path in sorted(entry.rglob("*")) if entry.is_dir() else [entry]:
                if not path.is_dir():
                    archive.write(path, path.relative_to(source))
        for name in LICENSES:
            archive.write(ROOT / "Assets/_Project" / name, Path(name).name)
        for name, text in texts.items():
            mac = name.endswith(".command")
            info = ZipInfo(name)
            info.create_system = 3
            info.external_attr = (0o100755 if mac else 0o100644) << 16
            if not mac:
                text = text.replace("\n", "\r\n")
            archive.writestr(info, text.encode("utf-8"), compress_type=ZIP_DEFLATED)
    print(output, output.stat().st_size)
    if output.stat().st_size >= 48_000_000:
        raise ValueError("压缩包超出大小限制")


def main():
    dest = Path(sys.argv[1]) if len(sys.argv) > 1 else BUILD
    dest.mkdir(exist_ok=True, parents=True)
    package(dest / "02-PortTrip-Windows版.zip", BUILD / "Win64",
            ["PortTrip.exe", "UnityPlayer.dll", "UnityCrashHandler64.exe", "PortTrip_Data", "MonoBleedingEdge"],
            {"在线模式启动.bat": BAT + 'start "" "%~dp0PortTrip.exe"\n',
             "离线模式启动.bat": BAT + 'start "" "%~dp0PortTrip.exe" -cloud-offline\n',
             "使用说明.txt": WIN})
    package(dest / "03-PortTrip-WebGL网页版.zip", BUILD / "PortTrip_WebGL",
            ["index.html"] + ["Build/PortTrip_WebGL." + ext for ext in ("loader.js", "framework.js", "data", "wasm")],
            {"Windows本地启动WebGL.bat": WEB_BAT, "macOS本地启动WebGL.command": MAC, "使用说明.txt": WEB})


if __name__ == "__main__":
    main()
