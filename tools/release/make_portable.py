#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""组装便携版并打 zip（覆盖更新策略，全程无删除操作）：
  <staging>/            ← 解压版组装目录（gitignore 排除，可作为解压版直接使用）
    FishWord.App.exe
    resources/fishword.db  ← 发布库（prepare_release.py 产物）
    resources/basic_505.json
    resources/audio/       ← 全量发音
  <zip-out> ← 上述目录的压缩包（发布仓库 dist/ 下，作为 Release 附件）

用法：
    python tools/release/make_portable.py \
        --publish src/FishWord.App/bin/Release/net9.0-windows/win-x64/publish \
        --release-db resources/fishword_release.db \
        --staging <发布目录>/dist/_portable/FishWord \
        --zip-out <发布目录>/dist/FishWord-portable.zip
"""

import argparse
import os
import shutil
import sys
import zipfile

try:
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
except Exception:
    pass

EXCLUDE = {".pdb"}  # 打包排除符号文件


def main():
    ap = argparse.ArgumentParser(description="组装便携版 zip（覆盖更新策略）")
    ap.add_argument("--publish", default="src/FishWord.App/bin/Release/net9.0-windows/win-x64/publish")
    ap.add_argument("--updater", default=None, help="updater.exe 路径（随程序一起分发，可选）")
    ap.add_argument("--release-db", default="resources/fishword_release.db")
    ap.add_argument("--basic505", default="resources/basic_505.json")
    ap.add_argument("--audio-pack", default="resources/audio-pack")
    ap.add_argument("--staging", required=True, help="便携版组装目录（gitignore 排除）")
    ap.add_argument("--zip-out", required=True, help="zip 输出路径（发布仓库 dist/ 下）")
    args = ap.parse_args()

    root = args.staging
    # 清空旧 staging（避免上次打包的残留文件，如已被单文件化的 dll 混入 zip/安装器）
    if os.path.exists(root):
        shutil.rmtree(root, ignore_errors=True)
    os.makedirs(root, exist_ok=True)

    # 1. publish 产物（exe + 原生 dll，覆盖拷贝）
    n = 0
    for f in os.listdir(args.publish):
        if any(f.endswith(ext) for ext in EXCLUDE):
            continue
        shutil.copy2(os.path.join(args.publish, f), os.path.join(root, f))
        n += 1
    print(f"publish 产物拷贝 {n} 个文件")

    # 1.5 updater（自动更新器，随程序一起分发）
    if args.updater and os.path.exists(args.updater):
        shutil.copy2(args.updater, os.path.join(root, "FishWord.Updater.exe"))
        print("FishWord.Updater.exe 已就位")

    # 2. 发布库 + 505 名单
    os.makedirs(os.path.join(root, "resources"), exist_ok=True)
    shutil.copy2(args.release_db, os.path.join(root, "resources", "fishword.db"))
    shutil.copy2(args.basic505, os.path.join(root, "resources", "basic_505.json"))
    print("resources/fishword.db + basic_505.json 已就位")

    # 3. 音频包（26 zip + manifest，原样分发，程序增量解压）
    shutil.copytree(args.audio_pack, os.path.join(root, "resources", "audio-pack"), dirs_exist_ok=True)
    n_pack = len([f for f in os.listdir(os.path.join(root, "resources", "audio-pack")) if f.endswith(".zip")])
    print(f"resources/audio-pack/ 已就位（{n_pack} 个 zip）")

    # 4. 打 zip（覆盖旧 zip 文件）
    os.makedirs(os.path.dirname(args.zip_out), exist_ok=True)
    if os.path.exists(args.zip_out):
        os.remove(args.zip_out)
    zip_base = os.path.dirname(args.zip_out)
    with zipfile.ZipFile(args.zip_out, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as zf:
        for dirpath, _, filenames in os.walk(root):
            for f in filenames:
                full = os.path.join(dirpath, f)
                arc = os.path.relpath(full, zip_base)
                zf.write(full, arc)

    print(f"完成：{args.zip_out}（{os.path.getsize(args.zip_out) / 1024 / 1024:.1f} MB）")


if __name__ == "__main__":
    main()
