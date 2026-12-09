#!/usr/bin/env python3
"""Gộp Temp/levelresearch/cands/campaign_NN_b<seed>.json (danh sách ứng viên) thành campaign_NN_k.json + campaign_NN_k.order.txt cho Unity chọn."""
import glob
import json
import os

DIR = os.path.join(os.path.dirname(__file__), "..", "Temp", "levelresearch", "cands")
counts = {}
for path in sorted(glob.glob(os.path.join(DIR, "campaign_??_b*.json"))):
    name = os.path.basename(path)[:11]
    base = os.path.join(DIR, name)
    with open(path, encoding="utf-8") as f:
        alts = json.load(f)
    for alt in alts:
        k = counts.get(name, 0)
        counts[name] = k + 1
        with open(f"{base}_{k}.json", "w", encoding="utf-8") as f:
            json.dump(alt["level"], f, indent=4, ensure_ascii=False)
        with open(f"{base}_{k}.order.txt", "w", encoding="utf-8") as f:
            f.write(",".join(str(i) for i in alt["order"]))
print(" ".join(f"{n[9:]}:{c}" for n, c in sorted(counts.items())))
