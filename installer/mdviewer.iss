; MD Viewer 安装器脚本（Inno Setup 6.7）· v4 WinUI 3
; 用户级安装（免管理员）：默认装到 %LocalAppData%\Programs\MDViewer。
; 安装动作：文件 → 若缺 WebView2 运行时则提示并中止（不再内嵌离线运行时）→
;           mdviewer-assoc --install 接管 .md/.txt 关联 + 登录守护。
; 卸载动作：mdviewer-assoc --uninstall 撤销关联与守护。

#define MyAppName "MD Viewer"
#define MyAppVersion "2.0.0"

[Setup]
AppId={{F3B7A2C1-5D84-4E6A-9B0F-1C2D3E4F5A6B}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher=MD Viewer
DefaultDirName={localappdata}\Programs\MDViewer
PrivilegesRequired=lowest
DisableProgramGroupPage=yes
OutputDir=..\dist-app
OutputBaseFilename=MDViewerSetup-{#MyAppVersion}
Compression=lzma2/max
SolidCompression=no
WizardStyle=modern
SetupIconFile=assets\mdviewer.ico
UninstallDisplayIcon={app}\MDViewer.exe
ArchitecturesInstallIn64BitMode=x64compatible

[Tasks]
Name: "desktopicon"; Description: "创建桌面快捷方式"; GroupDescription: "附加任务："; Flags: checkedonce

[InstallDelete]
; 升级时清掉旧版残留（旧便携 Python 的 app/ 与旧 exe 名）
Type: filesandordirs; Name: "{app}\app"
Type: files; Name: "{app}\md-viewer.exe"

[Files]
Source: "..\dist-app\MDViewer\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion createallsubdirs; Excludes: ".md-viewer-config.json,md-viewer-error.log,*.WebView2,__pycache__"
Source: "mdviewer-assoc.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\MD Viewer\MD Viewer"; Filename: "{app}\MDViewer.exe"
Name: "{autodesktop}\MD Viewer"; Filename: "{app}\MDViewer.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\mdviewer-assoc.exe"; Parameters: "--install ""{app}"""; \
  Flags: runhidden waituntilterminated; StatusMsg: "正在接管 .md / .txt 文件关联…"
Filename: "{app}\MDViewer.exe"; Description: "立即启动 MD Viewer"; \
  Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{app}\mdviewer-assoc.exe"; Parameters: "--uninstall"; Flags: runhidden; RunOnceId: "AssocUninstall"

[Code]
const
  WebView2Key = 'SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';
  WebView2KeyCU = 'Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';

function WebView2Installed: Boolean;
begin
  Result := RegKeyExists(HKLM, WebView2Key) or RegKeyExists(HKCU, WebView2KeyCU);
end;

function InitializeSetup: Boolean;
begin
  Result := WebView2Installed;
  if not Result then
    MsgBox('未检测到 WebView2 运行时。请先安装 Microsoft Edge WebView2 Runtime（https://go.microsoft.com/fwlink/p/?LinkId=2124703）后重试。', mbError, MB_OK);
end;
