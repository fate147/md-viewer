# 打包与发布操作手册（MD Viewer v4 · WinUI 3）

> 规则仍在 `AGENTS.md`：铁律三要求执行类命令（回归脚本、出包）必须先得到用户授权。
> 所有生成物固定在项目内 `dist-app/`，禁止复制到项目外、Documents、OneDrive 或桌面。

## 一、开发运行

```powershell
dotnet build src/shell/MdViewer.Shell.csproj -c Debug -p:Platform=x64
.\src\shell\bin\x64\Debug\net10.0-windows10.0.19041.0\MDViewer.exe
```

开发模式会从 exe 目录向上查找 `src/assets/app.html`；打包后使用 exe 同目录 `assets/`。

## 二、回归脚本（未经授权不得运行）

v4 起为 C# 壳。壳自带自测开关（隔离配置，不碰真实配置）：

```powershell
$env:MDV_CONFIG_PATH = "tmp\shell-test-config.json"
$env:MDV_SHELL_SELFTEST_RESULT = "tmp\shell-selftest.json"
$env:MDV_SHELL_SELFTEST_SAVE = "tmp\shell-saved.md"
$env:MDV_SHELL_SELFTEST_EXPORT = "tmp\shell-export.html"
Start-Process .\src\shell\bin\x64\Debug\net10.0-windows10.0.19041.0\MDViewer.exe -ArgumentList "tmp\shell-test.md" -Wait
```

## 三、出包流程

```powershell
# ① 发布自包含单目录（不内嵌 WebView2 运行时）
dotnet publish src/shell/MdViewer.Shell.csproj -c Release -p:Platform=x64 -r win-x64 --self-contained true -o dist-app/MDViewer

# ② 编译关联守护（系统自带 csc，相对路径）
cd installer
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe -nologo -target:winexe -win32icon:assets/mdviewer.ico -out:mdviewer-assoc.exe mdviewer-assoc.cs
Copy-Item mdviewer-assoc.exe ..\dist-app\MDViewer\
cd ..

# ③ 冒烟：dist-app\MDViewer\MDViewer.exe 能启动、能打开 .md

# ④ 出安装包（产物固定落 dist-app/）
& "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" installer\mdviewer.iss
#    → dist-app\MDViewerSetup-<版本>.exe

# ⑤ 安装验证直接从项目内跑，禁止复制到项目外
dist-app\MDViewerSetup-2.0.0.exe
dist-app\MDViewerSetup-2.0.0.exe /VERYSILENT /NORESTART
```

WebView2 运行时由系统提供或在线安装，安装器检测缺失时提示中止，不再内嵌离线包。

## 四、图标改版

```bash
bash tools/icon/render_svg.sh tmp/icon        # Edge headless 渲 7 档尺寸到 tmp/icon
python tools/icon/build_ico.py tmp/icon installer/assets/mdviewer.ico
# 然后：重新 publish + 重编 mdviewer-assoc + 重跑 ISCC
```

## 五、发版时同步的三处

| 改什么 | 在哪改 |
|---|---|
| 安装包版本号 | `installer/mdviewer.iss` `#define MyAppVersion` |
| 进度台账版本行 | `records/status.md`「当前版本：vX.Y.Z」（闸门 C 项会校验两处一致） |
| 对外版本记录 | `CHANGELOG.md` |

> 规格变更另记 `records/changelog.md`（对内流水账，与对外的 `CHANGELOG.md` 不同）。
> 历史安装包只保留最新一个，旧的直接删。
