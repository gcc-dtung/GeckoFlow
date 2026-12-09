#!/usr/bin/env python3
"""
Extract real pixel-art PictureData JSON files for SnackyGo from ColorBlastBlockShooter
Level_*.bytes assets (GZip-compressed Google Protobuf `DataLevel` binaries).

Format summary (discovered from ColorBlastBlockShooter):
  - File: GZip stream containing a protobuf `DataLevel` message.
  - `DataLevel` field 2 (`DataMapBlocks`, repeated `Layer`):
      - `Layer` field 1 (`Rows`, repeated `Row`):
          - `Row` field 1 (`Values`, packed int64 varints).
  - Each non-zero `long` cell value is decimal-packed:
      - `mechanic = value % 100` (1 = Normal, 5 = Hidden, 0 = Empty, others = special blockers)
      - `idColor  = (value // 100) % 100` (1-based: 1..27 -> `PixelMaterial (idColor - 1)`)
  - Y-axis orientation: Unity world-space bottom-up in source (`raw[0]` is bottom row),
    so rows are reversed vertically (`rows[0]` = top row) to match SnackyGo `PictureData`.

Usage examples:
  python Tools/extract_colorblast_pictures.py --stats
  python Tools/extract_colorblast_pictures.py --preview 1 102 107 108
  python Tools/extract_colorblast_pictures.py --export --count 30
  python Tools/extract_colorblast_pictures.py --export --levels 1 102 3 6 107 108
"""

import argparse
import glob
import gzip
import hashlib
import json
import os
import re
import sys
from collections import Counter
from typing import Dict, List, Optional, Sequence, Tuple

DEFAULT_SOURCE_DIR = (
    r"E:\DataGame\ColorBlastBlockShooter\ExportedProject\ExportedProject"
    r"\Assets\ConvertData\DataGD\DataNormal"
)
DEFAULT_MATERIALS_DIR = (
    r"E:\DataGame\ColorBlastBlockShooter\ExportedProject\ExportedProject"
    r"\Assets\MonoBehaviour"
)
DEFAULT_OUTPUT_DIR = (
    r"e:\Everything\Git\GeckoGo\Assets\_Project\Data\Pictures\ColorBlast"
)

MIN_DIM = 15
MAX_DIM = 32

# Authoritative 27-color palette extracted from PixelMaterial 0..26 .asset files.
# Binary idColor (1..27) maps to PixelMaterialSO.id = idColor - 1 (0..26).
# Tuple: (material_name, hex_color, preferred_key)
DEFAULT_COLOR_PALETTE: Dict[int, Tuple[str, str, str]] = {
    1:  ("Blue",         "#0073ff", "B"),
    2:  ("Dark Blue",    "#0e39cc", "D"),
    3:  ("Black",        "#2f2f2f", "K"),
    4:  ("Green",        "#3fac1d", "G"),
    5:  ("Orange",       "#ff6200", "O"),
    6:  ("Pink",         "#c04983", "P"),
    7:  ("Purple",       "#7829e1", "V"),
    8:  ("Red",          "#a00d0d", "R"),
    9:  ("Turquoise",    "#2faacf", "T"),
    10: ("Yellow",       "#d2a626", "Y"),
    11: ("White",        "#cccccc", "W"),
    12: ("Brown",        "#613e23", "N"),
    13: ("Dark Green",   "#046000", "F"),
    14: ("Emerald",      "#1d6553", "E"),
    15: ("Lilac",        "#bf83e2", "L"),
    16: ("Sage",         "#959d67", "S"),
    17: ("Salmon",       "#c37b7c", "A"),
    18: ("Lavender",     "#878ec0", "I"),
    19: ("Terracotta",   "#8d404d", "C"),
    20: ("Parmesan",     "#c4aa70", "M"),
    21: ("Brick",        "#b2544a", "H"),
    22: ("Gray",         "#888795", "U"),
    23: ("DarkGray",     "#474652", "Z"),
    24: ("DarkPurple",   "#39205d", "Q"),
    25: ("GypsyPink",    "#aa1d62", "J"),
    26: ("PowderPink",   "#cf8ab2", "X"),
    27: ("PastelOrange", "#d2914f", "C"),
}

FALLBACK_KEYS = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789"


def load_palette_from_materials(materials_dir: str) -> Dict[int, Tuple[str, str, str]]:
    """Load color definitions directly from PixelMaterial *.asset files if available."""
    palette = dict(DEFAULT_COLOR_PALETTE)
    if not materials_dir or not os.path.isdir(materials_dir):
        return palette

    for path in sorted(glob.glob(os.path.join(materials_dir, "PixelMaterial *.asset"))):
        if path.endswith("_0.asset"):
            continue
        try:
            with open(path, "r", encoding="utf-8", errors="ignore") as fp:
                txt = fp.read()
        except OSError:
            continue
        m_id = re.search(r"^\s*id:\s*(\d+)", txt, re.M)
        m_name = re.search(r"^\s*m_Name:\s*PixelMaterial\s+\d+\s*-\s*(.+)", txt, re.M)
        m_col = re.search(
            r"^\s*color:\s*\{r:\s*([\d.eE\-]+),\s*g:\s*([\d.eE\-]+),\s*b:\s*([\d.eE\-]+)",
            txt,
            re.M,
        )
        if not (m_id and m_col):
            continue
        so_id = int(m_id.group(1))
        id_color = so_id + 1
        r, g, b = [max(0, min(255, round(float(v) * 255.0))) for v in m_col.groups()]
        hex_col = f"#{r:02x}{g:02x}{b:02x}"
        name = m_name.group(1).strip() if m_name else palette.get(id_color, (f"Color{id_color}", hex_col, "A"))[0]
        pref_key = palette.get(id_color, (name, hex_col, "A"))[2]
        palette[id_color] = (name, hex_col, pref_key)
    return palette


# ---------------------------------------------------------------------------
# Minimal zero-dependency Google Protobuf wire decoder
# ---------------------------------------------------------------------------

def _read_varint(buf: bytes, pos: int) -> Tuple[int, int]:
    result = 0
    shift = 0
    while True:
        b = buf[pos]
        pos += 1
        result |= (b & 0x7F) << shift
        if not (b & 0x80):
            return result, pos
        shift += 7


def _parse_pb_fields(buf: bytes) -> List[Tuple[int, int, object]]:
    pos = 0
    end = len(buf)
    fields: List[Tuple[int, int, object]] = []
    while pos < end:
        tag, pos = _read_varint(buf, pos)
        field_num = tag >> 3
        wire_type = tag & 0x07
        if wire_type == 0:
            val, pos = _read_varint(buf, pos)
            fields.append((field_num, wire_type, val))
        elif wire_type == 2:
            length, pos = _read_varint(buf, pos)
            val = buf[pos : pos + length]
            pos += length
            fields.append((field_num, wire_type, val))
        elif wire_type == 5:
            val = buf[pos : pos + 4]
            pos += 4
            fields.append((field_num, wire_type, val))
        elif wire_type == 1:
            val = buf[pos : pos + 8]
            pos += 8
            fields.append((field_num, wire_type, val))
        else:
            raise ValueError(f"Unsupported protobuf wire type: {wire_type}")
    return fields


def _decode_row(buf: bytes) -> List[int]:
    values: List[int] = []
    for field_num, wire_type, val in _parse_pb_fields(buf):
        if field_num != 1:
            continue
        if wire_type == 2:
            raw: bytes = val  # type: ignore[assignment]
            p = 0
            n = len(raw)
            while p < n:
                v, p = _read_varint(raw, p)
                if v >= (1 << 63):
                    v -= 1 << 64
                values.append(v)
        elif wire_type == 0:
            v = int(val)  # type: ignore[arg-type]
            if v >= (1 << 63):
                v -= 1 << 64
            values.append(v)
    return values


def decode_level_bytes(path: str) -> List[List[int]]:
    """Decode layer 0 of `DataLevel.DataMapBlocks` from a Level_*.bytes file."""
    with gzip.open(path, "rb") as fp:
        data = fp.read()
    for field_num, wire_type, val in _parse_pb_fields(data):
        if field_num == 2 and wire_type == 2:
            rows: List[List[int]] = []
            for r_fn, r_wt, r_val in _parse_pb_fields(val):  # type: ignore[arg-type]
                if r_fn == 1 and r_wt == 2:
                    rows.append(_decode_row(r_val))  # type: ignore[arg-type]
            return rows
    return []


# ---------------------------------------------------------------------------
# Grid extraction, trimming, validation, and PictureData serialization
# ---------------------------------------------------------------------------

def extract_color_grid(
    raw_rows: List[List[int]],
    allowed_mechanics: Sequence[int] = (1,),
    trim_margins: bool = True,
) -> Optional[dict]:
    """
    Convert raw protobuf rows (bottom-up) into a top-down color-ID grid.
    Returns None if the level contains disallowed mechanics or has no colored pixels.
    """
    if not raw_rows:
        return None

    orig_h = len(raw_rows)
    orig_w = max((len(r) for r in raw_rows), default=0)
    if orig_w == 0 or orig_h == 0:
        return None

    allowed_set = set(allowed_mechanics)
    mechs_seen = set()
    grid: List[List[int]] = []

    # Reverse Y so index 0 is the TOP row (SnackyGo PictureData convention).
    for raw_row in reversed(raw_rows):
        row: List[int] = []
        for c in range(orig_w):
            v = raw_row[c] if c < len(raw_row) else 0
            if v == 0:
                row.append(0)
                continue
            mech = v % 100
            mechs_seen.add(mech)
            if mech not in allowed_set:
                return None
            id_color = (v // 100) % 100
            if id_color < 1 or id_color > 27:
                return None
            row.append(id_color)
        grid.append(row)

    non_empty_rows = [r for r, row in enumerate(grid) if any(x > 0 for x in row)]
    if not non_empty_rows:
        return None

    if trim_margins:
        r0, r1 = non_empty_rows[0], non_empty_rows[-1]
        non_empty_cols = [
            c for c in range(orig_w) if any(grid[r][c] > 0 for r in range(r0, r1 + 1))
        ]
        c0, c1 = non_empty_cols[0], non_empty_cols[-1]
        grid = [row[c0 : c1 + 1] for row in grid[r0 : r1 + 1]]

    h = len(grid)
    w = len(grid[0])

    color_counts = Counter(x for row in grid for x in row if x > 0)
    pixel_count = sum(color_counts.values())

    # Count isolated single pixels (0 orthogonal neighbors) to filter noisy frames.
    isolated = 0
    for r in range(h):
        for c in range(w):
            if grid[r][c] == 0:
                continue
            has_neighbor = False
            for dr, dc in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                nr, nc = r + dr, c + dc
                if 0 <= nr < h and 0 <= nc < w and grid[nr][nc] > 0:
                    has_neighbor = True
                    break
            if not has_neighbor:
                isolated += 1

    grid_hash = hashlib.md5(
        ";".join(",".join(str(x) for x in row) for row in grid).encode("ascii")
    ).hexdigest()

    return {
        "grid": grid,
        "width": w,
        "height": h,
        "orig_width": orig_w,
        "orig_height": orig_h,
        "color_counts": color_counts,
        "color_count": len(color_counts),
        "pixel_count": pixel_count,
        "fill_ratio": pixel_count / float(w * h),
        "min_color_pixels": min(color_counts.values()),
        "isolated_pixels": isolated,
        "mechs": sorted(mechs_seen),
        "hash": grid_hash,
    }


def build_picture_data(
    info: dict,
    palette_map: Dict[int, Tuple[str, str, str]],
    pic_id: str,
    pic_name: str,
    source_label: str,
    theme: str = "ColorBlast",
) -> dict:
    """Build and strictly validate a SnackyGo PictureData dict."""
    w = info["width"]
    h = info["height"]
    if not (MIN_DIM <= w <= MAX_DIM and MIN_DIM <= h <= MAX_DIM):
        raise ValueError(f"Unsupported size {w}x{h} (must be {MIN_DIM}..{MAX_DIM})")

    # Sort palette by descending pixel frequency (tie-break by color ID) for clean ordering.
    sorted_cids = sorted(
        info["color_counts"].keys(),
        key=lambda cid: (-info["color_counts"][cid], cid),
    )

    used_keys = set()
    cid_to_key: Dict[int, str] = {}
    palette_entries = []

    for cid in sorted_cids:
        _name, hex_color, pref_key = palette_map[cid]
        key = pref_key
        if key in used_keys or len(key) != 1 or key == ".":
            for cand in FALLBACK_KEYS:
                if cand not in used_keys:
                    key = cand
                    break
        used_keys.add(key)
        cid_to_key[cid] = key
        palette_entries.append({"key": key, "color": hex_color.lower()})

    rows: List[str] = []
    for row in info["grid"]:
        rows.append("".join("." if cid == 0 else cid_to_key[cid] for cid in row))

    picture = {
        "id": pic_id,
        "name": pic_name,
        "theme": theme,
        "source": source_label,
        "width": w,
        "height": h,
        "palette": palette_entries,
        "rows": rows,
    }

    validate_picture_data(picture)
    return picture


def validate_picture_data(picture: dict) -> None:
    """Mirror SnackyGo PictureData & LevelValidator.ValidatePicture rules."""
    w = picture["width"]
    h = picture["height"]
    if not (MIN_DIM <= w <= MAX_DIM and MIN_DIM <= h <= MAX_DIM):
        raise ValueError(f"{picture['id']}: invalid dimensions {w}x{h}")

    palette = picture["palette"]
    if not palette:
        raise ValueError(f"{picture['id']}: empty palette")

    hex_re = re.compile(r"^#[0-9a-fA-F]{6}$")
    keys = set()
    for entry in palette:
        k = entry["key"]
        c = entry["color"]
        if not isinstance(k, str) or len(k) != 1 or k == ".":
            raise ValueError(f"{picture['id']}: invalid palette key {k!r}")
        if k in keys:
            raise ValueError(f"{picture['id']}: duplicate palette key {k!r}")
        if not hex_re.match(c):
            raise ValueError(f"{picture['id']}: invalid hex color {c!r}")
        keys.add(k)

    rows = picture["rows"]
    if len(rows) != h:
        raise ValueError(f"{picture['id']}: row count {len(rows)} != height {h}")

    counts = Counter()
    for r_idx, row in enumerate(rows):
        if len(row) != w:
            raise ValueError(f"{picture['id']}: row {r_idx} len {len(row)} != width {w}")
        for ch in row:
            if ch != ".":
                if ch not in keys:
                    raise ValueError(f"{picture['id']}: unknown char {ch!r}")
                counts[ch] += 1

    for k in keys:
        if counts[k] == 0:
            raise ValueError(f"{picture['id']}: unused palette key {k!r}")


def list_level_files(source_dir: str) -> List[Tuple[int, str]]:
    files = glob.glob(os.path.join(source_dir, "Level_*.bytes"))
    out: List[Tuple[int, str]] = []
    for f in files:
        m = re.match(r"^Level_(\d+)\.bytes$", os.path.basename(f))
        if m:
            out.append((int(m.group(1)), f))
    out.sort(key=lambda x: x[0])
    return out


def scan_all_levels(
    source_dir: str,
    include_hidden: bool = False,
    trim_margins: bool = True,
) -> Tuple[dict, List[Tuple[int, str, dict]]]:
    files = list_level_files(source_dir)
    allowed = (1, 5) if include_hidden else (1,)

    stats = {
        "total_files": len(files),
        "decoded_ok": 0,
        "decode_errors": 0,
        "native_fit_any_mech": 0,
        "trimmed_fit_any_mech": 0,
        "pure_native_fit": 0,
        "pure_trimmed_fit": 0,
        "unique_pure_fit": 0,
    }

    seen_hashes = set()
    unique_candidates: List[Tuple[int, str, dict]] = []

    for level_num, path in files:
        try:
            raw = decode_level_bytes(path)
            stats["decoded_ok"] += 1
        except Exception:
            stats["decode_errors"] += 1
            continue

        if not raw:
            continue

        orig_h = len(raw)
        orig_w = max((len(r) for r in raw), default=0)
        if MIN_DIM <= orig_w <= MAX_DIM and MIN_DIM <= orig_h <= MAX_DIM:
            stats["native_fit_any_mech"] += 1

        # Compute trimmed bounding box regardless of mechanic type for reporting
        non_empty_r = [i for i, r in enumerate(raw) if any(v != 0 for v in r)]
        if non_empty_r:
            r0, r1 = non_empty_r[0], non_empty_r[-1]
            non_empty_c = [
                c
                for c in range(orig_w)
                if any(c < len(raw[r]) and raw[r][c] != 0 for r in range(r0, r1 + 1))
            ]
            if non_empty_c:
                tw = non_empty_c[-1] - non_empty_c[0] + 1
                th = r1 - r0 + 1
                if MIN_DIM <= tw <= MAX_DIM and MIN_DIM <= th <= MAX_DIM:
                    stats["trimmed_fit_any_mech"] += 1

        info = extract_color_grid(raw, allowed_mechanics=allowed, trim_margins=trim_margins)
        if info is None:
            continue

        if MIN_DIM <= info["orig_width"] <= MAX_DIM and MIN_DIM <= info["orig_height"] <= MAX_DIM:
            stats["pure_native_fit"] += 1

        if not (MIN_DIM <= info["width"] <= MAX_DIM and MIN_DIM <= info["height"] <= MAX_DIM):
            continue

        stats["pure_trimmed_fit"] += 1

        if info["hash"] in seen_hashes:
            continue
        seen_hashes.add(info["hash"])
        unique_candidates.append((level_num, path, info))

    stats["unique_pure_fit"] = len(unique_candidates)
    return stats, unique_candidates


def select_progression_batch(
    candidates: List[Tuple[int, str, dict]],
    count: int = 30,
) -> List[Tuple[int, str, dict]]:
    """
    Pick a curated progression-friendly batch of `count` unique clean pictures
    spanning simpler (2-4 colors, ~15-20 grid) up to richer (5-8 colors, ~24-32 grid).
    """
    # Filter clean pictures: 2..8 colors, no isolated floating stray pixels, decent min color count
    clean = [
        item
        for item in candidates
        if 2 <= item[2]["color_count"] <= 8
        and item[2]["isolated_pixels"] == 0
        and item[2]["min_color_pixels"] >= 6
    ]

    # Target tier quotas for 30 pictures:
    #   2 colors: up to 2
    #   3 colors: up to 4
    #   4 colors: up to 4
    #   5 colors: up to 5
    #   6 colors: up to 6
    #   7 colors: up to 5
    #   8 colors: up to 4
    tier_quotas = {2: 2, 3: 4, 4: 4, 5: 5, 6: 6, 7: 5, 8: 4}
    scale = count / 30.0

    selected: List[Tuple[int, str, dict]] = []
    selected_nums = set()

    for n_colors in sorted(tier_quotas.keys()):
        quota = max(1, round(tier_quotas[n_colors] * scale))
        tier_items = [it for it in clean if it[2]["color_count"] == n_colors]
        # Prefer native-fit (less padding), smaller-to-larger area progression, lower level_num
        tier_items.sort(
            key=lambda it: (
                0 if (MIN_DIM <= it[2]["orig_width"] <= MAX_DIM and MIN_DIM <= it[2]["orig_height"] <= MAX_DIM) else 1,
                it[2]["width"] * it[2]["height"],
                it[2]["pixel_count"],
                it[0],
            )
        )
        if len(tier_items) <= quota:
            picks = tier_items
        else:
            # Spread evenly across size range within this color tier
            picks = []
            for i in range(quota):
                idx = round(i * (len(tier_items) - 1) / float(max(1, quota - 1)))
                while tier_items[idx][0] in selected_nums and idx + 1 < len(tier_items):
                    idx += 1
                picks.append(tier_items[idx])
        for p in picks:
            if p[0] not in selected_nums and len(selected) < count:
                selected.append(p)
                selected_nums.add(p[0])

    # Top up if any tier had fewer items than its quota
    if len(selected) < count:
        remaining = [it for it in clean if it[0] not in selected_nums]
        remaining.sort(key=lambda it: (it[2]["color_count"], it[2]["width"] * it[2]["height"], it[0]))
        for it in remaining:
            if len(selected) >= count:
                break
            selected.append(it)
            selected_nums.add(it[0])

    # Final progression sort: color_count, then area, then pixel_count
    selected.sort(
        key=lambda it: (
            it[2]["color_count"],
            it[2]["width"] * it[2]["height"],
            it[2]["pixel_count"],
            it[0],
        )
    )
    return selected[:count]


def print_ascii_preview(picture: dict, palette_map: Dict[int, Tuple[str, str, str]]) -> None:
    hex_to_name = {v[1].lower(): v[0] for v in palette_map.values()}
    pal_str = ", ".join(
        f"{e['key']}={e['color']}({hex_to_name.get(e['color'].lower(), '?')})"
        for e in picture["palette"]
    )
    px = sum(sum(1 for ch in row if ch != ".") for row in picture["rows"])
    print(f"=== {picture['id']} | {picture['name']} | {picture['width']}x{picture['height']} | "
          f"{len(picture['palette'])} colors | {px} px | src={picture['source']} ===")
    print(f"Palette: {pal_str}")
    for row in picture["rows"]:
        print("  " + row)


def main() -> int:
    parser = argparse.ArgumentParser(description="Extract ColorBlast pixel-art into SnackyGo PictureData JSONs.")
    parser.add_argument("--source-dir", default=DEFAULT_SOURCE_DIR, help="Path to DataNormal directory")
    parser.add_argument("--materials-dir", default=DEFAULT_MATERIALS_DIR, help="Path to PixelMaterial .asset directory")
    parser.add_argument("--output-dir", default=DEFAULT_OUTPUT_DIR, help="Output directory for PictureData JSONs")
    parser.add_argument("--include-hidden", action="store_true", help="Include Hidden (mechanic=5) blocks as normal pixels")
    parser.add_argument("--no-trim", action="store_true", help="Do not trim empty outer margins")
    parser.add_argument("--stats", action="store_true", help="Print dataset statistics and clean candidate table")
    parser.add_argument("--preview", type=int, nargs="+", help="Print ASCII previews of specific Level numbers")
    parser.add_argument("--export", action="store_true", help="Export PictureData JSON files")
    parser.add_argument("--count", type=int, default=30, help="Number of curated pictures to export (default: 30)")
    parser.add_argument("--levels", type=int, nargs="+", help="Explicit list of Level numbers to export (overrides --count)")
    parser.add_argument("--names-json", help="Optional JSON file mapping level number (str) -> display name")
    args = parser.parse_args()

    palette_map = load_palette_from_materials(args.materials_dir)
    trim = not args.no_trim

    if args.preview:
        for num in args.preview:
            path = os.path.join(args.source_dir, f"Level_{num}.bytes")
            if not os.path.isfile(path):
                print(f"[WARN] Not found: {path}")
                continue
            raw = decode_level_bytes(path)
            info = extract_color_grid(
                raw,
                allowed_mechanics=(1, 5) if args.include_hidden else (1,),
                trim_margins=trim,
            )
            if info is None:
                print(f"[WARN] Level_{num} has non-pixel mechanics or empty grid")
                continue
            pic = build_picture_data(
                info,
                palette_map,
                pic_id=f"preview_{num}",
                pic_name=f"Level {num}",
                source_label=f"ColorBlast/Level_{num}.bytes",
            )
            print_ascii_preview(pic, palette_map)
        return 0

    stats, candidates = scan_all_levels(
        args.source_dir,
        include_hidden=args.include_hidden,
        trim_margins=trim,
    )

    if args.stats or not args.export:
        print("=== ColorBlastBlockShooter DataNormal Scan ===")
        for k, v in stats.items():
            print(f"  {k}: {v}")
        by_col = Counter(it[2]["color_count"] for it in candidates)
        print("  Unique pure-pixel by color_count:", sorted(by_col.items()))
        clean = [
            it for it in candidates
            if 2 <= it[2]["color_count"] <= 8
            and it[2]["isolated_pixels"] == 0
            and it[2]["min_color_pixels"] >= 6
        ]
        print(f"  Clean unique (2..8 colors, 0 isolated, minColor>=6): {len(clean)}")
        clean.sort(key=lambda it: (it[2]["color_count"], it[2]["width"] * it[2]["height"], it[2]["pixel_count"], it[0]))
        for level_num, _p, info in clean:
            native_tag = "native" if (MIN_DIM <= info["orig_width"] <= MAX_DIM and MIN_DIM <= info["orig_height"] <= MAX_DIM) else "trimmed"
            print(
                f"    Level_{level_num:<5d} {info['width']:2d}x{info['height']:2d} "
                f"(raw {info['orig_width']:2d}x{info['orig_height']:2d}, {native_tag:7s}) "
                f"colors={info['color_count']} px={info['pixel_count']:3d} "
                f"fill={info['fill_ratio']:.2f} minCol={info['min_color_pixels']:3d}"
            )
        if not args.export:
            return 0

    custom_names: Dict[str, str] = {}
    if args.names_json and os.path.isfile(args.names_json):
        with open(args.names_json, "r", encoding="utf-8") as fp:
            custom_names = json.load(fp)

    if args.levels:
        chosen: List[Tuple[int, str, dict]] = []
        allowed = (1, 5) if args.include_hidden else (1,)
        for num in args.levels:
            path = os.path.join(args.source_dir, f"Level_{num}.bytes")
            raw = decode_level_bytes(path)
            info = extract_color_grid(raw, allowed_mechanics=allowed, trim_margins=trim)
            if info is None:
                raise RuntimeError(f"Level_{num} could not be extracted cleanly.")
            chosen.append((num, path, info))
    else:
        chosen = select_progression_batch(candidates, count=args.count)

    os.makedirs(args.output_dir, exist_ok=True)
    exported = []
    for idx, (level_num, _path, info) in enumerate(chosen, start=1):
        pic_id = f"cb_{idx:03d}"
        pic_name = custom_names.get(str(level_num), f"ColorBlast #{level_num}")
        pic = build_picture_data(
            info,
            palette_map,
            pic_id=pic_id,
            pic_name=pic_name,
            source_label=f"ColorBlast/Level_{level_num}.bytes",
            theme="ColorBlast",
        )
        out_path = os.path.join(args.output_dir, f"{pic_id}.json")
        with open(out_path, "w", encoding="utf-8", newline="\n") as fp:
            json.dump(pic, fp, indent=4, ensure_ascii=False)
        exported.append((pic_id, level_num, pic, info))

    print(f"\nExported {len(exported)} PictureData JSON files to {args.output_dir}:")
    for pic_id, level_num, pic, info in exported:
        print(
            f"  {pic_id}.json  (Level_{level_num:<5d})  {pic['width']:2d}x{pic['height']:2d}  "
            f"colors={len(pic['palette'])}  px={info['pixel_count']:3d}  name={pic['name']}"
        )
    return 0


if __name__ == "__main__":
    sys.exit(main())
