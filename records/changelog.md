# 规格变更流水账（changelog）

> 类型：流水账（与「主规格只写规则」分离）｜格式：日期 / 变更 / 依据 / 是否已同步代码
> 本文件只追加，不改旧行。文件超 3000 行或跨 3 个自然月时按自然年切到 `records/archive/`。

<!-- 索引由人工维护；新增月份时补一行即可。 -->
| 月份 | 条目 | 该月最早一条 |
|---|---|---|
| [2026-12](#m-2026-12) | 7 | 2026-12-02 · SDD 文档体系重建 |
| [2026-11](#m-2026-11) | 46 | 2026-11-24 · 安装器升级清理旧文件 |
| [2026-10](#m-2026-10) | 24 | 2026-10-26 |

---

<a id="m-2026-12"></a>
## 2026-12-02 · 删除死代码 `TEXT_EXTS`

- **查证**：全仓 grep 只有定义处命中；`inspect.getsource()` 确认 `detect()` / `is_text_like()` 都不含它；无 `__all__`、无通配导入、无 `getattr` 动态取用；`git log -S` 显示引入它的那次提交里就已无人使用。
- **为什么删而不是补规格**：`detect()` 判 `text` 走嗅探（前 8KB 无 NUL + 严格解码），没有白名单这一步。保留这张表并补规格，等于发明一套代码并不存在的行为。
- **行为验证**：9 个真实文件（`.md/.txt/.py/.json/.csv/.log/.html/.png/.bin`）删除前后 `detect()` 返回逐一相同。
- **依据**：`specs/40-功能域/04-多格式文件查看.md` 的「类型判定」（规格写的就是嗅探口径，代码向规格对齐，`Spec: none`）。

## 2026-12-02 · 复查第二轮：代码注释与闸门盲区

- **又查出 5 处失效引用**：代码注释里 4 处（`actions.py` 引 TTS「TTS 配置」小节不存在；`main.pyw` / `app.js` / `web_client.py` 三处仍指「外壳下行与事件」，该小节上一轮已改名「外壳下行载荷」），`records/status.md` 1 处（引「最近文件」，实际标题是「recent_files 规则」）。
- **根因是闸门有盲区**：`check_refs()` 原来只遍历 `spec_files()`（`specs/` 目录），`AGENTS.md` / `README.md` / `records/*.md` / `tools/pack/README.md` 这些入口文档完全没扫。改成 `files + entry_files()`，并补 `[R1]`——只写文件不写小节时也要校验文件存在。
- **为什么上一轮没发现**：上一轮我改小节名「外壳下行与事件」→「外壳下行载荷」时只检查了 `specs/` 内部引用，代码注释是另一个方向。这正是把检查做进闸门而不是靠人眼的价值。
- **验证闸门真的会响**：往 `records/status.md` 插一行指向不存在的小节，`specs_check.py` 立刻报 `[R4]`；还原后回到 `SPECS_CHECK_PASS`。

## 2026-12-02 · 全仓复查：补 6 类漏项 + 修 1 处错字

- **怎么查的**：七类机器可查项 + 反向核对（代码里存在、规格没写）。反向核对是主要收获——之前只做了「旧规格 → 新规格」的正向搬运，没查「代码 → 规格」这个方向。
- **补下行方法全表**：`web_client.py` 实际 20 个 `window.__app.*` 调用，规格只散落提到 6 个。新增「下行方法全表」一张与代码逐一对齐；原「外壳下行与事件」里重复的方法描述改为只写载荷细节，避免同一事实两处。
- **补上行事件**：`section` / `tocToggle` / `windowResize` / `toast` / `ttsProgress` / `ttsState` / `ttsSkip` / `ttsError` 共 8 个在跑但未登记的事件；`readingFont` 在早期整理时被漏掉，已补回。
- **新建 `50-用户流程/01-快捷键与命令入口.md`**：`shortcuts.js` 里 18 条快捷键此前没有任何规格承载；`shortcuts.js` 的注释指向的「功能闭环」小节已不存在，改为指向新规格的「全表」。
- **补配置字段**：`window.width` / `height` / `x` / `y` 四个键规格未提；`window.maximized` 的死字段说明里也没交代同级的活字段。
- **补常量与关联注册约束**：`_READY_RETRIES`（100 次，≈12s）此前只在代码里；「`mdviewer.iss` 全权负责关联注册、`mdviewer-assoc.cs` 写 `HKCU\Run\MDViewerAssoc` 登录守护」只在归档的旧规格里，新树漏了。
- **修错字**：`10-架构/00` 的 `doonevent` → `dooneevent`（Tcl 的真实函数是 `Tcl_DoOneEvent`，`main.pyw` 的注释拼写与之一致）。
- **修记录层**：`records/status.md` 还有 4 处按 R 编号指路，编号已废，改为「文件 + 小节名」；`changelog` 月份索引条目数与实际不符（12 月写 1 实为 4、11 月写 45 实为 46）。
- **清归档噪音**：`records/archive/旧体系/plans/.gitkeep` 混进索引表，已删。
- **记一笔规格债**：`filetypes.py` 的 `TEXT_EXTS` 是死代码（定义了无引用），且看起来像「纯文本白名单」而规格写的是嗅探口径——记入 `records/规格债台账.md`，待拍板删或补规格。

## 2026-12-02 · 同一事实只留一处（AGENTS 与规格去重）

- **问题**：`AGENTS.md` 与 `specs/90-机制` 各写了一遍四条铁律，而且「铁律四」在两处含义不同（旧版必归档 / 引用写符号），同一编号两套意思。另有目录树三处、11 种扩展三处、禁止绝对路径两处、分发 diff 三处、图标色值只在手册里（违反「视觉数值唯一源」）。真缺失一条：启动器退出码 1/2/3 只写在手册，规格里没有。
- **归属重划**：四条铁律、变更分类、落点速查、标准动作、交付两句话 → `AGENTS.md` 唯一；规格写法、状态头、门禁、归档 → `specs/90-机制` 唯一；目录树 → `specs/README.md` 唯一；仓库纪律 → `10-架构/01` 的「仓库纪律」；分发 diff 校验 → `tools/pack/README.md`；图标配色 → `60-视觉与排版/00` 新增「应用图标」；启动器退出码 → 并入 `10-架构/02` 的「启动期能力检测必须报真话」⑤。
- **AGENTS.md 瘦身**：D-01~D-04 从「规则正文」降为「索引表」（一句话 + 正文在哪）；保留资产从带色值的描述改为「文件 → 规格在哪」的对照表；闸门段只留三类硬失败摘要。
- **顺带修**：`specs/90-机制` 原文还写着旧的 `Spec: 00,04` 与 `archive/plans/` 路径，已改；`10-架构/01` 里误留的「D-03」小节已删（D 编号不进规格）。

## 2026-12-02 · 规格剥离 R 编号（改为按主题分节描述）

- **问题**：重建后的规格仍把每条规则写成 `## R-09-03 后台线程纪律` 这样的编号条目，读起来是一张编号清单，不是「这个东西做什么」的说明。用户明确否决：规格里不应存在编号条目。
- **改法**：89 条规则的标题前缀全部去掉，标题即小节名；正文里的编号引用改为「`文件` 的「小节名」」（同文件内写「见「小节名」」）；代码注释 166 处同样改成小节名。
- **顺带**：规则顺序按内容重排（原编号顺序有 `R-09-11` 排在 `R-09-09` 之前这类错位）；`tools/specs_check.py` 删掉按编号判定迁移状态的检查，新增 `[R4]`——引用的「文件 + 小节名」必须能在对方文件里找到同名标题。
- **代价与保障**：改小节名等于改所有指向它的引用，所以 `[R4]` 是必须的；本次 21 份规格全部通过 `[R1]/[R3]/[R4]` 校验。剥离过程中一次批量清理误把换行吃掉、粘坏了 21 份文件，已从归档 v1.0 全部回滚重做。
- **归档**：改版前的编号版全部进 `records/archive/规格旧版/<层>/*-v1.0-2026-12-02.md`。

## 2026-12-02 · SDD 文档体系重建（规格重分层 + 记录层独立）

- **问题**：规格里混着日期、实测数字、迁移状态、批次号（43 处日期括注、37 处「实测/修前/修后」、15 处迁移状态）；同一数值在多份规格重复（`1200` 出现在 5 份、`_POLL_MS/20ms` 出现在 4 份）；旧规格与流水账同放 `specs/`，读的人分不清哪句是「现在必须成立」。
- **结构**：`specs/` 按八层重分 —— `00-总纲` / `10-架构` / `20-装载与标签` / `30-数据与契约` / `40-功能域` / `50-用户流程` / `60-视觉与排版` / `90-机制`。流水、进度、欠账移出 `specs/`，独立成 `records/`（`changelog.md` / `status.md` / `规格债台账.md` / `archive/`）。
- **事实归位**：89 条 R 规则全部迁入新层，编号不变（代码与脚本有 169 处按 `R-xx-xx` 引用规格，重编号会断掉代码注释）；数值收敛到两处唯一源 —— 性能阈值在 `00-总纲/02-验收口径.md`，视觉数值在 `60-视觉与排版/00-视觉总则.md`，别处只引用不复述。
- **旧规格归档**：10 份旧规格 + 旧 `specs/archive/`（86 份）+ 旧 `TODO.md` + 旧 `specs/spec-changelog.md` 全部 `git mv` 进 `records/archive/`，一份不删，可回溯。
- **门禁重写**：`tools/specs_check.py` 改为两类 —— 硬失败（同一主题两份「定版」/ 定版声明了不存在的旧版快照）阻止提交；告警（引用失效 / 功能与代码不符 / 规格混进流水词 / 出现 `文件:行号`）只指出位置、不卡流程。`tools/sdd_gate.py` 的 `Spec:` 由数字编号改为层名（如 `Spec: 40-功能域`）。
- **修掉的历史缺陷**：`spec-changelog.md` 里的 `{app}\x07pp` 控制字符（路径被破坏）已修回 `{app}\app`；`01-术语与命名` 里示例性的 `app.js:217` 已改写，否则新闸门会一直告警。
- **同步**：`AGENTS.md` / `CONTRIBUTING.md` / `README.md` / `tools/pack/README.md` / `.githooks/*` 指针全部改到新结构；代码注释里 **121 处**旧规格指针（`specs/09 R-09-03` 这种）按 R 编号改指到新层文件，逻辑未动。
- **新检查项**：`tools/specs_check.py` 增 `check_refs`（R1 规格路径 / R2 规则编号 / R3 代码文件是否存在）。首次运行即抓出 5 处真实失效引用（`40-功能域/02-中文排版与结构识别.md` 路径写错两处、`R-04-06` 无归属、`welcome.py` 已被开始页取代、第三方库路径误当仓内文件），全部已修。
- **保真核验**：旧 89 条 R 规则逐条比对，新树 0 缺失、归属唯一 89/89；102 项硬事实（常量、符号名、色值、阈值）0 缺失；差异项全部是「迁移状态 / 废弃条款 / 第三方库路径」，属应删内容。


<a id="m-2026-11"></a>
## 2026-11-24 · 安装器升级清理旧文件（第八批·打包范畴，无 R 条目）

- **问题**：Inno 升级安装不删 [Files] 里已不存在的文件，导致安装目录残留 `runtime_hook.py`、`ui/welcome.py`、`services/registry.py`（源码早已删除）与 2026-10-11 的旧日志，排查时误读旧日志里的崩溃栈。
- **改法**：`installer/mdviewer.iss` 增 `[InstallDelete] Type: filesandordirs; Name: "{app}\app"`，升级前清空 app 目录；用户配置 `.md-viewer-config.json` 在安装根目录，不受影响。版本 1.0.15。
- **实测**：静默安装 1.0.15 覆盖 1.0.14 → 三个死模块与两个旧日志消失、`services/` 只剩 export/plain_text/tts；安装版源码与负载逐文件一致；用户配置保留（1512 B）；11 种扩展关联仍指向安装目录；安装版启动正常。

## 2026-11-24 · 流水账防重复 + 索引 + 归档触发条件（第七批·无行为变更）

- **新增闸门 F 项**（`tools/specs_check.py` `check_changelog_unique`）：本文件 `## YYYY-MM-DD` 整行标题不得重复——正是 4 份重复块没人发现的漏洞。反向验证：追加一条同名标题 → `[F] spec-changelog.md:1404 日期标题重复`；恢复后 PASS。
- **顶部月份索引**：`<a id="m-YYYY-MM">` 锚点 + 索引表（月份 / 条目 / 行数 / 该月最早一条）。
- **归档触发条件**写进 `AGENTS.md`「计划文档与归档」：> 3000 行或跨 3 个自然月（先到者）即按自然年切到 `specs/archive/spec-changelog-YYYY.md`，主文件只留最近 3 个月。

## 2026-11-24 · 文档结构调整（第六批·无行为变更）

- **changelog 更名**：`specs/changelog.md` → `specs/spec-changelog.md`，与根目录对外版本记录 `CHANGELOG.md` 区分；同步更新 `AGENTS.md`(8)、`CONTRIBUTING.md`(1)、`README.md`(1)、`specs/00`(1)、`specs/07`(1)、`tools/sdd_gate.py`(2) 及本文件自引 4 处。归档材料里的旧指针按「历史失效」处理，映射说明见 `specs/archive/AGENTS-history.md`。
- **AGENTS.md 瘦身**（243 → 196 行）：`## 常用命令`（54 行）拆到 `tools/pack/README.md`（含出包六步、三闸、图标改版、发版同步三处）；历史来路（闸门来路、docs 退役 D1-D8、D 纪律来源、installer/legacy 删除）拆到 `specs/archive/AGENTS-history.md`；根文件保留规则与指针。
- **新增「目录分层」段**：明确根目录放入口与对外、`specs/` 放契约、`specs/archive/` 放失效件、`plans/` 放进行中计划、`tools/pack/` 放操作手册；并写明两个 changelog 的分工。

## 2026-11-24 · 文档体系纠错（第五批·无行为变更）

- **changelog 去重**：第二/三/四批各被写成 4 份（历史 replace 锚点重复命中），已删除 9 个完全重复块，1440 → 1377 行。
- **TTS 状态残留修正**（代码早已落地，标记仍写"待同步"）：`specs/09` 迁移状态行、`specs/06` R-06-10、`specs/00` F26 播放条条目，统一改为 ✅ 已同步代码。
- **表述失准修正**：`AGENTS.md`（08 暂缓 → 功能已实现/规格仍暂缓；落点速查与规格清单补 PDF/电子书/HTML）、
  `README.md`（规格表补 09/10，特性补多格式与双击即用）、`CONTRIBUTING.md`（钩子段原写"仓库不再提供任何钩子、请 unset core.hooksPath"，与现状相反，改为必须启用 `.githooks`）、
  `TODO.md`（删掉"1.0.10 保留用于验大文档"的失效说明）。
- **闸门补洞**（`tools/specs_check.py`）：`check_todo()` 原为空实现 → 实现 C1（"下一步候选"里的 F 编号不得在 specs/00 已标 ✅）与 C2（TODO 版本行须等于 `mdviewer.iss` 的 `MyAppVersion`）；D/E 项 glob 由 `0*.md` 扩到含 `1*.md`（`specs/10` 原不在检查范围）；F27 符号表补 `_zip_read`/`renderImageDoc`。
- **归档**：`specs/风险覆盖对照表.md` → `specs/archive/风险覆盖对照表-20261026.md`，文件头标注已失效（引用已删除的 `registry.py`、规则计数 47→实际 89）。
- 反向验证：临时把 iss 版本改成 9.9.9 → C2 报错；在 `specs/10` 插 `app.js:99999` → E 报错；恢复后 PASS。

## 2026-11-24 · 异常输入护栏（第四批）

- **R-10-03 增补**：图片解码失败（`img.onerror`）必须落提示卡，禁止只留白。
- **R-10-08 增补**：电子书解压走 `_zip_read()` + `MAX_UNPACKED`（512 MB）预算，超限报错而不是硬读。
- 代码：`assets/app.js` `renderImageDoc`（error 事件 → `renderBinaryDoc`）、`core/ebook.py`（`MAX_UNPACKED`/`_zip_read`，`extract_epub`/`extract_odt` 全部改走预算读取）。

## 2026-11-24 · 纯文本排版修正 + 扩展关联（第三批）

- **R-10-02 补一条排版约束**：纯文本必须按正文排版，压掉 `.md-body pre` 的代码块外框；`.txt/.log` 用正文字体，代码类加 `.mono` 用等宽。触发：用户实测 `.txt` 阅读态「被框在框里」。
- 代码：`assets/app.css`（`#reader pre.plain-text` 提权清零背景/边框/圆角/内边距）、`assets/app.js`（`CODELIKE_EXT` + 传 `{mono}`）、`assets/reader.js`（`renderPlain` 支持 `opts.mono`）。
- **关联注册扩到 11 种文档扩展**（安装/分发范畴，属 08 暂缓范围，不建 R 条目）：`installer/mdviewer-assoc.cs` 改为 `Exts` 数组 + `EnsureAssoc`；UserChoice 写不进去时改用 `RegDeleteKey` 删除他人 UserChoice，让 Classes 默认值生效。图片/网页/表格/压缩包**不接管**。
- 实测：注册表 11 项全部指向 MD Viewer（`.png/.jpg` 仍是鹰影看图、`.html` 仍是 Chrome）；`os.startfile` 双击 `.txt/.pdf/.epub/.mobi/.rtf` 均由 MD Viewer 打开；`.txt` 阅读态 computed style：background 透明、border 0px、padding 0、17px 正文字体。

## 2026-11-24 · 电子书与 HTML（第二批）

- **新增 R-10-08**：`core/ebook.py` 抽取 epub/mobi/azw3/rtf/odt/fb2 → Markdown（`# 书名` + `## 章节`），`kind=ebook` 只读复用文本管线；失败原因经 `note` 下发信息卡。纯标准库（zipfile + PalmDOC 解压 + HTMLParser），不引入第三方包。
- **新增 R-10-09**：`.html/.htm/.xhtml` 走 iframe 渲染（同 PDF 的 file:// 方案）。
- 代码：`core/ebook.py`（新）、`core/filetypes.py`（EBOOK_EXTS/HTML_EXTS）、`actions.py` `open_file`、`ui/web_client.py` meta `note`、`assets/app.js` `renderHtmlDoc` + 按 kind 分派、`assets/app.css` `.html-view`。
- 实测：合成样本 epub/mobi/rtf/odt/fb2 五类全部抽出正文且目录可建（outline 2–4）；`.html` → `frame:1`；损坏 mobi → 信息卡显示「MOBI 头部解析失败」。
- 未做（已在规格写明）：内嵌图片、原书排版、Kindle DRM、HUFF/CDIC 压缩、纯 KF8 AZW3。

## 2026-11-24（多格式文件查看 F27 · 已同步代码）

**问题**：应用只能打开 `.md`，用户需要用它打开其它类型（文本/源码/日志、图片、其它二进制）。

**变更（规格）**：新增 `specs/10-多格式文件查看.md`（R-10-01 类型判定 / R-10-02 纯文本渲染 / R-10-03 图片视图 / R-10-04 二进制不渲染 / R-10-05 编辑与写盘护栏 / R-10-06 桥字段）；`specs/05` 增 **R-05-13**（`openDoc` meta 携带 `kind/src/path/size` + 上行事件 `openExternal`）；`specs/02` 增 **R-02-09**（`TabState.kind` 与能力边界）；`specs/00` 增 **F27**；`AGENTS.md` 补 `10` 编号与落点；`tools/specs_check.py` 补 F27 标志符号。

**变更（代码）**：新增 `core/filetypes.py`（`detect`/`is_text_like`，扩展名 + 8KB 嗅探 + 尾部 4 字节规避截断 + 坏字符 ≤5% 兜底）；`session.TabState.kind` 与 `open_tab(..., kind)`；`actions.open_file` 按类型装载、`save`/`save_as`/`export_html`/`speak` 加非文本护栏、`open_dialog` 文件类型过滤；`web_client.file_url` 与 `open_doc`/`send_text` 新增 `kind/src/path/size`；`main.pyw` 命令行接受任意类型、`_auto_save`/`copy_as_plain_text` 护栏、`_open_external`（`os.startfile`）；`reader.js` `renderPlain`/`blockifyPlain`（按行切块，复用分块/分段，纯文本块不跑 marked、不挂复制按钮）；`app.js` `commitDoc` 记录 kind、`renderActiveReader` 按类型分派、`renderImageDoc`/`renderBinaryDoc`、`enterEditor`/`toggleMode`/`insertText` 类型护栏；`app.css` `.plain-text`/`.img-view`/`.bin-view`。

**验证**（`tmp/probe_formats.py`，五种真实文件）：`.py` → `kind=text`、`pre.plain-text`×1、源码原样（`#` 注释未变标题）；`.json` → text；`ft_novel2.txt`（896KB 小说）→ text、**目录 106 条**、复制按钮 0、F2 可进编辑；`.png` → `kind=image`、`.img-view` 1 张图；`.exe` → `kind=binary`、信息卡 1 个「用系统默认程序打开」按钮。回归：`鬼探实录.md` 仍 `markdown`、小 `.md` 仍可编辑。

**顺带修的真 bug**：`detect` 首版按 8KB 头部严格解码，头部恰好截断在多字节字符中间时（896KB 小说实测）误判 `binary`——改为先去掉尾部 4 字节再解码，并以坏字符 ≤5% 兜底。

**PDF（同批落地）**：新增 R-10-07——`#reader` 内 iframe 直接加载 `file://` PDF，由 WebView2 内置查看器渲染（spike 截图证实工具栏/页码/正文齐全），无需虚拟主机映射；只读、无大纲、隐藏目录侧栏。`app.js` `renderPdfDoc`、`app.css` `.pdf-view`/`.pdf-frame`、`filetypes.py` `PDF_EXTS`。实测：`tmp/spike.pdf` 打开后 `kind=pdf`、`.pdf-frame` 存在、画面铺满。

**是否已同步代码**：**是**（`specs_check.py` PASS）。

---

## 2026-11-24（100MB 级文本：分段挂载 + 章节提升修复 · 已同步代码）

**问题**：>100MB 文本打开后「后面都没有」，滚不到后 40%；目录有 9,838 章但正文里一个标题都没有，TOC 跳转全部落空。

**实测基线**（`tmp/sample_100mb_novel.md`，105.9MB / 37,460,512 字符，`tmp/probe_toc_jump.py` + CDP）：`scrollHeight` 恒为 **33,554,432**（Blink 元素高度上限 2^25），13,228 块中约 40% 无法到达；`scrollToHeading(最后一章)` 不产生标题元素。

**根因**：① 分段缺失——所有块占位一次性挂进 DOM，总高度超 Blink 上限被截断；② `promoteStructuredHeadings` 全文短路——只要任意一行以 `#` 开头（合集/转换来的 .md），章行整体不提升，目录靠 `buildOutline` 的行扫描仍有条目，但正文没有 `h2/h3`；③ 提升时未补空行，marked 把「正文行+章行」当同一段落；④ 标题 id 按渲染顺序去重分配，分段/跳跃渲染时与大纲不一致；⑤ `outlineBlockIndex` 走「标题文本匹配」，同名章命中第一次出现的位置。

**变更**：`specs/03` R-03-09 增「分段挂载」（`SEG_MAX_PX = 12_000_000`、段尾自动续读、TOC 切段、不变量②按段适用、标题 id 与渲染顺序解耦 + 两级定位兜底）；R-03-13 增「2026-11-24 再修」（禁止整篇短路、提升补空行、短章行豁免 prevBlank）。

**代码**：`reader.js` `blockify`（聚合成块）/`promoteStructuredHeadings`（逐行提升、补空行、围栏内跳过）/`decorateBlock`（确定性 id）/`buildOutline`（同源 id）/`outlineBlockIndex`（用大纲自带 blockIndex）/`buildSegmentDom`+`renderSegment`+`segmentEndFor`（分段）/`renderWindow`（段内窗口 + 段尾续读）/`scrollToHeading`（切段 + 三级定位）/`currentSection`（段偏移、全文百分比）/`MDV.debugState`/`MDV.debugBlock`（只读诊断）。

**验证**：105.9MB → 首屏 **14.2s**、单段 6,819 块、`scrollHeight` 419,306（远低于上限）、**TOC 跳最后一章命中**（`targetInDom=true`，标题文本「第三章」）；20.3MB → 3,770 块、跳最后一章命中；2.3MB《鬼探实录》→ 全量路径不变（776,210 字、256 标题、F2 载入 776,210 字符）。`specs_check.py` PASS。

**未做**：全文 `marked.lexer` 与 `promoteStructuredHeadings` 仍是整篇一次（105MB 首屏 14s 主要来自这里 + Python 100K 分块推送）；要压到 3s 内需分段解析/懒加载，属后续「加速包」。

**是否已同步代码**：**是**。

---

## 2026-11-24（大文档可读性治理：分块与文本权威 · 已同步代码）

**问题**：20MB 级文本打开后只显示开头一小段，往下滚不再出内容（用户实测「只显示一部分，卡住」）。

**实测基线**（`tmp/probe_doc.py`，CDP 读页面内部状态）：23.3MB / 7,958,578 字符样本 → `blockify` 产出 **97,308 块**，首屏 6.6s 只渲染 22 块；反复滚到底 37 次始终停在 **44/97308**。

**根因**：① `blockify` 只合并 heading/list 相邻项，**每条段落各自成块**（一段一块），块数与段落数同阶；② `splitByParagraph` 找不到 `\n\n` 时返回 `[block, null]`，中文小说（段间无空行）使 4000 字符护栏完全失效；③ `measureRendered` / `_recalibrate` / `rebuildPrefix` 每帧全表扫描并给全部占位重写 `style.height`；④ `commitDoc` 为 >200K 字符（本来不许编辑）的文档照建 CodeMirror `EditorState`；⑤ `computeStats` / `detectDocMode` / `buildOutline` 各自全文重扫。

**变更**：`specs/03` R-03-09 增「块数基准」与不变量⑤（四级降级切分）⑥（逐帧成本与块数无关）；R-03-14 增绝对上限 `F2_EDIT_HARD_CHARS = 3_000_000`（任何模式都拒绝）；新增 **R-03-16**（大文档文本权威 `raw` + 按需 `ensureState`、字数与排版判别按标签缓存）。

**代码**：`reader.js` `blockify`（相邻普通 token 合并到接近 `BLOCK_MAX_RAW`）/`splitByParagraph`（空行→行→句末→安全码点）/`measureRendered`（待测队列）/`rebuildPrefix`（增量）/`_recalibrate`（<1% 不动占位）；`app.js` `commitDoc`（>200K 不建 state）/`docText`/`docLength`/`ensureState`/`emptyState`/`computeStats`+`countText`（缓存）/`applyReadingClass`（`docMode` 缓存）/`switchActive`/`setMode`（懒建状态必须装进视图）/`__getTextMeta`/`__getTextChunk`/`insertText`/`toggleMode`。

**验证**：块数 **97,308 → 3,540**（27×）；首屏 6.6s → **4.8–5.5s**；目录 2,656 条；`MDV.scrollToHeading(最后一章)` **0.08–0.12s** 命中、目标标题在 DOM 且可继续顺滚（`tmp/probe_toc_jump.py`）；20MB 下 F2 被绝对上限拒绝并提示（`tooLargeForEditor`）；9,211 字符小文档仍走编辑器（统计 9211 字 / 4352 词正确）；2.3MB《鬼探实录》全量路径不变（776,210 字、256 章、F2 载入 776,210 字符）。

**未做（后续）**：全文 `marked.lexer` 仍是一次；Python 侧 100K 分块推送约 3s 可批量化（不动 `_CHUNK`）；`promoteStructuredHeadings` 每次重渲重跑。

**是否已同步代码**：**是**（`specs_check.py` PASS）。

---

## 2026-11-24（启动「小框→大框」修正 · 已同步代码）

**问题**：双击 `.md` 打开时，先闪一个约 216×239 的小窗，停约 1 秒后才出现最终尺寸窗口。

**实测证据**（`tmp/probe_all_windows.py`，10ms 采样，走 `.md` 文件关联启动）：
`1469ms` 建 `TkTopLevel` 于 (208,208) 216×239 → `1484ms` **该小窗已可见** → `1531ms` 才 `withdraw` → `1687ms` 才套最终 (360,140) 1360×800 → `2422ms` 才真正上屏。

**根因**：`main.pyw` 在 `tk.Tk()` 之后先做 `title`/`iconbitmap`/`minsize`/`protocol`，这些调用之间 Tk 已把默认尺寸窗口映射上屏；`withdraw()` 与 `geometry()` 都排在 `config.load()`+`Session()` 之后，中间约 200ms 窗口停留在默认尺寸。

**变更**：`specs/01` R-01-07 增「首帧尺寸」④⑤⑥——建窗后第一件事 `withdraw()`+`alpha=0`；配置读取与几何计算紧接建窗；`_on_web_ready` 中 `_reveal()` 早于 `_init_content()`（先显示、后灌内容）。

**依据**：用户 2026-11-24 反馈「打开文档先小框后大框」+ 上述探针实测数据。

**是否已同步代码**：**是**（`main.pyw` `_guarded`/`App.__init__`/`_reveal`/`_on_web_ready`；复测见同批次验证记录）。

---

## 2026-11-19（TTS 语音播报 · 已同步代码）

**变更**：新增 `specs/09-TTS语音播报.md`（R-09-01~10：引擎音色、分块流式、后台线程纪律、朗读文本来源、播放条、手动缓存、缓存管理、失败降级、性能不回归、桥契约）。`specs/00` 功能清单增 F26（TTS，标 ⏳ 待同步）+ 播放条外壳口径；`specs/05` R-05-05/R-05-12 登记上行事件 `ttsPlay/ttsStop/ttsCacheToggle` 与下行方法 `set_tts_state`；`specs/06` 增 R-06-10 `tts` 配置字段（`voice`/`rate`/`cache_docs`）；`specs/07` R-07-03 补「朗读复用 `plain_text`」；`AGENTS.md` 规格体系补 09 编号与落点速查。F26 在 Phase 0 标 ⏳（避免代码落地前误报），Phase 7 代码完成后改标 ✅ 并在 `tools/specs_check.py` 的 `FEATURE_SYMBOLS` 补 F26 标志符号。

**规格**：`specs/09`、`specs/00`、`specs/05`、`specs/06`、`specs/07`、`AGENTS.md`。

**依据**：用户 2026-11-19 指令「按推荐全定」，拍板计划 `plans/20261119-tts-voice-readout.md` 的 D-01~D-07（新建规格 09 / 全文+选中 / 状态栏播放条 / 按文档缓存+LOCALAPPDATA / 晓晓·+0%·1200字 / 授权探测 / 失败提示并停止）。

**变更（代码，Phase 1~5）**：`edge-tts>=7.3.0` 依赖 + `requirements.txt`；`services/tts.py`（分块/后台线程/退避重试/手动缓存 manifest）；`actions.py`（`speak`/`speak_stop`/缓存开关/退出停止）；`main.pyw`（控制器持有/事件轮询/派发/虚拟 host URL/缓存管理对话框）；`web_client.py`（`set_tts_state` 下行 + `mdv.cache` 音频目录映射）；`app.html/css/js` + `shortcuts.js`（播放条/流式音频队列/菜单/快捷键）；`main_window.py`（native 回退菜单+帮助）；`config.py`（`DEFAULTS.tts`）。Phase 4 事件集补 `ttsPause`/`ttsResume`，Phase 5 补 `ttsCacheManage`。

**验证（Phase 6，用户授权测试）**：`smoke_app.py` SMOKE_PASS；`perf_baseline.py` 两次 OPEN_MS 1829/1374ms（<2000ms 阈值，无回归）；GUI 端到端：合成→`ttsChunk` URL→WebView2 内 fetch `mdv.cache` 拿到 39024 字节（虚拟 host 生效、音频可加载）→缓存命中，GUI_VERIFY_PASS。

**是否已同步代码**：**是**——规格 00/05/06/07/09 与代码全对齐，闸门 `specs_check.py` PASS。

**（2026-11-19 补丁 · 短文档播放失败排查）** 修两点：① R-09-08 增「空音频（NoAudioReceived）非致命、跳过该块继续」兜底，避免单块空音频终止整篇；② 新增 R-09-11「致命错误态不被 stopped 覆盖」，修播放失败后播放条被清掉、看似"退出"的体验 bug。依据：`md-viewer-error.log` 两组 NoAudioReceived + 用户实测短文档（桌面《做项目的前面准备部分.md》，569 字，分 3 块均正常）播放后播放条消失。属行为变化，先改规格后改代码，`Spec: 09`。

**（2026-11-19 补丁 · "播到一半停"根因）** 定位：合成全速完成（3 块约 2 分钟音频仅几秒合成完）早于播放，`ttsDone` 提前发出触发 JS `ttsReset()` 清空播放队列，掐断正在播的音频。修法：R-09-02 明确"严格播完一块再合成下一块"，新增 R-09-12 背压门控（Python 每块等 `ttsChunkPlayed` 确认才推进、`ttsDone` 只在最后一块播完后发、非缓存临时目录延后清理），05 R-05-05 登记 `ttsChunkPlayed` 事件。依据：`tmp/tts_locate.py` 真实合成 3 块全成功（370/275/36KB）、排除端点问题。先改规格后改代码，`Spec: 05,09`。

---

## 2026-11-07（内置阅读字体：霞鹜文楷 · 已同步代码）

**变更**：阅读字体菜单新增「霞鹜文楷」（id `lxgw`），同时移除「楷体」(`kai`)、「华文中宋」(`stzhongsong`)、「微软雅黑」(`yahei`) 三项；旧配置若仍是这三个值，启动校验时回落 `auto`（不迁移写回）。字体随应用分发：`assets/fonts/LXGWWenKai-Regular.ttf`（25.9MB）+ `OFL.txt`；`app.css` 以 `@font-face` 声明应用私有族名，字体目录由 `web_client.py _on_core` 经 `SetVirtualHostNameToFolderMapping` 映射为 `https://mdv.assets/` 加载（`file://` 直连字体被 Chromium CORS 拦截，不可用）。映射失败回退系统字体栈，不阻断启动。

**规格**：`specs/00` 字体栈速查（阅读字体可选列表）；`specs/04` R-04-04（`reading_family` 取值集合增 `lxgw`、删 `kai`/`stzhongsong`/`yahei`，新增「内置字体加载」与旧值回落条款）。

**依据**：用户 2026-11-07 指令（把 `PhotoMM/assets/wm/fonts/LXGWWenKai` 复制进本项目并接入阅读字体；选择虚拟主机映射方案）。

**是否已同步代码**：**是**（`src/assets/fonts/`、`theme.py READING_FONTS`、`app.css @font-face`、`web_client.py _on_core`、`config.py` 注释）。

---

## 2026-11-06（窗口圆角丢失修复 · 已同步代码）

**问题**：默认 `chrome=custom` 下，MD Viewer 始终带 Windows 系统标题栏；10px 圆角从未生效（用户机器实测：`TkTopLevel` 样式 `0x16cf0008`（含 `WS_CAPTION|WS_THICKFRAME`）、`GetWindowRgn=0`）。

**根因**：`main.pyw::_apply_custom_frame` 在窗口映射前同步执行一次 `apply_custom`，Tk 映射时生成**新**的顶层句柄；代码用 `_frame_applied` 记账，之后所有 Map/180ms 兜底都被跳过，真正显示的句柄从未被去标题栏、未被圆角裁切。

**修复**：
- `_apply_custom_frame` 改为可重复调用：每次都按当前 `GetAncestor(GA_ROOT)` 重套（去标题栏 + Dwm 扩展 + 圆角 + WndProc），去掉 `_frame_applied`；
- `_reveal()` 之后（窗口已 map）同步再套一次；`<Map>` 回调与 `after(180)` 预留兜底。

**规格**：`specs/01` R-01-07（新增「Map 后重套」条款，并修订「无边框」条：映射前 apply 仅为 best-effort）。

**是否已同步代码**：**是**（`main.pyw::_apply_custom_frame` / `_reveal`）。
**验证**：隔离运行 `ui.win_chrome.apply_custom` 对映射后句柄生效（样式 `0x160b0008`、`GetWindowRgn=3=COMPLEXREGION`）；正式启动后在本机 Win32 读到的窗口为 `style 0x160b0008` + `GetWindowRgn 3`（见验证记录）。

---

## 2026-11-06（体检整改 · 已同步代码）

**问题**：两份只读体检（`specs/archive/AUDIT-01-信息层级体检-2026-11-06.md` / `AUDIT-02-动效体检与增补建议-2026-11-06.md`）发现：默认自定义外壳里「最近文件」不可达、单文件没有关闭路径、菜单/标签/目录键盘不可达、三份快捷键表不一致、自动保存每 2 秒覆盖状态栏、目录硬切换丢阅读位置、`prefers-reduced-motion` 未覆盖 `animation`。

**变更（代码）**：

- 开始页（零文档状态）取代欢迎文档：`app.html` `#start`；`app.js` `setTabs([])` → `showStart()`；`actions.py` `_do_close` 最后一步走 `main.pyw` `_empty_state`；`ui/welcome.py` 删除。
- File 菜单新增「最近文件」子菜单（上限 10、基名 + 完整路径 title、`清除最近文件列表`）与「关闭文件（Ctrl+W）」；`closeActive` / `openRecent` / `clearRecent` 事件 + `actions.py` `close_active` / `open_recent` / `clear_recent`。
- 新增 `src/assets/shortcuts.js`（`MDV_SHORTCUTS`）作为快捷键单一来源；页面帮助面板 `#help` 由其生成；自定义外壳 Help 菜单含「命令面板…/快捷键面板…」；原生回退 `main_window.py` 同步文案。
- 菜单/标签/目录键盘化：菜单按钮化 + roving focus + Arrow/Home/End/Escape；子菜单（排版模式/目录/外观/最近文件）；标签 `role=tab`、关闭按钮 `tab-close`；TOC `role=treeitem` + 方向键导航；`Ctrl+W` / `Ctrl+H`。
- 状态栏固定槽：左＝字数·词数，中＝行列（+ 卷/章 · 百分比），右＝编码 | 主题；删除文件名；自动保存成功静默，仅失败走临时槽；`statusbar.py` 增 `set_mid`、`_push` 发 `{left, mid, right}`。
- 状态栏左侧「阅读/编辑」chip（悬停提示 F2）；命令面板：快捷键列 + 勾选态 + 子序列匹配 + 90ms 退出；时长 token `--mo-hover`/`--mo-switch`；Reduced Motion 覆盖 `animation`；Tab 到代码复制按钮前工具条显形（`:focus-within`）、`opacity: 0` 不再挡拖选（`pointer-events: none` 默认）；TOC 开合保锚（标题 id + `scrollToHeading`）；无大纲时书卷不常驻空目录；章节字数单位万/千统一。
- `session.py` 删除 `TabState.title`（UI 用 JS dot 承担脏标记）。
- 顶级菜单归并为 文件 / 编辑 / 视图 / 帮助；视图下为「编辑 ⇄ 阅读 ＋ 排版模式 ＋ 目录 ＋ 外观（主题/阅读字体）」。

**规格**：`specs/00`（F03/F24/F25、动效行、外壳行为增补、修订记录）｜`specs/02` R-02-02 ④ 零文档状态、R-02-04 title 已删｜`specs/03` R-03-02 0ms 豁免、R-03-15 目录开合保锚、禁止清单追加｜`specs/05` R-05-05 事件集合、R-05-12 `set_ui_meta.recent` 与 `set_status` 三槽｜`specs/06` R-06-05 clearRecent、R-06-07 呈现规则。

**依据**：`plans/20261106-audit-remediation.md`（IA-01~10、MO-01~10、WP-01~30 全量；D-01~D-13 按推荐执行）；两份 AUDIT 快照。

**是否已同步代码**：**是**。
**验证**：未启动应用、未截图、未跑测试（未授权）；`py -3.12 -m py_compile` 与 `node --check` 通过；人工验收清单见计划文档第 7 节。

---

## 2026-11-06（启动首帧不闪 + 缩放期白边消除 · 已同步代码）

**问题**：深色主题下打开文档时，窗口内先「花一下」→ 白闪 → 才落到深色界面；拖边框缩小过程中出现一圈透明白色边框，松手即消失。

**根因**：
- 白闪/花屏：`web_client.py` 的 Tk 宿主 `bg="#ffffff"`；`tkwebview2` 建控件时 `background_color='#FFFFFF'`，而 pywebview 仅在 `transparent=True` 时才应用，控件实际一直白底；`app.html`/`app.css` 首帧兜底是 paper 亮色，midnight 要等 `_on_web_ready` 才下发；控件按 800×600 创建后又被 `geometry` + `SetParent`/`MoveWindow` 重排；自定义外壳在 `after(180ms)` 才套。
- 缩放白边：缩放开始时临时加 `WS_THICKFRAME` + `SWP_FRAMECHANGED`，而客户区已由 `DwmExtendFrameIntoClientArea(-1)` 整窗玻璃化，DWM 立即画出一圈玻璃边框。

**修复**：
- `WebClient` 新增 `set_background()`：设控件 `DefaultBackgroundColor` 与 Tk 宿主底色为当前主题背景色；`main.pyw` 在建控件前后与切主题时同步调用。
- 页面首帧主题经 URL hash `#pre=<JSON>` 注入，`app.html` 内联脚本在首次绘制前套用 `css_vars()`（含 `data-hljs`）。
- `main.pyw` 先算 `geometry` 再建 `WebClient`；`load_url` 延到控件映射且尺寸有效后执行。
- `win_chrome.install_wndproc` 子类化顶层窗口 WndProc：仅 `_mdv_resizing` 期间让 `WM_NCCALCSIZE` 返回 0（零非客户区），其余消息转回原窗口过程。

**规格**：`specs/01` R-01-07（新增「首帧主题」「缩放期零非客户区」两条）。

**是否已同步代码**：**是**（`src/ui/web_client.py`、`src/ui/win_chrome.py`、`src/main.pyw`、`src/assets/app.html`）。

**验证**：待实机目视（深色主题启动 + 拖边缩放）。

---

## 2026-11-05（测试/截图/临时产物统一落项目内 · 流程）

**变更**：
- `perf_baseline.py` 的测试副本从 `%TEMP%` 改到项目内 `tmp/`。
- `smoke_app.py` / `test_bridge_integration.py` / `visual_check.py` 的隔离配置与测试 md 统一放 `tmp/`。
- `tools/icon/render_svg.sh` 默认输出从 `%LOCALAPPDATA%\mdv-icon` 改到项目内 `tmp/icon`。
- `.gitignore` 增加 `tmp/`；`AGENTS.md` D-04 与 TODO 同步；删除项目根遗留 `.mdv-test-config.json`。
- 删除外部旧目录 `%LOCALAPPDATA%\mdv-icon`、`%LOCALAPPDATA%\mdv-test`。

**依据**：用户 2026-11-05 指令（测试/截图等生成内容都放项目内，不往系统里放）。

**是否已同步代码**：**不涉及**（仅测试/工具脚本与规则；未改产品行为）。

---

## 2026-11-05（清理外部落点 · 打包规则收紧）

**变更**：
- 删除 `C:\Users\89659\Build\md-viewer` 整个外部目录（旧安装包 1.0.0/1.0.1/1.0.4、`_samples`、历史 bundle）。
- `AGENTS.md` 顶部与 `specs/01` R-01-05 明确：所有生成物（安装包、便携负载、日志、截图、临时产物）只允许写在项目内；禁止 `%USERPROFILE%\Build`、Documents、桌面或任何项目外目录。
- 唯一打包落点：`C:\Projects\md-viewer\dist-app`。

**依据**：用户 2026-11-05 指令（外部全部删除，生成物只在项目内）。

**是否已同步代码**：**不涉及**（规则/目录清理；无应用代码改动）。

---

## 2026-11-05（SDD 变更分类闸门 · 流程）

**背景**：用户要求区分变更性质——小 bug 不必改规格，但功能/流程/契约变化不能漏改规格。

**变更**：
- 新增 `tools/sdd_gate.py` + `.githooks/commit-msg`。
- 提交信息声明 `Spec: 00,04`（列实际改的规格）或 `Spec: none`。
- `feat` 提交必须列规格并实际包含对应 `specs/0X` + `specs/spec-changelog.md`；`fix/refactor/perf/docs/chore` 可写 `Spec: none`。
- `AGENTS.md` 增「变更分类与规格落点」表与提交声明要求。

**依据**：用户 2026-11-05 澄清（小 bug 不改规格；功能/流程必须改且动作不能掉）。

**是否已同步代码**：**是**（`tools/sdd_gate.py`、`.githooks/commit-msg`、`AGENTS.md`）。

---

## 2026-11-05（1.0.5 打包 · 已同步）

**版本**：1.0.4 → 1.0.5（`installer/mdviewer.iss`、`CHANGELOG.md`、`TODO.md`）。

**打包**：
- `src` → `dist-app/MDViewer/app` 同步；`diff -r` 仅剩 `assets/mdviewer.ico`（D-03 允许差异）。
- csc 重编 `md-viewer.exe` / `mdviewer-assoc.exe`。
- 在 `dist-app/MDViewer` 项目内原地验证三项：`CLR_OK`、`have_runtime=True`、窗口出现。
- ISCC 生成 `dist-app\MDViewerSetup-1.0.5.exe`（223,770,498 B，Successful compile）；**只保留项目内这一份**，未复制到项目外。

**依据**：用户 2026-11-05 指令（打包成 exe 并提交）。

**是否已同步代码**：**不涉及**（版本/文档 + 打包产物；打包产物不入库）。

**落点纠正（2026-11-05 用户反馈）**：旧 `specs/01` R-01-05 / `AGENTS.md` 仍要求复制到 `%USERPROFILE%\Build\md-viewer`，那是迁移前 Documents/OneDrive 时代的规则。项目已在 `C:\Projects`（非同步树），该外部落点废止；已删除本次生成的 `Build\md-viewer\MDViewerSetup-1.0.5.exe` 与 `portable` 副本，`projects.json` 的 md-viewer 输出改为项目内 `dist-app`。

---

## 2026-11-05（圆角白圈修复 · 已同步代码）

**问题**：深色主题下窗口四周出现一圈浅色透明边。

**根因**：`apply_round_region` 把圆角区域向内缩了 2px，这 2px 不属于窗口，露出后面的浅色背景。

**修复**：区域改为贴窗口边缘 `CreateRoundRectRgn(0, 0, w+1, h+1, ...)`，只裁四个角，不再有整圈透明边。

**规格**：`specs/00` 圆角行、`specs/01` R-01-07。

**是否已同步代码**：**是**（`win_chrome.py` `apply_round_region`）。

**验证**：静态检查；深色主题实机目视待用户确认。

---

## 2026-11-05（原生窗口缩放 · 流畅度 · 已同步代码）

**问题**：拖边框/拖对角缩放发涩，最大化/还原也不如 PhotoMM 跟手。

**根因**：旧实现去掉 `WS_THICKFRAME`，在 Python 主线程轮询 `GetCursorPos`/`SetWindowPos`/`root.update()` + `sleep`；每帧都经过桥轮询与 Tk/WebView 重排。PhotoMM 走系统原生 resize。

**修复**：
- `win_chrome.apply_custom` 保留 `WS_THICKFRAME`（仍去 `WS_CAPTION`/`WS_BORDER`），客户区继续由 `DwmExtendFrameIntoClientArea(-1)` 覆盖。
- 新增 `win_chrome.resize`：把 8 个把手映射到 HT 码，发送 `WM_NCLBUTTONDOWN`，交系统原生 resize 循环。
- `main.pyw._win_resize` 删除 Python 轮询循环，改为调用原生入口。
- 原生 resize 期间清圆角区域、松手后恢复，避免区域裁切干扰拖拽；桥轮询 40 → 20ms。
- `WS_THICKFRAME` 改为**只在缩放期间临时添加**，松手移除；正常状态不加，避免 Win10 深色主题下 DWM 白边。

**规格**：`specs/01` R-01-07、`specs/05` R-05-02。

**是否已同步代码**：**是**（`win_chrome.py`、`main.pyw`）。

**验证**：静态检查 + 实机边框/缩放目视；未构建、未跑测试脚本。

---

## 2026-11-05（最大化版心居中 + 顶部缺口修复 · 已同步代码）

**问题**：双击最大化后内容贴左、右侧空出一大块；窗口顶部残留一截桌面缺口。

**根因**：
- `max-width` 生效，但 `.md-body p/h1/...` 的 `margin` 简写覆盖了低优先级 `.md-body > *` 的左右 `auto`，内容未居中。
- 圆角区域只按 Tk `state()` 判断最大化；外部/时序不同步时仍套用 2px 外缩区域，顶部漏出桌面。

**修复**：
- 居中规则改为 `#reader.md-body > * { margin-inline: auto }`，以 id 优先级压过元素 margin 简写。
- `win_chrome.apply_round_region` 增加 Win32 `IsZoomed(hwnd)` 判定；最大化时清除区域并 `RedrawWindow`。

**规格**：`specs/04` R-04-06、`specs/01` R-01-07。

**是否已同步代码**：**是**（`app.css`、`win_chrome.py`）。

**验证**：实机最大化截图；未构建、未跑测试脚本。

---

## 2026-11-05（阅读字体可选 · 已同步代码）

**背景**：用户希望自己试字体（含楷体），并保留四主题；黑体不作为主选项。

**规格变更**：
- `specs/00`：新增阅读字体可选列表与默认 `auto` 语义。
- `specs/04` R-04-04：`font.reading_family` 与 `--reading-font` 唯一源 `theme.py READING_FONTS`；`font.size/family` 仅编辑层。
- `specs/05` R-05-12：`set_ui_meta` 增加 `readingFonts/readingFont/readingFontCss`；事件 `readingFont(id)`。
- `specs/06` R-06-09：新增 `font.reading_family` 配置，默认 `auto`，非法值回落。

**依据**：用户 2026-11-05 指令（做字体选择，楷体也放入，供自己试）。

**是否已同步代码**：**是**（`theme.py`、`config.py`、`main.pyw`、`app.js`、`app.css`、`main_window.py`；字体经 `set_ui_meta` 下发，无需新增桥方法）。

**验证**：静态检查 + 实机切换；未构建、未跑测试脚本。

---

## 2026-11-05（技术文档模式排版 A+B · 已同步代码）

**背景**：技术文档模式太窄、表格要横向拉、短文档/长文档目录行为不合适，自动判别也会把技术文档误判成书卷。

**规格变更**：
- `specs/00`：文档模式宽度改为**屏幕宽 2/3 上限**；段落 1em；表格全宽/自动列宽/单元格换行；长文档目录规则。
- `specs/03` R-03-05：`detectDocMode` 升级为“代码/表格优先 + 标题/列表/行内代码/链接特征 + 小说结构排除”；R-03-09 增第六项后处理“表格外层 `.table-wrap`”。
- `specs/04` R-04-06：文档模式版心 `min(--doc-max-width, 100%)`；表格必须外包滚动容器，禁止 `table{display:block}`。
- `specs/05` R-05-12：`set_ui_meta` 增加 `docMaxWidth`。
- `specs/06` R-06-07：auto 目录在文档模式下按 `DOC_TOC_MIN=6` 判断，长文档显示、短文档隐藏。

**依据**：用户 2026-11-05 拍板（A+B；正文最大宽度屏幕 2/3；短文档无目录、长文档有目录；表格自适应并到上限换行）。

**是否已同步代码**：**是**（`app.css`、`reader.js`、`toc.js`、`app.js`、`main.pyw`）。

**验证**：静态检查 + 本地实机文档查看；未构建、未跑测试脚本。

---

## 2026-11-05（PhotoMM 外壳视觉对齐 + 启动尺寸 + 版心加宽 · 已同步代码）

**背景**：用户认可 PhotoMM 的圆角窗口与菜单质感，要求外壳跟随 PhotoMM、内容仍用自己的排版并适当加宽；同时解决启动铺满桌面。

**规格变更**：
- `specs/00`：外壳**结构/尺寸**对齐 PhotoMM（标题栏 44px、菜单/侧栏 14px、10px 圆角 + Win10 2px 外缩）；**配色仍由原四主题决定**；版心 36em/40em/42em → 42em/46em/46em。
- `specs/01` R-01-07：恢复 Win10 `SetWindowRgn` 区域圆角，最大化清区域；启动始终普通窗口，尺寸夹取屏幕 90% 内；保存最后正常尺寸，不保存最大化尺寸。
- `specs/04` R-04-07：外壳配色跟随内容主题；外壳 token 统一为 `--shell-*`，由 `theme.py shell_vars(theme_id)` 经 `setUIMeta` 下发；`ui_theme` 只管 DWM/Mica。
- `specs/05` R-05-12：`set_ui_meta` 载荷增加 `shellVars`。
- `specs/06` R-06-08：`window.maximized` 列为死字段，不读、不主动写入；默认 1200×800。
- `specs/03` 目录行高：`TOC_ROW_H` 27 → 36px，与新的 `.toc-item` 固定高度一致。
- `specs/04` R-04-06：滚动容器必须全宽；版心移到 `.md-body > *` / `.cm-content`，修复滚动条停在版心右缘的问题。

**依据**：用户 2026-11-05 拍板（圆角与外壳尺寸跟随 PhotoMM、内容宽度取稳妥值、永远普通窗口启动）。

**是否已同步代码**：**是**（`win_chrome.py`、`main.pyw`、`actions.py`、`config.py`、`theme.py`、`app.css`、`app.js`、`toc.js`）。

**验证**：仅静态核对与 `tools/specs_check.py`；**未构建、未运行测试脚本**（按铁律三）。

---

## 2026-11-02（文档对齐审计 + 1.0.4 打包 + 便携运行时修复 · 已同步）

**背景**：用户要求重新打包 EXE，并仔细核对文档是否与实现对齐（历史多次脱节）。

**文档对齐审计（specs/00~07 全量扫描 325 处 `文件:行号` 引用）**：
- **越界引用 = 0**（其余「缺失文件」为第三方库 `clr_loader/tkwebview2/webview`、根测试脚本、`docs/sync.py`/`registry.py` 等历史条目，属正常）。
- **内容口径已修正**：`specs/00` 可维护性行「单文件 <400 行」已失真（实测 main.pyw 628 / web_client 486 / app.js 676 / reader.js 1125 / toc.js 337），改为 ⚠️ 并标注实际行数；性能行补充「F2 对 >20 万字符书卷按 R-03-14 禁用」；功能表新增 F24 应用外壳现代化。
- **已知残余**：因本轮 `main.pyw`（+~180 行）与 `app.js`（+~240 行）变长，部分内联行号已偏移（如 `_on_web_event` 117→279、`_update_status_tail` 345→546），规则内容仍正确、符号名可信；行号需后续统一重排（待办）。
- 建议：`tools/specs_check.py` 仅做符号级校验，行号漂移不拦截；后续可增「行号越界」检查。

**引用规范（用户拍板 B）**：`AGENTS.md` 新增「代码引用规范」——`specs/` 代码依据统一写「`文件` `符号名`」，历史行号以符号名为准；`tools/specs_check.py` 新增 `check_line_refs()`，「行号越界」直接阻止提交。本轮新增/改写规则（R-01-07/R-04-07/R-05-02/R-05-12/R-06-08/R-03-14）均已用符号引用。

**去行号化（2026-11-02，用户拍板）**：`specs/00~07` 中所有 `文件:行号` 已批量替换为「`文件`/符号名」（含 `py/js/css/html/iss/cs/md` 等扩展，200+ 处）；`tools/specs_check.py` 新增 `check_no_line_refs()`——specs 里**再出现 `文件:行号` 即阻止提交**，从机制上根治“代码一改文档就脱轨”。`specs/00` 仅保留 `4.5:1`（对比度，非引用）。

**打包（1.0.3 → 1.0.4）**：
- `src` → `dist-app\MDViewer\app` 同步：文件哈希比对仅 `assets\mdviewer.ico` 差异（符合 D-03）。
- 版本号 `installer\mdviewer.iss` + `CHANGELOG.md` 升 1.0.4。
- **便携运行时修复**：`import clr` 曾报 `Failed to resolve Python.Runtime.Loader.Initialize`；根因为运行时 `pythonnet/clr_loader` 文件带 MOTW/污染。用系统 `pythonnet`/`clr_loader`/`clr.py` 覆盖并对 `dist-app\MDViewer` 全量 `Unblock-File` 后，`CLR_OK`、`have_runtime=True`、窗口可启动。
- ISCC 生成 `dist-app\MDViewerSetup-1.0.4.exe`（220 MB，`Successful compile`）。

**规格**：`specs/00` 口径修订（F24/可维护性/性能）。

**是否已同步代码**：**是**（本批为文档 + 打包配置，无业务逻辑改动）。

---

## 2026-11-02（外壳细节定稿：无边框主题色铺满 + 自绘边缘缩放 + 拖动/双击修复 + 轮询 40ms · 已同步代码）

**背景**：真实运行 + 用户目视反馈逐步定稿外壳细节。

**变更**：
- **外圈白/黑边**：定位为 Tk 顶层 wrapper 的**窗口类背景刷子默认白色** + 系统边框；改为 `GWL_STYLE` 去 `WS_CAPTION|WS_THICKFRAME|WS_BORDER`，并把 `GCLP_HBRBACKGROUND` 设为主题背景色 → 外圈以主题色铺满、无突兀边。
- **自定义边框时序/句柄**：`_hwnd()` 用 `GetAncestor(GA_ROOT)` 取真顶层、`after(180ms)` 映射后套用；修前用 `GetParent`/内层句柄导致「系统标题栏+自绘标题栏」两条（真实截图发现）。
- **补常量**：`win_chrome.WS_THICKFRAME` 未定义导致 `NameError` 被静默吞、去边框失效（已补）。
- **边缘缩放**：去 `WS_THICKFRAME` 后新增 8 个自绘边缘/角落把手 + `App._win_resize`（GetWindowRect/SetWindowPos 实时缩放），可自由拖边改大小；系统 Aero 贴边不支持。
- **拖动/双击**：标题栏按下即系统移动循环；双击第二下不发起拖动（`dblclick` 走最大化/还原），修复“重复双击放大缩小会卡”。
- **拖动启动延迟**：主桥轮询 `_POLL_MS` 120 → **40ms**（R-05-02 同步），抓取更跟手。

**规格**：`specs/01 R-01-07` 重写为无边框/主题色铺满/自绘缩放/拖动双击；`specs/00` 外壳补窗口实现说明；`specs/05 R-05-02` 轮询 40ms。

**验证**：`smoke` PASS、`specs_check` PASS、probe9（标题栏3按钮/最大化 normal↔zoomed/去 caption style=0x160b0008/命令面板/深色跟随）全 PASS；PrintWindow 边缘采样为主题色（顶37/左30）。完整回归见收尾。

**是否已同步代码**：**是**。

---

## 2026-11-02（应用外壳现代化 · 第二/三期：无边框自绘标题栏 + 命令面板 + 深色跟随 · 已同步代码）

**第二期（无边框 + 自绘标题栏）**：
- 新增 `src/ui/win_chrome.py`（ctypes/DWM）：去系统标题栏但**保留 `WS_THICKFRAME`**（系统缩放/贴边/阴影/无障碍仍在）、`DwmExtendFrameIntoClientArea`、深色标题栏 `DWMWA_USE_IMMERSIVE_DARK_MODE`、Win11 条件圆角/Mica、Win10 `SetWindowRgn` 圆角近似、拖动/最小化/最大化/关闭。
- `app.html/app.css/app.js`：自绘标题栏（图标/标题/菜单/窗口按钮 + `data-drag` 拖拽区、双击最大化）；`web_client.set_window_title`；`main.pyw` 窗口控制事件（windowMin/Max/Close/Drag）与标题同步。

**第三期（命令面板 + 深色跟随 + 动效）**：
- `app.html/app.css/app.js`：`Ctrl+K` 命令面板（模糊筛选/上下键/回车执行）；菜单/面板淡入动效。
- 外壳独立 `--shell-*` token + `body.shell-dark`：`layout.ui_theme = system|light|dark` 控制外壳深色跟随（内容排版不变）；Win11 Mica 条件启用。

**验证**：`smoke` PASS、`integration` 8/8、`perf` OPEN<2s、`specs_check` PASS、UI 探针 8/9 全 PASS（标题栏 3 按钮、`data-drag`、标题同步、最大化 normal↔zoomed、去 `WS_CAPTION` 生效 style=0x56000000、命令面板 29 命令/筛选/关闭、深色跟随 appbar rgb(32,33,36)）。

**真实截图复核（2026-11-02）**：启动真实 App 用 `PrintWindow` 抓图，发现「系统标题栏 + 自绘标题栏」**两条**——根因 `_hwnd()` 用 `GetParent` 只取到 Tk 内层窗口、且窗口未映射时 `GetAncestor(GA_ROOT)` 返回 0，导致「去标题栏」加到了错误句柄。修正：`_hwnd()` 改用 `GetAncestor(GA_ROOT)` 稳健上溯；自定义边框改为**窗口映射后 `after(180ms)` 套用**。复测：真实窗口只剩一条自绘标题栏，最大化 normal↔zoomed、style=0x56000000。

**是否已同步代码**：第二/三期**已同步**。

---

## 2026-11-02（应用外壳现代化 · 第一期：页面内菜单栏 + 状态栏 · 已同步代码）

**背景**：用户要求应用外壳（标题栏/菜单/状态栏）向主流桌面软件看齐，内容排版不动；确认 5 条方向后按铁律二先改规格。

**规格变更**：
- specs/00 新增「应用外壳视觉法（现代桌面范式）」+ 数值表；旧「平面/禁阴影/禁渐变」条款限定为**内容区**。
- specs/04 新增 **R-04-07**（系统主题跟随 + 外壳 token）。
- specs/01 新增 **R-01-07**（窗口外壳/自绘标题栏 + `native` 降级）。
- specs/05：R-05-05 事件集合登记 `theme/readingMode/tocMode/help/about`；新增 **R-05-12**（`set_status`/`set_ui_meta` 下行 + 事件）。
- specs/06 新增 **R-06-08**（`window.chrome`、`layout.ui_theme`）。

**代码（第一期）**：
- `app.html` 增 `#appbar/#menubar/#statusbar`；`app.css` 外壳样式；`app.js` 菜单渲染 + 状态栏 + `setUIMeta/setStatus`。
- `web_client.py` 增 `set_status/set_status_temp/set_ui_meta`；`statusbar.py` 增 `bind_page()` 转发页面状态栏（调用点零改动）。
- `main_window.py` 按 `window.chrome` 选自绘/原生外壳（原生菜单/状态栏仅 native 时挂载）；`main.pyw` 下发 UI 元数据 + 新增 5 类外壳事件；`config.py` 增 `window.chrome`、`layout.ui_theme`。

**验证**：`smoke` PASS、`integration` 8/8、`perf` OPEN 1837ms(<2s)、`specs_check` PASS、UI 探针8 全 PASS（菜单 5 项 / 状态栏 24px / 菜单切换 / 主题切换 / native 回退）、功能探针 1–7 全过。

**是否已同步代码**：第一期**已同步**；第二期（无边框自绘标题栏）、第三期（命令面板/动效/Win11 Mica）**未做**。

---

## 2026-11-02（完整测试驱动修复 · BUG-1~6 · 已同步代码）

**背景**：用户要求「完整测试」，实测发现 6 处缺陷（1 个 P1 产品漏洞、2 个目录语义缺陷、3 个次要/文档缺陷），按铁律二「先规格后代码」同批修复。

**变更 1 · 规格 03**
- R-03-14：由「只拦 F2/菜单」改为「必须拦**所有进入编辑态的交互入口**（F2/菜单/Ctrl+F·Ctrl+H）」，并补 2026-11-02 补漏说明（`runCmd("find")` 曾绕过守卫）。
- R-03-10 性能约束③：删除过时的「`TOC_MAX_ITEMS=400` 不建 DOM、提示条目过多」，改为「`TOC_MAX_ITEMS=200` 目录窗口化」，与 R-03-10「目录窗口化」条及 `toc.js` 对齐。

**变更 2 · 规格 06（R-06-07）**
- 明确 `toc_mode` 三值语义（auto/always/never）与优先级（manual > toc_mode > auto）。
- `manual` 改为三态 `{true,false,null}`：手动隐藏只作用于当前排版模式（模式切换复位），修前 `setTocVisible(false)` 置 null 导致书卷模式立即复现。
- 启动下发尊重 `toc_visible=false`（无手动覆盖时直接隐藏）。

**变更 3 · 规格 02（R-02-08）**
- 会话恢复补充「恢复 `active_tab`（按实际存在文件顺序，越界回退 0）」。

**变更 4 · 代码**
- `app.js`：新增统一入口 `enterEditor()`，`runCmd("find")` 改走守卫（BUG-1：776K 小说 Ctrl+F 实测 ~875ms 卡顿）。
- `toc.js`：`render()` 重建时使 `_rowIndex` 缓存失效（BUG-2：切到行数相同文档目录高亮丢失）；`manual` 三态 + `tocMode` + `setTocMode`（BUG-3/5）。
- `web_client.py`：新增 `set_toc_mode` 桥方法。
- `main.pyw`：启动下发 `toc_mode`；`_init_content` 恢复 `active_tab`（BUG-4）。

**变更 5 · 收尾 3 项（2026-11-02 追加）**
- 状态栏「章/卷」上报口径：`currentSection()` 只把 `kind=volume/chapter` 当章卷，纯文本小说提升的书名 h1（`kind=heading`）不再显示为「章」（specs/03 R-03-10）。
- `toc_mode` 菜单入口：「视图 → 目录显示模式」（auto/always/never），`App.set_toc_mode` 持久化并下发（specs/06 R-06-07）；菜单选择时清除 `manual` 覆盖令其立即生效（补测发现：手动隐藏后选「始终显示」曾被 manual=false 压住）。
- 清理 `reader.js` 死变量 `titleDone`。

**依据**：用户 2026-11-02「完整测试 + 修复完整」授权；探针实测证据见本轮排查报告（BUG-1 875ms、BUG-2 TOC active=[]、BUG-3 hide 后 refresh 复现、BUG-4 active_index=2≠0）。

**是否已同步代码**：**是**（同批落地，待回归测试复核）。

**回归**：`smoke_app.py` SMOKE_PASS、`test_bridge_integration.py` INTEGRATION_PASS=True、`perf_baseline.py` exit=0、`tools/specs_check.py` PASS；功能探针复测见下条结果。

---

## 2026-11-02（深色版图标统一 + 超大书卷禁用 F2 · 已同步代码）

### 一、图标统一为深色版（用户指定）

**变更**：全部使用 `md-editor-icon-dark.svg`（#1A1B1E 底 / #F7F6F3 的 M / #4C7BFF 的 D）。
· 新增 `md-editor-icon-dark-small.svg`（16–48px 专用：M 笔画加粗、D 镂空孔放大）；
· 重新生成 `mdviewer.ico`（7 尺寸 16/24/32/48/64/128/256，108,514 字节）；
· 修正工具链引用：旧文件名 `mdviewer-icon*.svg` 已不存在，
  同步更新 `render_svg.sh` / `build_ico.py` / `build_exe.bat`；
· 实测 `render_svg.sh` 重新跑通（7 个尺寸全部生成）。

### 二、超大书卷禁用 F2（用户授权，规格 R-03-14）

**根因（实测）**：776K 字符小说切到编辑态，
**第二次**耗时 **636ms**（首次仅 72ms）。
分段测量已排除嫌疑：`anchorLineFromReader` 2ms、`view.setState` 1ms、首帧渲染 72ms。
真因是 **CodeMirror 首次真正布局全部 10,690 行**的固有开销 —— 与文件长度直接相关，**非本项目逻辑缺陷**。

**修复**：新增规则 R-03-14 —— 文本 > `F2_EDIT_MAX_CHARS=200_000` 字符且为书卷模式时，
拒绝 F2/菜单切换，保持阅读态，状态栏提示「文档过大，暂不支持编辑（N 万字）」。
文档模式不受限（技术文档标题少、行数少）。

**实测**：
| 场景 | 结果 |
|---|---|
| 776K 字符小说按 F2 | **0ms 拒绝**，保持阅读态，提示可见 |
| 小文档按 F2 | 正常切到编辑态 |

**回归测试**：`test_bridge_integration.py` INTEGRATION_PASS=True（8 项全过）。

**是否已同步代码**：**是**。

---

## 2026-11-02（目录滚动卡顿 · 三处全量开销 · 已同步代码）

**现象（用户真机反馈）**：目录**能滚了但卡卡的**。

**根因** 滚动时每帧都在做三件全量工作：
① `windowize()` 每次滚动都 `innerHTML = ""` + 重造几十个节点 ——
   而滚动每 ~27px 触发一次，等于每移一行就整表重建；
② `syncActive()` 遍历 `_rows`（256+ 条）线性找目标行，每帧都跑；
③ `syncActive()` 无条件调 `getBoundingClientRect()` 触发布局，且对每个节点 `classList.toggle`。

**修复**：
· `windowize`：窗口未跨过「一屏 1/3 缓冲」时**直接返回**，不重建；
· `syncActive`：① 建 `id→行号` 映射缓存（`_rows` 变化时失效重建）；
  ② 当前章 id 未变则跳过（除非窗口刚重绘）；③ 只对目标项 `classList.add`，先移除上一个 `_activeEl`；
  ④ 只在需要自动跟随时才读一次布局。

**实测**：连续 200 次滚动事件（0 → 5373px）总耗时 **2ms**，DOM 重建 **0 次**，
最终位置正确、scrollHeight 稳定 7005。

**回归测试**：
| 脚本 | 结果 |
|---|---|
| `test_bridge_integration.py` | INTEGRATION_PASS=True（8 项全过） |

**是否已同步代码**：**是**。

---

## 2026-11-02（标签栏消失 + 目录不可滚 + F2 失效 · 已同步代码）

**用户真机反馈三条**：① 小说左边目录**不能滚动**；② **F2 切换两次后失效**；③ **标签栏没了**
（高亮跟随、文档模式隐藏、切标签不窜 —— 已确认正常）。

**根因 ①：标签栏被挤出视口**
  `body` 不是 flex 容器，`#tabbar`（36px）与 `#stack`（`height:100%`）相加 = **136%**，
  `body{overflow:hidden}` 把溢出的部分裁掉 —— 标签栏因此不可见。
  **修复**：`body` 改 `display:flex; flex-direction:column`，`#stack` 改 `flex:1; min-height:0`。
  **实测**：`tabbarH=36 + stackH=827 = bodyH=863`，`overflow=false`，标签栏正常显示。

**根因 ②：目录滚不动**
  两个叠加原因：
  · `TOC_ROW_H=24` 与 `.toc-item` 实测 **27px** 不符 —— 占位高度算错，滚动位置漂移；
  · 更关键：用户手动滚目录后，`syncActive()` 立刻检测到「当前章不在窗口内」
    又把目录**强行拉回**当前章位置 —— 表现为「怎么滚都弹回去」。
  **修复**：行高改为 27；`syncActive` 增加 `fromSidebar` 参数 + `_userScrolledAt` 时间戳，
  `USER_GRACE_MS=1200` 内不因正文滚动而回拉目录。
  **实测**：`scrollTop` 可从 6142 滚到 2000，`scrollH=7002 > clientH=827`。

**根因 ③：F2 两次后失效（双触发抵消）**
  JS 侧 `app.js` 全局 keydown 处理 F2 → `toggleMode()`；
  同时 Tk 侧 `main_window.py` 也绑定了 `<F2>` → `web.toggle_mode()` → 再调一次。
  **两次切换互相抵消**，表现为「按 F2 没反应」。前两次看似正常是时序巧合。
  **修复**：Tk 侧 `_on_f2` 加 **150ms 防重入守卫**（`monotonic` 时间戳），
  同一次按键被 JS 处理过则丢弃，并 `return "break"` 阻止 Tk 继续传播。

**验证**（浏览器加载真实 `app.html`）：
| 项 | 结果 |
|---|---|
| `toggleMode()` 连调 4 次 | 编辑/阅读交替正确（ed/rd 的 hidden 正确翻转） |
| 派发真实 F2 `KeyboardEvent` 3 次 | 三次全部翻转，`defaultPrevented` 均为 true |
| 布局 | `tabbarH=36 + stackH=827 = bodyH`，无溢出 |
| 目录滚动 | 可从 6142 滚到 2000，scrollH > clientH |

**回归测试**：
| 脚本 | 结果 |
|---|---|
| `test_bridge_integration.py` | INTEGRATION_PASS=True（8 项全过） |

**待验证**：F2 的双触发是推测（Tk 与 JS 各处理一次）。修复用了时间窗去重，
**真实窗口下需用户复验** —— 若仍失效，则根因不同，需重新排查。

**是否已同步代码**：**是**。

---

## 2026-11-02（文档模式目录未隐藏 · 启动下发污染 manual · 已同步代码）

**现象（用户真机反馈）**：文档仍显示左侧目录栏 —— 按 `toc_mode:auto` 的规定，
文档模式应隐藏目录。

**根因**：启动时 `main.pyw:92` 下发 `set_toc_visible(toc_visible)`，
而 JS 侧 `setTocVisible(true)` 会把 `manual` 置为 `true` 并写 localStorage。
但 `manual=true` 的语义是「**用户手动强制显示**」（粘性），
于是 `shouldShow()` 直接 `return true`、**跳过 auto 判定** ——
启动时的配置下发被误当成「用户点了显示」，文档模式从此永远显示目录。

**更糟的是**：这个错误状态被持久化到 localStorage（键 `mdv.toc.manual`），
**重装/重启都无法恢复**，因为每次启动又会再次写一遍。

**修复 ①（语义分离）**：新增独立初始化通道 `initTocVisible(defaultVisible)`，
只设显示状态、**不写 manual**；决策顺序为「手动显示(true) 优先 → 否则 auto 判定」。
Python 侧新增 `web_client.init_toc_visible()`，启动改走该通道；
菜单 / `Ctrl+Shift+O` 仍走 `set_toc_visible()`（用户手动，粘性）。

**修复 ②（清除被污染状态）**：localStorage 键由 `mdv.toc.manual` 升级为 `mdv.toc.manual.v2`，
并在 `initToc` 里主动 `removeItem` 旧键 —— 旧值自然失效，无需用户手动清缓存。

**实测**（浏览器加载真实 `app.html`）：
| 场景 | 结果 |
|---|---|
| 书卷模式（纯文本卷章） | `hidden=false, visible=true, docMode=false` —— 目录显示 ✅ |
| 文档模式（含 2 表格） | `hidden=true, visible=false, docMode=true` —— 目录隐藏 ✅ |
| 手动显示后 auto 不再覆盖 | `stillShown=false` ✅ |
| 手动隐藏 | `manualHide=true` ✅ |

**回归测试**：
| 脚本 | 结果 |
|---|---|
| `test_bridge_integration.py` | INTEGRATION_PASS=True（8 项全过） |
| `smoke_app.py` | SMOKE_PASS（首次 FAIL 为会话恢复干扰，清空 session 后通过） |
| `perf_baseline.py` | OPEN 1854ms / F2 114ms / BACK 16ms / PULL 1250ms —— 与上次同噪声范围，无回归 |

**是否已同步代码**：**是**。

---

## 2026-11-01（真机反馈修正 · 章节识别 + 高亮跟随 · 已同步代码）

**起因**：用户真机测试反馈三条 —— ① 滚动时目录不高亮跟随；② 目录侧栏
「没注意看」（实际只显示了 6 条卷、无章）；③ 之前疑似卡死已消失。

**根因 ①（最严重）：250 个章全部未被识别**
  `promoteStructuredHeadings` 要求卷/章行**前后都是空行**才提升为标题。
  但《鬼探实录》的真实格式是「`第一章：诡异现场` 紧跟全角缩进正文、中间无空行」，
  实测 **250 个章行全部不满足 nextBlank，目录里 0 个章**（仅 6 个卷通过）。
  **这是 v3.0 起就存在的问题，我在阶段 0 的「准确性校验」中遗漏了** —— 当时用的
  测试文本恰好带空行，未覆盖真实格式。
  **修复**：prevBlank 必须成立（防正文误伤），nextBlank 放宽为「下一行不是另一个卷/章行」。
  **实测**：outline 6 → **256 条**（6 卷 + 250 章），字数归属正常（卷 26.7 万 / 章 3.1k）。

**根因 ②：高亮不跟随**
  修完 ① 后仍不高亮。原因：目录窗口化后只渲染 56 行，当前章（如第 79 章）
  **不在 DOM 里**，`syncActive` 只查已渲染行 → 永远匹配不到。
  **修复**：先在完整行数组 `_rows` 里定位目标行索引 → 滚动侧栏使窗口覆盖它
  → 重绘 → 再高亮。
  **实测**：0%/30%/60%/90% 分别正确高亮「鬼探实录 / 第七十九章 / 第一百五十九章 / 第二百二十九章」。

**根因 ③：打开变慢（1765ms）**
  章被正确识别后，`buildOutline` 在**渲染同步阶段**读 `h.offsetTop` ——
  此时 DOM 刚被 innerHTML 换过、布局是脏的，这一次读触发全量布局，实测 **450ms**
  （786K 字符）。这与 `anchorReaderFromEditor` 是同一类问题（第二次踩到）。
  **修复**：坐标改为 `offsetTop: 0` 占位，统一由 `remeasureOutline()`
  在 rAF 里布局稳定后回填。
  **另**：新增 `structKind` 首字符预筛（第/楔/序/引/尾/终/后/番/附/结），
  全文扫描时 99% 的行直接短路，不必每行跑 6 条正则。

**附带修正**：

  · `outlineBlockIndex` 原每次全量扫描 4822 块，而 `syncActive` 每帧都调它；
    改为复用一次性构建的 id→块 映射缓存。
  · 分块路径的字数归属不再二次调 `buildRawOffsetsFor` 重扫全文，改为扫描时直接记录 charStart。

**回归测试**：
| 脚本 | 结果 |
|---|---|
| `test_bridge_integration.py` | INTEGRATION_PASS=True（8 项全过） |
| `smoke_app.py` | SMOKE_PASS（首次 FAIL 是因会话恢复了 CHANGELOG.md，清空 session 后通过 —— 测试环境问题，非代码缺陷） |
| `perf_baseline.py` | OPEN 1765ms / F2 **118ms**（修前 172ms）/ BACK 15ms / PULL 1188ms |

**性能说明**：OPEN 1765ms 高于 v3.0 基线的 1496ms，但**旧值只识别 6 个卷、0 章**；
现识别 256 个卷章，这是功能正确性带来的必要开销，仍在 `specs/00` 的 <2s 阈值内。

**是否已同步代码**：**是**。

---

## 2026-11-01（实施计划逐项核对 · 补齐 4 处与计划不符 · 已同步代码）

**起因**：用户质疑「计划是否全做完」。逐条比对 `specs/archive/implementation-plan-v3.1.md` 后，
发现 4 处与计划不符 —— 其中 1 处是**真实 bug**，此前被我笼统的「三项全做完」掩盖了。

**① 【BUG】切标签后目录串档（计划 2.10，R-03-10 补充）**
   `MDV.outline` 是模块级变量，而 `renderReader` 从不重置它；
   `buildOutline` 仅在 `_outlineMeasured` 为假时重建。结果：切到另一标签后
   目录仍显示上一个标签的卷章。
   **实测复现**：A = 3 卷 12 章，B = 2 章；切到 B 后 `outline` 仍是 12 条、目录仍列 A 的章节。
   **修复**：`renderReader` 入口显式 `MDV.outline = []` + `_outlineMeasured = false`。
   **修复后实测**：切到 B 后 `outline` = 2 条 [B一, B二]，目录 = [序, B一, B二]，无串档。

**② 目录长表行为与计划不符（计划 2.3）**
   计划要求「>200 项只渲染可见窗」；实际实现是「>400 项整表放弃 + 显示提示」，
   导致 400–2000 项的长篇完全没有目录。
   **修复**：改为真正的窗口化 —— 树扁平化为行，固定行高 `TOC_ROW_H=24`，
   上下各预渲染 20 行，前后用等高 `.toc-pad` 占位撑出滚动范围；侧栏滚动时重算窗口。
   **实测**：300 章文档 DOM 行数恒为 56（不是 301），滚到 3000px 后窗口平移到第 105–144 章，总高守恒。

**③ 高亮语义与计划不符（计划 3.5）**
   计划要求 `HL_CAP` 改为「每次进入视口时高亮」；实际只给分块路径加了去重，
   全量路径仍是「只高亮前 500 块」，第 501 块起滚动到也永远是纯文本。
   **修复**：全量路径首屏同步高亮 + 绑定滚动补高亮（`bindFullScrollHighlight`），
   视口内未高亮的块按需补上，`data-hl` 去重，单次上限 `HL_IDLE_LIMIT=200`。

**④ 锚点实现与计划不符（计划 3.6）**
   计划要求 `anchorLineFromReader` 用「前缀和二分反查」；实际是「快照数组 + 线性扫描」。
   功能等价且已优化到 <1ms，但方案不符。**修复**：分块模式改为前缀和二分定位块，
   再在块内按大纲 `blockIndex` 查找；全量模式保留快照方案（单次布局）。

**未改项（按用户拍板 B）**：计划 1.4 `normalizePunct()` 把 `--` → `——` 的字符替换
**未实施**，因用户拍板「只做 CSS 样式层，不改写源文本」（R-03-12 禁止）—— 这是决策，非遗漏。

**回归测试（用户授权）**：
| 脚本 | 结果 |
|---|---|
| `test_bridge_integration.py` | INTEGRATION_PASS=True（8 项全过） |
| `smoke_app.py` | SMOKE_PASS |
| `perf_baseline.py` | OPEN 1498ms / F2 98ms / BACK 11ms / PULL 1174ms —— 无回归 |

**是否已同步代码**：**是**。

---

## 2026-11-01（架构遗留第二步 · tab_key 切 seq + 关闭时序修正 · 已同步代码）

**变更 ①** `src/core/session.py`：`tab_key()` 由 `return id(tab)` 改为 `return tab.seq`。
跨语言键空间由内存地址变为单调递增整数（1,2,3,…），标签关闭后 seq 作废且永不复用，
消除「id() 地址被新对象复用 → JS state.docs 旧缓冲被新标签继承」的静默串档隐患。

**变更 ②** `src/actions.py` `_do_close` 重排（R-02-02 禁止颠倒的三步）：
1. 记下 `closing_key`（闭包内统一取值，避免中途重算）；
2. 先 `set_tabs(不含该标签的列表)` → JS 按差集删除 `state.docs[closing_key]`；
   `evaluate_js` 为同步调用，返回即代表 JS 已执行完毕；
3. 再 `sess.close_tab(idx)` + `_loaded.discard(closing_key)`。
修前为「先 discard 后经 refresh_all 通知」，存在 120ms 轮询窗口期双源不一致。

**实现细节（本次踩到并修正）**：② 中传入的 `active` 标记不能直接取 `remaining[0]` ——
此时 Python session 尚未 pop，须按 `close_tab` 的同一规则（越界取末位 / 前移一位）预演，
否则 JS 侧会短暂把错误的标签标为活动页。

**测试（用户授权）**：
| 脚本 | 结果 |
|---|---|
| `test_bridge_integration.py` | **INTEGRATION_PASS=True**（8 项全过，含 close_b_back_to_a / tab_a_intact 串档检查） |
| `smoke_app.py` | **SMOKE_PASS** |
| `perf_baseline.py` | OPEN 1451ms / F2 108ms / BACK 15ms / PULL 1186ms —— 与改前（1504/93/13）同噪声范围，无回归 |

**是否已同步代码**：**是**（R-02-01 / R-02-02 迁移状态均标「已同步」）。

---

## 2026-11-01（状态失真根因修复 · 一致性检查机制 · 已同步代码）

**根因**：原本的自动同步链路是 `.githooks/post-commit` → `docs/sync.py --git` →
自动生成/归档文档并自提交。提交 2ccdbca 随 `docs/` 整体退役把钩子与脚本一并删除，
但 `git config core.hooksPath` 仍指向 `.githooks`。目录不存在 → **钩子静默失效**，
且 `specs/` 是手写 Markdown、与代码零关联，没有任何机制校验二者一致。
结果：F21/F22/F23 已交付并测试，规格却长期标 ⏳。**这不是疏漏，是结构上不可能自动更新。**

**修复（机制层）**：
① 新增 `tools/specs_check.py`：机器对照「规格承诺」与「代码实际」，双向检查 ——
   - 标 ✅ 但代码缺实现符号 → 报错；
   - 标 ⏳/未做 但代码已有实现符号 → 报错（本次真实踩到的方向，初版检查器漏了它）；
   - 标「未同步」但代码已实现 → 报错。
   只收录有唯一标志性符号的功能，宁可漏检不误报。
② 重建 `.githooks/pre-commit`（`core.hooksPath` 已有配置，无需改 git 设置）：
   一致性检查失败即**阻止提交**，强制「先改规格再改代码」（铁律二）。
   已实测：故意把 F21 改回 ⏳ 后提交被成功拦下，提示为 ASCII 以防 GBK 终端乱码。
   跳过方式仅 `git commit --no-verify`。

**修复（数据层）**：
③ `specs/00` 功能清单：F05 / F21 / F22 / F23 由 ⏳ 改为 ✅ 并写明实际实现；
④ `TODO.md`：当前版本 v3.0 → **v3.1**；性能基线行标注「2026-10-11 快照，跨机器不可比」
   并新增 2026-11-01 复测行；删除「下一步候选」中已完成的 F19；补 v3.1 收尾里程碑。

**修复（补齐计划漏项）** `src/assets/reader.js`：
⑤ **3.7 图片高度回填**：原实现完全缺失 —— `img` 异步加载撑高块后前缀和不更新，
   其后的章定位会漂移。现为每个 `img` 挂 `load`/`error` 处理器，加载后只重测该块并重建前缀和；
   已缓存完成的图（`img.complete`）主动补测。
⑥ **3.8 滚动比例**：`readerScrollRatio` 原用 `scrollHeight`（占位高度抖动导致口径不一），
   改为分块模式下取前缀和总高，与不变量④「语义位置一致」对齐。

**是否已同步代码**：**是**。

---

## 2026-11-01（性能阈值口径统一 · 已同步代码）

**问题**：`specs/00` 内存在两处互相矛盾的打开时间阈值 —— 非功能需求表写「2.3MB 打开 <2s」，
长文档性能阈值表写「≤1.5s，且不比 v3.0 的 1.23s 劣化 > 30%」。同一规格两个数字，
会让 1.50s 的实测结果同时「通过」和「超标」，规格失去裁决能力（违反 `AGENTS.md`「specs 是唯一权威」）。

**变更**：
① 阈值表统一为 **< 2s**，与非功能需求表一致（用户拍板）；
② 删除「较 1.23s 劣化 >30%」相对基准 —— 1.23s 是当年机器快照，跨环境不可比，
   v3.0 代码今日同环境实测为 1.49s，用旧值作基准会把正常版本误判为回归；
③ 新增「基准唯一性」条：两处表述必须一致，禁止再引入相对劣化百分比。

**附带修正**（`README.md`）：
① 性能数字更新为 2026-11-01 实测（1.50s / 93ms / 13ms），并补一条「超长文档可读」（分块渲染能力）；
② 主题名 `purple` 更正为 `pure` —— `src/core/theme.py` 实际主题为 paper / midnight / forest / pure，
   README 自 v3.0 起即写错（2026-11-01 首次发现，非本次改动引入）。

**是否已同步代码**：**是**（仅文档，无代码改动）。

---

## 2026-11-01（v3.1 真实样本复测 · 归因完成 · 无回归）

**样本**：用户提供的真实 `鬼探实录.md`（2,317,625 字节 / 776,210 字符 / 0 个 `#` 标题 / 6 卷 253 章，共 259 个卷章节点）。与上一轮生成样本（1977 章、3955 标题）密度相差 15 倍，即为此前疑似回归的成因。

**四版本同环境交叉对比（同一台机、同一脚本、同一真实样本）**：

| 版本 | OPEN | F2_RENDER_DIRTY | F2_TOGGLE_BACK |
|---|---|---|---|
| v3.0 基线（a5455fd，未含 v3.1 任何改动） | 1496ms | 96ms | 14ms |
| 阶段 1（442d869） | 1385ms | 92ms | 13ms |
| 阶段 2（e3bb37c） | 1500ms | 97ms | 13ms |
| 阶段 3 + 性能修正（5e4ac6f，现行） | 1504ms | **93ms** | 13ms |

**结论（推翻上一轮判断）**：现行版本 F2 93ms，v3.0 基线在同环境自身测得 96ms —— v3.1 未引入 F2 回归。

**历史记录 65ms / 1230ms 不可比**：本轮中未经任何 v3.1 改动的 v3.0 代码自身测得 96ms / 1496ms。故 `specs/00` 与 `TODO.md` 记录的 65ms / 1230ms 是当年不同机器状态下的快照，不能作为今天的验收基准；四版本间 1385-1504ms / 89-97ms 的波动才是同环境真实差异。

**其它实测**：PULL_TEXT 1168ms（优于记录的 1222ms）；`smoke_app.py` SMOKE_PASS（页面就绪 + 欢迎页渲染）；`test_bridge_integration.py` INTEGRATION_PASS=True（8 项全过：桥就绪 / 文档装载 / 保存往返 / 脏标记清除 / 双标签 / A 内容完整 / B 编辑保留 / 关闭 B 回 A）。

**遗留观察（不阻塞）**：OPEN 1504ms 略超 `specs/00` 的 1.5s 阈值 4ms，而 v3.0 基线自身为 1496ms —— 说明该阈值在当前机器上本就处于边界，非 v3.1 引入。是否调整阈值待用户决定。

**是否已同步代码**：**是**。

---

## 2026-11-01（v3.1 回归测试 · 性能修正 · 已同步代码）

**测试**：按用户授权运行 `perf_baseline.py`（铁律三已由用户放行）。仓库无版权样本，临时生成 2.3MB / 1977 章等效样本（测后删除，不入库）。

**基线对比（同一台机、同一脚本、同一 863,666 字符样本）**：

| 版本 | OPEN | F2_RENDER_DIRTY | F2_TOGGLE_BACK | PULL_TEXT |
|---|---|---|---|---|
| 阶段 2（e3bb37c） | 1151ms | 152ms | 24ms | 1325ms |
| 阶段 3 原版（04dea31） | 1182ms | 185ms | 30ms | 1322ms |
| 阶段 3 + 本次修正 | 1399ms | **153ms** | 30ms | 1314ms |

结论：阶段 3 原版把 F2 从 152ms 劣化到 185ms（+22%），本次修正拉回 153ms，**与阶段 2 持平**。OPEN 时间在三次测量间波动（1151–1399ms），属测量噪声，均优于 00 规定的 ≤1.5s。

**修正的 4 处复杂度缺陷（全部为本次测试新发现）**：
1. **`buildOutline` 的 `headingPos` 是 O(n²)**：每个标题调一次 `createRange().toString()`，3955 标题实测 **9.9 秒**。已改为与分块路径共用的「原文偏移」算法（`buildRawOffsetsFor` 泛化，全量模式传 `[全文]`），降到 **629ms**，并消除了两条路径的字数口径分叉。
2. **`remeasureOutline` 逐个 `getElementById`**：改为一次 `querySelectorAll` 建 id→offsetTop 映射 + 一次性 id→块下标映射，574ms → **11ms**。
3. **`anchorLineFromReader` 在循环条件里读 `offsetTop`**：3955 个标题 = 3955 次强制布局，实测该函数 **570ms**。改为先取快照数组（单次布局）再比较。
4. **目录条目无上限**：3955 项重建一次 234ms。新增 `TOC_MAX_ITEMS=400`，超限显示「目录条目过多（N 项），已省略」，234ms → **1ms**。

**另**：渲染后的 `remeasureOutline` 移入 `requestAnimationFrame`，避免在布局脏状态下同步读取 `offsetTop` 触发全量重排。

**待确认项已解除**（见上方「真实样本复测」条）：该差距源于生成样本标题密度过高（3955 个 vs 真实 259 个），非真实回归。
**是否已同步代码**：**是**。
---

## 2026-11-01（v3.1 长文档阅读 · 阶段 3 分块渲染 · 已同步代码）

**变更**：`reader.js` 拆为双路径——`renderFull`（≤ `CHUNK_THRESHOLD=1_000_000` 字符，与 v3.0 行为一致）与 `renderChunked`（> 阈值）。分块路径由 `blockify` → 占位容器 → `renderWindow` 增量渲染构成；`CHUNK_THRESHOLD = Infinity` 即整体回滚到全量路径。
**变更**：新增 `measureRendered` / `_recalibrate` / `blockAtY` / `rebuildPrefix` / `ensureBlockRendered` / `outlineBlockIndex`；`buildOutline` 在分块模式下改从块 raw 建索引；`currentSection` / `jumpChapter` / `scrollToHeading` 全部适配分块。
**变更**：`app.css` 新增 `.md-block` / `.md-block.md-placeholder` 占位样式；`app.js` 渲染后调 `remeasureOutline`。

**实测（WebView2，117 万字符 / 4822 块）发现并修复的 6 个缺陷**：
1. **无占位导致滚动条到不了后文**：4822 块只渲染 11 块、maxScroll 仅 3293px。已为每块建占位容器并按估算高度撑开，实测总高 1,973,467px。
2. **滚动渲染卡死**：无预算时 rAF 超时 30s。已加 `RENDER_BUDGET=60` 单帧上限。
3. **高度估算严重偏低**：初版「行数 × 32px」对 240 字符/块只估 48px，实际约 380–2200px。已改为「字符数 × 每字符像素」并由实测反推校准。
4. **同帧测量拿到过期值**：真实高度 [50,46,440,380] 但前缀和得到 [0,26,52,234]。已改为「块自报高度 `_h`」，由下一帧 `measureRendered` 统一回填，禁止同帧 `getBoundingClientRect`。
5. **分块后大纲为空**：DOM 里只有占位，未渲染标题不存在，查 DOM 建索引得到空表。已改为从块 raw 建索引（117 万字符得 422 条）。
6. **初始定位落到末章**：前缀和未就绪时 `blockAtY` 返回末块。已加就绪守卫 + 首条回落（不再回退到列表末尾）。

**实测结论**：初始定位「鬼探实录」；滚动 50% → 「第11卷 · 第1章 · 50%」；滚动末尾 → 「第20卷 · 第20章 · 100%」且「尾声」正常渲染；章节字数 2868 / 卷汇总 5.8 万，与原文一致。
**是否已同步代码**：**是**（R-03-09 迁移状态已标「已同步」）。
---

## 2026-11-01（v3.1 长文档阅读 · 阶段 2 卷/章导航 · 已同步代码）

**变更（新增）**：`src/assets/toc.js` —— 卷/章目录侧栏，数据唯一来源为 `MDV.outlineTree()`（R-03-10），不重算标题、不重算 slug；点击跳转、滚动同步高亮（rAF 节流）、章节字数显示。
**变更**：`reader.js` 新增 `buildOutline()` / `outlineTree()` / `currentSection()` / `jumpChapter()` / `scrollToHeading()` / `ensureOutline()` / `remeasureOutline()`；`STRUCT_RES` 扩至 6 条（R-03-13）。
**变更**：`app.html` 加 `#toc` 侧栏 DOM 并引入 `toc.js`；`app.css` 将 `#stack` 由 absolute 叠层改 flex（编辑层/阅读层靠 `hidden` 互斥的语义不变，R-03-02 不受影响），新增侧栏样式；`app.js` 接线 TOC 刷新、`Ctrl+←/→` 章间跳转、`Ctrl+Shift+O` 目录开关、`__drain` 携带 `section`。
**变更（Python）**：`config.py` DEFAULTS 增 `layout.toc_visible` / `layout.toc_mode`（R-06-07）；`web_client.py` 增 `set_toc_visible()`（R-05-11）；`main.pyw` 增 `_on_section`（状态栏位置）/ `_on_toc_toggle` / `set_toc_visible` 并在启动时下发；`main_window.py` 视图菜单增「目录 Ctrl+Shift+O」复选。

**实测发现并修复的 4 个缺陷**：
1. **`editor.js` 既有 bug（扩充词表后必然触发）**：`buildStructDecos` 返回 `Decoration.set(b.finish())`，而 `RangeSetBuilder.finish()` 已返回 `RangeSet`，再包一层会被当成可迭代对象展开 → `TypeError: object is not iterable`。已修为 `return b.finish()`。原 bug 因首屏极少命中卷/章行而未暴露。
2. **`offsetTop` 全 0 导致定位错**：`buildOutline()` 在渲染同步阶段被调用时布局未完成，全量索引坐标失效，`currentSection` 永远返回末章。已加 `ensureOutline()` 惰性重测 + `remeasureOutline()` 在渲染后回填。
3. **「楔子」归类错误**：初版把开篇类归 `volume`，导致其所在真实卷的子章被整体挂到「楔子」名下（第二卷 chars=0、kids=0）。已定稿为开篇/收束一律归 `chapter`（R-03-13）。
4. **同章名误高亮 + 高亮残留**：`syncActive` 原按文本相等匹配，同名章会同时高亮；且首帧不清空导致残留。已改为按 `data-id` 精确匹配 + 先全清后设。

**逃生阀语义定稿（R-06-07）**：只有「手动显示」粘性；「手动隐藏」不跨越 auto 判定，切回书卷模式自动恢复显示。实测四种场景（手动隐藏→文档→回书卷→文档下强制显示）全部符合预期。

**实测（WebView2 + 真实 app.html）**：3 卷 × 5 章长文（10290 字）——目录树层级正确、卷字数为子章之和（3.4k）、章字数 674；`jumpChapter` 前进/后退/跨卷位置准确；目录点击定位准确；滚动同步高亮无残留。
**是否已同步代码**：**是**（R-03-10 / R-03-11 / R-03-13 / R-06-07 迁移状态均已标「已同步」）。
---

## 2026-11-01（v3.1 长文档阅读 · 阶段 1 中文排版细化 · 已同步代码）

**变更**：`src/assets/app.css` 落地 R-03-12 的中文排版细则——`.md-body` 基础规则新增 `line-break: strict`（避头尾）与 `text-spacing-trim: space-first`（标点挤压），保留既有 `text-autospace: normal`；并补「`.code-wrap`/`pre`/`table`/`ul`/`ol`/`hr` 之后段落不缩进」的承接块排除规则（`:196-202`）。**零 JS 介入，`state.docs` 与 `__getTextChunk` 文本零改动**（R-03-12 禁改写源文本）。
**依据**：`specs/00` 中文排版数值表；`specs/03` R-03-12；阶段 0 计划。
**实测**：WebView2（Chromium）支持度探测——`text-autospace`、`line-break`、`text-spacing-trim` 三属性均被识别（`window.CSS` 侧读取为空串＝受支持未设值）；`hanging-punctuation` 不支持，未使用。
**是否已同步代码**：**是**（2026-11-01 已落 `app.css`；R-03-12 迁移状态已标「已同步」）。
---

## 2026-11-01（v3.1 长文档阅读 · 阶段 0 规格修订）

**变更**：按用户拍板建立 v3.1 四条机制规则——03 **R-03-09**（分块渲染阈值 `CHUNK_THRESHOLD=200_000` 与五条不变量：后处理逐块生效/不卸载已渲染块/标题与首段同组/锚点语义等价/单块 4000 字符再切，回滚开关 `Infinity`）、**R-03-10**（`MDV.buildOutline()` 为大纲索引唯一数据源，四处消费者禁自算）、**R-03-11**（章间跳转落到目标块顶部而非翻页）、**R-03-12**（中文排版 CSS 优先、**禁改写源文本**，明确禁止 `--`→`——`、`...`→`……` 与插入不可见字符）。
**变更**：00 新增「中文排版数值表」（缩进 2em / `line-break:strict` / `text-spacing-trim:space-first` / `text-autospace:normal`）与「长文档性能阈值」（2.3MB ≤1.5s 且劣化 ≤30%、10MB 首屏 ≤1s、30MB 首屏 ≤2s），功能清单补 F21 目录侧栏 / F22 分块渲染 / F23 中文排版细则。
**变更**：06 新增 **R-06-07**（`layout.toc_visible` 默认 true、`layout.toc_mode` 默认 `auto`＝书卷显示/文档隐藏，复用 03 R-03-05 的 `detectDocMode`）。
**变更**：05 新增 **R-05-11**（`setTocVisible(bool)` 走既有 `evaluate_js`，禁新建 IPC 通道；大纲数据不经桥传输）。
**变更**：02 补「大纲索引随标签作废」（并入 R-02-03 对账延伸，不新增编号）。
**依据**：用户拍板 4 项（位置显示→Tk 状态栏；标点→只做 CSS 不改字符；目录策略→auto；写入范围→切 workspace）；只读排查结论 `reader.js:111`（唯一全量瓶颈）、`app.css:193-194`（`h1 + p` 相邻选择器风险）；marked v12.0.2 实测 `lexer`/`parser` 可用。实施计划见 `specs/archive/implementation-plan-v3.1.md`。
**是否已同步代码**：否（阶段 0 只改 specs/ 与台账；阶段 1~3 待逐阶段拍板后实施）。

**准确性校验（2026-11-01 同日，按用户要求逐条核对）**：对阶段 0 全部 `文件:行号` 引用做逐行提取比对，**结论：全部引用属实**（`reader.js:111/16-17/113-122/222-228/45-81`、`app.css:117-129/189-194/163-166/84-88`、`app.js:11/105-119/280-303/313-325`、`config.py:31-40`、`main_window.py:74-93`）。同时用 Node 复刻现有算法做行为实测，发现并修正 **2 处规格自身错误 + 1 处口径缺失**：
1. **阈值口径错误（已修）**：原拟 `CHUNK_THRESHOLD=200_000` 会让 2.3MB 基线（UTF-8 中文 3 字节/字 ≈ **80 万字符**）走分块路径，与「行为与 v3.0 完全一致」自相矛盾。改为 **`1_000_000`**，并在 R-03-09 写明「基线例外」；00 性能表补「渲染路径」列与字符口径。
2. **目录 auto 误判（已修）**：实测 `detectDocMode` 的「围栏+表格 ≥ 2」会把**含 2 个表格的小说**判为文档模式 → 目录被隐藏。03 R-03-05 阈值不改（不属本次范围），在 06 R-06-07 补「已知误判 + 逃生阀」：手动设置 `toc_visible` 后不被 auto 覆盖。
3. **结构识别缺口（已补）**：实测「楔子/序章/序幕/尾声/终章/番外/后记」全部识别为 `null`（`reader.js:24-36` 仅覆盖第X卷/部/章/节/回）。新增 **R-03-13**，并入阶段 2 实施，00 同步标注覆盖缺口。

**是否已同步代码**：否（同上；本轮为规格自校，未动业务代码）。

<a id="m-2026-10"></a>
## 2026-10-26

**变更**：建立 `specs/` 体系——新增 7 个主规格（01 启动、02 文件与标签生命周期、03 双态与排版、04 主题、05 桥协议、06 配置、07 导出与复制），并将《功能地图与风险点排查.md》修订版移入 `specs/archive/`。
**依据**：用户 SDD 第二步指令；入参为确认的排查报告。
**是否已同步代码**：否（仅写 specs，业务代码未改）。

**变更**：跨语言主键决策——采用方案 A：Python 维护单调递增 `tab_seq` 为唯一跨语言主键，`id()` 仅作 Python 内部键，桥上统一传 `tab_seq`，JS `state.docs` 键即 `tab_seq`（写入 02 R-02-01）。
**依据**：排查报告 R2 + 用户拍板前置决定。
**是否已同步代码**：否（当前代码仍用 `id()`，迁移在执行阶段）。

**变更**：桥分块权威值定为 `_CHUNK=100_000`；`app.js:4` 注释“256K”须与常量一致（写入 05 R-05-01/R-05-08）。
**依据**：排查报告 R1-③ + 用户拍板。
**是否已同步代码**：**是**（2026-10-26 已改 `app.js:4` 注释 256K→100K；见「第四步演练」条）。

**变更**：死字段规则——`preview_ratio`/`sidebar_visible`/`view_mode` 执行“不读、不再写、不主动删用户已有键”（写入 06 R-06-02）。
**依据**：排查报告 R4 + 用户拍板。
**是否已同步代码**：否（当前 `save` 仍为覆盖式合并，待改保留式）。

**变更**：08-安装与关联注册 **暂缓**——`installer` 未验证，暂不建对应规格。
**依据**：用户指令 + 排查报告 §7（installer `*.cs`/`*.iss` 未读内部，`mdviewer_reg` 失败模式待确认）。
**是否已同步代码**：N/A（规格未建）。

---

## 2026-10-26（补充 · 对齐确认骨架）

**变更**：按用户确认骨架对齐 7 个主规格——02 强化 `tab_seq` 宪法级主键与双源对齐、补 R-02-06（R6 编码回写不得丢 BOM：沿用读取编码/保留 BOM/探测失败报错，禁止 `actions.py:75` 无差别强制 utf-8）；01 合并 STA+CWD 与 `__appReady` 唯一信号；03 补术语统一“编辑↔阅读”禁“预览”（R-03-08）；05 补禁止桥旁路通道（R-05-09）+ 回调按 `tab_seq` 匹配（R-05-10）；06 补 DEFAULTS 只含 v3 字段（R-06-02）；07 补 plain_text 正则唯一（R-07-03）。
**依据**：用户确认骨架；排查报告 R1-R9。
**是否已同步代码**：否（业务代码未改、未跑测试）。

---

## 2026-10-26（补充 · 第三步 确立铁律）

**变更**：更新根目录 `AGENTS.md` 为 SDD 执行入口——置顶三条铁律（先查后改 / 先改规格再改代码 / 严禁私自跑测试），明确 `specs/` 为唯一权威、`docs/` 旧体系降为历史参考（不以之为准），固化第四步标准动作（读 AGENTS+specs → 只读排查 → 用户拍板 → 先改规格再改代码 → 更新 changelog）。保留原构建命令与保留资产，测试脚本加铁律三授权标注。
**依据**：用户 SDD 第三步指令。
**是否已同步代码**：N/A（仅改工程规范入口，业务代码未动、未跑测试）。

---

## 2026-10-26（补充 · 02 审校修订）

**变更**：02 审校修订——R-02-02 补关闭时序可执行顺序（① 记 tab_seq → ② 发关闭通知令 JS 删 `state.docs[tab_seq]` → ③ Python 再 `_loaded.discard` 并移 session，禁止先 discard 再通知），依据补 `web_client.py:183`(set_tabs)/`:196`(send_text)/`app.js:219,241,245`；R-02-08「上限 8 个」补出处 `main.pyw:109`（`open_tabs[:8]`），核实为真约束（非臆测，未删）；R-02-01 术语统一「标签标识符」并钉死「tab_seq 只增不减、不复用」；`【注】` 改为 `**迁移状态**` 格式。
**依据**：审校。
**是否已同步代码**：否（仅改 specs，业务代码未同步）。

## 2026-10-26（补充 · 05 审校修订）

**变更**：05 审校修订——开头加术语约定「本规格『标签标识符』= 02 R-02-01 的 tab_seq，不使用 tab_id 一词」；R-05-07 与 02 R-02-01 的「桥上所有 tab_id」改为「桥上所有标签标识符一律传 tab_seq（不存在名为 tab_id 的独立概念；历史代码若有 tab_id 参数，其值必须等于 tab_seq）」；R-05-02 行号核实改为 `web_client.py:32-38`（_CHUNK 在 :32，勿漏）；R-05-04 `:365-372` 核实为 `_on_ready_msg` 的 `_early` 补发逻辑（确认无误，保留）；R-05-05 加限定句「本节仅定义事件名与通道；各事件业务语义归 02/03/07，05 不重复定义其行为」；`【注】` 改为 `**迁移状态**` 格式。
**依据**：审校。
**是否已同步代码**：否（仅改 specs，业务代码未同步）。

---

## 2026-10-26（补充 · 06 审校修订）

**变更**：06 审校修订——R-06-01 加限定句「原子写只保证不损坏文件，不保证不丢键；是否保留用户已有键由 R-06-03③ 的保留式合并单独约束」；R-06-05「上限 10」核实为真（`actions.py:225` 的 `recent[:10]`），补去重 `:223-224`、有 path 才记 `:221`、菜单刷新 `:227` 的确切行号；R-06-01/04 行号核实（`:58-98`=原子写+load+save，`:76-87`=load、`:90-98`=save）；R-06-06 加「与 02 咬合」：session 上限只在 02 R-02-08、recent_files 以 06 R-06-05 为源；`【注】` 改 `**迁移状态**`；R-06-05 待确认改引 `.md-viewer-config.json:25`。
**依据**：审校。
**是否已同步代码**：否（仅改 specs，业务代码未同步）。

## 2026-10-26（补充 · 02/01/03/04/07 审校修订）

**变更**：02——R-02-02 关闭时序（①记 tab_seq → ②发通知令 JS 删 `state.docs` → ③再 `_discard`+移 session，禁先 discard 再通知）、依据补 `web_client.py:183`(set_tabs)/`:196`(send_text)、`app.js:219,241,245`；R-02-08「上限 8 个」出处 `main.pyw:109`（`open_tabs[:8]`），并加「单一真相」：session 上限在 02、recent_files 以 06 R-06-05 为源。01——R-01-04 删「最多 8 个」改「上限见 02 R-02-08」，行号改为 `main.pyw:100-104`（命令行）/`:107-117`（会话恢复+欢迎）/`:73-74`、`:323-328`（`_auto_register`），纠正 `:73-74` 非命令行参数。03——R-03-04 同源写明「引用同一实现」（`editor.js:67` 调 `reader.js:39-41` 的 `structKindOf`，基于 `STRUCT_RES`/`STRUCT_MAX_LEN`）；R-03-05「≥2」核实 `reader.js:106`。04——新增 R-04-05（前端与导出只消费 `css_vars`，禁写死主题色；`app.css` 十六进制为首帧兜底）；R-04-02 补「新增主题须同步 `THEMES`+`css_vars`+导出 hljs 三处」。07——R-07-02 slug 同源统一为「双份实现+两端行号+changelog 登记」（`reader.js:11-14`、`export.py:49-52`）。
**依据**：审校。
**是否已同步代码**：否（仅改 specs，业务代码未同步）。

## 2026-10-26（验收材料）

**变更**：新增 `specs/风险覆盖对照表.md`（R1–R9 → 规格/规则编号，R8 标注「08 暂缓，changelog 有记录」，附规则计数 47 条）。
**依据**：用户验收要求。
**是否已同步代码**：N/A（文档）。

## 2026-10-26（补充 · AGENTS.md 例外条款）
变更：AGENTS.md 增补——docs/plans/implementation-plan.md 明确为 docs/ 降级后唯一例外，仅作进度追踪、不作行为依据；顶部进度台账说明同步加注。
依据：审校。
是否已同步代码：N/A（仅工程规范入口，业务代码未动）。

---

## 2026-10-26（第四步演练 · 桥分块注释）

**变更**：`app.js:4` 注释「内容按 256K 字符分块」改为「内容按 100K 字符分块」，与 `_CHUNK = 100_000`（`web_client.py:32`）一致；仅改注释，未动任何逻辑。05 R-05-01 迁移状态记为已消除。
**依据**：用户拍板（第四步演练）；R-05-01/R-05-08；D2。
**是否已同步代码**：**是**（`src/assets/app.js:4`）。

---

## 2026-10-26（第四步演练 2 · 清理 AGENTS.md 孤立括号）

**变更**：删除 `AGENTS.md` 末尾 `:130-131` 两个孤立全角右括号 `）`（手工编辑残留；删除前全文件 `（`=44/`）`=46，删除后 44/44 平衡）。仅删这两行，未动其它内容；文件由 131 行变为 129 行。
**依据**：用户拍板（第四步演练 2）。
**是否已同步代码**：N/A（仅工程规范；AGENTS.md 非业务代码）。

---

## 2026-10-26（第四步演练 3+4 · 文档漂移 D1/D7）

**变更**：D1——`src/core/session.py:5` 与 `:23` 的「ui 层 Tk Text 控件」改为「浏览器前端 assets/app.js 的 state.docs」（docstring 与行内注释同步修正；`:6` 的 cursor 未动，留待 R-02-04）。D7——`src/ui/welcome.py:15`「编辑 ↔ 预览」→「编辑 ↔ 阅读」、`:22`「在编辑和预览之间切换」→「在编辑和阅读之间切换」。仅改文字，未动逻辑；`theme.py`/`web_client.py` 的技术用法未动。
**依据**：用户拍板（第四步演练 3+4）；02 R-02-05（D1）、03 R-03-08（D7）。
**是否已同步代码**：**是**（`session.py:5,23`、`welcome.py:15,22`）。
**补充**：02 R-02-05 迁移状态已消除。

---

## 2026-10-26（第四步任务 5 · 死字段治理落地 R-06-03）

**变更**：`src/core/config.py:34-35` 从 `DEFAULTS.layout` 删除 `preview_ratio`/`sidebar_visible`/`view_mode`，只留 `reading_mode`；`src/core/config.py:90-98` 的 `save` 改为保留式合并（现有文件 ← data ← DEFAULTS），并加读失败降级：文件不存在/解析失败时 `existing={}` 继续写，不中止、不丢数据。未改 `.md-viewer-config.json`（保留用户已有键）；06 R-06-03 迁移状态措辞已按审校更正。
**依据**：用户拍板（第四步任务 5）；06 R-06-02/03（R4/D3）。
**是否已同步代码**：**是**（`config.py:34-35`、`:89-110`；save 改前为 `:90-98`）。

---

## 2026-10-26（第四步任务 6·第一步 · tab_key 键出口收口，方案乙）

**变更（纯重构，行为零变化）**：
- `src/core/session.py`：`TabState` 加 `seq: int = 0`（`:23`，`0`=未分配）；`Session.__init__` 加 `_next_seq`（`:55`）；新增 `Session._alloc_seq()`（`:75-78`，只增不减、不复用）；新增模块级 `tab_key(tab)`（`:36-46`，**实现暂为 `return id(tab)`**）；`open_tab`（`:86`）与 `add_untitled`（`:93`）成为唯一 `seq` 分配点。
- `src/actions.py` 13 处 `id(...)` → `session.tab_key(...)`：`:33,34,36,50,51,101,111,121,134,154,165,171,201`（复用已有 `from core import fileio, session`，未加 import）。
- `src/main.pyw` 6 处 `id(...)` → `tab_key(...)`：`:118,186,246,250,266,293`；顶部 `:27` 新增 `from core.session import tab_key`。
- **未动**：`app.js`（零改动，键语义仍是 Python 传入的数字）；`web_client.py`（`tab_id: int` 参数名与 `id` 字段名均不变）；`actions.py:164-167` 关闭时序（留第二步）；`main.pyw:44` 注释（第二步随 seq 切换再改）。

**规格先行（铁律二）**：02 R-02-01 补「唯一键出口」（业务代码禁写 `id(tab)`/`tab.seq`，只经 `tab_key()`）+「分配规则」（`Session._next_seq` 自增、`open_tab`/`add_untitled` 唯一分配点、作废不复用），依据行号校正为实际 13 处；02 R-02-02 迁移状态补「当前代码顺序待修正（`actions.py:164` close → `:165` discard → `:167` 才通知 JS）」，修正并入第二步。

**等价性依据**：全项目 `\bid\(` 检索后，裸 `id(...)` 仅剩 `session.py:46` 的 `return id(tab)` 本体与两处 docstring 文字；`actions.py` 13 处、`main.pyw` 6 处 `tab_key(` 计数与改前 `id(` 计数一一对应（19/19）。

**依据**：用户拍板（方案乙第一步）；02 R-02-01/02；排查报告 R1-②/R2。
**是否已同步代码**：**是**（`session.py`、`actions.py`、`main.pyw`）。
**第二步待拍板**：`tab_key` 改 `return tab.seq` + 修 `_do_close` 时序。已核实零热切换风险——`tab_key` 改动必须重启 Python 进程才生效；`state.docs` 每次启动由 `app.js:20-21` 重建为空 Map；`_loaded` 属进程内集合，两侧同时归零，不存在旧 `id()` 键残留。

---

## 2026-10-26（切换 bug 修复 · 阅读层渲染归属 R-03-03）

**现象**：开 3 个文件后切换标签，阅读区永远显示最后打开的那个；按 F2 进编辑模式能看到正确文件，再按 F2 回阅读又变回错的。

**根因**：`renderedRev` 原为 per-tab `Map<id, rev>`，按标签记账「我曾渲染过 rev」，但阅读区**全局只有一份 DOM**（`app.js:14` 单个 `#reader`）。渲染 B/C 会覆盖 A 的 DOM，而 `renderedRev[A]` 仍留真账；`switchActive` 只做 `view.setState` + `swapVisibility`，从不渲染阅读层 → 切回 A 时 DOM 仍是 C。F2 往返也救不了（该标签 `rev` 未变，走跳过分支只恢复 `readerScroll`）。

**变更（全部在 `src/assets/app.js`，Python 侧零改动）**：
- `:30` `renderedRev` 由 `new Map()` 改为单值 `{ id: null, rev: -1 }`（语义 = 阅读区 DOM 当前归属）。
- `:73-100` `setMode` 的 reader 分支改用 `readerShows(state.activeId, d.rev)` 判断。
- `:102-119` 新增 `readerShows()` 与 `renderActiveReader()`：把原 reader 分支的渲染逻辑（`applyReadingClass` → `renderReader` → 记录归属 → `anchorReaderFromEditor`）抽出，供 `setMode` 与 `switchActive` 共用。
- `:142` `commitDoc` 里改为归属作废 `{ id: null, rev: -1 }`。
- `:233-236` `setTabs` 对账删除时，仅当归属确为该 id 才作废。
- `:295-299` `switchActive` 末尾按当前 mode 调 `renderActiveReader()`，并恢复该标签自己的 `readerScroll`（避免滚动位置串到上一个标签）。
- **未动** tabbar 指示色条逻辑（`:226-227` 一带）；**未加** HTML 缓存（性能单独评估）。

**规格先行（铁律二）**：`specs/03` R-03-03 由「阅读层仅在 `rev` 变化时才重渲染」改写为「**阅读区渲染归属**」——`renderedRev` 为单值 `{id, rev}`；仅当 `id === activeId && rev === d.rev` 才允许跳过；**切换标签必改归属、必须重渲染**；明确禁止用「该标签曾渲染过」推断「阅读区现在显示的是它」。同步修订禁止事项与依据表。

**定性**：**既有 bug**（规格缺陷导致的设计漏洞），与任务 6 第一步 `tab_key` 收口**无关**——同一对象 `id()` 恒定，第一步前后传给桥的是逐一相同的数字；且第一步未改动 `app.js` 任何字节。

**依据**：用户现场确认（高亮随切换、内容不随；F2 进编辑内容正确、回阅读又错）+ 拍板；03 R-03-03；排查记录 2026-10-26。
**是否已同步代码**：**是**（`app.js:30,73-100,102-119,142,233-236,295-299`）。

---

## 2026-10-26（启动可诊断性 · R-01-05/R-01-06 建立 + D-01~D-03 纪律）

**背景**：`md-viewer.exe` 启动报「未检测到 WebView2 运行时」。实际 WebView2 完全可用（`dist-app\MDViewer\runtime\python.exe.WebView2\EBWebView` 有 260 个真实文件、`Local State` 13366B 与本机 13365B 不同，证明是便携版自己生成的），真因是 `import clr` 的 CLR 装配失败（`Failed to resolve Python.Runtime.Loader.Initialize`）被 `webview_available()` 的裸 `except Exception: return False` 伪装成「环境缺 Runtime」；三个 CWD 判别实验全部失败，CWD 假设被推翻。

**变更（规格 · 铁律二先行）**：
- `specs/01` **R-01-01 改写**：删除「冻结模式必须 `chdir` 到 exe 目录」条款（归因错误）；保留 STA 与「mainloop 留主线程」；注明 `main.pyw:380-387` 为死代码（便携分发下 `sys.frozen` 恒 `False`），删除随 R-01-05 处置结论执行、**本轮不动**。
- `specs/01` **新增 R-01-05**（便携版运行时未知装配缺陷）：钉死「CWD 假设已被证伪」——三实验全失败且报错一致，且 `clr_loader/ffi/__init__.py:49-61` 用 `ffi.dlopen(绝对路径)`、`clr_loader/netfx.py:38-44` 传 `str(Path(assembly_path))` 绝对路径，CWD 不参与解析；**禁止**再用切 CWD 解释或修复；处置方向为「重新规范打包」或「专项排查 pythonnet/.NET 依赖」；补出包三前置闸（`import clr`→`CLR_OK`、`have_runtime()`→`True`、`app\main.pyw`→窗口）、`BUILD-INFO.txt`、禁止手工剪枝不留清单、禁止随包分发 `*.WebView2`；附「Documents/OneDrive 毒性」为**未验证线索**（有 `docs/archive/packaging.md:34-37`、`docs/log/2026-10.md:27` 记载，尚未实测，不得当结论）。
- `specs/01` **新增 R-01-06**（启动期检测必须报真话）：三元组 `(ok, reason, detail)`；失败必须落盘 `md-viewer-error.log`；`missing`/`broken` 文案与退出码分离（`EXIT_NO_WEBVIEW2=2` / `EXIT_RUNTIME_BROKEN=3`）；判定口径「抛异常→broken，返回布尔→missing」。
- `specs/01` 禁止事项删「未 `chdir` 就建 `Tk root`」，增「禁止用 CWD 解释 `Failed to resolve`」「禁止检测吞异常不落盘 / 用同一句『未检测到 WebView2』覆盖装配失败」；依据表补 R-01-05/R-01-06，R-01-01 行号校正为 `:372-378`。

**变更（工程纪律）**：`AGENTS.md` 新增「分发与诊断纪律 D-01~D-03」——D-01 启动检测不得吞异常（落盘 + 原因/退出码区分）；D-02 启动器缺依赖不得静默退出（`md-launcher.cs:13`）；D-03 A 级同步后必须 `diff -r src dist-app/MDViewer/app` 校验无输出（唯一允许 ico）。

**变更（代码）**：
- `src/ui/web_client.py:410-424` → `:410-450`：新增 `EXIT_NO_WEBVIEW2=2` / `EXIT_RUNTIME_BROKEN=3`；`webview_available()` 由 `-> bool` 改为返回 `(ok, reason, detail)`；`have_runtime()` 抛异常 → `broken` 并携带完整 traceback，正常返回 `False` → `missing`。
- `src/main.pyw:28-29`：import 增补两个退出码常量。`:339-345` 抽出 `_log_path()`、`_crash_log()` 复用之。`:347-361` → `:352-379`：`_guarded()` 解包三元组，`broken` 时先 `_crash_log(detail)` 落盘，再按 `reason` 分文案、分退出码。
- **未动**：`main.pyw:380-387`（frozen CWD 死代码，按用户指令等 R-01-05 结论）；`app.js` 与 `web_client.py` 其余部分。

**依据**：用户拍板（选顺序乙：先落规则再改代码）；`specs/01` R-01-05/R-01-06；三 CWD 实验（用户实测 2026-10-26）；`clr_loader/netfx.py:38-51`、`clr_loader/ffi/__init__.py:49-61`、`tkwebview2.py:141-143`。
**是否已同步代码**：**是**（`web_client.py:410-450`、`main.pyw:28-29,340-350,352-379`）。
**验证**：仅做 AST 语法解析（两文件均 OK）与调用点核对（`webview_available` 唯一调用点 `main.pyw:355` 已同步）。**未运行任何测试**，由用户本地 `python src/main.pyw` 验证。

---

## 2026-10-26（根因确认 · 便携包落点约束 + CWD 死代码删除 + 双份分发同步）

**根因确认**：把 `dist-app\MDViewer` 拷到 `%USERPROFILE%\Build\md-viewer\portable\` 后，`import clr` 输出 `CLR_OK`、`app\main.pyw` 正常出窗口——确证 **Documents / OneDrive 同步树下 .NET `Assembly.LoadFrom` 加载程序集失败**（`docs/archive/packaging.md:34-37`、`docs/log/2026-10.md:27` 早有记载）。CWD 归因彻底证伪。

**规格变更（`specs/01`）**：
- **R-01-05 定性升级**：由「便携版运行时未知装配缺陷」改为「**便携包落点约束（根因已确认）**」——整包禁止存放在 Documents / OneDrive / 任何同步树内运行；正确处置为搬到 `%USERPROFILE%\Build\md-viewer\`；保留「CWD 已证伪」与出包三闸，三闸明确要求**必须在非同步路径下执行**；原「已知线索（未验证）」升级为已确认根因并入正文；新增「已排除项（勿重复排查）」。
- **R-01-01 迁移状态**：`main.pyw:398-405` 死代码由「当前不动」改为「**已删除**」。
- 禁止事项新增「禁止把便携包放在同步树内运行或验证」；依据表 R-01-05 改名「便携包落点约束」并补 `docs/log/2026-10.md:27`。

**工程纪律（`AGENTS.md`）**：
- 打包流程插入新的 **② 搬家验证**（`robocopy` → 三道闸），原 ②③④ 顺延为 ③④⑤；明确「三项全过才允许继续」「禁止在 dist-app 原地验证（会得到假失败）」。

**代码变更**：
- `src/main.pyw:398-405`：删除 frozen 模式 `os.chdir()` 死代码及其 5 行误归因注释（便携分发下 `sys.frozen` 恒 `False`，该分支从未执行）。
- 未改动 `web_client.py`、`main.pyw:352-379`（上一轮已按 R-01-06 完成三元组 + 落盘 + 退出码分离）。

**分发同步（D-03）**：`cp -r src/.` → `dist-app/MDViewer/app/` 与 `%USERPROFILE%\Build\md-viewer\portable\app\` 两处；`diff -r` 唯一差异为 `assets/mdviewer.ico`（打包专用，D-03 允许）与 `src` 侧 `__pycache__`/日志残留；`main.pyw`、`web_client.py` 三份 sha1 全同（`8d39b0d9…` / `44fbfd8c…`）。

**依据**：用户拍板（搬家验证通过）；`specs/01` R-01-05/R-01-06；`docs/archive/packaging.md:34-37`。
**是否已同步代码**：**是**（`src/main.pyw` 删 8 行；`dist-app` 与 `Build/portable` 两份部署目录已同步）。
**验证**：仅 `ast.parse` 语法校验（两文件 OK）与 `chdir`/`frozen` 残留检索（无 CWD 残留）。**未运行任何测试**；由用户双击 `%USERPROFILE%\Build\md-viewer\portable\md-viewer.exe` 验证，异常看 `md-viewer-error.log`。

---

## 2026-10-26（开源前清理与重构 · 规格/文档/脱敏/历史重建）

**背景**：项目准备公开到 GitHub。排查发现三类问题：① 37 条历史提交含本机绝对路径与另外两个私有项目路径；② `docs/` 有 11 个 v2 架构文档已被 `specs/` 取代、留着会误导；③ 工作区多个文件含 `C:\Users\<用户>` 硬编码。

**规格与纪律**：
- `AGENTS.md` 新增 **D-04 · 仓库内禁止出现绝对路径**（统一用 `%USERPROFILE%` / `%LOCALAPPDATA%` / `tempfile.gettempdir()`；仓库内用相对路径）。
- `AGENTS.md` 的 `docs/` 降级说明同步修正（`rules/`、`bugs/`、`features/` 已删除或归档）。
- `specs/01` R-01-05 依据中的 `docs/features/packaging.md:34-37` → **`docs/archive/packaging.md:34-37`**（正文 + 依据表两处）；`specs/spec-changelog.md` 同源引用一并修正。

**文档处置（删除 11 / 归档 7）**：
- 删除（v2 架构已失效）：`docs/rules/{core,README}.md`、`docs/bugs/{001..004,README}.md`、`docs/MODULES.md`、`docs/features/{README,statusbar,registry}.md`。
- 归档至 `docs/archive/`：`packaging.md`、`web-client.md`、`config.md`、`theme.md`、`export.md`、`plain_text.md`、`encoding.md`（其规则已并入 `specs/01~07`，`packaging.md` 的踩坑结论保留在 `specs/01` R-01-05）。
- `docs/README.md` 重写为「docs 导读」，明确 `specs/` 为唯一契约、docs 为历史参考；移除 `rules/`、`features/`、`bugs/`、`MODULES.md` 死链与私有项目简称。
- `docs/sync.py` 的 `MODULE_DOCS` 收敛为仅跟踪 `docs/architecture.md`，`FEATURE_STATUS` 清空（`docs/features/` 已移除）。

**脱敏（工作区 11 文件 24 处）**：`AGENTS.md:122,123,131,134`、`specs/01:27`、`specs/changelog:186,189,200,204,202`、`docs/archive/packaging.md:38,79`、`docs/log/2026-10.md:11`、`docs/log/2026-09.md:32`（私有项目名 → 「同类个人项目」）、`perf_baseline.py:35`（→ `tempfile.gettempdir()`）。统一替换为 `%USERPROFILE%` / `%LOCALAPPDATA%` / `~/`。

**文件清理**：删除 `installer/mdviewer-app.txt`（内容为一行失效绝对路径）、`src/runtime_hook.py`（PyInstaller 遗留，`.spec` 已不存在）；`鬼探实录.md`（2.3MB 版权样本）移出仓库至本地构建目录；`.gitignore` 全量重写（新增 `.workbuddy/`、`*.log`、`docs/MODULES.md`、虚拟环境、密钥、编辑器与系统文件等）。

**新建**：`README.md`（项目门面：特性 / 架构 / 快速开始 / 已知限制 / SDD 说明）、`LICENSE`（MIT）。

**暂缓项**：`docs/plans/implementation-plan.md` 新增「暂缓项」表——**08 安装与关联注册规格**、**重写打包脚本**。

**历史重建**：采用路线 A，`git checkout --orphan clean` 以脱敏后的当前快照作为首次提交；`user.email` 改为 GitHub 隐私邮箱（`@users.noreply.github.com`）。旧 37 条提交仅保留在本地 `main` 分支，不推送。

**依据**：用户拍板（任务 7 + 补充要求）；`AGENTS.md` D-04；开源脱敏清单。
**是否已同步代码**：**是**（`perf_baseline.py:35`、`docs/sync.py:29-42`、`AGENTS.md`、`specs/01`）。
**验证**：全项目本机用户名 / 私有项目名检索已归零（排除已删除文件与本地数据目录）；`ast.parse` 校验 4 个改动文件全通过；**未运行任何测试**。

---

## 2026-10-26（内部深度清理 · 第 1 批：死代码与废弃资产）

**背景**：开源前最后一次内部大扫除。静态排查（AST + 全仓 grep）定位死代码后，用户拍板分三批执行。本批为**无行为变更的纯删除**。

**代码删除（零引用，均已反向核验）**：
- `src/core/theme.py`：删 `theme_ids()`、`theme_names()`（原 `:180-185`，全仓零调用）。
- `src/core/session.py`：删 `Session.restore()`（原 `:125-130`，零调用——会话恢复实际由 `main.pyw:108-117` 内联实现）；`from dataclasses import dataclass, field` 去掉未使用的 `field`（`:11`，原地改写，行数不变）。
- `src/actions.py`：删未使用的 `import tkinter as tk`（原 `:16`，全文件零 `tk.` 调用，只用 `:17` 的 `filedialog`/`messagebox`）。
- `src/ui/web_client.py`：删未使用的 `import threading`（原 `:24`）。
- `src/ui/statusbar.py`：删 `StatusBar.hide()`（原 `:42-44`，零调用）。

**资产删除**：
- `installer/legacy/`（`register.bat` 27 行、`mdviewer_reg.py` 280 行）整目录删除——`register.bat` 引用的是 v2 平铺布局（`%~dp0installer\…` + `%~dp0md-viewer\…`）且要求 `pyinstaller md-viewer.spec`（该 spec 已不存在），`mdviewer_reg.py` 的 UserChoice 哈希已被 `mdviewer-assoc.cs` 逐行取代（`_wordswap`⇄`WordSwap`、`_reversible`⇄`Reversible`、`_set_user_choice`⇄`WriteUserChoice`）。历史留档见 `docs/log/2026-10.md:67`。
- `installer/mdviewer-assoc.log`（2026-10-04 运行残留）、空目录 `installer/dist-app/`（误生成的 `OutputDir` 占位）。

**D-02 落码（`installer/md-launcher.cs`）**：原 `:13` 的 `if (!File.Exists(pyw) || !File.Exists(script)) return;` 是 D-02 明令禁止的静默退出（winexe 无控制台，双击表现为「毫无反应」）。重写为 MessageBox + 分离退出码：**1**=缺 `runtime\pythonw.exe`、**2**=缺 `app\main.pyw`、**3**=调起运行时失败（含异常类型与消息），文案均给出缺失的绝对路径。用 user32 的 `MessageBoxW` 而非 `System.Windows.Forms`，以免打包命令需额外 `/r` 引用（`AGENTS.md` 打包步骤不变）。

**`.gitignore`**：新增 `mdv-it-*.md`（`test_bridge_integration.py` 在仓库根生成的三份临时文档，中途崩溃会留尸）与 `installer/dist-app/`（防误生成目录复现）。

**已知影响（须在下一批消化）**：删行导致**依据行号整体位移**，`specs/01~07` 内的 `文件:行号` 引用暂时失效：
- `src/actions.py` 自 `:17` 起 **−1**（主规格内 40 处引用）
- `src/ui/web_client.py` 自 `:25` 起 **−1**（主规格内 41 处）
- `src/core/theme.py` 自 `:188` 起 **−8**（`css_vars` 188→180、`preview_css` 210→202；主规格内 14 处，且原 `:173-185` 区间的语义已变）
- `src/core/session.py`：`:11` 原地改写、`:125-130` 位于文件尾 → **行号未变**
- `src/main.pyw`、`src/services/*`：本批未动 → **未变**

处置：并入第 2 批（还要再删 `theme.py` 的 `PYG_STYLE`/`pygments_style` 与 `main.pyw` 的 `_auto_register`，届时位移叠加）**一次性重算**，避免改两遍。

**对照表同步（C-17）**：`specs/风险覆盖对照表.md` —— `:4` 状态措辞改为「只证明风险有规则覆盖，代码同步逐条见本 changelog」（原写「代码未同步」已不成立）；`:15` R8 行改为「已判死」并写明 `registry.py:20` 必抛 `ModuleNotFoundError`、关联移交 `mdviewer-assoc.cs`；`:21` 覆盖结论补同义说明；`:28` 01 规则数 **4 → 6**（`R-01-01 ~ R-01-06`）；`:35` 合计 **47 → 49**。

**未预期的既有改动（未处理，待用户决定）**：`docs/archive/tabs.md` 工作区版本比 HEAD 少末尾「## 验收」两行，文件 mtime 为 2026-10-26 11:32（本会话只读阶段），**非本次清理造成**。已列为 C-20 保留原样，未纳入本批改动。

**未同步（待第 2 批）**：`specs/01:20-22` 的 `_auto_register` 分句与 `mdviewer_reg` 待确认条、`specs/02` R-02-01 迁移状态、`specs/04:31`、`specs/07:37`、`AGENTS.md:104` pip 行、`docs/plans/implementation-plan.md:25`。

**依据**：用户拍板（第 1 批范围 + C-16/C-18）；`AGENTS.md` D-02；内部清理候选清单 C-01~C-19。
**是否已同步代码**：**是**（`src/` 5 文件、`installer/` 3 项、`.gitignore`、`AGENTS.md` D-02 依据与「保留资产」段、`:93` 待确认项）。
**验证**：`py_compile` 语法校验 5 个改动文件全通过；已删符号（`theme_ids`/`theme_names`/`Session.restore`/`StatusBar.hide`/`web_client` 的 `threading`）反向检索零命中；保留项（`mark_dirty`、`preview_css`、`css_vars`）确认仍在。**未运行任何测试脚本**（铁律三）。

---

## 2026-10-26（内部深度清理 · 第 2 批：规格先行 + 删僵尸注册链 + 测试脚本收口）

**规格先行（铁律二，先于代码）**：
- `specs/01` R-01-04：删除尾句「冻结模式下在后台守护线程执行 `.md` 关联注册（`_auto_register`…），失败静默吞掉」，改为**迁移状态**说明（便携分发下 `sys.frozen` 恒 `False`，分支不可达；`_auto_register()` 与 `services/registry.py` 已删除）；依据行号去掉 `:73-74`、`:323-328`；原「待确认：`mdviewer_reg` 失败模式」一条删除（文件已不存在）。
- `specs/01` **禁止事项新增**：「禁止在应用进程内做 `.md` 关联注册」——并写明正确归属（`mdviewer.iss:45,51` 调 `mdviewer-assoc.exe --install/--uninstall`，`mdviewer-assoc.cs:427` 写 `Run\MDViewerAssoc` 做登录守护）。
- `specs/02` R-02-01：唯一键出口补「仓库根测试脚本同样适用，不得例外」；迁移状态补「测试脚本同步（8 处）」。
- `specs/04` R-04-05：补第二段——「代码高亮唯一实现为 highlight.js，禁止引入第二套高亮器（如 Pygments）」；`:31` 与 `specs/07` 的依赖句去掉 `pygments_style`，改为「`preview_css`/`hljs` 同源 + 导出内联 hljs CSS」；`:17`/`:40` 依据删 `:219-220`。
- `docs/plans/implementation-plan.md:25`：08 暂缓原因改为「Python 侧实现已整体删除，风险面收敛为 `mdviewer-assoc.cs` 单文件」。

**代码（规格对齐后执行）**：
- `src/core/theme.py`：删 `PYG_STYLE`（`pygments` 配色表）与 `pygments_style()`；模块 docstring 改指「高亮唯一实现是 highlight.js，本模块不参与高亮配色」。
- `src/main.pyw`：删 `import threading`、`sys.frozen` 守卫 + 起线程块、`App._auto_register()` 与 `# ==== 注册` 段落。
- `src/services/registry.py`：**整文件删除**（其 `import mdviewer_reg` 在 `installer/legacy/` 删除后必抛 `ModuleNotFoundError`，且唯一调用方已被删）。
- `smoke_app.py:48`、`perf_baseline.py:101`、`test_bridge_integration.py:78,114,117,122,125,130`：`id(...)` → `tab_key(...)`，各文件补 `from core.session import tab_key`。**实为 8 处**（首轮漏计 `perf_baseline.py`，第二轮补扫发现）。

**依据行号一次性重算（P-5）**：用 `difflib` 按 `HEAD` → 工作区实际差异生成 old→new 行映射，批量改写 `specs/01~07` 的 `文件:行号`，共 **107 处**（01:18、02:27、03:2、04:16、05:25、06:15、07:4）。`specs/archive/` 与 `specs/spec-changelog.md` 旧条目**不动**（前者是历史证据，后者是流水账）。唯一落到删除边界的 `theme.py:185` 已人工校正为 `:99-175`（`THEMES` ~ `get()`）。
顺手校正一处**既有**错误：R-01-01 依据 `main.pyw:372-378` 在 `HEAD` 版里指向 messagebox 文案（非 STA 代码），已改为 `main.pyw:377-383`（`CoInitializeEx` 块）。

**依据**：用户拍板（第 2 批范围 + P-1~P-5 全部照准）；内部清理候选清单 C-03/C-09/C-10/C-11/C-12。
**是否已同步代码**：**是**（`theme.py`、`main.pyw`、`services/registry.py`、3 个测试脚本、4 份规格、1 份计划）。
**验证**：`py_compile` 6 个改动文件全通过；`registry|pygments|PYG_STYLE|_auto_register` 在 `src/` 与根脚本内**零命中**；裸 `id(` 仅剩 `session.py:46` 的 `return id(tab)` 本体（`tab_key` 第一步实现）；重算后抽查 5 处行号（`actions.py:224`=`recent[:10]`、`theme.py:196`=`__hljs`、`main.pyw:96-100`=argv 循环、`web_client.py:413`=`webview_available`）全部指对。**未运行任何测试脚本**（铁律三）。

---

## 2026-10-26（开源基建与收尾 · 依赖清单 / 贡献流程 / 换行策略）

本节记录**工程纪律与仓库层面**的变更（不改任何行为规则），便于日后回溯「为什么仓库长这样」。

**依赖声明（`requirements.txt`）**：锁定 3 个直接依赖（`tkwebview2==3.5.0`、`pywebview==4.4.1`、`pythonnet==3.2.0`）+ 4 个传递依赖（`bottle`/`proxy-tools`/`cffi`/`typing-extensions`）。`clr-loader==0.2.6` **不进本文件**，改用第二步 `pip install "clr-loader==0.2.6" --no-deps`——`pythonnet 3.2.0` 声明 `clr_loader>=0.3.1`，与实测可用的 `0.2.6` 冲突，同文件写入会让 pip 直接 `ResolutionImpossible`（2026-10-26 实测）。明确**不写入** `markdown`、`pygments`（代码零引用，见第 2 批）。

**一键启动（`run.bat`）**：自检 Python 3.12 → `import tkwebview2` → `clr-loader` 版本，缺什么直接打印可复制的命令；前台运行 `python.exe` 而非 `pythonw`，保证 traceback 与退出码（2/3，见 R-01-06）可见。CRLF 换行。

**对外 / 内部分工**：新建 `CHANGELOG.md` 面向使用者，**只写用户可感知的变更**；`tab_key` 收口、死代码清理、依据行号重算等内部改动只留在本文件。`CONTRIBUTING.md` 置顶硬性声明「不附带 `specs/` 修改的 PR 一律拒绝」，并写明两段式安装与验证命令。`.github/ISSUE_TEMPLATE/bug_report.md` 强制要求 `md-viewer-error.log`，`feature_request.md` 列明「不在范围内」。

**README**：顶部加开发者入口（先读 `AGENTS.md` → `specs/` → `src/`）；「工程方法」小节扩写为「架构方法：规格驱动开发」，补 7 份规格的职责表与阅读顺序；快速开始改为 `requirements.txt` 两段式。

**`AGENTS.md`**：常用命令的 `pip install` 行改为两段式（原命令装 5 个包，其中 `markdown`/`pygments` 已无引用）；文档路由表新增「对外版本记录 / 贡献流程 / issue 模板」一行。

**换行策略（`.gitattributes`）**：默认 `text=auto eol=lf`；`*.bat`/`*.cmd`/`*.ps1` 强制 CRLF（cmd 对 LF 下的 `goto`/label 解析不可靠）；`*.sh`/`*.py`/`*.pyw`/`*.cs` 强制 LF；二进制与生成物标记 `-diff`/`linguist-generated`；`specs/`、`docs/` 标记 `linguist-documentation`。实测：仓库内 blob 本就是 LF（`git add --renormalize .` 零产出），但**工作区**有 28 个文件被检出为 CRLF，已按字节归一化；同时把仓库级 `core.autocrlf` 置 `false`（属性已显式化，留着只会产生「`git diff` 为空但 `git status` 报 M」的假阳性）。

**依据**：用户拍板（5 项全按建议）；`pip install --dry-run` 冲突实测。
**是否已同步代码**：**是**（新增 8 个基建文件；`AGENTS.md` 两处；28 个工作区文件换行归一化）。
**验证**：`ast.parse` 校验 `src/` 全部 Python 文件 + 根脚本通过；`git ls-files --eol` 全仓 `w/lf`（仅 `run.bat` 为 `w/crlf`，符合属性）；脱敏自查（`C:\Users\` 等）零命中。**未运行任何测试脚本**（铁律三）。

---

## 2026-10-26（P-5 收尾抽检 · 行号引用失真修正）

本节记录**依据行号重算后的全量校验**结果，以及校验暴露出的 4 处历史失真。不改任何行为规则，只让「规格里写的行号」能真的指到代码。

**校验方法**：`ast` 导出 `src/` 全部符号定义行 → 正则抽取 `specs/01~07` 内所有 `文件:行号` → 逐条比对「行号是否越界」+「标注的符号名是否真落在该区间」。

**结论**：仓库内引用 **129 处，越界 0**；第三方库引用 12 处（`clr_loader`、`tkwebview2`、`webview/platforms`）不在仓库内，跳过。

**修正明细**：

| # | 位置 | 原文（失真） | 改为 | 性质 |
|---|---|---|---|---|
| 1 | `01:12` | 死代码 `main.pyw:398-405` | 两处 `sys.frozen` 分支，清理前位于 `main.pyw:75-76`、`:325-331`；并注明旧坐标**已废止** | 失效坐标：清理前文件仅 398 行，且**代码内从无 `chdir` 块**，该引用指向不存在的行 |
| 2 | `01:46` | `main.pyw:326-332`（`_crash_log`）、`:334-348`（`_guarded`） | `:327-331`（`_log_path`）、`:333-337`（`_crash_log`）、`:339-375`（`_guarded`） | **符号串位**：把 `_log_path` 的区间标成了 `_crash_log`，`_crash_log` 的标成了 `_guarded`。清理前（`339-345`/`347-361`）**同样串位**，非本轮造成；本轮位移量本身算对（−13） |
| 3 | `07:23`、`07:48` | `actions.py:253-265` | `main.pyw:251-263`（`copy_as_plain_text`） | 越界：`actions.py` 清理前 252 行、清理后 251 行，**任何版本都不存在 253 行**。`copy_as_plain_text` 实际一直在 `main.pyw` |
| 4 | `07:26` | `actions.py:78-100`、`:253-265` | `actions.py:78-100`（`export_html`）、`main.pyw:251-263` | 同上；因换了文件，省略式 `:253-265` 必须补全文件名 |
| 5 | `02:42`、`:43`、`:71` | `main.pyw:105` 的 `open_tabs[:8]` | `:107` 的 `s.get("open_tabs", [])[:8]` | **机械换算继承了既有偏差**：原引用 `:109` 在清理前快照里就差 2 行（实际 `:111`）。它指向了正确的函数、错误的语句——越界校验查不出，只有抽验「声称的片段是否真在那一行」才能发现 |
| 6 | `docs/architecture.md:51` | tab 身份用 `id(tab)`（对象身份） | 统一经 `tab_key(tab)`（全仓唯一出口），注明当前 `return id(tab)`、第二步 `return tab.seq` | 文档滞后：`tab_key` 收口后未同步此文件（`docs/sync.py` 的 mtime 检查提示了这条） |

**顺带订正**：本节之前那段「抽查 5 处行号」里写的 `web_client.py:413`=`webview_available`，实测 `def` 在 **`:414`**（`:413` 是空行），已按 `ast` 结果更正。

**为什么这 6 处不能靠重算解决**：`difflib` 只能保证「新旧版本的同一行」对齐，无法判断规格里那句 `（`_crash_log`）` 是否从头就贴错了符号、也无法发现「引用的行号在所有历史版本里都不存在」。第 5 项更隐蔽——**位移算得完全正确**，错的是被位移的那个起点，机械换算只会把既有偏差原样搬运。这类失真必须靠 `ast` 符号表 + 「声称片段 vs 实际行」双重交叉校验才能查出来。

**依据**：`ast` 符号表 + 全量正则比对（129 处）；用户拍板 P-5「只重算 `specs/01~07`，改完给对照表抽查」。
**是否已同步代码**：**不涉及**（纯规格文本修正，代码零改动）。
**验证**：越界引用 **0**；符号配对错配 **0**（`DEFAULTS` 为变量非函数，校验脚本按 `def|class` 判定，该条为误报）。**未运行任何测试脚本**（铁律三）。

---

## 2026-10-30 · 仓库清理（P1+P2+P4）：`docs/` 整体删除、真源收编、僵尸产物清零

**背景**：SDD 已于 2026-10-26 落地，`specs/` 成为唯一权威；`docs/` 旧体系（26 个文件）被降级为历史参考后仍占位。
全仓只读排查发现四类问题，用户拍板分四批清理，本次执行 P1（磁盘残留）+ P2（文档体系）+ P4（台账归一）；
P3（配置死字段裁剪）因涉及落盘行为变更，**未执行**，留作独立规格提案。

**变更 1 · `docs/` 目录整体删除（26 个跟踪文件）**
`DESIGN.md`、`requirements.md`、`architecture.md`、`README.md`、`sync.py`、`append_log.py`、
`decisions/tech-choices.md`、`log/2026-08~10.md`、`plans/implementation-plan.md`、`archive/`（12 份）。
连带删除 `.githooks/post-commit`——其调用的 `docs/sync.py` 已不存在，且钩子唯一产物
`docs/MODULES.md` 早已被 `.gitignore` 排除、不入库，属空转机制（每次 commit 还可能制造自动 commit）。
**依据**：用户拍板（"我需要把 docs 文件夹清理掉，只保留一份 specs"）；排查证据：全仓检索"已退役资产"关键词命中 77 处，几乎全在 `docs/archive/`（`preview.md:6,60` 仍写 tkinterweb 回退路径等）。
**是否已同步代码**：**不涉及**（纯文档删除，业务代码零改动）。

**变更 2 · 两份「真源」收编为 `specs/00-视觉法与产品口径.md`（新增规格）**
仅这两份含 `specs/01~07` 未覆盖的实质内容——01~07 只规定机制（谁决策、同源、唯一数据源），不含取值：
四主题色值表（`#d4a373`/`#fdfbf7` 等）、排版细则数值（h1 1.75em / 行高 2.0 / 版心 36em / 段首缩进 2em）、
字体栈、F01–F20 功能清单与现状、非功能需求（2.3MB 打开 <2s）、验收五步。
编号用 `00` 而非 `08`：`08` 已承诺给暂缓的「安装与关联注册」规格，且 `00` 排在最前便于入口查阅。
**依据**：用户拍板（"收编为 specs/00"）；覆盖度核查：`specs/04` 仅 5 条 R-04-xx 机制规则、`specs/03` R-03-05 只写阈值位置未写色值/排版数值。
**是否已同步代码**：**不涉及**（口径文档化，代码零改动）。

**变更 3 · 进度台账归一到根目录 `TODO.md`**
`docs/plans/implementation-plan.md` 的里程碑 / 暂缓项 / 下一步候选 / 已知遗留 / 历史版本全部并入 `TODO.md`，
后者升为**全项目唯一状态源**。顺带订正 `TODO.md` 两处失真：① 08 暂缓项原写「`mdviewer_reg` 的失败模式未完全读取」
**已作废**（该脚本随 `installer/legacy/` 于 2026-10-26 删除，见 `AGENTS.md`）；② `recent_files` 悬空条目由「待确认」改为**已确认**。
**依据**：用户拍板（"并入根目录 TODO.md"）。
**是否已同步代码**：**不涉及**。

**变更 4 · 仓库内僵尸产物清零**
删除 21 个 `.pyc`（含 5 个僵尸缓存：`src/services/__pycache__/registry.cpython-312.pyc` 对应已删的 `registry.py`、
`src/__pycache__/main.cpython-312/313.pyc` 无对应 `src/main.py`、根 `__pycache__/` 下 2 个 313 缓存）。
`dist-app/`（376MB）按用户指示**原地保留、未动**。
**依据**：用户拍板（"原地保留，仅清 pyc"）。
**是否已同步代码**：**不涉及**（缓存产物，已被 `.gitignore` 覆盖）。

**变更 5 · 全仓 `docs/` 失效指针同步**
- `AGENTS.md`：`:4` 顶部说明、`:6` 台账指向、`:24-25` 规格清单（7 → 8 份，补 `00`）、「规格体系（唯一权威）」段改写、
  文档路由表（删 `docs/*` 行、补 `specs/00` 与 `TODO.md` 行）、常用命令段删 `append_log.py`/`sync.py`、
  `:161` 保留资产中「历史留档见 `docs/log/2026-10.md:67`」标注失效、已知待确认段 R-06-05 标为已确认。
- `README.md`：`架构方法`段、目录树、规格表新增 `00` 行。
- `CONTRIBUTING.md`：删除「启用 git hook」步骤，改为提示 `git config --unset core.hooksPath`。
- `.gitignore`：删 `docs/MODULES.md` 条目。
- `.gitattributes`：删 `docs/**` 语言统计行，补 `TODO.md`/`AGENTS.md`。
- `specs/01`：R-01-05 正文依据与依据表两处的 `docs/archive/packaging.md:34-37`、`docs/log/2026-10.md:27`
  删除，改为「指针失效说明（2026-10-30）」+ 保留代码依据（`clr_loader/netfx.py:38-51`、`ffi/__init__.py:49-61`）与搬家验证；**结论不变**（已确认根因）。
- `specs/06`：R-06-05 的「待确认」改为 2026-10-30 已确认（含 3 条其他项目 `D:\...` 路径），处置见 `TODO.md`。
- 未改动：`specs/spec-changelog.md` 与 `specs/archive/` 中的历史 `docs/...` 指针**按「历史只增不改」纪律保留**，
  读者须按 `AGENTS.md` 的说明一律视为已失效。
**依据**：全仓检索 `docs/` 命中 47 处，逐条处置。
**是否已同步代码**：**不涉及**（纯指针修正）。

**未执行（留待拍板）· P3 配置死字段裁剪**
本地 `.md-viewer-config.json` 中 `layout.preview_ratio` / `layout.sidebar_visible` / `layout.view_mode` 三个 v2 死字段：
`src/core/config.py:29-38` 的 `DEFAULTS` 中**不存在**，`src/` 全量检索**引用数为 0**，
但因 `config.py:88` 的保留式合并 `_deep_merge(DEFAULTS, _deep_merge(existing, data))` 被永久保留并每次保存时重写落盘（排查报告 R4 的活样本）。
裁剪会改变落盘行为，按铁律二须先出 `specs/06` 修订提案、用户书面拍板后再动代码。**本批未动。**

**依据**：用户拍板（清理范围 P1+P2+P4；docs 整体删除只留 specs；dist-app 原地保留仅清 pyc；真源收编 specs/00；台账并入 TODO.md）。
**是否已同步代码**：**不涉及**（本批为零代码改动：仅删文档/缓存 + 修正失效指针 + 收编口径文档）。
**验证**：`git status` 显示 28 个删除 + `TODO.md` 修改 + `specs/00` 新增；仓库内 `.pyc` 计数 21 → 0；
`docs/` 目录不存在。**未运行任何测试脚本**（铁律三）。

---

## 2026-10-31

**变更（图标改版）**：应用/文件图标由「纸页 + 蓝 `Md` 字样」改为「纸白底 + 墨黑井号 + 钴蓝 M」。
- 矢量源：`installer/assets/mdviewer-icon.svg` 重写为主版（240×240，`#F7F6F3` 底 / `#1A1B1E` 井号 / `#2D5BFF` M，64px 起使用）；
  **新增** `installer/assets/mdviewer-icon-small.svg`（小尺寸专用：井号笔画由 5% 加粗到 10%，M 压到 3 单位，16/24/32/48px 使用）。
- 光栅化分流：`tools/icon/render_svg.sh` 改为按 `N<=48` 选小尺寸版。原「一张 svg 渲全部 7 档」会让井号在 16px 只剩 0.8px 笔画、
  主版在 48px 的 M 退化为蓝点；48 一并归入简化版，经渲染比对后由用户 2026-10-31 拍板。
- 重新生成 `installer/assets/mdviewer.ico`（106,808 B，7 档 16/24/32/48/64/128/256），并同步至 `dist-app/MDViewer/app/assets/mdviewer.ico`。
- **版本号 1.0.0 → 1.0.1**：`installer/mdviewer.iss:11` 的 `MyAppVersion`、`CHANGELOG.md` 新增 `[1.0.1]` 段与链接、
  `AGENTS.md` 出包命令里的产物文件名示例。安装包产物随之变为 `MDViewerSetup-1.0.1.exe`。
**依据**：用户 2026-10-31 指令「重新换个图标，打包 exe」+ 指定素材（井号 + M 方案，色值 `#F7F6F3` / `#1A1B1E` / `#2D5BFF` / 深底 `#4C7BFF`）。

**附带发现（D-03 抓出，已处置）**：出包前跑 `diff -r src dist-app/MDViewer/app`，发现打包负载是 2026-10-26 11:02 的旧快照，
与 `src`（11:35–11:48）有 7 处文件差异，并多带 3 个已作废文件：
- 代码旧于 `src`：`main.pyw`（残留已废弃的 `_auto_register` + `threading`）、`core/theme.py`（残留 `pygments_style()`/`PYG_STYLE`/`theme_ids()`）、
  `core/session.py`（`restore()`）、`ui/statusbar.py`（`hide()`）、`ui/web_client.py`（`import threading`）、
  `assets/hljs-scoped.css`（未作用域化的旧版）、`actions.py`（多余的 `import tkinter as tk`）。
- 多带文件：`services/registry.py`（`src` 已于 2026-10-26 删除，全仓 0 引用）、`runtime_hook.py`（PyInstaller 时代产物，现打包不用 PyInstaller，0 引用）、
  `md-viewer-error.log`（运行时日志被误打进包）。
**处置**：`cp -r src/. dist-app/MDViewer/app/` 同步 + 删除上述 3 个文件，复跑 `diff -r` 至**仅剩 `assets/mdviewer.ico`**（D-03 唯一允许差异）；
刷新 `%USERPROFILE%\Build\md-viewer\portable` 后重跑搬家验证三项（`CLR_OK` / `have_runtime=True` / 窗口标题 `MD Viewer - 未命名`，稳定驻留 24s 以上）。
**教训**：`dist-app` 不在版本控制内，长期停留会悄悄变旧；出包前那次 `diff -r` 不能省。

**是否已同步代码**：**是**（图标资源、ico、打包负载、两个 exe、安装包全部落地；`specs` 01~07 无 R-xx 约束图标形态，本次不涉及规格条款改动）。

---

## 2026-12-26 · v4 重构 Phase 0：规格全量修订（WinUI 3 壳 + 减配提效）

- **拍板（用户 2026-12-26）**：① 壳技术选 **WinUI 3（C#）+ WebView2 内容页**；② 减配：砍 F26 TTS、F27 多格式（只留 md / 纯文本）、冻结全部 Backlog、关联收窄 `.md` / `.txt`；③ 方向定为本地 Markdown / 纯文本阅读与轻写作、只做 Windows、不联网；④ 先测基线再定性能数值（已授权运行 `perf_baseline.py`）。
- **基线（同机实测，写入 `plans/20261226-v4-winui3-refactor.md`）**：`OPEN_MS=1424`、`PULL_TEXT_MS=450`、`STATS chars=776210 words=685877`、F2 首渲因超大书卷护栏跳过；安装包 219,550,350 字节；`dist-app\MDViewer` 106,553,957 字节（`runtime\` 78,963,166、`app\` 27,349,563）。
- **环境**：本机无 .NET SDK（三处目录 + 注册表均无）；有 Visual Studio 2022 Build Tools 17.14.44；NuGet 缓存为空——Phase 1 安装需另行授权。
- **规格变更（先规格后代码）**：归档旧版 22 份到 `records/archive/规格旧版/<层>/*-2026-12-26.md`；重写 20 份定版（版本号升 v1.2，`50-用户流程/01` 升 v1.1）并更新 `specs/README.md`、`AGENTS.md`、`tools/specs_check.py`。
  - `00-总纲`：定位改为本地 Markdown / 纯文本；功能表 F26 / F27 标「已废弃」；Backlog 冻结为「冻结的功能（不排期）」；文档类型收敛为 `markdown` / `text`。
  - `10-架构`：系统形态改「WinUI 3 壳 + WebView2 页面」两层，桥改 WebView2 消息通道；目录分层改 `src/shell/` + `src/assets/`；关联范围 11 → `.md` / `.txt`；删 OneDrive / CLR / SetWindowRgn / Tk 等旧栈条款；启动时序改原生标题栏 + 首帧主题 + 启动失败不静默退出。
  - `20-装载与标签` / `30-数据与契约`：Python 引用全部改为「壳侧」；`TabState.Kind` 收敛为两个值；桥协议删除 11 个 TTS 事件 / 方法并删窗口自绘事件、多格式装载字段；配置删除 `tts` 与 `window.chrome`。
  - `40-功能域`：`03-TTS语音播报.md`、`04-多格式文件查看.md` 废弃（旧版归档、原位置删除）；纯文本渲染规则并入 `00-阅读渲染与长文档.md` 的「纯文本渲染」；导出改为页面生成 + 壳侧写盘，slug 单一实现；纯文本规则落到 `app.js` 的 `MDV.toPlainText`。
  - `50-用户流程` / `60-视觉与排版`：流程重写为壳侧 `FileKind` 两条渲染路径；删 TTS 快捷键；外壳视觉法改为 WinUI 3 原生 Fluent（Mica / 系统圆角 / 原生标题栏与菜单 / 状态栏 24px），页面侧不再自绘窗口按钮与缩放把手；主题唯一数据源改壳侧 `CssVars()` / `ShellVars()` / `ReadingFonts`。
  - `90-机制`：只改第三方文件登记示例（删 `netfx.py`）；`tools/specs_check.py` 删 F26 / F27 符号映射、`THIRD_PARTY` 清空（F06 / F08 / F09 / F10 / F24 仍指向现行旧代码，待 Phase 3/5 换新宿主符号）。
- **门禁**：`py -3.12 tools/specs_check.py` → `SPECS_CHECK_PASS`。
- **未同步代码**：是（本轮只改规格与门禁；壳、桥、打包的代码迁移按 `plans/20261226-v4-winui3-refactor.md` 的 Phase 1–6 进行）。

---

*（后续每次规格更新在此追加一行；主规格文件本身只写规则、不写流水账。）*

## 2026-12-27 · 阅读版心放宽（书卷≈990 / 文档 1200）（Spec: 60-视觉与排版）

- **需求**：阅读界面正文列太窄（书卷 ~734px），大屏上左右留白过多，用户要求放宽展示内容。
- **规格**：`60-视觉与排版/00-视觉总则.md` 升 v1.8——数值表版心由「书卷 42em / 文档 屏幕2/3 上限」改为「书卷 52em（约 990px，随字号缩放）/ 文档 1200px 上限」；「文档模式版心」说明改为 `--doc-max-width` 由壳侧下发默认 1200px。旧版归档 `records/archive/规格旧版/60-视觉与排版/00-视觉总则-v1.7-2026-12-27.md`。
- **代码**：`src/assets/app.css:199` 书卷 `--content-max: calc(42*var(--fs)-64px)` → `calc(52*var(--fs))`（≈988px@19px）；`src/assets/app.css:471` 与 `src/shell/MainWindow.xaml.cs:153` 的 `--doc-max-width`/`docMaxWidth` 由 1080 改 1200（与编辑版心一致）。
- **验证**：截图 `tmp/widen-book.png`（《鬼探实录》书卷 ≈988px）、`tmp/widen-doc.png`（文档 ≈1200px）均明显变宽；`SPECS_CHECK_PASS`。
- **出包**：`dist-app/MDViewerSetup-2.0.0.exe` = 77,171,811 B。

## 2026-12-27 · 规范化现有原生对话框（ContentDialog）（Spec: none）

- **现状**：确认/错误/帮助/关于弹窗本就是 WinUI 原生 `ContentDialog`，但存在两处不一致——① 未保存确认框（`CloseTabAsync`）没套主题；② `ApplyDialogTheme` 把圆角写死 `CornerRadius=16`，非 WinUI 官方默认。
- **改动**（`src/shell/MainWindow.xaml.cs`）：`ApplyDialogTheme` 去掉写死的 `CornerRadius=16`，改用系统默认圆角（仅保留 `RequestedTheme` 与主题底色/前景/边框）；`CloseTabAsync` 的未保存确认 `ContentDialog` 也调用 `ApplyDialogTheme`，与其它弹窗统一为「官方外观 + 当前主题色」。
- **范围**：仅规范化现有对话框；命令面板（Ctrl+K）、开始页「查看全部快捷键」仍为页面 HTML 浮层（未动）。
- **验证**：`dotnet build` 0 error；`SPECS_CHECK_PASS`。
- **出包**：重新 publish + ISCC。

## 2026-12-27 · 修复目录当前章高亮丢失 + 当前项对齐菜单外观（Spec: none）

- **根因（两个叠加）**：
  1. `app.js` `renderActiveReader` 连续两次调用 `MDV.refreshToc`；第二次 `toc.js render()` 清空并重建目录 DOM，而 `syncActive` 里 `if (wantId === _lastActiveId && !_winRedrawn) return;` 直接提前返回，重建后不再补高亮 → 当前章高亮整体消失。
  2. `syncActive` 首屏兜底用 `_rows[k].node.classList.contains(...)`，但 `_rows[].node` 是**数据对象**（非 DOM），顶部 `currentSection()` 无章时抛异常中断高亮。
- **修复（`src/assets/toc.js`）**：`render()` 结束时置 `_winRedrawn = true;` 强制下一次 `syncActive` 重新打高亮；首屏兜底改用 `!_rows[k].isVol` 判断，不再访问不存在的 `classList`。
- **外观对齐（`src/assets/app.css`）**：`.toc-item.active` 改为与 `⋯` 菜单当前项一致——柔色底 `--shell-selected` + `--accent` 的 `✓` 前缀 + 加粗，去掉原贴边 `inset` 强调条；清理重复的旧 `.toc-item.active` 规则（后续以页面内浮层柔和选中为准，符合 `60-视觉与排版` v1.7）。
- **验证**：`node --check` OK；屏幕截图 `tmp/toc-final-crop.png` 当前章显示「✓ + 加粗 + 柔色圆角高亮」；探针实测 `A=1`。
- **出包**：重新 publish + ISCC。

## 2026-12-27 · 文档切换 / 外观对齐原生 MenuFlyout（Spec: 60-视觉与排版）

- **方向**：以 `⋯` 菜单（WinUI 原生 `MenuFlyout`）为标准，把「文档切换」「外观」两个弹层改成同一套原生控件，选中、圆角、阴影、开合动画全部随微软官方默认模板，不再自绘卡片/自绘选中。
- **规格**：`60-视觉与排版/00-视觉总则.md` 升 v1.7——新增「例外——原生菜单类一律对齐微软官方控件」：`⋯` 菜单 / 文档切换 / 外观（主题·阅读字体）用官方 `MenuFlyout` / `MenuFlyoutItem` / `RadioMenuFlyoutItem`，选中/圆角/动画随系统，`--shell-selected` 柔和选中只约束页面内浮层（目录、命令面板）；文档切换描述与数值表同步。旧版归档 `records/archive/规格旧版/60-视觉与排版/00-视觉总则-v1.6-2026-12-27.md`。
- **代码**（`src/shell/MainWindow.xaml.cs`）：
  - 文档切换 `BuildDocFlyout`(自绘 Flyout+Button) → `BuildDocMenu`(原生 `MenuFlyout`)：当前项 `FontIcon ✓` + 半粗、脏点 `●`、最近文件子菜单、新建/打开/关闭当前。`OnDocButtonClick` 改为 `BuildDocMenu().ShowAt(DocButton)`。
  - 外观 `ShowAppearanceDialogAsync`(ContentDialog+自绘主题卡) → `BuildAppearanceMenu`(原生 `MenuFlyout` + `RadioMenuFlyoutItem` 单选)：主题 4 项、阅读字体 7 项、字号只读项。`OnThemeClick` 改为 `BuildAppearanceMenu().ShowAt(ThemeBtn)`。
  - 移除 `FlyoutPresenterStyle`、`BuildDocFlyout`、`ShowAppearanceDialogAsync`、`PaintThemeCard`；`⋯` 菜单里冗余的「主题 / 阅读字体…」项删除（已由主题点 + 菜单内主题/字体子菜单覆盖）。
- **验证**：`dotnet build` 0 error；`SPECS_CHECK_PASS`；屏幕截图 `tmp/v17-docmenu.png`、`tmp/v17-appearance.png` 两个弹层均为原生 MenuFlyout 观感，与 `⋯` 菜单一致。
- **出包**：`dist-app/MDViewerSetup-2.0.0.exe` = 77,171,857 B。

## 2026-12-27 · 清理旧栈代码与死资源（Spec: none）

- **删除旧 Python 栈残留**：`src/core`、`src/services`、`src/ui`、各 `__pycache__` 目录物理删除（此前 git 已删源文件，仅剩 .pyc 与空目录）。
- **删除旧产物**：`dist-app/MDViewerSetup-1.0.15.exe`（旧 Python 栈 219 MB 安装包）删除，`dist-app` 只保留最新 `MDViewerSetup-2.0.0.exe`。
- **归档计划**：`plans/20261226-v4-winui3-refactor.md` → `records/archive/旧体系/plans/`。
- **页面死代码**：`app.html` 移除 `#appbar` / `#statusbar` / `#resize-edges` 旧外壳 DOM；`app.js` 移除多格式渲染 `renderImageDoc/renderPdfDoc/renderHtmlDoc/renderBinaryDoc/renderPlain` 分支与旧窗口控制 `win-title/windowMin/windowMax/windowDrag/windowResize` 绑定；`renderActiveReader` 精简为 text/markdown 两路，并保留编辑↔阅读锚点定位（带 `MDV.view` 空值保护）。
- **死 CSS**：`app.css` 删除 `#appbar/#win-*/.win-btn/#menubar/.menu*`、`#statusbar/#mode-chip`、`#ttsbar`、`#resize-edges/.rz-*`、`.img-view/.bin-view/.bin-open/.pdf-view/.pdf-frame/.html-view/.html-frame`（共 172 行）；保留 `body.chrome-native #tabbar{display:none}`（tabbar 仍被标签模型使用）。
- **文档对齐**：`README.md` 技术栈改为 WinUI 3（C#/.NET 10）+ WebView2；`CONTRIBUTING.md` 改为 `dotnet build` 流程；`records/status.md` 删除 `main.pyw`、pywebview 回调等过期遗留行。
- **验证**：`node --check app.js` OK、CSS 括号 184/184 平衡、`SPECS_CHECK_PASS`；多标签启动截图 `tmp/clean-verify.png` 布局正常，状态栏字数仍正常（来自页面快照而非已删 DOM）。

## 2026-12-27 · 选中态改为「菜单同款柔和选中」

- **规格**：`60-视觉与排版/00-视觉总则.md` 升 v1.6：选中态不再用黑/白大面积反转，统一为 `--shell-selected` 柔色底 + `--shell-fg` 文字 + `--accent` 左细线/点/✓ 作为第二信号。
- **同步位置**：外观主题卡（柔底 + accent 2px 边 + ✓ 当前）、More 菜单当前项（✓ + 加粗 + 柔底）、文档切换当前文件（柔底 + ✓）、文档切换关闭按钮（常显柔底，悬停危险色）、目录当前章（柔底 + accent 左条）、命令面板当前项（柔底 + accent 左条）、阅读/编辑段控与目录按钮（柔底 + accent 指示）。
- **目录首屏**：`toc.js syncActive` 在没有滚动章节时默认高亮第一章，避免“目录看起来没有选中”。
- **出包**：`MDViewerSetup-2.0.0.exe` = 77,177,500 B；`SPECS_CHECK_PASS`。

## 2026-12-27 · 选中态统一高对比（覆盖所有浅色主题）

- **规格**：`60-视觉与排版/00-视觉总则.md` 升 v1.5，新增「选中态统一反转」：所有主题选中/当前项必须用 `--shell-fg` 实底 + `--shell-bg` 文字，禁止只靠浅色 tint / 细强调线；覆盖外观主题卡、菜单当前项、TOC 当前项、文档切换当前文件、命令面板当前项、阅读/编辑段控。
- **代码**：外观主题卡选中用 `Fg` 2px 描边 + `✓ 当前` 加粗；More 菜单的模式/目录规则/主题/字体当前项加 `✓ ` 前缀并加粗；文档切换当前文件用 `Fg` 实底 + `Bg` 文字；TOC 当前项、命令面板当前项、TOC 按钮选中态均改高对比反转。
- **出包**：`MDViewerSetup-2.0.0.exe` = 77,176,980 B；`SPECS_CHECK_PASS`。

## 2026-12-27 · v4 文档切换浮层滚动遮住关闭按钮修复

- **问题**：点文档胶囊弹出的文档切换浮层，文件多时出现竖向滚动条；`ScrollViewer` 的 overlay 滚动条压在行尾 `×` 上，同时标题/最近文件被一起滚走。
- **修复**：`BuildDocFlyout` 改为「标题固定 + 只有文档列表滚动 + 最近文件/新建打开固定」；滚动列表外包 `Border Padding=(0,0,16,0)` 预留滚动条槽，行尾关闭按钮改为 28×28 圆形命中区、右留 6px；最近文件固定显示 4 条。
- **同时**：菜单/外观/文档切换浮层统一套主题 `MenuFlyoutPresenterStyle`/`FlyoutPresenterStyle`/`ApplyDialogTheme`，切主题时全部跟随；标题栏「文档胶囊 / 阅读编辑」改为 Border 背景 + 透明 Button，绕开 WinUI Button 子内容圆角裁剪的锯齿（issue #13311）。
- **出包**：`MDViewerSetup-2.0.0.exe` = 77,176,826 B；`SPECS_CHECK_PASS`。

## 2026-12-27 · v4 外观/菜单主题与标题栏圆角二次修正

- **外观选中态**：外观弹层主题卡改为选中态卡片：2px 主题强调色描边 + 面板底色 + 右侧「✓ 当前」；点击即刷新四张卡，浅色四主题也能明显区分。
- **菜单跟随主题**：`MenuFlyoutPresenterStyle` / `FlyoutPresenterStyle` 统一用当前主题的 `Bg/Divider`，菜单项、子菜单、子项前景取 `Fg`；`RootGrid.RequestedTheme` 随主题切换 Dark/Light；文档切换 Flyout 与 `ContentDialog` 也套 `ApplyDialogTheme`，不再固定系统默认色。
- **标题栏圆角**：撤掉 `UseLayoutRounding`（会台阶化圆角）；文档胶囊 / 阅读编辑段控改为「`Border` 背景 + 透明 Button」，避免 Button 子内容圆角裁剪的 WinUI 3 compositor 锯齿（参考 microsoft-ui-xaml issue #13311：`Border` 自身背景裁剪误差远小于子内容裁剪）。
- **出包**：`dotnet publish` + ISCC → `dist-app\MDViewerSetup-2.0.0.exe` = 77,176,722 B；`SPECS_CHECK_PASS`。
- **说明**：WinUI 3 在 Win10 的圆角抗锯齿仍有平台极限（compositor 圆角裁剪）；若仍可见极细齿，属于平台渲染而非样式值。

## 2026-12-27 · v4 外观与标题栏二次修正

- **外观选中态**：`ShowAppearanceDialogAsync` 的主题卡改为「选中态卡片」：2px 主题强调色描边 + 卡片底色改为主题面板色 + 右侧「✓ 当前」；浅色四主题也靠描边与勾选区分，不再只靠相近底色。点击主题后当场刷新四张卡状态。
- **标题栏锯齿**：撤掉 `RootGrid/Header` 的 `UseLayoutRounding="True"`（整像素吸附会把圆角变成台阶）；保留 `PreferredHeightOption=Tall`，让 XAML 胶囊走子像素抗锯齿。
- **软件图标**：标题栏品牌位已改为原 `mdviewer.ico` 图像（`BrandIcon`），同时 `ApplicationIcon` / `AppWindow.SetIcon` 保留。
- **出包**：`dotnet publish` + ISCC 重出 `dist-app\MDViewerSetup-2.0.0.exe` = 77,175,999 B；`SPECS_CHECK_PASS`。
- **未改规格**：均为壳实现修正；F2 大文档限制仍按 `40-功能域/00` 执行。

## 2026-12-27 · v4 壳修正：F2 焦点、标题栏像素对齐、原图标

- **F2**：确认 2.3MB《鬼探实录》按规格（>20 万字书卷）禁止进编辑态，F2 无效属预期；壳层补 `Header` 的 `KeyboardAccelerator Key="F2"`，解决焦点在标题栏时 F2 到不了页面的问题（`MainWindow.xaml` / `MainWindow.xaml.cs` `OnF2Invoked`）。
- **标题栏圆角**：`RootGrid` 与 `Header` 加 `UseLayoutRounding="True"`，避免 34/48px 控件在布局中落到半像素导致胶囊/圆形按钮边缘发毛；`AppWindow.TitleBar.PreferredHeightOption = Tall` 让系统窗口按钮与 48px 标题栏对齐。
- **软件图标**：`MdViewer.Shell.csproj` 加 `ApplicationIcon` 与 `assets/mdviewer.ico` 内容；`MainWindow` 启动 `AppWindow.SetIcon` 并把标题栏品牌位改为原图 `mdviewer.ico`（Backup M 圆点保留在代码外不再使用）。
- **验证**：`dotnet build` 0 错误；`dotnet publish` + ISCC 成功，安装包 `MDViewerSetup-2.0.0.exe` = 77,175,501 B；真实窗口截图 `tmp/v4-native-reading.png`。
- **未改规格**：F2 大文档限制、视觉数值均为已定版行为；本轮为壳实现修正。

## 2026-12-27 · v4 UI 定稿：单行文档头落到真实 WinUI 壳

- **样稿定稿**：`tmp/mdv-ui-v4`（单行文档头、文档切换浮层、右侧按需目录抽屉、四主题）；用户确认。
- **规格（先改）**：归档并重写 `60-视觉与排版/00-视觉总则.md`（v1.4：单行自定义标题栏 / 不设左栏 / 不设第二排 / 目录抽屉 / 四主题）、`10-架构/02-启动时序.md`（v1.3：ExtendsContentIntoTitleBar / DragRegion / RightInset）、`00-总纲/00-产品定位与边界.md`（v1.3：F24 单行文档壳）。
- **代码（真实壳）**：
  - `src/shell/MainWindow.xaml` 重写为 48px 自定义标题栏（品牌 / 文档胶囊 / 阅读编辑段控 / 查找 / 目录 / 主题点 / ⋯ / 系统窗口按钮）+ WebView2 + 32px 原生状态栏；不再使用 MenuBar。
  - `src/shell/MainWindow.xaml.cs`：`ExtendsContentIntoTitleBar` + `SetTitleBar(DragRegion)`；文档切换 Flyout（打开文件/脏点/关闭 + 最近 + 新建/打开）；`⋯` 分组 Flyout（文件/编辑/视图/外观/帮助）；外观 ContentDialog（四主题 + 阅读字体）；主题刷子/标题栏颜色/右内边距同步；目录按钮改右抽屉；查找走 `runCmd("find")`；命令走页面 Ctrl+K。
  - 页面：`src/assets/app.css` 隐藏页面标签栏、目录改右侧 296px 按需抽屉、编辑版心 `min(1200px,100%)`；`app.html` 开始页加 `M` 标记。
- **出包**：重新 publish + ISCC → `MDViewerSetup-2.0.0.exe` = 77,141,512 B；发布版可直接打开 2.3MB 样书（标题栏文档胶囊 / 阅读 / 状态栏正常）。
- **截图**：`tmp/v4-native.png`（开始页真实壳）、`tmp/v4-native-reading.png`（阅读真实壳）、`tmp/mdv-ui-v4/*.png`（样稿四主题与浮层）。
- **未做**：安装包未执行安装；真实壳的目录抽屉/文档切换浮层/外观弹层的交互回归待人工点验。

## 2026-12-27 · v4 视觉一期（方向 1：bolder + layout + colorize）

- **规格先改（铁律二）**：归档并重写 `60-视觉与排版/00-视觉总则.md`、`60-视觉与排版/01-主题与颜色.md`、`50-用户流程/00-打开到导出全链路.md`（均升 v1.3，旧版落 `records/archive/规格旧版/...-2026-12-27.md`）。
  - 60/00：新增「表面层次」（`--shell-panel` 三级表面）、「开始页视觉」（520px 版心 / 34px 品牌 / 主按钮实底 / 拖入区 / 20px 间距）、「强调色职责」（accent 只做非文字强调）；外壳数值表补标签活动指示 2px、开始页版心/品牌字。
  - 60/01：新增「链接与强调」（`--link-fg` ≥ AA、`--on-accent`），`ShellVars` 明确 `--shell-panel` 派生规则。
  - 50/00：打开流程补「拖入文件（原生窗口接收拖放）」。
- **代码变更**：
  - `src/shell/Core/Theme.cs`：四主题增 `Link` / `Panel` / `OnAccent`；`CssVars` 输出 `--link-fg` / `--on-accent`；`ShellVars` 的 `--shell-panel` 改用派生面板色。
  - `src/shell/MainWindow.xaml.cs`：原生菜单与状态栏改用 `Panel` 表面；窗口原生拖放（`RootGrid.DragOver/Drop`）打开 `.md/.txt`；拖拽时给开始页加 `.drag` 反馈。
  - `src/assets/app.html` / `app.css`：开始页新增拖入区、主/次按钮分级；链接改用 `--link-fg`；标签栏/目录面板色分层；活动标签加 2px 强调底线；开始页版心/字体/间距按规格。
- **出包复测**：重新 publish + ISCC → `MDViewerSetup-2.0.0.exe` = 77,136,959 B；发布版自测 `readyMs=1329`、`openMs=1394`、常驻 156.3MB；`SPECS_CHECK_PASS`。
- **截图**：改前 `tmp/crit-start.png` / `tmp/crit-reading-web-light.png`；改后 `tmp/design-start.png` / `tmp/design-read.png`。
- **未做（留在方向 2）**：Win10 暗色标题栏、加载进度、错误恢复分支、TOC 当前章强化。

## 2026-12-27 · v4 Phase 4–6：减配落地、删旧栈、出包验收

- **Phase 4（页面减配）**：`app.html` 删除 TTS 播放条 DOM；`app.js` 删除 TTS 播放/状态/事件全部实现（约 130 行）与命令菜单 TTS 项；`shortcuts.js` 删除两个 TTS 快捷键。多格式渲染 JS 暂留但不触发（壳只发 `markdown`/`text`）。
- **Phase 5（删旧栈）**：`git rm` 旧 Python 栈共 20 个文件（`src/main.pyw`、`actions.py`、`core/*.py` 6 个、`services/*.py` 3 个、`ui/*.py` 4 个、`requirements.txt`、`run.bat`、`installer/md-launcher.cs`、`tools/pack/build_exe.bat`、`test_bridge_integration.py`、`smoke_app.py`、`perf_baseline.py`）。`installer/mdviewer-assoc.cs`：扩展 `.md`/`.txt`，可执行名 `MDViewer.exe`。`installer/mdviewer.iss` 重写为安装 `dist-app\MDViewer`、不内嵌 WebView2、缺运行时提示中止。`tools/pack/README.md` 改为 `dotnet publish` 流程。
- **Phase 6（出包验收）**：
  - `dotnet publish … -r win-x64 --self-contained true -o dist-app\MDViewer` → 负载 **251,852,368 B（251.85 MB）**。
  - `installer/mdviewer.iss` 出包 → **`dist-app\MDViewerSetup-2.0.0.exe` = 77,135,645 B（约 73.6 MB）**（旧版 219,550,350 B，降约 66%）。
  - 发布版自测（2.3MB 样本 `鬼探实录.md`，786,900 字）：`readyMs=996`、`openMs=1406`（另一次热缓存 `openMs=698`）、`workingsetMB=155.7`、编码识别 `UTF-8 BOM`、渲染/统计正常。
  - 门禁：`SPECS_CHECK_PASS`。
- **未安装验证**：只生成安装包，未在本机执行安装（安装动作未授权）。
- **未改 specs**：实现与已定版规格一致。

## 2026-12-27 · v4 Phase 3 完成 / Phase 4 开始

- **Phase 3 完成项（增量 2）**：
  - **单实例转交**：`Services/SingleInstance.cs`（命名 Mutex + 命名管道），第二个实例把文件参数转交首个实例后退出；`MainWindow.OpenExternal` 在 UI 线程打开。
  - **导出 HTML**：页面侧新增 `MDV.buildExportHtml(css)`（以已渲染 `#reader` DOM 为准，slug/表格包裹/hljs 与阅读层同源）；壳侧 `BuildExportHtmlAsync` 读 `app.css` + 当前主题 hljs CSS，拼完整 HTML 写盘。
  - **复制纯文本**：页面侧新增 `MDV.toPlainText`（marked → textContent，唯一实现）；壳侧原生菜单「编辑 → 复制纯文本」调桥取全文并写剪贴板。
  - **自动保存**：`DispatcherTimer` 每 2s，脏且有路径时拉全文原子写回原编码。
  - **状态栏右侧**：显示「编码 | 主题名」。
- **回归自测（隔离配置）**：`readyMs=911`、`tabs=1`、`active=shell-test.md`、`statusLeft="193 字 · 116 词"`、`statusRight="UTF-8 | 温润纸白"`、常驻 `122.8MB`；**保存往返字节完全一致（411 == 411）**；**导出 HTML 头部正常 `<!DOCTYPE html>`**；截图 `tmp/shell-screenshot.png`。
- **Phase 4 已做**：`src/assets/shortcuts.js` 删除两个 TTS 快捷键；`app.js` 删除全局 TTS 按键与命令菜单 TTS 项；TTS 播放条 DOM/CSS 与多格式渲染分支暂留（`chrome=native` 已隐藏播放条，后续清理）。
- **未改 specs**：按既定规格实现。

## 2026-12-27 · v4 Phase 3（增量 1）：`src/shell` 壳骨架跑通

- **新增源码**：`src/shell/`（WinUI 3 C# 工程，`MDViewer.exe`），含 `Core/`（AppPaths / EncodingIo / FileKind / Session / Theme / AppConfig）、`Bridge/BridgeClient.cs`、`Services/Pickers.cs`、`MainWindow`。`.gitignore` 增 `bin/` `obj/`。
- **已接能力**：原生标题栏 + 原生 MenuBar（文件/编辑/视图/帮助）+ 原生状态栏；WebView2 载 `app.html`（`chrome=native` 隐藏页面自绘外壳）；打开文件（编码探测 utf-8-sig/utf-8/gbk、`kind` 判定、`openDoc→pushChunk(100K)→commitDoc`）；多标签 `setTabs/activateTab`；主题切换（`CssVars` 下发 + 外壳同步）；阅读字体；排版模式；会话恢复；最近文件；保存（`__getTextMeta/__getTextChunk` 拉全文 + 原子写回原编码）；剪贴板复制/粘贴；未保存关闭确认；退出保存 session。
- **自测（`MDV_SHELL_SELFTEST_RESULT`，隔离配置 `MDV_CONFIG_PATH=tmp/`）**：`readyMs=1125`、`tabs=1`、`active=shell-test.md`、`statusLeft="193 字 · 116 词"`、`statusMid="1:1"`、`workingsetMB=123.8`、后台记录 `WebView2 159.0.4402.78`；截图 `tmp/shell-screenshot.png` 显示标签条 + 标题/段落/列表/引用/代码块正常渲染。
- **尚未完成（Phase 3 余量 / Phase 4）**：导出 HTML 目前为占位提示（需页面侧导出函数 + 壳侧写盘）；复制纯文本依赖页面选区/`toPlainText`；单实例转交未做；会话恢复的真实路径回归、保存回归未脚本化。
- **未改 specs**：Phase 3 是按已定版规格实现，无规格变更。

## 2026-12-27 · v4 Phase 2：WinUI 3 + WebView2 最小原型跑通

- **原型位置**：`tmp/spike-webview2/`（不入库，试验工程）。
- **结果（`tmp/spike-webview2/phase2-result.json`）**：原生 WinUI 窗口 + WebView2（运行时 159.0.4402.78）加载现有 `https://mdv.assets/app.html`（虚拟主机映射 `src/assets`）→ `navSuccess=true`、`appReady=true`；下行 `typeof window.__app.setTabs === "function"`，调用成功；上行经 `window.chrome.webview.postMessage` 收到 `{"type":"spikePing",...}`；旧 `window.__drain()` 返回合法 JSON（迁移前接口兼容）。
- **截图**：`tmp/spike-webview2/phase2-screenshot.png`（原生标题栏 + 开始页正常渲染，含「打开文件 / 新建文档 / 最近文件 / 查看全部快捷键」）。
- **测量（原型，含 200ms 轮询粒度与固定 500ms 等待，仅供方向）**：进程启动到页面就绪 **≈1489ms**；App 构造到就绪 ≈1329ms；常驻工作集 **≈108.6MB**；`WebView2 159.0.4402.78`。
- **结论**：Win10 19045 上「WinUI 3 原生壳 + 现有 WebView2 页面 + 桥」路线可行；原生标题栏/窗口控制在 Win10 显示正常（无 Mica，纯色）。
- **未改业务代码**：`src/`、`specs/` 未动；仅 `tmp/` 试验工程与 `records/` 记录。
- **下一步**：Phase 3 正式建 `src/shell` 并迁移业务逻辑，需用户确认后开始。

## 2026-12-27 · v4 Phase 1：工具链安装与 WinUI 3 编译验证

- **用户授权**：同意安装 .NET SDK 与 NuGet 下载。
- **安装**：`winget install Microsoft.DotNet.SDK.10` → **.NET SDK 10.0.405**（10.0.16 host，MSBuild 18.9.25）；`C:\Program Files\dotnet\`。
- **验证**：项目内 `tmp/spike-winui/` 建空 WinUI 3 工程（`net10.0-windows10.0.19041.0` + `Microsoft.WindowsAppSDK 1.8.260921001` + `WindowsPackageType=None` + `WindowsAppSDKSelfContained=true`），`dotnet build -c Debug -p:Platform=x64` → **0 错误 0 警告**，产物 `SpikeWinUI.dll`。
- **环境事实**：OS 为 Windows 10 19045（Win10 22H2，无 Mica，按规格走纯色降级）；首次 restore 出现一次 NuGet 传输 EOF，重试后成功（9.89 分钟）。
- **未改业务代码**：仅工具链与 `tmp/` 内试验工程；`src/` / `specs/` 未动。
- **下一步**：Phase 2 最小原型（WinUI 3 原生壳 + WebView2 加载现有 `app.html` + 桥 ping），需用户确认后开始。

## 2026-12-27 · 保留现有布局，统一选中反馈与动效（Spec: 30-数据与契约,60-视觉与排版）

- **标题栏与菜单**：文档胶囊和阅读编辑按钮的反馈贴合外轮廓。选中底块随页面实际模式平移，拒绝编辑时留在阅读态。正文保持瞬切。菜单保留项目的圆角和最小行高，排版、目录规则、主题与字体共用 WinUI 单选项。
- **目录与命令面板**：覆盖式目录从右侧进出，开合保持章中阅读位置。复用目录可见行，章节标记不挤动文字。命令面板只在筛选时重建列表，移动选择更新前后两行，执行不等退场。支持减少动画和键盘焦点。
- **状态同步**：标题栏使用只读快照，不消费保存事件。原生菜单与命令面板共用偏好设置处理，启动时恢复目录初始状态，用户重选规则时清除手动覆盖。
- **依据**：`specs/60-视觉与排版/00-视觉总则.md` 的「选中与交互反馈」「动效边界」、`specs/60-视觉与排版/02-中文排版与结构识别.md` 的「目录开合保锚」、`specs/30-数据与契约/00-桥协议.md` 的「标题栏状态」「下行方法全表」。
- **旧版**：`records/archive/规格旧版/60-视觉与排版/00-视觉总则-v1.8-2026-12-27.md`、`records/archive/规格旧版/60-视觉与排版/02-中文排版与结构识别-2026-12-27.md`、`records/archive/规格旧版/30-数据与契约/00-桥协议-2026-12-27.md`。
- **归档与核对**：计划 `records/archive/旧体系/plans/20261227-选中反馈与动效.md`。代码静态核对与规格门禁，未构建、启动、回归或出包，实机效果待验证。

## 2026-12-27 · 选中反馈与动效体验包（Spec: none）

- 依据 `tools/pack/README.md` 与 `specs/10-架构/01-目录分层与落点.md`，使用 .NET SDK 10.0.405 发布 win-x64 Release 自包含程序，复用已核对的关联组件，使用 Inno Setup 生成 `dist-app/MDViewerSetup-2.0.0.exe`（77,174,369 字节），替换同名旧包。
- 安装包 SHA-256 为 `F96432258EB20871F268CB4891396A3E2F9284693460357B5587D444FF4C346A`。15 个前端文件、图标、主程序与资源逐项比对一致。`tmp/pack/md-viewer-release-files.txt` 所列 526 个文件与编译清单一致。构建日志见 `tmp/pack/md-viewer-release.log` 与 `tmp/pack/inno-release.log`。
- 本次仅交付安装器。发布目录原有 WebView2 本机数据保留原位，未打入安装器。未安装、启动或运行回归测试。

## 2026-12-27 · MD 与 TXT 性能优化（Spec: 00-总纲,20-装载与标签,30-数据与契约,40-功能域,50-用户流程）

- 打开、拖放、最近文件和恢复限定为 `.md`、`.txt`。先打开指定文档，其余历史标签按需加载。读盘和解码移到后台，文档操作串行提交，重新打开同一路径保留编辑缓冲。隐藏的历史标签不创建空文档。
- 状态按变化推送。空目录也缓存，卷章定位使用块索引。纯文本跳过 Markdown 特征判别，分时计数。全量 Markdown 按标签版本有限缓存解析结果，重新生成当前 DOM。编辑视图首次编辑时创建，变更局部统计。分片避免切断代理对，读取核对内容版本，保存异步原子写入，自动保存计时器只在有待保存文档时运行。
- 本机隔离配置、独立 WebView2 用户目录、合成样本。最终 15 组运行结果在 `tmp/perf-20261227-1210/measurements.log`。带四个历史标签打开目标文件时仅加载一份正文。验证了切换、重复打开、编辑、手动保存、计时自动保存、关闭、缺失和不支持路径过滤、无章节长文滚动。13 份未改动内容的回写副本与输入逐字节一致，含 BOM、GBK、空文档、跨片表情和分块 Markdown。另两份百兆样本仅阅读。
- 本轮单次采样从进程启动至初始装载完成，普通 MD 1062 ms，约 2.3 MB MD 1533 ms，约 2.3 MB TXT 1105 ms。约 10、30、100 MiB 的有章 TXT 分别为 1485、2314、4762 ms，其中装载阶段分别为 480、1259、3817 ms。分别识别 100、300、1000 章并验证末章、中间章、首章跳转。装载结束时间不等同屏幕首次绘制时间，未测帧率与全进程组资源占用。
- 计划归档 `records/archive/旧体系/plans/20261227-MD与TXT性能优化.md`。依据 `specs/10-架构/02-启动时序.md`、`specs/00-总纲/02-验收口径.md` 及以下已更新规格。旧版快照按对应层存于 `records/archive/规格旧版/`。
- `00-总纲/01-术语与命名-2026-12-27.md`、`20-装载与标签/00-文件与标签生命周期-2026-12-27.md`、`20-装载与标签/01-会话恢复-2026-12-27.md`、`30-数据与契约/00-桥协议-v1.3-2026-12-27.md`、`40-功能域/00-阅读渲染与长文档-2026-12-27.md`、`40-功能域/01-编辑双态-2026-12-27.md`、`50-用户流程/00-打开到导出全链路-v1.3-2026-12-27.md`。
- 按 `tools/pack/README.md`，.NET SDK 10.0.405 发布 win-x64 Release 自包含程序，复用相同的关联组件，Inno Setup 输出 `dist-app/MDViewerSetup-2.0.0.exe`（77,182,147 字节）。SHA-256 为 `5C8CE8FB1A6AB89C160173F1E1AD5499795E1E2878939002544F732792666A9F`。15 个前端文件逐个核对，发布清单的 526 项与编译日志一致。发布目录原有 WebView2 数据保留原位，已从安装包排除。记录见 `tmp/pack/perf-release.log`、`tmp/pack/perf-release-files.txt`、`tmp/pack/perf-inno.log`。仅运行发布程序的隔离自测，未执行安装器。

## 2026-12-27 · 四种中文阅读排版（Spec: 00-总纲,10-架构,30-数据与契约,40-功能域,50-用户流程,60-视觉与排版）

- 记录、书卷、文章、项目文档均可自动识别或按路径覆盖。字号、行距、段距与编辑层分开，长段仅在记录中可选分段。修正内置文楷的资源路径，区分阅读排版与大文档编辑保护。自动目录只在不遮挡正文的宽度下展开。
- 隔离配置与合成样本见 `tmp/perf-20261227-1210/`。四类样本均通过自动判别、手选、重开、恢复自动、原文一致及字号检查。修正连续切换后字位偏移，`type4` 往返偏移均为零。多标签、编辑保护、保存与自动保存在副本上通过。另核对深色与窄窗口、带 BOM、GBK 和空文件。
- 最终发布程序在本机约 2.3 MB MD、TXT 启动至装载完成分别 1628 ms、1188 ms，非首帧耗时。10 MiB 和 100 MiB 纯文本分别识别 100、1000 章，末章、中间章、首章跳转通过。100 MiB 样本未回写，其余本轮回写副本哈希一致。
- 计划归档 `records/archive/旧体系/plans/20261227-四种中文阅读排版.md`。依据 `specs/60-视觉与排版/00-视觉总则.md`、`specs/60-视觉与排版/02-中文排版与结构识别.md` 及下列旧版对应的现行规格。
- 旧版快照 `records/archive/规格旧版/00-总纲/00-产品定位与边界-v1.3-2026-12-27.md`、`records/archive/规格旧版/00-总纲/01-术语与命名-v1.3-2026-12-27.md`、`records/archive/规格旧版/00-总纲/02-验收口径-v1.2-2026-12-27.md`、`records/archive/规格旧版/30-数据与契约/00-桥协议-v1.4-2026-12-27.md`、`records/archive/规格旧版/30-数据与契约/01-配置字段-v1.2-2026-12-27.md`、`records/archive/规格旧版/40-功能域/00-阅读渲染与长文档-v1.3-2026-12-27.md`、`records/archive/规格旧版/40-功能域/01-编辑双态-v1.3-2026-12-27.md`、`records/archive/规格旧版/50-用户流程/00-打开到导出全链路-v1.4-2026-12-27.md`、`records/archive/规格旧版/50-用户流程/01-快捷键与命令入口-v1.1-2026-12-27.md`、`records/archive/规格旧版/60-视觉与排版/00-视觉总则-v1.9-2026-12-27.md`、`records/archive/规格旧版/60-视觉与排版/01-主题与颜色-v1.3-2026-12-27.md`、`records/archive/规格旧版/60-视觉与排版/02-中文排版与结构识别-v1.3-2026-12-27.md`、`records/archive/规格旧版/10-架构/00-系统形态与进程-v1.2-2026-12-27.md`
- 按 `tools/pack/README.md` 以 .NET SDK 10.0.405 和 Inno Setup 生成 win-x64 自包含安装包 `dist-app/MDViewerSetup-2.0.0.exe`，77,192,311 字节，SHA-256 为 `EAD579464836EB19F33E66A0890A41C1A9D9F4AFBE94C513728279FC4EC151E7`。16 个前端文件与源文件逐项一致，527 项负载与编译日志核对一致，排除用户配置与 WebView2 数据。日志见 `tmp/pack/typography-release.log`、`tmp/pack/typography-release-files.txt`、`tmp/pack/typography-inno.log`。仅运行隔离发布程序，未执行安装器。
