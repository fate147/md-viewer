<!-- MACHINE-WORKSPACE-20261105 -->
## 本机统一项目与构建入口

操作前读取 C:\Projects\电脑统一规划\AGENT-RULES.md 和 projects.json，核对当前项目路径。
正式项目仅使用登记的 C:\Projects 下目录。D:\新建文件夹\DeepSeek 是迁移前保留副本，不再开发或构建。
不得为换 Agent 复制/clone/worktree 项目，不另设编译输出；未知输出先查配置。
所有生成物（安装包、便携负载、日志、截图、临时产物）只允许写在项目内；禁止写到 `%USERPROFILE%\Build`、Documents、桌面或任何项目外目录。旧外部落点 `C:\Users\89659\Build\md-viewer` 已删除，不再重建。
本项目原有产品、规格、数据保护和测试授权纪律仍须遵守。旧 E 盘/旧 Documents 路径属于迁移前记录，不据此新建目录。
<!-- /MACHINE-WORKSPACE-20261105 -->

# MD Viewer 工程规范（会话入口 · SDD 版）

> **规格驱动开发（SDD）已生效。** 本文件是 AI 与开发者接续工作的唯一入口。
> 最后核对：2026-12-02 ｜ 文档体系已重建：`specs/` 只写规则，`records/` 只记经过。
> **本文件不含进度状态。** 进度只看 `records/status.md`；变更经过看 `records/changelog.md`。

## 文档在哪（先记这一张表）

| 要查什么 | 去哪 |
|---|---|
| 这套文档本身怎么运转 | `specs/90-机制/00-SDD自维护机制.md` |
| 目录地图与四条硬规矩 | `specs/README.md` |
| 产品是什么、功能清单、明确不做 | `specs/00-总纲/` |
| 架构、代码放哪、启动顺序 | `specs/10-架构/` |
| 标签生命周期、会话恢复、编码 | `specs/20-装载与标签/` |
| 桥协议、配置字段 | `specs/30-数据与契约/` |
| 某个功能怎么工作 | `specs/40-功能域/` |
| 打开到导出的完整路径 | `specs/50-用户流程/` |
| 长什么样、颜色字号、中文排版 | `specs/60-视觉与排版/` |
| 现在做到哪、还欠什么 | `records/status.md` |
| 哪天改了什么 | `records/changelog.md` |
| 代码先走了规格没跟上 | `records/规格债台账.md` |
| 旧版规格与历史材料 | `records/archive/`（索引见 `records/archive/INDEX.md`） |
| 对外版本记录 / 贡献流程 / issue 模板 | `CHANGELOG.md`、`CONTRIBUTING.md`、`.github/ISSUE_TEMPLATE/` |
| 打包 / 出包 / 图标 / 三闸细节 | `tools/pack/README.md` |

**一句话分界**：**现在必须成立 → `specs/`；某天发生了什么 → `records/`。**

---

## ⛔ 四条铁律（不可逾越）

### 铁律一 · 先查后改

- 任何 bug / 需求 / 改动请求，**第一回应必须是「只做排查分析，不改代码」**。
- 输出带 `文件路径:行号` 的排查报告（**这是排查报告，不是规格**）；读不到的标「未验证 / 待确认」，**严禁推测编造**。
- 用户拍板前，任何业务代码、配置、测试脚本都不得动。
- 固定开场：「收到。按铁律一，我先只做排查分析、不改代码。将读 AGENTS.md + 对应 specs，输出带 文件:行号 的排查报告与方案，交你拍板。在你拍板前不动任何代码/配置/测试。」

### 铁律二 · 先改规格，再改代码

- 任何**行为 / 数值 / 布局 / 文案 / 数据字段 / 桥协议 / 平台边界**的改动，**先改 `specs/` 对应那份，再动一行代码**。
- 规格是代码必须满足的契约。代码与规格冲突时：先判断是「代码不符规格」还是「规格写错/过时」；
  代码问题 → 改代码；规格问题 → 先出规格修订提案（写明哪条规则、为什么错、依据 `文件` `符号名`、改后条款），用户书面拍板后才改规格。
- **禁止 AI 自行判定「规格错了」就直接改代码或改规格。**

### 铁律三 · 严禁私自跑测试

- 没有用户**明确「测一下」**的指令，绝不运行任何测试脚本（`test_bridge_integration.py` / `smoke_app.py` / `perf_baseline.py` 等）。
- 排查与分析阶段只读源码，不执行、不安装、不跑测试。

### 铁律四 · 旧版必归档，事实只留一份

- 改一份规格前，**旧文整篇移入 `records/archive/规格旧版/<层>/<名>-YYYY-MM-DD.md`**，`git mv`，**不删除、不留原地**。
- 用脚本做，别手工：`py -3.12 tools/spec_archive.py specs/40-功能域/00-阅读渲染与长文档.md`
- **同一主题任何时刻只能有一份「定版」。** 两份 = 后来者不知道该信哪个。
- **同一条事实只写一处。** 别处写 `文件` `符号名` 或指向某份规格，**不复述数值**。
  - 性能阈值唯一源：`specs/00-总纲/02-验收口径.md`
  - 视觉数值唯一源：`specs/60-视觉与排版/00-视觉总则.md`
- 规格里**不得出现**日期 / 批次号 / 实测数字 / 修前修后 / 迁移状态 / 谁拍的板 —— 这些进 `records/`。

---

## 变更分类与提交声明

| 变更性质 | 规格动作 | 提交声明 |
|---|---|---|
| 改行为 / 数值 / 布局 / 文案 / 字段 / 契约 / 平台边界 | **必须**先改对应层规格 → 归档旧版 → 定版 → 再改代码 | `Spec: 40-功能域`（列实际改的层名，多层逗号分隔） |
| 纯实现（同一行为的另一种写法）/ 性能 / 内部重构 / 把代码修回规格 | 不改规格；`records/changelog.md` 记一行，注明依据哪份规格 | `Spec: none` |
| 构建 / 打包 / 门禁 / 文档整理 | 不动 `specs/` | `Spec: none` |
| **拿不准** | **一律当「改规格」** | 列层名 |

**规格落点速查**：

| 改动内容 | 对应层 |
|---|---|
| 视觉数值、外壳尺寸、排版口径 | `60-视觉与排版`（+ `00-总纲` 验收口径） |
| 启动、窗口、标题栏、最大化/缩放 | `10-架构`（启动时序） |
| 编辑/阅读切换、目录、文档判别 | `40-功能域`（编辑双态、阅读渲染、中文排版） |
| 主题、字体、CSS 变量、外壳 token | `60-视觉与排版`（主题与颜色） |
| 桥方法、事件、`set_ui_meta` 字段 | `30-数据与契约`（桥协议） |
| 配置字段、持久化 | `30-数据与契约`（配置字段） |
| 导出 HTML、复制纯文本 | `40-功能域`（导出与复制） |
| 标签生命周期、会话恢复、编码回写 | `20-装载与标签` |
| 非 .md 文件（文本/图片/PDF/电子书/HTML/二进制）打开与护栏 | `40-功能域`（多格式文件查看）+ `20` 标签类型 + `30` 装载字段 |
| TTS 语音播报 | `40-功能域`（TTS）+ `30`（事件/配置）+ `00`（播放条口径） |

**因直接指令先改了代码的**：当场在 `records/规格债台账.md` 记一笔，不得口头承诺。

---

## 标准动作（每次需求都走这套）

1. 读 `AGENTS.md` + 相关 `specs/` 层（先确认规则）。
2. 只读排查，出方案（带 `文件:行号`），交用户拍板。
3. 用户拍板后：**先改 `specs/` 规则 → 归档旧版 → 定版 → 再改代码**。
4. `records/changelog.md` 追加一条（日期 / 变更 / 依据 / 旧版路径 / 代码引用）。
5. 跑 `py -3.12 tools/specs_check.py`（提交时钩子会自动跑一次）。
6. 提交信息写 `Spec: <层名>` 或 `Spec: none`；commit-msg 钩子会校验。

> 🔒 **任务完成 = 规格已对齐 + 旧版已归档 + 代码完成 + changelog 已记**，缺一不算完成。
>
> 每次交付最后必须写两句话：
> ```
> 本次是否改规格：是 / 否
> 改了 / 依据哪份：<文件路径>
> ```

---

## 闸门

`tools/specs_check.py` + `.githooks/pre-commit` 组成机器闸门，分两级：

**硬失败（阻止提交）**

- 同一主题存在两份「定版」
- 定版声明的旧版快照不存在

**告警（指出文件与行，处理掉再往下走，不卡流程）**

- 规格里的引用失效
- 功能标「已交付」但代码找不到实现符号 / 标「未做」但代码已实现
- 规格正文混进流水词（日期 / 实测 / 迁移状态 / ✅⏳）
- 规格里出现 `文件:行号`

`tools/sdd_gate.py` 管提交信息：`feat` 必须写 `Spec: <层名>`，且本次提交必须真的包含该层规格与 `records/changelog.md`。

**跳过闸门只能用 `git commit --no-verify`，而且要说明理由。**

---

## 代码引用规范

`specs/` 引用代码依据一律写「`文件` `符号名`」，例如 `web_client.py` `request_text`、`app.js` `MDV.setTabs`。

**禁止写 `文件:行号`** —— 行号随重构漂移，会让规格「看着对、实则错」。`tools/specs_check.py` 会对规格里的 `文件:行号` 报警。

引用另一份规格写「文件 + 小节名」，例如 `40-功能域/00-阅读渲染与长文档.md` 的「分块渲染阈值与不变量」。同文件内写「见「小节名」」。

（注意：**排查报告**里写 `文件:行号` 是对的，那是定位现场；只有**规格**不允许。）

---

## 计划与归档

- **改功能先出计划**：`plans/YYYYMMDD-<功能名>.md`（`plans/` 只放「进行中」）。
- **完成即归档**：规格 + 代码 + 测试都完成并提交后，
  ```bash
  git mv plans/<文件>.md records/archive/旧体系/plans/
  ```
  并在 `records/changelog.md` 记一条。然后跑 `py -3.12 tools/archive_index.py` 更新索引。
- **changelog 归档触发**（先到者即执行）：超 **3000 行**，或跨 **3 个自然月**。
  按自然年切到 `records/archive/`，主文件只留最近 3 个月 + 顶部索引。

---

## 分发与诊断纪律（D-01 ~ D-04）

> 共性教训：**错误被伪装成另一个错误**。

**D-01 · 启动检测不得吞异常**
能力检测（`webview_available()` 等）禁止裸 `except Exception: return False`。检测失败必须落盘 `md-viewer-error.log`（异常类型 + str + traceback），并区分「能力缺失」与「检测过程本身失败」——两者提示文案与退出码都必须不同。`pythonw` / `winexe` 无控制台，**落盘是唯一可观测通道**。
依据：`specs/10-架构/02-启动时序.md` 的「启动期能力检测必须报真话」；`web_client.py` `webview_available`；`main.pyw` `_guarded`。

**D-02 · 启动器缺依赖不得静默退出**
`md-launcher.cs` 找不到 `runtime\pythonw.exe` 或 `app\main.pyw` 时必须给出可见错误（MessageBox + 非 0 退出码），禁止 `return` 静默退场。退出码 1=缺运行时、2=缺程序文件、3=调起失败，三种文案分别给出缺失路径（用 user32 的 `MessageBoxW` 以免 csc 额外 `/r` 引用）。

**D-03 · 分发同步必须校验**
A 级快验同步（`cp -r src/. dist-app/MDViewer/app/`）后必须跑 `diff -r src dist-app/MDViewer/app`，校验无输出（唯一允许 ico）。否则验的是旧前端，会得出「改了没生效」的假结论。

**D-04 · 仓库内禁止出现绝对路径**
所有入库文件（代码 / 文档 / 脚本 / 配置模板）不得出现本机绝对路径或用户名。统一写法：用户目录 `%USERPROFILE%`（bash 用 `~/`）、本地程序目录 `%LOCALAPPDATA%`；**测试/截图/临时产物统一写项目内 `tmp/`（gitignored）**；仓库内一律相对路径。新增或修改文件后自查 `C:\Users\` / `C:/Users/` / `D:\` 是否零命中。
依据：`specs/10-架构/01-目录分层与落点.md` 的「便携包落点约束」与「仓库纪律」。

---

## 目录分层

```
AGENTS.md  README.md  LICENSE  CHANGELOG.md  CONTRIBUTING.md   入口与对外
specs/                                                          只放「现在必须成立」
records/                                                        只放「某天发生了什么」
plans/                                                          只放进行中的计划
tools/                                                          检查脚本与打包脚本
tools/pack/                                                     打包操作手册
tmp/                                                            临时产物（gitignored）
dist-app/                                                       唯一生成物落点（不入库）
```

**两个 changelog 不要混**：根 `CHANGELOG.md` = 对外版本记录；`records/changelog.md` = 对内规格变更流水账。

---

## 已知待确认（不得臆测）

- `cm6.bundle.js` 内部 API（未逐行验证，运行时以打包产物为准）。
- `recent_files` 中悬空引用：本地配置含已删 `PRODUCT.md`、不入库的 `docs/MODULES.md` 及 3 条其他项目的 D 盘绝对路径。该文件被 `.gitignore` 覆盖、不入库，**属本地动作、尚未清理**，详见 `records/status.md`。
- 08（安装与关联注册）**暂不建规格**：关联功能已实现（`installer/mdviewer-assoc.cs` 接管 11 种文档扩展，图片/网页/表格不接管），但装配与注册按「打包动作」维护、不升为行为契约；若将来做成用户可配功能，再补规格层。

---

## 常用命令（细节见 `tools/pack/README.md`）

- 开发运行：`pip install -r requirements.txt` → `pip install "clr-loader==0.2.6" --no-deps` → `python src/main.pyw`
- 回归脚本：`test_bridge_integration.py` / `smoke_app.py` / `perf_baseline.py`（**铁律三：未经授权不得运行**）
- 规格检查：`py -3.12 tools/specs_check.py`
- 规格改版归档：`py -3.12 tools/spec_archive.py specs/<层>/<文件>.md`
- 归档索引重建：`py -3.12 tools/archive_index.py`
- 出包：`tools/pack/build_exe.bat` → 三闸验证 → `ISCC installer/mdviewer.iss`，产物只落 `dist-app/`

---

## 保留资产

- `installer\mdviewer-assoc.cs` + 同名 `.exe` —— .md 关联守护（系统 csc 编译，勿删）
- `installer\md-launcher.cs` —— 便携版 C# 启动器源码
- `installer\mdviewer.iss` —— Inno Setup 安装器脚本
- `installer\assets\mdviewer-icon.svg`（主版）+ `mdviewer-icon-small.svg`（16–48px 专用）+ `mdviewer.ico` —— 应用/文件图标（自绘矢量，纸白底 `#F7F6F3` + 墨黑井号 `#1A1B1E` + 钴蓝 M `#2D5BFF`；ico 由 `tools/icon/` 生成，勿手改）
- `installer\WebView2RuntimeX64.exe` —— WebView2 离线运行时（不入库，fwlink 2099617 重下）
- `installer\legacy\` —— 已删除，**不要重建**
- `dist-app\` —— 打包负载与 MDViewerSetup 产物（不入库；唯一生成物落点，禁止复制到项目外）
