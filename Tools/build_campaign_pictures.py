#!/usr/bin/env python3
"""
Dựng 30 tranh campaign (T-079) từ tranh ColorBlast đã xuất (Temp/levelresearch/cb_pics/cbx_<id>.json).

Mỗi tranh:
1. Lấp nền trong suốt '.' bằng 1 màu nền (tranh cần kín khung).
2. Bỏ chấm ký hiệu vật cản của game gốc: cụm cùng màu <= 9 pixel chỉ giáp màu nền hoặc mép tranh.
3. Cắt hàng / cột toàn màu nền ở mép (giữ 1 hàng / cột lề) cho chủ thể to hơn.
4. Đệm 2 bên: mép hàng là mảng phong cảnh dày (>= 4 ô cùng màu) thì kéo dài, còn lại màu nền; tới tỉ lệ ~TARGET_ASPECT (tối đa 30 cột, rộng hơn thì cắt lề) để tranh kín bề ngang khung.
5. Ghi Assets/_Project/Data/Pictures/ColorBlast/cb_0NN.json và ảnh xem trước Temp/levelresearch/final30.png.

shortcut: nguồn là Temp/levelresearch/cb_pics (git-ignore), xuất lại bằng Temp/levelresearch/extract_colorblast_all.py nếu mất.
"""
import json
import os
from collections import Counter, deque

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
SRC = os.path.join(ROOT, "Temp", "levelresearch", "cb_pics")
OUT = os.path.join(ROOT, "Assets", "_Project", "Data", "Pictures", "ColorBlast")
PREVIEW = os.path.join(ROOT, "Temp", "levelresearch", "final30.png")

# Màn -> id tranh ColorBlast (dễ -> khó; màn 5, 10, 15, 20, 25, 30 là màn khó).
PICKS = [4103, 2051, 1533, 4626, 1238, 1168, 127, 4571, 2161, 4731,
         4447, 2591, 3043, 4999, 2031, 3585, 5051, 3330, 129, 3310,
         12124, 3324, 4587, 4985, 3191, 5123, 4510, 193, 4738, 5090]

TARGET_ASPECT = 1.65
MAX_W, MAX_H = 30, 32  # T-081: rộng tối đa 30 (PictureData.MaxWidth)
MARKER_MAX = 9

# Màu khối theo ColorBlastPalette.cs (Pink / Brown dùng mã đang lưu trong game).
CANON = {
    "#0073ff": ("B", "#0073FF"), "#0e39cc": ("D", "#0E39CC"), "#2f2f2f": ("K", "#2F2F2F"),
    "#3fac1d": ("G", "#3FAC1D"), "#ff6200": ("O", "#FF6200"), "#c04983": ("P", "#CE3B92"),
    "#ce3b92": ("P", "#CE3B92"), "#7829e1": ("V", "#7829E1"), "#a00d0d": ("R", "#A00D0D"),
    "#2faacf": ("T", "#2FAACF"), "#d2a626": ("Y", "#D2A626"), "#cccccc": ("W", "#CCCCCC"),
    "#613e23": ("N", "#692C17"), "#692c17": ("N", "#692C17"), "#046000": ("F", "#046000"),
    "#1d6553": ("E", "#1D6553"), "#bf83e2": ("L", "#BF83E2"), "#959d67": ("S", "#959D67"),
    "#c37b7c": ("A", "#C37B7C"), "#878ec0": ("I", "#878EC0"), "#8d404d": ("C", "#8D404D"),
    "#c4aa70": ("M", "#C4AA70"), "#b2544a": ("H", "#B2544A"), "#888795": ("U", "#888795"),
    "#474652": ("Z", "#474652"), "#39205d": ("Q", "#39205D"), "#aa1d62": ("J", "#AA1D62"),
    "#cf8ab2": ("X", "#CF8AB2"), "#d2914f": ("9", "#D2914F"), "#ffffff": ("8", "#FFFFFF"),
}
FILL_CHOICES = ["#2faacf", "#878ec0", "#cf8ab2", "#959d67"]


def load(pid):
    with open(os.path.join(SRC, f"cbx_{pid}.json"), encoding="utf-8") as f:
        d = json.load(f)
    colors = {e["key"]: e["color"].lower() for e in d["palette"]}
    grid = [[colors[ch] if ch != "." else None for ch in row] for row in d["rows"]]
    return grid


def border_cells(h, w):
    for r in range(h):
        for c in range(w):
            if r in (0, h - 1) or c in (0, w - 1):
                yield r, c


def process(grid):
    h, w = len(grid), len(grid[0])
    used = {v for row in grid for v in row if v}
    if any(v is None for row in grid for v in row):
        fill = next(c for c in FILL_CHOICES if c not in used)
        grid = [[v or fill for v in row] for row in grid]
    bg = Counter(grid[r][c] for r, c in border_cells(h, w)).most_common(1)[0][0]

    # Chấm ký hiệu: cụm nhỏ chỉ giáp nền / mép (2 lượt: chấm dính chấm khác màu).
    for _ in range(2):
        grid = clean_markers(grid, bg)
    return crop_and_pad(grid, bg)


def clean_markers(grid, bg):
    h, w = len(grid), len(grid[0])
    seen = [[False] * w for _ in range(h)]
    for r0 in range(h):
        for c0 in range(w):
            if seen[r0][c0] or grid[r0][c0] == bg:
                continue
            col = grid[r0][c0]
            comp, q, ok = [], deque([(r0, c0)]), True
            seen[r0][c0] = True
            while q:
                r, c = q.popleft()
                comp.append((r, c))
                for dr, dc in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    rr, cc = r + dr, c + dc
                    if not (0 <= rr < h and 0 <= cc < w):
                        continue
                    if grid[rr][cc] == col:
                        if not seen[rr][cc]:
                            seen[rr][cc] = True
                            q.append((rr, cc))
                    elif grid[rr][cc] != bg:
                        ok = False
            if ok and len(comp) <= MARKER_MAX:
                for r, c in comp:
                    grid[r][c] = bg
    return grid


def crop_and_pad(grid, bg):
    # Cắt mép toàn nền, giữ 1 lề.
    def row_bg(r): return all(v == bg for v in grid[r])
    def col_bg(c): return all(grid[r][c] == bg for r in range(len(grid)))
    while len(grid) > 16 and row_bg(0) and row_bg(1):
        grid = grid[1:]
    while len(grid) > 16 and row_bg(-1) and row_bg(-2):
        grid = grid[:-1]
    while len(grid[0]) > 16 and col_bg(0) and col_bg(1):
        grid = [row[1:] for row in grid]
    while len(grid[0]) > 16 and col_bg(len(grid[0]) - 1) and col_bg(len(grid[0]) - 2):
        grid = [row[:-1] for row in grid]
    assert len(grid) <= MAX_H, f"cao {len(grid)} > {MAX_H}"
    while len(grid[0]) > MAX_W:  # T-081: cắt lề xen kẽ 2 bên cho vừa bề ngang
        grid = [row[1:] for row in grid] if len(grid[0]) % 2 else [row[:-1] for row in grid]

    h, w = len(grid), len(grid[0])
    target = min(MAX_W, max(w, round(h * TARGET_ASPECT)))
    left = (target - w) // 2
    right = target - w - left
    lefts = [edge_fill(row, bg) for row in grid]
    rights = [edge_fill(row[::-1], bg) for row in grid]
    for fills in (lefts, rights):
        for r in range(len(fills)):
            # Vạch 1 hàng kéo dài thành sọc xấu: chỉ giữ khi hàng trên hoặc dưới cũng kéo dài.
            if fills[r] != bg and all(fills[k] == bg for k in (r - 1, r + 1) if 0 <= k < len(fills)):
                fills[r] = bg
    grid = [[lefts[r]] * left + row + [rights[r]] * right for r, row in enumerate(grid)]
    return grid


def edge_fill(row, bg, run=4):
    """Màu đệm cho 1 mép hàng: pixel mép nếu là mảng phong cảnh dày (cùng màu >= run ô), ngược lại màu nền."""
    return row[0] if all(v == row[0] for v in row[:run]) else bg


def to_json(grid, lv, pid):
    keys = {}
    for v in sorted({v for row in grid for v in row}):
        keys[v] = CANON[v]
    palette = [{"key": k, "color": hexc} for k, hexc in sorted(set(keys.values()))]
    assert len({p["key"] for p in palette}) == len(palette)
    return {
        "id": f"cb_{lv:03d}",
        "name": f"ColorBlast #{pid}",
        "theme": "ColorBlast",
        "source": f"ColorBlast/Level_{pid}.bytes",
        "width": len(grid[0]),
        "height": len(grid),
        "palette": palette,
        "rows": ["".join(keys[v][0] for v in row) for row in grid],
    }


def main():
    from PIL import Image, ImageDraw
    previews = []
    for lv, pid in enumerate(PICKS, 1):
        pic = to_json(process(load(pid)), lv, pid)
        with open(os.path.join(OUT, f"{pic['id']}.json"), "w", encoding="utf-8", newline="\n") as f:
            json.dump(pic, f, indent=4, ensure_ascii=False)
            f.write("\n")
        colors = {p["key"]: p["color"] for p in pic["palette"]}
        img = Image.new("RGB", (pic["width"], pic["height"]))
        for r, row in enumerate(pic["rows"]):
            for c, ch in enumerate(row):
                img.putpixel((c, r), tuple(int(colors[ch][i:i + 2], 16) for i in (1, 3, 5)))
        previews.append((lv, pid, pic, img.resize((pic["width"] * 5, pic["height"] * 5), Image.NEAREST)))
        print(f"{lv:2d} {pid:6d} {pic['width']}x{pic['height']} colours={len(pic['palette'])} px={sum(len(r) for r in pic['rows'])}")

    cw, ch = 240, 175
    sheet = Image.new("RGB", (5 * cw, 6 * ch), (40, 40, 60))
    d = ImageDraw.Draw(sheet)
    for i, (lv, pid, pic, im) in enumerate(previews):
        im.thumbnail((cw - 8, ch - 20))
        x, y = (i % 5) * cw + 4, (i // 5) * ch + 2
        sheet.paste(im, (x, y))
        d.text((x, y + ch - 18), f"{lv}: {pid} {pic['width']}x{pic['height']} c{len(pic['palette'])}", fill=(255, 255, 255))
    sheet.save(PREVIEW)


if __name__ == "__main__":
    main()
