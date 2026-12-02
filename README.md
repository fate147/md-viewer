# MD Viewer

> 无干扰的 Windows 桌面 Markdown 阅读与写作工具。界面的存在是为了被遗忘。

打开即读，F2 即写，装完接管 `.md` 关联。无账号、无网络、无遥测。

> **给开发者**：本项目遵循 **SDD（规格驱动开发）**。动手前请先读
> [`AGENTS.md`](AGENTS.md)，再读 [`specs/`](specs/)，最后才看 `src/`。
> 改了行为却不带 `specs/` 修改的 PR 不予受理 —— 见 [CONTRIBUTING.md](CONTRIBUTING.md)。

## 特性

- **纸间微光排版**：衬线窄栏、两端对齐、段首缩进；四套主题（paper / midnight / forest / pure）
- **双排版模式**：自动识别「书卷」（小说/长文，卷章分层）与「文档」（笔记/技术文档），也可手动切换
- **大文件流畅**：2.3MB 纯文本 —— 打开约 1.5s / F2 带重渲约 0.1s / 切回约 13ms
- **超长文档可读**：超 100 万字符自动分块渲染，占位撑高 + 滚动增量注入，几十 MB 也能翻到底
- **编辑即写作**：CodeMirror 6 源码编辑，与阅读层同页 F2 秒切，光标锚点自动对齐
- **多标签**：会话恢复上限 8 个 + 最近文件 10 条；运行时标签数量不额外截断
- **开始页**：首启或关闭最后一个文档后，展示不可编辑的开始页（打开文件 / 新建 / 最近文件 / 快捷键面板）
- **什么都能打开**：除 `.md` 外，`.txt/.log/源码/JSON/CSV` 按纯文本读，图片只读查看，PDF 走内置查看器，
  `.epub/.mobi/.azw3/.rtf/.odt/.fb2` 抽成带章节目录的正文，`.html` 直接渲染；其它二进制给信息卡 + 系统打开
- **语音播报**：edge-tts 神经音色朗读全文或选中文字，分块流式播放不卡界面
- **双击即用**：安装后接管 11 种文档扩展（图片、网页、表格不接管）
- **本地优先**：配置只存在本地 JSON

## 架构

WebView2 **单页双态**：编辑层（CodeMirror 6）与阅读层（marked + highlight.js）常驻同一个
Chromium 页面，靠 `hidden` 属性切换；Tk 只做窗口壳。文本缓冲权威在页面 `state.docs`，
Python 只存元数据，落盘经桥异步拉全文（分块 100K，轮询 120ms）。

```
Tk 窗口壳 ────── WebView2 (Chromium)
  菜单 / 状态栏     ├─ 编辑层 CodeMirror 6
  文件对话框        ├─ 阅读层 marked + hljs
                    ├─ 标签条
                    └─ 桥（分块 / 轮询）
```

## 快速开始

源码运行（Windows + Python 3.12 + WebView2 Runtime）：

```bat
rem 依赖分两步装，第二步不能省（原因见 requirements.txt 注释）
pip install -r requirements.txt
pip install "clr-loader==0.2.6" --no-deps

run.bat
```

或手动 `python src/main.pyw`。也可以双击 `run.bat` —— 它会先自检 Python 与依赖，
缺什么直接告诉你该执行哪条命令。

安装版：`MDViewerSetup-x.y.z.exe`，用户级安装（免管理员权限），内嵌 WebView2 离线运行时。

## 已知限制

- 仅 Windows（依赖 WebView2 + .NET Framework 4.6.2+）
- **不要把程序放在 Documents / OneDrive 等同步目录下运行** —— .NET 的
  `Assembly.LoadFrom` 在这些目录会失败（见 `specs/10-架构/01-目录分层与落点.md` R-01-05）
- 会话恢复上限 8 个；运行时标签数量不额外截断；不做插件、不做云同步

## 架构方法：规格驱动开发（SDD）

这个项目把「文档」当「契约」用。`specs/` 不是给人看的说明书，是代码**必须满足**
的规则集合——它是全项目唯一权威。

**分界线只有一条**：**现在必须成立 → `specs/`；某天发生了什么 → `records/`。**

### 先读 AGENTS.md，再读代码

推荐顺序（约 40 分钟，比直接翻 `src/` 快得多）：

1. [`AGENTS.md`](AGENTS.md) —— 四条铁律、变更分类、分发与诊断纪律 D-01~D-04
2. [`specs/README.md`](specs/README.md) —— 目录地图与四条硬规矩
3. [`specs/`](specs/) —— 八层规格，每份由若干 `R-xx-xx` 规则条目组成
4. `src/` —— 此时再看代码，每条实现都能对上一条规则

### 规格分层

| 层 | 管什么 |
|---|---|
| [`00-总纲`](specs/00-总纲/) | 产品定位与功能清单、术语、验收口径与性能阈值 |
| [`10-架构`](specs/10-架构/) | 三层结构、目录分层与产物落点、启动时序与外壳 |
| [`20-装载与标签`](specs/20-装载与标签/) | 标签生命周期、会话恢复、编码与回写 |
| [`30-数据与契约`](specs/30-数据与契约/) | 桥协议（分块/轮询/超时重发）、配置字段 |
| [`40-功能域`](specs/40-功能域/) | 阅读渲染与长文档、编辑双态、导出与复制、TTS、多格式查看 |
| [`50-用户流程`](specs/50-用户流程/) | 从双击文件到导出结果的完整路径 |
| [`60-视觉与排版`](specs/60-视觉与排版/) | 视觉法与数值、主题与颜色、中文排版与卷章识别 |
| [`90-机制`](specs/90-机制/) | 这套文档本身怎么维护、闸门查什么 |

记录层（不在 `specs/` 里）：

| 文件 | 管什么 |
|---|---|
| [`records/status.md`](records/status.md) | 唯一进度源：做到哪、还欠什么 |
| [`records/changelog.md`](records/changelog.md) | 规格变更流水账（只追加） |
| [`records/规格债台账.md`](records/规格债台账.md) | 代码先走了、规格还没跟上的欠账 |
| [`records/archive/`](records/archive/INDEX.md) | 旧版规格与历史材料，索引自动生成 |

对外的版本记录见根目录 `CHANGELOG.md` —— 两个 changelog 不要混。

### 四条铁律

1. **先查后改** —— 任何改动先出只读排查报告（带 `文件:行号`），拍板后才动代码
2. **先改规格再改代码** —— 行为变更必须先改 `specs/` 对应规则，并归档旧版
3. **不跑未经授权的测试** —— 测试需要显式指令才执行
4. **旧版必归档，事实只留一份** —— 同一主题只有一份「定版」；同一条事实只写一处

### 为什么不按常规来

因为这是一个人维护的项目，而 AI 参与度高。没有契约，模型每次都会「顺手优化」
出与既有行为不一致的代码；有了 `specs/` + `records/changelog.md`，任何偏离都能被指着
条款拒绝。代价是前期慢，收益是三个月后还能改得动。

### 目录

```
specs/       规格（00 总纲 / 10 架构 / 20 标签 / 30 契约 / 40 功能 /
             50 流程 / 60 视觉 / 90 机制）—— 只写「现在必须成立」
records/     变更流水 / 进度 / 规格债 / 归档 —— 只写「某天发生了什么」
src/         应用源码
installer/   C# 启动器 + Inno Setup 脚本
tools/       检查脚本、打包脚本、CodeMirror bundle 与图标生成链
plans/       进行中的计划
```

## 技术栈

Python 3.12 · pywebview + tkwebview2（pythonnet / WebView2）· Tk（窗口壳）·
CodeMirror 6 · marked · highlight.js · Inno Setup 6

## License

[MIT](LICENSE)
