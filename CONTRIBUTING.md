# 贡献指南

## ⛔ 硬性规定：本项目遵循 SDD（规格驱动开发）

**任何改了行为却不带 `specs/` 修改的 PR，一律拒绝。**

`specs/` 不是文档，是**契约**。代码与规格冲突时，以规格为准；要改行为，
先改规格里对应的小节，再改代码。

一个 PR 被接受的最低要求：

1. 改了行为 → `specs/<层>/` 里对应规则同步更新，**引用写 `文件` `符号名`，不写行号**。
2. 旧版规格已用 `py -3.12 tools/spec_archive.py <路径>` 归档到 `records/archive/规格旧版/<层>/`，
   且**同一主题只剩一份「定版」**。
3. `records/changelog.md` 追加一条（日期 / 变更 / 依据 / 旧版路径）。
4. PR 描述里贴出你本地跑过的验证输出（见下「验证」）。
5. 纯重构 / 纯格式化 / 纯依赖升级可以不带 specs 修改，但标题前缀
   `refactor:` / `style:` / `chore:`，并在描述里说明「无行为变更」。

不满足以上任一条 → 关闭，并附本文件链接。

## 四条铁律（维护者与贡献者同等适用）

1. **先查后改** —— 改动前先出只读排查报告，带 `文件:行号`；读不到的地方标「待确认」，不许猜。
2. **先改规格再改代码** —— 见上。
3. **不跑未经授权的测试** —— 不要提交会自动执行 GUI 的 CI 脚本。
4. **旧版必归档，事实只留一份** —— 同一主题任何时刻只有一份「定版」；同一条事实只写一处。

## 文档在哪

| 目录 | 放什么 |
|---|---|
| `specs/` | **现在必须成立**的规则。按 `00-总纲` / `10-架构` / `20-装载与标签` / `30-数据与契约` / `40-功能域` / `50-用户流程` / `60-视觉与排版` / `90-机制` 分层 |
| `records/` | **某天发生了什么**。`changelog.md` / `status.md` / `规格债台账.md` / `archive/` |
| `specs/README.md` | 目录地图与四条硬规矩，**先读这个** |
| `specs/90-机制/00-SDD自维护机制.md` | 变更流程、归档规则、闸门查什么 |

判断口诀：**这段话如果明天代码没变，它还会成立吗？** 会 → `specs/`；不会 → `records/`。

## 开发环境

仅 Windows，.NET SDK 10 + WebView2 Runtime。

```powershell
git clone https://github.com/fate147/md-viewer.git
cd md-viewer

dotnet build src/shell/MdViewer.Shell.csproj -c Debug -p:Platform=x64
.\src\shell\bin\x64\Debug\net10.0-windows10.0.19041.0\MDViewer.exe
```

缺少 WebView2 Runtime 时，安装器会提示在线安装地址，不需要手动内嵌运行时。

## 验证

提交 PR 前至少跑：

```powershell
py -3.12 tools/specs_check.py     # 期望 SPECS_CHECK_PASS 或 PASS_WITH_WARNINGS
```

壳层自测开关见 `tools/pack/README.md` 的「回归脚本」；测试脚本未经授权不得运行。

## 常用工具

| 命令 | 干什么 |
|---|---|
| `py -3.12 tools/specs_check.py` | 规格 ↔ 代码一致性、行号禁令、两份定版 |
| `py -3.12 tools/spec_archive.py <规格路径>` | 改规格前归档旧版，留骨架 |
| `py -3.12 tools/archive_index.py` | 重建 `records/archive/INDEX.md` |

## 代码结构

| 路径 | 说明 |
|---|---|
| `specs/` | 行为契约，**先读这里** |
| `records/` | 变更流水、进度、欠账、归档 |
| `src/shell/` | WinUI 3 原生壳（C#/.NET）：窗口、菜单、状态栏、文件 IO、配置、会话、主题、导出 |
| `src/assets/` | 前端（CodeMirror 6 编辑层 + marked 阅读层） |
| `installer/` | 关联守护 + Inno Setup 脚本 |
| `tools/` | 规格检查、打包脚本、CodeMirror bundle 与图标生成链 |

文本缓冲的权威在前端 `state.docs`，壳侧只存元数据——改桥相关逻辑前请先读
`specs/30-数据与契约/00-桥协议.md`。

## 提交信息

`<type>: <一句话>`，type 取 `feat` / `fix` / `refactor` / `docs` / `chore` / `spec`。

末尾必须写一行 `Spec:`：

- 改了规格：`Spec: 40-功能域`（多层用逗号，如 `Spec: 30-数据与契约,40-功能域`）
- 没改规格：`Spec: none`

`feat` 提交写 `none` 会被 commit-msg 钩子拒绝。

## 许可

提交即表示你同意以 [MIT](LICENSE) 授权你的贡献。
