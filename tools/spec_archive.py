#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""规格改版的归档帮手。

改一份规格时用它，保证「旧的一定归档、新的只有一份」：

    py -3.12 tools/spec_archive.py specs/40-功能域/00-阅读渲染与长文档.md

做的事：
  1. 把旧文 `git mv` 到 records/archive/规格旧版/<层>/<名>-<今天>.md
  2. 在原位置留一份骨架（H1 + 状态头「草案」+ 指向旧版），供你填新规则
  3. 打印新状态头，定版时把它贴进骨架
  4. 重算 records/archive/INDEX.md

只做机械动作，不写规则正文——正文由人写，规格才有意义。
"""

from __future__ import annotations

import datetime as _dt
import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SPECS = ROOT / "specs"
ARCHIVE = ROOT / "records" / "archive" / "规格旧版"

# 与 tools/specs_check.py / tools/sdd_gate.py 保持一致
LAYERS = (
    "00-总纲", "10-架构", "20-装载与标签", "30-数据与契约",
    "40-功能域", "50-用户流程", "60-视觉与排版", "90-机制",
)


def git_mv(src: Path, dst: Path) -> bool:
    dst.parent.mkdir(parents=True, exist_ok=True)
    try:
        subprocess.run(["git", "mv", str(src), str(dst)],
                       cwd=ROOT, check=True,
                       capture_output=True, text=True)
        return True
    except subprocess.CalledProcessError:
        # 未入库的新文件走普通移动
        shutil.move(str(src), str(dst))
        return False


def main(argv: list[str]) -> int:
    if len(argv) < 2:
        print(__doc__)
        return 2

    src = Path(argv[1])
    if not src.is_absolute():
        src = ROOT / src
    if not src.exists():
        print(f"找不到文件：{src}")
        return 2

    layer = src.parent.name
    if layer not in LAYERS:
        print(f"「{layer}」不在已知层里：{', '.join(LAYERS)}")
        return 2

    today = _dt.date.today().isoformat()
    title = ""
    for line in src.read_text(encoding="utf-8", errors="replace").splitlines():
        if line.startswith("# "):
            title = line[2:].strip()
            break
    if not title:
        title = src.stem

    dst = ARCHIVE / layer / f"{src.stem}-{today}.md"
    if dst.exists():
        print(f"归档目标已存在，先处理它：{dst.relative_to(ROOT)}")
        return 1

    used_git = git_mv(src, dst)
    rel_dst = dst.relative_to(ROOT).as_posix()

    skeleton = (
        f"# {title}\n"
        f"\n"
        f"> **状态**：草案 v1.1 ｜ 起草日 {today} ｜ "
        f"旧版：`{rel_dst}` ｜ 对应代码：`（待填）`\n"
        f"> **本文只回答**：（一句话写清这份规格管什么）\n"
        f"\n"
        f"<!-- 从旧版抄规则过来，只留「现在必须成立」的部分：\n"
        f"     删掉日期、批次、实测数字、迁移状态；数值只写一次。 -->\n"
        f"\n"
        f"## 与其它规格的依赖\n"
        f"\n"
        f"<!-- 引用写 `文件` `符号名`，禁止写 文件:行号 -->\n"
    )
    src.write_text(skeleton, encoding="utf-8")

    print(f"{'git mv' if used_git else 'mv'}  {src.relative_to(ROOT)} -> {rel_dst}")
    print(f"骨架已留：{src.relative_to(ROOT)}（状态「草案」，写完改「定版」）")
    print()
    print("定版时把状态头改成：")
    print(f"> **状态**：定版 v1.1 ｜ 定版日 {today} ｜ 旧版：`{rel_dst}` ｜ 对应代码：`<commit>`")

    try:
        subprocess.run([sys.executable, str(ROOT / "tools" / "archive_index.py")],
                       cwd=ROOT, check=False)
    except Exception:
        pass
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv))
