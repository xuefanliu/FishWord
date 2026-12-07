#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""把 resources/audio/ 按首字母（忽略大小写）分 26 个 zip 到 resources/audio-pack/，
并生成 audio-manifest.json（zip 名 → SHA256）。程序按哈希增量解压，音频更新自动识别、无需人工清单。

用法：python tools/build_audio_pack.py --audio resources/audio --out resources/audio-pack
"""

import argparse
import hashlib
import json
import os
import sys
import zipfile
from collections import defaultdict

try:
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
except Exception:
    pass


def sha256(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(8192), b""):
            h.update(chunk)
    return h.hexdigest()


def main():
    ap = argparse.ArgumentParser(description="音频按首字母分 26 zip + manifest")
    ap.add_argument("--audio", default="resources/audio")
    ap.add_argument("--out", default="resources/audio-pack")
    args = ap.parse_args()

    groups = defaultdict(list)
    for f in sorted(os.listdir(args.audio)):
        if not f.lower().endswith(".mp3"):
            continue
        groups[f[0].lower()].append(os.path.join(args.audio, f))

    os.makedirs(args.out, exist_ok=True)
    # 清空旧的 zip（避免残留上次的 zip）
    for old in os.listdir(args.out):
        if old.endswith(".zip") or old == "audio-manifest.json":
            os.remove(os.path.join(args.out, old))

    manifest = {"version": 1, "packs": {}}
    total = 0
    for letter in sorted(groups):
        zip_name = f"{letter}.zip"
        zip_path = os.path.join(args.out, zip_name)
        with zipfile.ZipFile(zip_path, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as zf:
            for mp3 in groups[letter]:
                zf.write(mp3, os.path.basename(mp3))
        manifest["packs"][zip_name] = {"sha256": sha256(zip_path), "count": len(groups[letter])}
        total += len(groups[letter])
        print(f"  {zip_name}: {len(groups[letter])} 个 mp3")

    with open(os.path.join(args.out, "audio-manifest.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, ensure_ascii=False, indent=2)
    print(f"完成：{len(groups)} 个 zip，共 {total} 个 mp3")


if __name__ == "__main__":
    main()
