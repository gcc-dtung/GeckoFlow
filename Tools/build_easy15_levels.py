#!/usr/bin/env python3
"""
Màn dễ dùng tranh 15×15 (T-084): thu nhỏ 2× tranh ColorBlast 30×30 rồi gắn vào màn có sẵn.

Mỗi màn trong PICKS:
1. Đọc Level_<id>.bytes gốc (ColorBlast), lấy khung 30×30 (ox, oy), thu nhỏ 2×: mỗi khối 2×2 lấy màu
   nhiều nhất, hòa thì lấy màu hiếm hơn trong cả tranh (giữ nét mắt / viền).
2. Ô trống lấp màu `fill`, gộp màu theo `merge` (màu lặt vặt) → tranh kín khung, màu thuộc ColorBlastPalette.
3. Ghi đè Assets/_Project/Data/Pictures/ColorBlast/cb_0NN.json (giữ id tranh của màn).
4. Giữ nguyên bảng (tường, lỗ, vị trí rắn, cơ chế); đổi màu theo nhóm: nhóm màu cũ (xếp theo tổng pixel)
   giữ màu nếu tranh mới còn màu đó, còn lại ghép theo hạng vào màu mới (xếp theo số pixel), nhóm dư nhập vào màu mới đang "đói" nhất. Chia lại value của
   từng đốt theo tỉ lệ cũ cho khớp số pixel từng màu (bất biến màu).
5. Ảnh xem trước: Temp/levelresearch/easy15.png.

`--base`: thư mục chứa campaign_NN.json + cb_0NN.json bản 30×30 trước khi đổi (script ghi đè file trong
Assets nên chạy lại phải trỏ vào bản sao cũ).
shortcut: nguồn E:/DataGame/ColorBlast (chỉ có ở máy chủ dự án), đổi SRC nếu chuyển máy.
"""
import argparse
import collections
import json
import os
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
sys.path.insert(0, os.path.dirname(__file__))
import extract_colorblast_pictures as X  # noqa: E402
from build_campaign_pictures import CANON  # noqa: E402

SRC = r"E:/DataGame/ColorBlast/Assets/_VietPtit/Data/Text"
PIC_DIR = os.path.join(ROOT, "Assets", "_Project", "Data", "Pictures", "ColorBlast")
LV_DIR = os.path.join(ROOT, "Assets", "_Project", "Data", "Levels", "Campaign")
PREVIEW = os.path.join(ROOT, "Temp", "levelresearch", "easy15.png")
SIZE = 15

# màn -> (Level ColorBlast hoặc "own" = tranh 30×30 cũ của màn trong --base, ox, oy, màu lấp ô trống, gộp màu {hex: hex}, tên)
PICKS = {
    1: (2414, 3, 3, "#1d6553", {"#046000": "#3fac1d"}, "Octopus"),
    2: ("own", 0, 0, "#2faacf", {"#cccccc": "#cf8ab2"}, "Flower"),
    3: (2060, 3, 3, "#2faacf", {"#613e23": "#2f2f2f"}, "Tree"),
    4: (1257, 1, 0, "#2faacf", {}, "Pizza"),
    6: ("own", 0, 0, "#2faacf", {"#cccccc": "#cf8ab2"}, "Grapefruit"),
    7: (2201, 3, 3, "#3fac1d", {"#cccccc": "#c4aa70"}, "Bunny"),
}


def hex_of(color_id):
    return X.DEFAULT_COLOR_PALETTE[color_id][1].lower()


def source_grid(level_id):
    raw = X.decode_level_bytes(os.path.join(SRC, f"Level_{level_id}.bytes"))
    g = X.extract_color_grid(raw, allowed_mechanics=range(100), trim_margins=False)["grid"]
    return [[hex_of(v) if v else None for v in row] for row in g]


def downscale(grid, ox, oy):
    h, w = len(grid), len(grid[0])
    freq = collections.Counter(v for row in grid for v in row)
    out = []
    for y in range(SIZE):
        row = []
        for x in range(SIZE):
            cells = [grid[oy + 2 * y + dy][ox + 2 * x + dx]
                     if oy + 2 * y + dy < h and ox + 2 * x + dx < w else None
                     for dy in (0, 1) for dx in (0, 1)]
            cnt = collections.Counter(cells)
            top = max(cnt.values())
            best = [k for k in cnt if cnt[k] == top]
            best = [k for k in best if k] or best
            row.append(min(best, key=lambda k: (freq[k], k or "")))
        out.append(row)
    return out


def own_grid(base, lv):
    with open(os.path.join(base, f"cb_{lv:03d}.json"), encoding="utf-8") as f:
        p = json.load(f)
    assert p["width"] == 30 and p["height"] >= 30, "--base phải chứa tranh 30×30 trước khi đổi"
    pal = {e["key"]: e["color"].lower() for e in p["palette"]}
    return [[pal.get(ch) for ch in row] for row in p["rows"]], p["source"].split("_")[-1].split(".")[0]


def build_picture(lv, spec, base):
    src, ox, oy, fill, merge, name = spec
    if src == "own":
        grid, src = own_grid(base, lv)
    else:
        grid = source_grid(src)
    g = downscale(grid, ox, oy)
    g = [[merge.get(v or fill, v or fill) for v in row] for row in g]
    keys = {}
    for row in g:
        for v in row:
            keys[v] = CANON[v]
    rows = ["".join(keys[v][0] for v in row) for row in g]
    palette = [{"key": k, "color": c} for k, c in sorted(set(keys.values()))]
    return {
        "id": f"cb_{lv:03d}", "name": f"ColorBlast #{src} {name} 15x15", "theme": "ColorBlast",
        "source": f"ColorBlast/Level_{src}.bytes (thu nhỏ 2×, T-084)",
        "width": SIZE, "height": SIZE, "palette": palette, "rows": rows,
    }


def segs_of(level):
    """Mọi đốt mang màu: segs của rắn + inner (lồng nhau)."""
    for g in level["board"]["geckos"]:
        for s in g["segs"]:
            yield s
        for s in g.get("inner") or []:
            yield s


def split(total, weights):
    """Chia total theo tỉ lệ weights (dư lớn nhất), mỗi phần >= 1."""
    n = len(weights)
    sw = float(sum(weights))
    raw = [max(1.0, total * w / sw) for w in weights]
    base = [int(r) for r in raw]
    rest = total - sum(base)
    order = sorted(range(n), key=lambda i: raw[i] - base[i], reverse=True)
    i = 0
    while rest > 0:
        base[order[i % n]] += 1
        rest -= 1
        i += 1
    while rest < 0:
        j = max(range(n), key=lambda k: base[k])
        base[j] -= 1
        rest += 1
    assert sum(base) == total and min(base) >= 1, (total, weights, base)
    return base


def remap_level(level, pic):
    counts = collections.Counter(ch for row in pic["rows"] for ch in row)
    groups = collections.defaultdict(list)
    for s in segs_of(level):
        groups[s["color"]].append(s)
    old = sorted(groups, key=lambda c: -sum(s["value"] for s in groups[c]))
    new = sorted(counts, key=lambda c: -counts[c])
    if len(new) > len(old):
        raise SystemExit(f"{level['id']}: tranh {len(new)} màu > {len(old)} nhóm màu rắn")
    # màu giữ nguyên nếu tranh mới còn màu đó, phần còn lại ghép theo hạng
    mapping = {o: o for o in old if o in counts}
    free = [n for n in new if n not in mapping.values()]
    rest = [o for o in old if o not in mapping]
    mapping.update(zip(rest, free))
    for o in rest[len(free):]:
        # nhóm dư nhập vào màu mới có nhiều pixel / đốt nhất
        load = collections.Counter()
        for k, v in mapping.items():
            load[v] += len(groups[k])
        mapping[o] = max(new, key=lambda c: counts[c] / (load[c] + len(groups[o])))
    by_new = collections.defaultdict(list)
    for o, n in mapping.items():
        by_new[n].extend(groups[o])
    for n, segs in by_new.items():
        for s, v in zip(segs, split(counts[n], [s["value"] for s in segs])):
            s["value"] = v
    for s in segs_of(level):
        s["color"] = mapping[s["color"]]
    for h in level["board"]["holes"]:
        h["colors"] = [mapping[c] for c in h["colors"]]
    for g in level["board"]["geckos"]:
        for k in ("lockColor", "keyColor"):
            if g.get(k):
                g[k] = mapping[g[k]]
    for f in level["board"].get("floors") or []:
        if f.get("color"):
            f["color"] = mapping[f["color"]]
    for step in level.get("tutorial") or []:
        if step.get("highlightColor"):
            step["highlightColor"] = mapping[step["highlightColor"]]
    return mapping


def preview(pics):
    from PIL import Image, ImageDraw
    sc, pad = 16, 8
    im = Image.new("RGB", (len(pics) * (SIZE * sc + pad), SIZE * sc + 18), "#555")
    d = ImageDraw.Draw(im)
    for i, (lv, p) in enumerate(pics):
        pal = {e["key"]: e["color"] for e in p["palette"]}
        x0 = i * (SIZE * sc + pad)
        for y, row in enumerate(p["rows"]):
            for x, ch in enumerate(row):
                d.rectangle([x0 + x * sc, y * sc, x0 + x * sc + sc - 1, y * sc + sc - 1], fill=pal[ch])
        d.text((x0, SIZE * sc + 3), f"man {lv}: {p['name']}", fill="yellow")
    os.makedirs(os.path.dirname(PREVIEW), exist_ok=True)
    im.save(PREVIEW)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--base", default=LV_DIR, help="thư mục chứa campaign_NN.json bản trước khi đổi")
    ap.add_argument("--dry", action="store_true", help="chỉ dựng ảnh xem trước")
    a = ap.parse_args()
    pics = []
    for lv, spec in PICKS.items():
        pic = build_picture(lv, spec, a.base)
        pics.append((lv, pic))
        if a.dry:
            continue
        with open(os.path.join(a.base, f"campaign_{lv:02d}.json"), encoding="utf-8") as f:
            level = json.load(f)
        mapping = remap_level(level, pic)
        with open(os.path.join(PIC_DIR, f"cb_{lv:03d}.json"), "w", encoding="utf-8", newline="\n") as f:
            json.dump(pic, f, ensure_ascii=False, indent=4)
        with open(os.path.join(LV_DIR, f"campaign_{lv:02d}.json"), "w", encoding="utf-8", newline="\n") as f:
            json.dump(level, f, ensure_ascii=False, indent=4)
        print(lv, pic["name"], mapping, collections.Counter(ch for r in pic["rows"] for ch in r))
    preview(pics)


if __name__ == "__main__":
    main()
