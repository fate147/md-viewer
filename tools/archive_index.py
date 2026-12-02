#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""生成 records/archive/INDEX.md（归档索引）。

归档件只增不改；索引是「找旧东西的地图」，由本脚本重新生成，不手改。

用法：
    py -3.12 tools/archive_index.py
"""

from __future__ import annotations

import re
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
ARCHIVE = ROOT / "records" / "archive"
OUT = ARCHIVE / "INDEX.md"

# 分区：(目录相对 archive 的路径, 标题, 说明)
SECTIONS = [
    ("规格旧版", "规格旧版", "被新规格取代的旧版规格。改规则时整篇移入，不删除。"),
    ("旧体系", "旧体系（SDD 重建前的 archive）", "重建前的历史材料：排查报告、体检、方案、计划、决策记录。"),
    ("工具旧版", "工具旧版", "被重写的检查/闸门脚本的旧版本，留作对照。"),
]

DATE_RE = re.compile(r"(20\d\d)-?(\d\d)-?(\d\d)")


def guess_date(p: Path) -> str:
    """从文件名猜日期：20261127 / 2026-11-27 / 2026-12-02。"""
    m = DATE_RE.search(p.stem)
    return f"{m.group(1)}-{m.group(2)}-{m.group(3)}" if m else "—"


def first_heading(p: Path) -> str:
    try:
        for line in p.read_text(encoding="utf-8", errors="replace").splitlines():
            s = line.strip()
            if s.startswith("# "):
                return s[2:].strip()
            if not s or s.startswith(("#", ">", "<!--", "//", "\"\"\"", "'''", "-*-")):
                continue
            if s.startswith(("import ", "from ", "#!/")):
                continue
            return s[:60]
    except Exception:
        pass
    return ""


def scan(d: Path) -> list[Path]:
    if not d.is_dir():
        return []
    return sorted(
        [x for x in d.rglob("*") if x.is_file() and x != OUT and x.suffix in (".md", ".py")],
        key=lambda x: (guess_date(x), str(x)),
    )


def table(files: list[Path], base: Path) -> list[str]:
    if not files:
        return ["_（无）_", ""]
    rows = ["| 日期 | 文件 | 一句话 |", "|---|---|---|"]
    for f in files:
        relp = f.relative_to(base).as_posix()
        rows.append(f"| {guess_date(f)} | `{relp}` | {first_heading(f)} |")
    rows.append("")
    return rows


def main() -> int:
    lines = [
        "# 归档索引",
        "",
        "> **本文件由 `tools/archive_index.py` 生成，不要手改**（手改会被下次覆盖）。",
        "> 归档件只增不改；这里只解决「旧东西去哪找」。",
        "> 现行规则一律看 `specs/`，现行进度看 `records/status.md`。",
        "",
    ]

    # 规格旧版：顶层文件 + 按主题子目录
    old_specs = ARCHIVE / "规格旧版"
    if old_specs.is_dir():
        lines += ["## 规格旧版", "",
                  "被新规格取代的旧版规格。改规则时整篇移入，不删除、不留原地。", ""]
        tops = sorted([p for p in old_specs.iterdir() if p.is_file()])
        if tops:
            lines += table(tops, ARCHIVE)
        for sub in sorted([p for p in old_specs.iterdir() if p.is_dir()]):
            lines += [f"### {sub.name}", ""]
            lines += table(scan(sub), ARCHIVE)

    # 旧体系
    legacy = ARCHIVE / "旧体系"
    if legacy.is_dir():
        lines += ["## 旧体系（SDD 重建前的 archive）", "",
                  "重建前的历史材料：排查报告、体检、方案、计划、决策记录。"
                  "其中对 `docs/...` 的指针全部失效。", ""]
        plans = legacy / "plans"
        if plans.is_dir():
            lines += ["### 已完成的计划", ""]
            lines += table(scan(plans), ARCHIVE)
        rest = [p for p in scan(legacy) if plans not in p.parents]
        lines += ["### 报告与材料", ""]
        lines += table(rest, ARCHIVE)

    # 工具旧版
    tools_old = ARCHIVE / "工具旧版"
    if tools_old.is_dir():
        lines += ["## 工具旧版", "",
                  "被重写的检查/闸门脚本的旧版本，留作对照。", ""]
        lines += table(scan(tools_old), ARCHIVE)

    OUT.write_text("\n".join(lines) + "\n", encoding="utf-8")
    n = len([x for x in ARCHIVE.rglob("*") if x.is_file() and x != OUT])
    print(f"INDEX.md 已生成：收录 {n} 份归档件")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
