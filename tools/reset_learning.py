#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""重置学习记录：清空学习队列/复习队列/复习日志，把所有「已学」重置为未学状态。
**保留**：熟词标记（user_words）、设置（settings）、词库静态数据。
（标记熟词的词本来就不在复习队列里，两者无交集，重置不会影响熟词。）

默认清用户数据副本（%LocalAppData%\\FishWord\\fishword.db，程序唯一读写的数据源）；
--also-dev 同时清开发库（种子里的测试残留，避免以后 bump 版本迁移时混入）。

用法：
    python tools/reset_learning.py                 # 清用户数据副本
    python tools/reset_learning.py --also-dev      # 副本 + 开发库
"""

import argparse
import os
import sqlite3
import sys

try:
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
except Exception:
    pass

TABLES = ["daily_study", "memory_states", "review_logs"]


def reset(db_path):
    con = sqlite3.connect(db_path)
    cur = con.cursor()
    before = {t: cur.execute(f"SELECT COUNT(*) FROM {t}").fetchone()[0] for t in TABLES}
    for t in TABLES:
        cur.execute(f"DELETE FROM {t}")
    con.commit()
    known = cur.execute("SELECT COUNT(*) FROM user_words WHERE is_known = 1").fetchone()[0]
    con.close()
    return before, known


def main():
    ap = argparse.ArgumentParser(description="重置学习记录（保留熟词与设置）")
    ap.add_argument("--also-dev", action="store_true", help="同时清开发库 resources/fishword.db")
    ap.add_argument("--db", default=None, help="指定 db（默认用户数据副本）")
    args = ap.parse_args()

    targets = []
    if args.db:
        targets.append(args.db)
    else:
        app = os.path.join(os.environ.get("LOCALAPPDATA", ""), "FishWord", "fishword.db")
        if os.path.exists(app):
            targets.append(app)
        if args.also_dev and os.path.exists("resources/fishword.db"):
            targets.append("resources/fishword.db")

    for db in targets:
        before, known = reset(db)
        print(f"[{db}]")
        print(f"  已清空: daily_study {before['daily_study']} / memory_states {before['memory_states']} / review_logs {before['review_logs']}")
        print(f"  保留: 熟词 {known} 个（未动）")


if __name__ == "__main__":
    main()
