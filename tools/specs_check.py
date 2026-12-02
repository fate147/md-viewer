#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""规格-代码一致性检查（specs_check.py）。

把「规格里承诺的」与「代码里实际的」做机器对照，不一致就报告。

两类结论：
  硬失败（exit 1，阻止提交）—— 同一主题两份「定版」/ 定版缺旧版快照 / 缺状态头
  告警（exit 0，只指出位置）—— 引用失效 / 功能与代码不符 / 规格混进流水词

用法：
    py -3.12 tools/specs_check.py
"""

from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SPECS = ROOT / "specs"

# 规格层级目录（新增层必须加进这里，否则该层不被检查）
LAYERS = (
    "00-总纲", "10-架构", "20-装载与标签", "30-数据与契约",
    "40-功能域", "50-用户流程", "60-视觉与排版", "90-机制",
)

# 功能编号 → 该功能必须存在的代码符号（全部命中才视为已实现）
FEATURE_SYMBOLS: dict[str, list[tuple[str, str]]] = {
    "F01": [("src/assets/app.js", "toggleMode")],
    "F03": [("src/assets/app.js", "setTabs")],
    "F05": [("src/assets/reader.js", "MDV.buildOutline")],
    "F06": [("src/services/export.py", "to_html")],
    "F08": [("src/core/fileio.py", "ENCODINGS")],
    "F09": [("src/core/theme.py", "css_vars")],
    "F10": [("src/actions.py", "_save_recent")],
    "F21": [
        ("src/assets/toc.js", "MDV.refreshToc"),
        ("src/assets/reader.js", "MDV.buildOutline"),
    ],
    "F22": [
        ("src/assets/reader.js", "renderChunked"),
        ("src/assets/reader.js", "CHUNK_THRESHOLD"),
    ],
    "F23": [
        ("src/assets/app.css", "line-break: strict"),
        ("src/assets/app.css", "text-spacing-trim"),
    ],
    "F24": [("src/ui/win_chrome.py", "apply_custom")],
    "F26": [
        ("src/services/tts.py", "class TTSController"),
        ("src/assets/app.js", "MDV.setTtsState"),
    ],
    "F27": [
        ("src/core/filetypes.py", "def detect"),
        ("src/assets/reader.js", "MDV.renderPlain"),
        ("src/assets/app.js", "renderBinaryDoc"),
        ("src/core/ebook.py", "_zip_read"),
        ("src/assets/app.js", "renderImageDoc"),
    ],
}

# 规则编号 → 迁移状态判定所需的代码符号
RULE_SYMBOLS: dict[str, tuple[str, str]] = {
    "R-03-09": ("src/assets/reader.js", "renderChunked"),
    "R-03-10": ("src/assets/reader.js", "MDV.buildOutline"),
    "R-03-11": ("src/assets/reader.js", "MDV.jumpChapter"),
    "R-03-12": ("src/assets/app.css", "line-break: strict"),
    "R-03-13": ("src/assets/reader.js", "STRUCT_RES"),
    "R-06-07": ("src/assets/toc.js", "MDV.setTocVisible"),
    "R-05-11": ("src/ui/web_client.py", "set_toc_visible"),
}

# 规格正文的流水特征（机制文档本身在讲「禁止写什么」，豁免）
FLOW_WORDS = re.compile(r"20\d\d-\d\d-\d\d|\b实测\b|本轮|复测|迁移状态|已同步|未同步|✅|⏳|修前|修后")
FLOW_EXEMPT = {"90-机制/00-SDD自维护机制.md"}

# 第三方库文件（不在本仓库，允许被规格引用却不做存在性校验）。
# 新增条目须注明来源库，避免这里变成「什么都往里塞」的垃圾桶。
THIRD_PARTY = {
    "netfx.py",          # clr-loader
    "ffi/__init__.py",   # clr-loader
    "winforms.py",       # pywebview 平台层
    "tkwebview2.py",     # tkwebview2
}


def read(rel_path: str) -> str | None:
    p = ROOT / rel_path
    if not p.exists():
        return None
    return p.read_text(encoding="utf-8", errors="replace")


def spec_files() -> list[Path]:
    out: list[Path] = []
    for layer in LAYERS:
        d = SPECS / layer
        if d.is_dir():
            out.extend(sorted(d.glob("*.md")))
    return out


def rel(p: Path) -> str:
    return p.relative_to(ROOT).as_posix()


# ---------------------------------------------------------------- 告警类
def check_features() -> list[str]:
    errs: list[str] = []
    spec = read("specs/00-总纲/00-产品定位与边界.md")
    if spec is None:
        return ["specs/00-总纲/00-产品定位与边界.md 缺失"]

    for line in spec.splitlines():
        m = re.match(r"^\|\s*(F\d{2})\s*\|([^|]*)\|([^|]*)\|", line)
        if not m:
            continue
        fid, status = m.group(1), m.group(3)
        if fid not in FEATURE_SYMBOLS:
            continue
        syms = FEATURE_SYMBOLS[fid]
        present = [
            (r, s) for r, s in syms
            if (src := read(r)) is not None and s in src
        ]
        if "已交付" in status:
            missing = [(r, s) for r, s in syms if (r, s) not in present]
            for r, s in missing:
                errs.append(f"[A] {fid} 标「已交付」但未找到实现符号 {s!r}（{r}）")
        elif "未做" in status and present:
            hit = ", ".join(f"{s}（{r}）" for r, s in present)
            errs.append(f"[A] {fid} 标「未做」但代码已实现 {hit} —— 规格过时")
    return errs


def check_pending_rules() -> list[str]:
    errs: list[str] = []
    texts = {rel(p): p.read_text(encoding="utf-8", errors="replace") for p in spec_files()}
    for rid, (code_rel, sym) in RULE_SYMBOLS.items():
        src = read(code_rel)
        if src is None or sym not in src:
            continue
        for f, t in texts.items():
            idx = t.find(f"**{rid}**")
            if idx < 0:
                continue
            if re.search(r"迁移状态[^\n]{0,20}未同步", t[idx:idx + 2000]):
                errs.append(f"[B] {rid} 标「未同步」但代码已实现 {sym!r}（{code_rel}）—— {f}")
    return errs


def check_status_doc() -> list[str]:
    errs: list[str] = []
    st = read("records/status.md")
    if st is None:
        return ["records/status.md 缺失"]
    m = re.search(r"当前版本：\s*v(\d+\.\d+\.\d+)", st)
    iss = read("installer/mdviewer.iss") or ""
    m2 = re.search(r'#define\s+MyAppVersion\s+"([\d.]+)"', iss)
    if m and m2 and m.group(1) != m2.group(1):
        errs.append(f"[C] status.md 版本行 v{m.group(1)} 与 mdviewer.iss 的 v{m2.group(1)} 不一致")
    return errs


def check_no_line_refs() -> list[str]:
    errs: list[str] = []
    pat = re.compile(r"[A-Za-z0-9_./\\-]+\.(?:pyw?|js|css|html):\d")
    for sp in spec_files():
        for i, line in enumerate(
                sp.read_text(encoding="utf-8", errors="replace").splitlines(), 1):
            if pat.search(line):
                errs.append(f"[D] {rel(sp)}:{i} 出现「文件:行号」引用，须改为「文件」+符号名："
                            f"{line.strip()[:60]}")
    return errs


def check_changelog_unique() -> list[str]:
    errs: list[str] = []
    log = read("records/changelog.md")
    if log is None:
        return ["records/changelog.md 缺失"]
    seen: dict[str, int] = {}
    for i, line in enumerate(log.splitlines(), 1):
        m = re.match(r"^## (\d{4}-\d{2}-\d{2}.*)$", line)
        if not m:
            continue
        title = m.group(1).strip()
        if title in seen:
            errs.append(f"[E] records/changelog.md:{i} 日期标题重复"
                        f"（首次在第 {seen[title]} 行）：{title[:48]}")
        else:
            seen[title] = i
    return errs


def check_flow_words() -> list[str]:
    errs: list[str] = []
    for sp in spec_files():
        r = rel(sp).replace("specs/", "", 1)
        if r in FLOW_EXEMPT:
            continue
        for i, line in enumerate(
                sp.read_text(encoding="utf-8", errors="replace").splitlines(), 1):
            if line.startswith("> **状态**"):
                continue
            m = FLOW_WORDS.search(line)
            if m:
                errs.append(f"[I] {rel(sp)}:{i} 出现流水词「{m.group(0)}」，"
                            f"应移到 records/：{line.strip()[:56]}")
    return errs


# ---------------------------------------------------------------- 硬失败类
def check_single_current() -> list[str]:
    """同一主题（同名 H1）只能有 1 份「定版」；声明的旧版快照必须存在。"""
    errs: list[str] = []
    by_title: dict[str, list[Path]] = {}
    for sp in spec_files():
        head = "\n".join(
            sp.read_text(encoding="utf-8", errors="replace").splitlines()[:6])
        if "状态**：定版" not in head:
            continue
        m = re.search(r"旧版[：:]\s*(.+)", head)
        if m:
            for path in re.findall(r"`([^`]+\.md)`", m.group(1)):
                if not (ROOT / path).exists():
                    errs.append(f"[H] {rel(sp)} 声明的旧版快照不存在：{path}")
        title = sp.read_text(encoding="utf-8", errors="replace").splitlines()[0].lstrip("# ")
        by_title.setdefault(title.strip(), []).append(sp)

    for title, files in by_title.items():
        if len(files) > 1:
            names = ", ".join(rel(p) for p in files)
            errs.append(f"[G] 主题「{title}」有 {len(files)} 份「定版」：{names}"
                        f" —— 同一主题只能有一份")
    return errs


def check_status_header() -> list[str]:
    errs: list[str] = []
    for sp in spec_files():
        head = "\n".join(
            sp.read_text(encoding="utf-8", errors="replace").splitlines()[:6])
        if "> **状态**：" not in head:
            errs.append(f"[F] {rel(sp)} 缺少状态头（H1 后第二行须写 `> **状态**：定版 …`）")
    return errs


def check_refs() -> list[str]:
    """引用的规格文件、R 编号、代码文件是否都还在。"""
    errs: list[str] = []
    files = spec_files()
    all_text = "\n".join(
        p.read_text(encoding="utf-8", errors="replace") for p in files)

    known_rules = set(re.findall(r"^#{2,3} (R-\d\d-\d\d)", all_text, re.M))

    # 1) 规格之间的相对路径引用
    for sp in files:
        for i, line in enumerate(
                sp.read_text(encoding="utf-8", errors="replace").splitlines(), 1):
            for m in re.finditer(r"`((?:\d\d-[^`/]+)/[^`]+\.md)`", line):
                target = SPECS / m.group(1)
                if not target.exists():
                    errs.append(f"[R1] {rel(sp)}:{i} 引用的规格不存在：{m.group(1)}")

    # 2) 引用的 R 编号是否存在
    for sp in files:
        for i, line in enumerate(
                sp.read_text(encoding="utf-8", errors="replace").splitlines(), 1):
            for rid in set(re.findall(r"R-\d\d-\d\d", line)):
                if rid not in known_rules:
                    errs.append(f"[R2] {rel(sp)}:{i} 引用的规则未定义：{rid}")

    # 3) 引用的代码文件是否存在
    CODE = re.compile(r"`([A-Za-z0-9_][\w./-]*\.(?:pyw?|js|css|html|cs|iss))`")
    for sp in files:
        for i, line in enumerate(
                sp.read_text(encoding="utf-8", errors="replace").splitlines(), 1):
            for name in set(CODE.findall(line)):
                if name.startswith(("http", "//")) or name in THIRD_PARTY:
                    continue
                hits = list(ROOT.glob(f"src/**/{name}")) + \
                       list(ROOT.glob(f"installer/**/{name}"))
                if not hits and not (ROOT / name).exists():
                    errs.append(f"[R3] {rel(sp)}:{i} 引用的代码文件找不到：{name}")
    return errs


def _out(s: str) -> None:
    """Windows 控制台常为 GBK，直接 print 含特殊符号会 UnicodeEncodeError。"""
    try:
        print(s)
    except UnicodeEncodeError:
        enc = sys.stdout.encoding or "utf-8"
        sys.stdout.buffer.write((s + "\n").encode(enc, errors="replace"))


def main() -> int:
    hard = check_single_current() + check_status_header()
    soft = (check_features() + check_pending_rules() + check_status_doc()
            + check_no_line_refs() + check_changelog_unique() + check_flow_words()
            + check_refs())

    if soft:
        _out(f"SPECS_CHECK_WARN 共 {len(soft)} 处需要处理（不阻止提交）：")
        for e in soft:
            _out("  " + e)
        _out("")

    if hard:
        _out(f"SPECS_CHECK_FAIL 共 {len(hard)} 处硬失败（阻止提交）：")
        for e in hard:
            _out("  " + e)
        _out("")
        _out("硬失败只有两类：同一主题两份定版 / 定版缺旧版快照。先归档旧版再提交。")
        return 1

    if not soft:
        _out("SPECS_CHECK_PASS")
    else:
        _out("SPECS_CHECK_PASS_WITH_WARNINGS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
