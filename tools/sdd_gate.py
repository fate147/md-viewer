#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""SDD 提交闸门（commit-msg hook）。

规则：
- 改行为/数值/布局/字段/契约 → 提交信息写 `Spec: <层名>`，例如 `Spec: 40-功能域`；
  多层用逗号：`Spec: 30-数据与契约,40-功能域`。
- 纯实现/小 bug/重构/性能/打包/文档整理 → 写 `Spec: none`。
- `feat` 类型提交必须列层名，写 `none` 或缺失一律拒绝。

层名清单见 specs/README.md；新增层必须同步本文件 LAYERS。

用法：commit-msg hook 会把提交信息文件路径作为 argv[1] 传入。
"""

from __future__ import annotations

import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent

# 规格层级目录（与 tools/specs_check.py LAYERS 保持一致）
LAYERS = (
    "00-总纲", "10-架构", "20-装载与标签", "30-数据与契约",
    "40-功能域", "50-用户流程", "60-视觉与排版", "90-机制",
)


def fail(msg: str) -> int:
    print("", file=sys.stderr)
    print("=" * 60, file=sys.stderr)
    print("SDD GATE: COMMIT BLOCKED", file=sys.stderr)
    print(msg, file=sys.stderr)
    print("=" * 60, file=sys.stderr)
    return 1


def staged_files() -> set[str]:
    try:
        out = subprocess.check_output(
            ["git", "-c", "core.quotepath=false", "-C", str(ROOT),
             "diff", "--cached", "--name-only", "--diff-filter=ACMR"],
            text=True, encoding="utf-8", errors="replace")
    except Exception:
        return set()
    return {line.strip().replace("\\", "/") for line in out.splitlines()
            if line.strip()}


def main(argv: list[str]) -> int:
    if len(argv) < 2:
        return 0
    msg_path = Path(argv[1])
    try:
        text = msg_path.read_text(encoding="utf-8", errors="replace")
    except Exception:
        return 0

    lines = [ln.strip() for ln in text.splitlines()
             if ln.strip() and not ln.strip().startswith("#")]
    subject = lines[0] if lines else ""
    is_feat = bool(re.match(r"^feat(?:\([^)]*\))?!?\s*:", subject, re.I))

    m = re.search(r"(?im)^\s*Spec(?:-Impact)?\s*:\s*(.+?)\s*$", text)
    spec = m.group(1).strip() if m else None
    spec_none = (spec is None or spec.lower() in ("none", "no", "-"))

    if is_feat and spec_none:
        return fail("feat 提交必须声明规格落点，例如 `Spec: 40-功能域`；\n"
                    "纯实现改动请用 fix/refactor 类型并写 `Spec: none`。")

    if spec_none:
        return 0

    ids = [x for x in re.split(r"[,，\s]+", spec or "") if x]
    unknown = [x for x in ids if x not in LAYERS]
    if unknown:
        return fail("`Spec:` 出现未知层名：" + ", ".join(unknown) + "\n"
                    "可用层名：" + " / ".join(LAYERS) + "\n"
                    "不改规格请写 `Spec: none`。")

    changed = staged_files()
    missing = []
    for sid in ids:
        prefix = f"specs/{sid}/"
        if not any(p.startswith(prefix) for p in changed):
            missing.append(f"specs/{sid}/*.md")
    if changed and "records/changelog.md" not in changed:
        missing.append("records/changelog.md")
    if missing:
        return fail("声明了规格但本次提交未包含：\n  - " + "\n  - ".join(missing))

    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
