# 2026-12-26 · v4 重构：WinUI 3 壳 + 减配提效

> **状态**：进行中（Phase 0 待规格修订）。四项方向已由用户拍板。
>
> **输入材料**：`AGENTS.md`、`specs/` 八层全量、`src/` 代码、`requirements.txt`、`tools/pack/README.md`、2026-12-26 实测基线。
>
> **路径纪律**：仓库内不写本机绝对路径（D-04）；测试/临时产物只落项目内 `tmp/`。

---

## 0. 一页结论

- **换壳**：WinUI 3（C#/.NET）原生壳 + WebView2 内容页；不再使用 Python/Tk/pythonnet/pywebview。
- **提效**：去掉 Python 运行时 + CLR + Tk 启动链与打包体积；桥改用 WebView2 官方消息通道。
- **减配**：砍 TTS 云端朗读（F26）、多格式文件查看（F27，只留 md/txt/纯文本/日志）、冻结全部 Backlog；关联范围从 11 种扩到只留 `.md` `.txt`。方向收敛为「本地 Markdown / 纯文本阅读与轻写作，只做 Windows，不联网」。
- **好看**：原生 Fluent 外壳（Mica / 系统圆角 / 投影 / Segoe UI Variable / Fluent 图标），页面层视觉资产（`app.html` / `app.css` / `reader.js` / `editor.js` / `toc.js` / `cm6` / `marked`）基本复用，只换宿主与桥。
- **先规格后代码**：Phase 0 全量修订 `specs/` 并归档旧版 → Phase 1 工具链 → Phase 2 最小原型 → Phase 3 壳迁移 → Phase 4 页面适配 → Phase 5 清旧栈 → Phase 6 打包验收。

---

## 1. 已拍板（2026-12-26）

| # | 事项 | 结果 |
|---|---|---|
| D-01 | 壳技术 | **WinUI 3（C#）+ WebView2 内容页**（非 Tauri/Rust） |
| D-02 | 减配清单 | 砍 F26 TTS、F27 多格式（仅留纯文本类）、冻结 Backlog、关联收窄 .md/.txt |
| D-03 | 软件方向 | 本地 Markdown / 纯文本阅读与轻写作；Windows only；不做联网功能 |
| D-04 | 基线 | 先测基线，再定性能数值（授权本次 `perf_baseline.py` 运行） |

---

## 2. 基线（2026-12-26，本机实测，写入 `records/`）

样本：`鬼探实录.md` 2,317,625 字节 / 776,210 字（`tmp/samples/`，不入库）。

执行：`py -3.12 perf_baseline.py`

| 指标 | 实测 |
|---|---|
| OPEN_MS（打开：推送+提交+首渲） | **1424 ms** |
| STATS chars / words | 776,210 / 685,877 |
| F2 首渲 | 跳过（书卷模式 >20 万字符禁止进入编辑态，符合 R-03-14） |
| PULL_TEXT_MS（全文拉取 2.3MB） | **450 ms** |
| 安装包 `MDViewerSetup-1.0.15.exe` | **219,550,350 字节**（约 219.5 MB） |
| `dist-app\MDViewer` 整包 | 106,553,957 字节（其中 `runtime\` 78,963,166；`app\` 27,349,563） |

工具链现状：
- 本机**无 .NET SDK**（`Program Files` / `Program Files (x86)` / 用户目录均无 `dotnet.exe`，注册表无安装项）；
- 有 Visual Studio 2022 Build Tools（17.14.44）；
- `~/.nuget/packages` 为空；
- Python 3.12.10 与现有依赖可用（基线已跑通）。

---

## 3. 目标架构

**形态**：单进程，两层。

| 层 | 是什么 | 职责 |
|---|---|---|
| WinUI 3 壳（C#/.NET） | `src/shell/`（新 C# 工程） | 窗口、标题栏（系统标题栏 + Mica/圆角/投影）、菜单/命令、状态栏、文件读写、编码探测、配置、会话、主题 token、导出与纯文本、单实例、文件关联入口参数 |
| WebView2 页面 | `src/assets/`（保留） | HTML/CSS/JS 渲染：CodeMirror 6 编辑层 + marked 阅读层 + 目录 + 中文排版 + 分块渲染 |

**桥**：WebView2 官方通道——C# → 页面用 `ExecuteScriptAsync` / `PostWebMessageAsJson`；页面 → C# 用 `window.chrome.webview.postMessage`。不再有 pythonnet / pywebview / `clr-loader`。

**打包**：.NET 自包含单文件 exe（或按验证结果选 MSIX/self-contained 二选一），**不再内嵌 WebView2 离线运行时**（Win11 自带；Win10 由安装器/系统在线补齐）。便携负载仍只落 `dist-app/`。

**删除**：`main.pyw`、`actions.py`、`ui/`、`services/`、`core/*.py`、`requirements.txt`、`run.bat`、`installer/md-launcher.cs`（改由 WinUI 主程序承担启动）、`installer/mdviewer-assoc.cs` 的 11 种扩展范围收缩为 `.md` `.txt`。

**保留前端资产**：`app.html` / `app.css` / `app.js` / `reader.js` / `editor.js` / `toc.js` / `shortcuts.js` / `cm6.bundle.js` / `marked.min.js` / `highlight.min.js` / `hljs-*.css` / `fonts/`（霞鹜文楷）。

---

## 4. 减配清单

**砍掉（归档规格、删代码）**
- F26 TTS 语音播报：`src/services/tts.py`（419 行）+ 播放条 + `edge-tts` 依赖 + 规格 `40-功能域/03-TTS语音播报.md`；
- F27 多格式文件查看：`src/core/ebook.py`（382 行）+ `filetypes.py` 收窄 + 规格 `40-功能域/04-多格式文件查看.md`；只保留 `.md`、`.txt`、`.log` 等纯文本按纯文本渲染（保留编码自动探测）；
- Backlog 全部冻结：F13 图片插入 / F14 全项目搜索 / F15 自定义主题 / F16 数学公式 / F17 导出 PDF / F18 专注写作 / F19 大纲目录 / F20 提示块；
- 关联注册范围：`.md` `.txt`（其余 9 种不再接管）；
- 删除外壳 `window.chrome=native` 回退分支（Tk 原生菜单/状态栏随之消失）。

**保留（核心，不能少）**
F01 编辑⇄阅读、F03 多标签、F04 查找替换、F06 导出 HTML、F08 编码自动检测、F09 四主题、F11 字号、F12 窗口状态记忆、F21 目录侧栏、F22 分块渲染、F23 中文排版细则、F25 开始页、纯文本复制、卷/章识别与双排版模式、应用图标。

---

## 5. 性能与验收目标

**沿用（不劣化）**
- `00-总纲/02-验收口径.md` 既有阈值：2.3MB < 2s（基线 1424 ms）、10MB 首屏 ≤1s、30MB ≤2s、打字零卡顿。

**新增候选目标（原型阶段实测后写入 `00-总纲/02-验收口径.md` 定版）**
| 指标 | 候选方向 | 状态 |
|---|---|---|
| 冷启动到可交互 | 待原型实测后设阈值 | 待定 |
| 常驻内存（空载） | 待原型实测后设阈值 | 待定 |
| 安装包体积 | 去掉内嵌 WebView2 运行时大头后设阈值 | 待实测 |
| 2.3MB 打开 | 不劣化基线（1424 ms） | 沿用 |

> 所有新阈值先在此计划中标候选，原型实测数据回来后由用户确认再写入规格。

---

## 6. 阶段划分

### Phase 0 · 规格修订（先批后改，不碰代码）
修改 specs 下列文件（每份先 `py -3.12 tools/spec_archive.py` 归档旧版再写新定版）：
| 规格 | 修订方向 |
|---|---|
| `00-总纲/00-产品定位与边界.md` | 产品定位收敛本地轻工具；功能清单删 F26/F27、Backlog 冻结；非功能需求更新 |
| `00-总纲/02-验收口径.md` | 性能阈值按基线/原型结果定版（见第 5 节） |
| `10-架构/00-系统形态与进程.md` | 删 Tk/Python/CLR/STA 条款；改 WinUI 3 壳 + WebView2 两层；桥改 WebView2 消息通道 |
| `10-架构/01-目录分层与落点.md` | 新源码分层（`src/shell` C# + `src/assets`）；关联范围 11 → `.md` `.txt`；打包移除内嵌 WebView2 运行时；删 OneDrive/CLR 条款 |
| `10-架构/02-启动时序.md` | 重写启动链（WinUI 3 → WebView2 → 页面首帧）；删 Tk 启动/Style/CLR 注入步骤 |
| `20-装载与标签/*` | 只留页面/DOM 与控制流，引用宿主符号全部改 C# 侧；删多格式分支 |
| `30-数据与契约/00-桥协议.md` | 桥实现换 WebView2 通道；删 TTS 相关事件/方法；补关联参数与打开约定 |
| `30-数据与契约/01-配置字段.md` | 删 `tts.*` 等配置；保留 `window`/`layout`/`font`/`theme`/`auto_save` 等 |
| `40-功能域/00-阅读渲染与长文档.md` | 引用改前端符号（JS 保留）；删 Tk 出口 |
| `40-功能域/01-编辑双态.md` | 引用改前端符号；保留 F2/布局口径 |
| `40-功能域/02-导出与复制.md` | 导出逻辑改 C# 服务（或保留网页端导出，Phase 2 定） |
| `40-功能域/03-TTS语音播报.md` | **废弃**：整篇移入 `records/archive/规格旧版/`，正文标废弃说明 |
| `40-功能域/04-多格式文件查看.md` | **废弃**：整篇移入归档；只留纯文本口径并入 `40-功能域/00` 或新建小节 |
| `50-用户流程/00-打开到导出全链路.md` | 重写宿主符号引用；删 TTS/多格式流程 |
| `50-用户流程/01-快捷键与命令入口.md` | 删 TTS 快捷键；其余保留 |
| `60-视觉与排版/00-视觉总则.md` | 应用外壳视觉法改为 WinUI 3 原生 Fluent（Mica/圆角/投影/系统图标/Segoe UI Variable）；删 Tk 自绘外壳数值与 `win_chrome` 实现；保留内容区视觉法与排版 |
| `60-视觉与排版/01-主题与颜色.md` | 外壳 token 来源改 C#；`ui_theme` 改 FollowSystem/浅色/深色三态；删 python 侧实现引用 |
| `60-视觉与排版/02-中文排版与结构识别.md` | 引用改前端符号（规则不变） |
| `90-机制/00-SDD自维护机制.md` | 若层/工具清单变动则同步；否则不动 |
| `AGENTS.md` / `specs/README.md` | 目录树、常用命令、落点速查更新（Python/Tk → WinUI 3/C#）；保留四铁律不动 |
| `tools/specs_check.py` | `FEATURE_SYMBOLS` 删 F26/F27，改按新宿主符号表 |

### Phase 1 · 工具链准备（已完成 2026-12-27）
1. .NET SDK 10.0.405 已安装（`C:\Program Files\dotnet`）。
2. 验证：`tmp/spike-winui` 空 WinUI 3 工程（`Microsoft.WindowsAppSDK 1.8.260921001`，`net10.0-windows10.0.19041.0`）编译 0 错误 0 警告。
3. 本机为 Windows 10 19045：无 Mica，按规格走纯色降级。

### Phase 2 · 最小原型（验证架构可行性）

> **已完成 2026-12-27**：`tmp/spike-webview2` 跑通——原生 WinUI 窗口 + WebView2 加载现有 `app.html`（虚拟主机 `mdv.assets`），`navSuccess/appReady` 均真；下行 `window.__app.setTabs` 可调，上行 `postMessage` 收到，`__drain()` 兼容。原型测量：进程启动到就绪 ≈1489ms、常驻 ≈108.6MB。详见 `records/changelog.md`。

1. WinUI 3 空工程：原生标题栏 + Mica（Win11）/ 纯色降级（Win10），打开即显示。
2. 挂 WebView2 加载现有 `src/assets/app.html`（只读验证加载与字体映射）。
3. 桥 ping：C# → JS `ExecuteScriptAsync` → JS `postMessage` → C# 收到，证明往返通道。
4. 原型跑起来截图记录、测启动时间与内存（带用户授权执行）。
5. 验收：原生外观 + 现有页面能显示 + 桥通。

### Phase 3 · 壳层迁移（C#）

> **已完成 2026-12-27**：`src/shell/` 原生菜单/状态栏 + WebView2 + 打开/多标签/主题/字体/排版模式/会话恢复/最近文件/保存/自动保存/导出 HTML/复制纯文本/单实例转交均已实现。自测：`readyMs=911`、保存往返 411==411 字节、导出 HTML 正常、常驻 122.8MB。详见 `records/changelog.md`。

1. 文件读写/编码探测/配置/会话/主题 token/窗口状态/最近文件（原 `core/*.py` → C#）。
2. 导出 HTML / 纯文本（原 `services/*.py` → C#，或保留页面端 JS，Phase 2 定）。
3. 主窗口：菜单、标签同步、状态栏、开始页、命令面板入口、键盘快捷键。
4. 桥协议按 `30-数据与契约/00-桥协议.md` 重写（WebView2 通道）。
5. 验收：每一项功能入口存在/可达/可见/落盘/有错误反馈（验收五步）。

### Phase 4 · 页面适配与减配

> **已完成 2026-12-27**：TTS 播放条 DOM + 前端实现 + 快捷键全部移除；多格式渲染 JS 暂留不触发。
1. `app.js` / `app.html` / `app.css`：桥接 API 换 WebView2 通道；删 TTS 播放条与事件；删多格式分支与界面；删 `window.chrome=native` 回退样式/分支。
2. `shortcuts.js`：删 TTS 快捷键。
3. 验收：F 功能清单逐项回归；铁律三要求测试脚本需用户单独授权。

### Phase 5 · 清旧栈

> **已完成 2026-12-27**：旧 Python 栈 20 个文件已 `git rm`；关联守护收窄 `.md/.txt`；`mdviewer.iss` 与 `tools/pack/README.md` 改为 `dotnet publish`。
1. 删除 `src/main.pyw`、`src/actions.py`、`src/ui/`、`src/services/`、`src/core/`（Python 版）。
2. 删除 `requirements.txt`、`run.bat`、`installer/md-launcher.cs`（新壳自带启动）。
3. `installer/mdviewer-assoc.cs` 收窄为 `.md` `.txt`；`installer/mdviewer.iss` 重写安装项（不内嵌 WebView2 离线运行时）。
4. `tools/pack/README.md` 重写打包步骤。
5. 验收：仓库内无旧栈残留引用（`specs_check.py` 无 R3 告警）。

### Phase 6 · 打包与验收

> **已完成 2026-12-27（安装未执行）**：发布负载 251.85 MB；安装包 `MDViewerSetup-2.0.0.exe` 77,135,645 B；2.3MB 打开 698–1406ms、冷启动就绪 ≈1.0s、常驻 ≈156MB；门禁 PASS。详见 `records/changelog.md`。
1. `dotnet publish` 自包含产出落 `dist-app/`（唯一落点）。
2. 安装包用 Inno Setup 重打，不再包含 WebView2 离线运行时。
3. 测新基线（冷启动/内存/打开/安装包体积）——测试脚本运行需用户授权。
4. 更新 `records/status.md`、`records/changelog.md`；归档本计划到 `records/archive/旧体系/plans/`；跑 `py -3.12 tools/specs_check.py`、`py -3.12 tools/archive_index.py`。
5. 提交信息按 `Spec: 00-总纲,10-架构,...`（列出实际改动层）。

---

## 7. 规格落点与旧版归档

每份规格改版前执行：`py -3.12 tools/spec_archive.py specs/<层>/<文件>.md`。
所有旧版快照落 `records/archive/规格旧版/<层>/<名>-2026-12-26.md`。
改动后的规格状态头写：`定版 v1.x ｜ 定版日 2026-12-26 ｜ 旧版：records/archive/规格旧版/... ｜ 对应代码：<commit>`（commit 在提交时补）。
废弃的 `03-TTS` / `04-多格式` 文件整篇移入旧版目录并标「废弃」，原位置不再留文件。

---

## 8. 风险与回滚

| 风险 | 表现 | 应对 |
|---|---|---|
| .NET SDK / Windows App SDK 安装失败 | 无法编译 WinUI 3 | Phase 1 先验证空工程；不可用则停下来重新提案（退回 Tauri 或保留旧栈） |
| Win10 无 Mica/材质降级 | Win10 上只有纯色圆角 | 规格明确降级口径，功能不减 |
| WebView2 未预装（旧 Win10） | 页面空白/无法建控件 | 安装器检测并在线引导装 WebView2 Runtime（不内嵌离线运行时） |
| 页面/壳桥迁移不全 | 功能回归 | Phase 2 先验证 ping；按验收五步逐项回归 |
| 性能新阈值定得过紧 | 达不到 | 原型实测后再定，不在计划期拍数字 |
| 旧 Python 栈删除过早 | 无回退 | Phase 3/4 完成并验收后才进 Phase 5 |
| 打包产物外溢 | 违反落点纪律 | 产物只落 `dist-app/`、临时只落 `tmp/` |

---

## 9. 不包含

- 不做跨平台（macOS/Linux/移动端）；
- 不恢复任何联网功能（无 TTS、无云同步、无遥测）；
- 不做原生 C# 编辑器/渲染器（继续用 WebView2 页面 + CodeMirror 6 / marked）；
- 不引入新的 Markdown 扩展语法；
- 不在未授权时自动运行测试脚本或打包；
- 不在 Phase 0 完成前改任何业务代码。

---

## 10. 待办 / 阻塞

- [x] **Phase 1 工具链安装**：.NET SDK 10.0.405 已装；WinUI 3 空壳编译通过（2026-12-27）。
- [x] Phase 0 规格修订（已完成 2026-12-26，见 `records/changelog.md`）。
- [x] Phase 2 最小原型（已完成 2026-12-27，见 `records/changelog.md`）。
- [x] 性能数值按实测记录于 `records/changelog.md`；规格阈值沿用 2.3MB < 2s，未新增未批准数值。
- [x] Phase 3 壳层迁移（已完成 2026-12-27）。
- [x] Phase 4 页面适配与减配（已完成 2026-12-27）。
- [x] Phase 5 清旧栈（已完成 2026-12-27）。
- [x] Phase 6 出包验收（已完成 2026-12-27；安装包已生成，安装动作未执行）。
