#!/usr/bin/env python3
"""
SnackyGo 30-Level Campaign Generator & Dual-Layer Solver (Phuong an A).

Combines empirical design rules from:
- Gecko Out (board silhouettes, internal pillars, 52-65% gecko occ, wall/alcove holes,
  L/U/coiled shapes, cross-board pairing, high t=0 spatial blocking, breather resets)
- PixeNew (exact equal-split ammo conservation, sawtooth progression, vertical inversions)
- ColorBlastBlockShooter (welcoming turns vs partial-drain traps + unexposed blockers
  forcing strategic tray-buffer sacrifices, mismatched-color linked pairs)

Outputs:
- Assets/_Project/Data/Levels/Campaign/campaign_01.json .. campaign_30.json
- Tools/campaign_30_manifest.json (solutions + verified difficulty telemetry)
"""

import copy
import json
import math
import os
import random
import sys
from collections import deque
from concurrent.futures import ProcessPoolExecutor

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
PIC_DIR = os.path.join(REPO_ROOT, "Assets", "_Project", "Data", "Pictures", "ColorBlast")
OUT_DIR = os.path.join(REPO_ROOT, "Assets", "_Project", "Data", "Levels", "Campaign")
MANIFEST_PATH = os.path.join(REPO_ROOT, "Tools", "campaign_30_manifest.json")

DIRS4 = [(-1, 0), (0, 1), (1, 0), (0, -1)]  # Exact Cell.Dirs4 order in C#


# ---------------------------------------------------------------------------
# 1. Exact PictureModel (Bottom-Entry-Only, matching C# PictureModel.cs)
# ---------------------------------------------------------------------------
class PictureSim:
    def __init__(self, pic_data):
        self.w = pic_data["width"]
        self.h = pic_data["height"]
        self.palette = [e["key"] for e in pic_data["palette"]]
        self.key_to_idx = {k: i for i, k in enumerate(self.palette)}
        self.grid = [[-1] * self.w for _ in range(self.h)]
        self.pixels_left = 0
        self.color_counts = [0] * len(self.palette)
        for r, row in enumerate(pic_data["rows"]):
            for c, ch in enumerate(row):
                if ch != ".":
                    idx = self.key_to_idx[ch]
                    self.grid[r][c] = idx
                    self.pixels_left += 1
                    self.color_counts[idx] += 1
        self._exposed_dirty = True
        self._exposed_cells = []
        self._exposed_counts = [0] * len(self.palette)

    def clone(self):
        p = PictureSim.__new__(PictureSim)
        p.w = self.w
        p.h = self.h
        p.palette = self.palette
        p.key_to_idx = self.key_to_idx
        p.grid = [row[:] for row in self.grid]
        p.pixels_left = self.pixels_left
        p.color_counts = self.color_counts[:]
        p._exposed_dirty = True
        p._exposed_cells = []
        p._exposed_counts = [0] * len(self.palette)
        return p

    def _recompute_exposed(self):
        if not self._exposed_dirty:
            return
        w, h, g = self.w, self.h, self.grid
        vis = [[False] * w for _ in range(h)]
        q = deque()
        # Như C# PictureModel (T-085): loang từ ô trống trên cả 4 mép khung, pixel nằm trên mép nào cũng lộ.
        for r in range(h):
            for c in range(w):
                if (r == 0 or r == h - 1 or c == 0 or c == w - 1) and g[r][c] == -1 and not vis[r][c]:
                    vis[r][c] = True
                    q.append((r, c))
        while q:
            r, c = q.popleft()
            for dr, dc in DIRS4:
                nr, nc = r + dr, c + dc
                if 0 <= nr < h and 0 <= nc < w and not vis[nr][nc] and g[nr][nc] == -1:
                    vis[nr][nc] = True
                    q.append((nr, nc))
        counts = [0] * len(self.palette)
        cells_by_color = [[] for _ in range(len(self.palette))]
        for r in range(h):
            for c in range(w):
                col = g[r][c]
                if col == -1:
                    continue
                is_exp = (r == 0 or r == h - 1 or c == 0 or c == w - 1)
                if not is_exp:
                    for dr, dc in DIRS4:
                        nr, nc = r + dr, c + dc
                        if 0 <= nr < h and 0 <= nc < w and vis[nr][nc]:
                            is_exp = True
                            break
                if is_exp:
                    counts[col] += 1
                    cells_by_color[col].append((r, c))
        self._exposed_counts = counts
        self._exposed_cells = cells_by_color
        self._exposed_dirty = False

    def count_exposed(self, col):
        self._recompute_exposed()
        return self._exposed_counts[col]

    def eat_color_available(self, col, max_amount, mode=0):
        """Eat up to max_amount currently exposed pixels of col in given order mode."""
        self._recompute_exposed()
        avail = self._exposed_cells[col]
        if not avail or max_amount <= 0:
            return 0
        if mode == 0:
            avail_sorted = sorted(avail, key=lambda rc: (-rc[0], rc[1]))
        elif mode == 1:
            avail_sorted = sorted(avail, key=lambda rc: (-rc[0], -rc[1]))
        elif mode == 2:
            cx = self.w // 2
            avail_sorted = sorted(avail, key=lambda rc: (abs(rc[1] - cx) + (self.h - rc[0]), rc[1]))
        else:
            # Exact C# PictureModel.GetExposed row-major (r ascending, c ascending)
            avail_sorted = sorted(avail, key=lambda rc: (rc[0], rc[1]))
        take = min(max_amount, len(avail_sorted))
        for i in range(take):
            r, c = avail_sorted[i]
            self.grid[r][c] = -1
            self.pixels_left -= 1
            self.color_counts[col] -= 1
        self._exposed_dirty = True
        return take


def resolve_tray_instant(pic: PictureSim, tray: list, mode=0):
    """Exact mirror of TrayResolver.ResolveInstant: loop until no slot can eat."""
    total_eaten = 0
    while True:
        eaten_round = 0
        for slot in tray:
            if slot is None:
                continue
            col, rem = slot[0], slot[1]
            if rem <= 0:
                continue
            eaten = pic.eat_color_available(col, rem, mode=mode)
            if eaten > 0:
                slot[1] -= eaten
                eaten_round += eaten
                total_eaten += eaten
        for i in range(len(tray)):
            if tray[i] is not None and tray[i][1] <= 0:
                tray[i] = None
        if eaten_round == 0:
            break
    return total_eaten


def tray_occupied(tray):
    return sum(1 for s in tray if s is not None)


def tray_push(tray, col, val):
    for i in range(len(tray)):
        if tray[i] is None:
            tray[i] = [col, val]
            return True
    return False


# ---------------------------------------------------------------------------
# 2. Exact BoardModel + MoveFinder + All 9 Mechanics (matching C#)
# ---------------------------------------------------------------------------
class BoardSim:
    def __init__(self, level_data, pic_data, board=None):
        b = level_data["board"] if board is None else board  # board: bảng của 1 phase
        self.rows = b["rows"]
        self.cols = b["cols"]
        self.key_to_idx = {e["key"]: i for i, e in enumerate(pic_data["palette"])}
        self.walls = set((w["r"], w["c"]) for w in b.get("walls", []))
        self.holes = []
        self.hole_at = {}
        for hid, h in enumerate(b.get("holes", [])):
            hd = {
                "id": hid,
                "cell": (h["r"], h["c"]),
                "colors": [self.key_to_idx[c] for c in h["colors"]],
                "kind": h.get("kind", "normal"),
                "frozen": h.get("frozen", 0),
                "used": False,
                "gone": False,
            }
            self.holes.append(hd)
            self.hole_at[hd["cell"]] = hid

        self.geckos = []
        self.occ = {}
        for gid, g in enumerate(b.get("geckos", [])):
            cells = [(c["r"], c["c"]) for c in g["cells"]]
            segs = [[self.key_to_idx[s["color"]], s["value"], s["len"]] for s in g["segs"]]
            inner = [[self.key_to_idx[x["color"]], x["value"]] for x in g.get("inner", [])]
            gd = {
                "id": gid,
                "cells": cells,
                "segs": segs,
                "frozen": g.get("frozen", 0),
                "hidden": g.get("hidden", 0),
                "lockColor": g.get("lockColor", ""),
                "keyColor": g.get("keyColor", ""),
                "inner": inner,
                "gone": False,
            }
            self.geckos.append(gd)
            for cell in cells:
                self.occ[cell] = gid

        self.rocks = []
        self.spawners = []
        for obj in b.get("objects", []):
            cell = (obj["cells"][0]["r"], obj["cells"][0]["c"])
            if obj["type"] == "rock":
                self.rocks.append({"cell": cell, "n": obj["n"]})
            elif obj["type"] == "spawner":
                sp = obj["spec"]
                self.spawners.append({
                    "cell": cell,
                    "n": obj["n"],
                    "color": self.key_to_idx[sp["color"]],
                    "value": sp["value"],
                    "len": sp["len"],
                    "spawned": False,
                })

        self.floors = {}
        for f in b.get("floors", []):
            self.floors[(f["r"], f["c"])] = self.key_to_idx[f["color"]]

        self.turns = 0

    def in_bounds(self, r, c):
        return 0 <= r < self.rows and 0 <= c < self.cols

    def is_lock_open(self, lock_color):
        if not lock_color:
            return True
        for g in self.geckos:
            if not g["gone"] and g["keyColor"] == lock_color:
                return False
        return True

    def can_move(self, g):
        if g["gone"]:
            return False
        if g["frozen"] > 0:
            return False
        if g["lockColor"] and not self.is_lock_open(g["lockColor"]):
            return False
        return True

    def can_exit(self, g):
        if not self.can_move(g):
            return False
        if g["hidden"] > 0:
            return False
        return True

    def is_obstacle(self, cell):
        for rk in self.rocks:
            if rk["n"] > 0 and rk["cell"] == cell:
                return True
        for sp in self.spawners:
            if not sp["spawned"] and sp["cell"] == cell:
                return True
        return False

    def is_hole_open(self, hole):
        if hole["gone"]:
            return False
        if hole["kind"] == "perm" and hole["used"]:
            return False
        if hole["frozen"] > 0:
            return False
        return True

    def end_color(self, g, end_idx):
        return g["segs"][0][0] if end_idx == 0 else g["segs"][-1][0]

    def check_step_from(self, g, cells, end_idx, target):
        if not self.in_bounds(target[0], target[1]):
            return (False, False, -1)
        if target in self.walls:
            return (False, False, -1)
        if target in cells:
            return (False, False, -1)
        if self.is_obstacle(target):
            return (False, False, -1)
        hid = self.hole_at.get(target, -1)
        if hid >= 0:
            hole = self.holes[hid]
            if not hole["gone"]:
                if not hole["colors"] or hole["colors"][0] != self.end_color(g, end_idx):
                    return (False, False, -1)
                if not self.is_hole_open(hole):
                    return (False, False, -1)
                if not self.can_exit(g):
                    return (False, False, -1)
                return (True, True, hid)
        occ_gid = self.occ.get(target, -1)
        if occ_gid >= 0 and occ_gid != g["id"]:
            return (False, False, -1)
        if target in self.floors and self.floors[target] != self.end_color(g, end_idx):
            return (False, False, -1)
        return (True, False, -1)

    def find_shortest_exit(self, g, max_path=26, max_states=1200):
        """Exact mirror of MoveFinder.TryFindShortestExit."""
        if not self.can_exit(g) or not g["cells"]:
            return None
        init = tuple(g["cells"])
        visited = {init}
        # queue entries: (body_tuple, depth, parent_idx, step)
        nodes = [(init, 0, -1, None)]
        head = 0
        while head < len(nodes):
            body, depth, _, _ = nodes[head]
            if depth < max_path:
                for end_idx in (0, 1):
                    end_cell = body[0] if end_idx == 0 else body[-1]
                    for dr, dc in DIRS4:
                        target = (end_cell[0] + dr, end_cell[1] + dc)
                        ok, enters, hid = self.check_step_from(g, body, end_idx, target)
                        if not ok:
                            continue
                        if enters:
                            # reconstruct path
                            path = [(end_idx, target)]
                            cur = head
                            while cur > 0:
                                _, _, p_idx, st = nodes[cur]
                                path.append(st)
                                cur = p_idx
                            path.reverse()
                            seg = g["segs"][0] if end_idx == 0 else g["segs"][-1]
                            return {
                                "gecko_id": g["id"],
                                "end": end_idx,
                                "path": path,
                                "hole_id": hid,
                                "color": seg[0],
                                "value": seg[1],
                            }
                        if depth + 1 >= max_path or len(nodes) >= max_states:
                            continue
                        if end_idx == 0:
                            nb = (target,) + body[:-1]
                        else:
                            nb = body[1:] + (target,)
                        if nb not in visited:
                            visited.add(nb)
                            nodes.append((nb, depth + 1, head, (end_idx, target)))
            head += 1
        return None

    def find_all_exits(self, max_path=26, max_states=1200):
        res = []
        for g in self.geckos:
            m = self.find_shortest_exit(g, max_path=max_path, max_states=max_states)
            if m is not None:
                res.append(m)
        return res

    def _try_spawn_all(self):
        for si, sp in enumerate(self.spawners):
            if sp["spawned"] or sp["n"] > 0:
                continue
            path = self._find_spawn_path(si, sp["cell"], sp["len"])
            if path is None:
                continue
            path.reverse()
            sp["spawned"] = True
            new_id = len(self.geckos)
            gd = {
                "id": new_id,
                "cells": list(path),
                "segs": [[sp["color"], sp["value"], len(path)]],
                "frozen": 0,
                "hidden": 0,
                "lockColor": "",
                "keyColor": "",
                "inner": [],
                "gone": False,
            }
            self.geckos.append(gd)
            for cell in path:
                self.occ[cell] = new_id

    def _is_cell_free_for_spawn(self, cell, ignore_si):
        if not self.in_bounds(cell[0], cell[1]) or cell in self.walls:
            return False
        if cell in self.hole_at and not self.holes[self.hole_at[cell]]["gone"]:
            return False
        if cell in self.occ:
            return False
        for rk in self.rocks:
            if rk["n"] > 0 and rk["cell"] == cell:
                return False
        for i, sp in enumerate(self.spawners):
            if i != ignore_si and not sp["spawned"] and sp["cell"] == cell:
                return False
        return True

    def _find_spawn_path(self, si, origin, length):
        for dr, dc in DIRS4:
            start = (origin[0] + dr, origin[1] + dc)
            if not self._is_cell_free_for_spawn(start, si):
                continue
            path = [start]
            while len(path) < length:
                last = path[-1]
                moved = False
                for ndr, ndc in DIRS4:
                    nxt = (last[0] + ndr, last[1] + ndc)
                    if self._is_cell_free_for_spawn(nxt, si) and nxt not in path:
                        path.append(nxt)
                        moved = True
                        break
                if not moved:
                    break
            if len(path) == length:
                return path
        return None

    def apply_exit_move(self, move):
        g = self.geckos[move["gecko_id"]]
        path = move["path"]
        # Apply normal steps
        for end_idx, target in path[:-1]:
            ok, enters, _ = self.check_step_from(g, g["cells"], end_idx, target)
            if not ok or enters:
                return None
            cells = g["cells"]
            if end_idx == 0:
                vac = cells[-1]
                cells.pop()
                cells.insert(0, target)
            else:
                vac = cells[0]
                cells.pop(0)
                cells.append(target)
            self.occ.pop(vac, None)
            self.occ[target] = g["id"]
            self._try_spawn_all()

        # Final hole entry
        end_idx, target = path[-1]
        ok, enters, hid = self.check_step_from(g, g["cells"], end_idx, target)
        if not ok or not enters:
            return None

        seg_idx = 0 if end_idx == 0 else len(g["segs"]) - 1
        seg = g["segs"].pop(seg_idx)
        cells = g["cells"]
        n = len(cells)
        k = min(seg[2], n)
        remaining = n - k
        cells_before = list(cells) if (not g["segs"] or remaining == 0) else None

        if end_idx == 0:
            for c in cells[remaining:]:
                self.occ.pop(c, None)
            del cells[remaining:]
        else:
            for c in cells[:k]:
                self.occ.pop(c, None)
            del cells[:k]

        # Consume hole
        hole = self.holes[hid]
        if hole["kind"] == "perm":
            hole["used"] = True
        else:
            hole["colors"].pop(0)
            if not hole["colors"]:
                hole["gone"] = True
                self.hole_at.pop(hole["cell"], None)

        # Check gone / nested restore
        if not g["segs"] or not cells:
            for c in cells:
                self.occ.pop(c, None)
            cells.clear()
            g["segs"].clear()
            g["gone"] = True
            if cells_before and g["inner"]:
                # Check CanRestoreCells
                can_restore = all(
                    self.in_bounds(c[0], c[1])
                    and c not in self.walls
                    and (c not in self.hole_at or self.holes[self.hole_at[c]]["gone"])
                    and c not in self.occ
                    for c in cells_before
                )
                if can_restore:
                    nxt = g["inner"].pop(0)
                    g["cells"] = list(cells_before)
                    g["segs"] = [[nxt[0], nxt[1], len(cells_before)]]
                    g["gone"] = False
                    for c in cells_before:
                        self.occ[c] = g["id"]

        self.turns += 1
        # OnTurn mechanics
        for gg in self.geckos:
            if not gg["gone"]:
                if gg["frozen"] > 0:
                    gg["frozen"] -= 1
                if gg["hidden"] > 0:
                    gg["hidden"] -= 1
        for hh in self.holes:
            if not hh["gone"] and hh["frozen"] > 0:
                hh["frozen"] -= 1
        for rk in self.rocks:
            if rk["n"] > 0:
                rk["n"] -= 1
        for sp in self.spawners:
            if not sp["spawned"] and sp["n"] > 0:
                sp["n"] -= 1
        self._try_spawn_all()

        return (seg[0], seg[1])

    def count_slide_unblocks(self):
        """
        Check how many currently-blocked geckos can be unblocked simply by sliding
        ONE movable blocker gecko 1..3 steps aside (without exiting that blocker!).
        Measures genuine Gecko-Out spatial sliding depth!
        """
        base_exits = {m["gecko_id"] for m in self.find_all_exits()}
        blocked_ids = [g["id"] for g in self.geckos if not g["gone"] and g["id"] not in base_exits]
        if not blocked_ids:
            return 0
        unlocked_set = set()
        for blocker in self.geckos:
            if not self.can_move(blocker):
                continue
            orig_cells = list(blocker["cells"])
            # Try sliding blocker 1..3 steps in greedy directions away from center
            for end_idx in (0, 1):
                for dr, dc in DIRS4:
                    # Save state
                    saved_cells = list(blocker["cells"])
                    saved_occ = dict(self.occ)
                    cur = list(saved_cells)
                    moved_any = False
                    for step_n in range(3):
                        ec = cur[0] if end_idx == 0 else cur[-1]
                        cand_dirs = [(dr, dc)] + [d for d in DIRS4 if d != (dr, dc)]
                        stepped = False
                        for sdr, sdc in cand_dirs:
                            tgt = (ec[0] + sdr, ec[1] + sdc)
                            ok, enters, _ = self.check_step_from(blocker, cur, end_idx, tgt)
                            if ok and not enters:
                                if end_idx == 0:
                                    vac = cur.pop()
                                    cur.insert(0, tgt)
                                else:
                                    vac = cur.pop(0)
                                    cur.append(tgt)
                                self.occ.pop(vac, None)
                                self.occ[tgt] = blocker["id"]
                                blocker["cells"] = cur
                                stepped = True
                                moved_any = True
                                break
                        if not stepped:
                            break
                    if moved_any:
                        for bid in blocked_ids:
                            if bid not in unlocked_set and bid != blocker["id"]:
                                if self.find_shortest_exit(self.geckos[bid], max_path=24, max_states=600) is not None:
                                    unlocked_set.add(bid)
                    # Restore
                    blocker["cells"] = saved_cells
                    self.occ = saved_occ
            blocker["cells"] = orig_cells
        return len(unlocked_set)


# ---------------------------------------------------------------------------
# 3. Verification & Bot Simulation (Matches LevelPlaytester.cs)
# ---------------------------------------------------------------------------
def level_boards(level_data):
    """Các bảng của màn: phase 1 = "board", phase 2..3 = "phases"."""
    return [level_data["board"]] + level_data.get("phases", [])


class MultiBoard:
    """Chạy lần lượt các phase: bảng hết tắc kè thì bảng phase kế hiện ngay (tranh + khay dùng chung, giữ ở ngoài)."""

    def __init__(self, level_data, pic_data):
        self.boards = [BoardSim(level_data, pic_data, b) for b in level_boards(level_data)]
        self.phase = 0

    @property
    def cur(self):
        return self.boards[self.phase]

    def advance(self):
        """Sang phase kế khi bảng hiện tại hết tắc kè. False nếu còn spawner chưa nhả (lời giải hỏng)."""
        while self.phase + 1 < len(self.boards) and all(g["gone"] for g in self.cur.geckos):
            if not all(sp["spawned"] for sp in self.cur.spawners):
                return False
            self.phase += 1
        return True

    def find_all_exits(self, **kw):
        return self.cur.find_all_exits(**kw)

    def apply_exit_move(self, move):
        return self.cur.apply_exit_move(move)

    def finished(self):
        """Mọi phase đã qua, mọi tắc kè gone, mọi spawner đã nhả."""
        if not self.advance() or self.phase != len(self.boards) - 1:
            return False
        return all(g["gone"] for g in self.cur.geckos) and all(sp["spawned"] for sp in self.cur.spawners)


def verify_solution_order(level_data, pic_data, order):
    """order = danh sách phẳng id tắc kè: id phase 1, rồi id phase 2 (đếm lại từ 0), ..."""
    board = MultiBoard(level_data, pic_data)
    pic = PictureSim(pic_data)
    tray = [None] * level_data.get("traySlots", 4)
    peak_tray = 0
    unexposed_sacrifices = 0
    partial_drains = 0
    full_drains = 0
    traces = []

    for step, gid in enumerate(order):
        resolve_tray_instant(pic, tray)
        if tray_occupied(tray) >= len(tray):
            return False, f"TrayFull before step {step}", {}
        if not board.advance():
            return False, f"Spawner chưa nhả khi hết phase {board.phase} tại bước {step}", {}
        exits = board.find_all_exits()
        if not exits:
            return False, f"NoMoves at step {step}", {}
        chosen = None
        for m in exits:
            if m["gecko_id"] == gid:
                chosen = m
                break
        if chosen is None:
            return False, f"No exit for gecko #{gid} at step {step}", {}

        # Measure strategic tray telemetry before applying!
        exp_before = pic.count_exposed(chosen["color"])
        if exp_before == 0:
            unexposed_sacrifices += 1
        elif exp_before < chosen["value"]:
            partial_drains += 1
        else:
            full_drains += 1

        path_cells = list(board.cur.geckos[gid]["cells"]) + [st[1] for st in chosen["path"][:-1]]
        traces.append({
            "step": step,
            "phase": board.phase,
            "gecko_id": gid,
            "hole_id": chosen["hole_id"],
            "color": chosen["color"],
            "path_cells": set(path_cells),
        })

        res = board.apply_exit_move(chosen)
        if res is None:
            return False, f"Apply failed for gecko #{gid} at step {step}", {}
        col, val = res
        if not tray_push(tray, col, val):
            return False, f"Tray push failed at step {step}", {}
        occ_now = tray_occupied(tray)
        if occ_now > peak_tray:
            peak_tray = occ_now
        resolve_tray_instant(pic, tray)

    resolve_tray_instant(pic, tray)
    if pic.pixels_left != 0 or tray_occupied(tray) != 0 or not board.finished():
        return False, f"Not won: pxLeft={pic.pixels_left}, tray={tray_occupied(tray)}, phase={board.phase}", {}

    return True, "", {
        "peak_tray": peak_tray,
        "unexposed_sacrifices": unexposed_sacrifices,
        "partial_drains": partial_drains,
        "full_drains": full_drains,
        "traces": traces,
    }


def run_bots(level_data, pic_data, random_runs=35, seed=123, bot_max_states=500):
    rng = random.Random(seed)
    wins = 0
    tray_full_losses = 0
    no_move_losses = 0
    peak_sum = 0
    for _ in range(random_runs):
        board = MultiBoard(level_data, pic_data)
        pic = PictureSim(pic_data)
        tray = [None] * level_data.get("traySlots", 4)
        pk = 0
        outcome = "none"
        for _it in range(200):
            resolve_tray_instant(pic, tray)
            if pic.pixels_left == 0 and tray_occupied(tray) == 0:
                outcome = "won"
                break
            if tray_occupied(tray) >= len(tray):
                outcome = "tray_full"
                break
            if not board.advance():
                outcome = "no_moves"
                break
            exits = board.find_all_exits(max_path=24, max_states=bot_max_states)
            if not exits:
                outcome = "no_moves"
                break
            m = rng.choice(exits)
            res = board.apply_exit_move(m)
            if res is None:
                outcome = "no_moves"
                break
            tray_push(tray, res[0], res[1])
            pk = max(pk, tray_occupied(tray))
        if outcome == "won":
            wins += 1
        elif outcome == "tray_full":
            tray_full_losses += 1
        else:
            no_move_losses += 1
        peak_sum += pk

    # Deterministic Greedy bot (GDD 6.3 formula: 100 + 10*min(exp, val) - val)
    board = MultiBoard(level_data, pic_data)
    pic = PictureSim(pic_data)
    tray = [None] * level_data.get("traySlots", 4)
    g_pk = 0
    g_won = False
    for _it in range(200):
        resolve_tray_instant(pic, tray)
        if pic.pixels_left == 0 and tray_occupied(tray) == 0:
            g_won = True
            break
        if tray_occupied(tray) >= len(tray):
            break
        if not board.advance():
            break
        exits = board.find_all_exits(max_path=26, max_states=1200)
        if not exits:
            break
        exits.sort(key=lambda m: (-(100 + 10 * min(pic.count_exposed(m["color"]), m["value"]) - m["value"]), m["gecko_id"]))
        res = board.apply_exit_move(exits[0])
        if res is None:
            break
        tray_push(tray, res[0], res[1])
        g_pk = max(g_pk, tray_occupied(tray))

    return {
        "random_win_rate": round(wins / random_runs, 3),
        "random_avg_peak": round(peak_sum / random_runs, 2),
        "tray_full_losses": tray_full_losses,
        "no_move_losses": no_move_losses,
        "greedy_won": g_won,
        "greedy_peak": g_pk,
    }


# ---------------------------------------------------------------------------
# 4. Strategic Exit-Order Planner (PixeNew + ColorBlast Engine)
# ---------------------------------------------------------------------------
def split_equal(total, parts):
    """PixeNew 100% equal-split rule: max - min <= 1."""
    base = total // parts
    rem = total % parts
    return [base + (1 if i < rem else 0) for i in range(parts)]


def build_gecko_specs(pic_data, target_geckos, min_len, max_len, tier, rng):
    pic = PictureSim(pic_data)
    counts = pic.color_counts
    m = len(counts)
    total_px = sum(counts)
    active_colors = [i for i in range(m) if counts[i] > 0]

    # Allocate gecko counts proportionally to color pixel counts (at least 1 per color)
    parts = {c: 1 for c in active_colors}
    while sum(parts.values()) < target_geckos:
        best_c = max(active_colors, key=lambda c: counts[c] / parts[c] if counts[c] > parts[c] else -1)
        if counts[best_c] <= parts[best_c]:
            break
        parts[best_c] += 1

    specs = []
    for c in active_colors:
        p = parts[c]
        vals = split_equal(counts[c], p)
        # On Hard/Normal, optionally skew one chunk slightly upward to create partial-drain trap!
        if tier in ("normal", "hard", "final") and p >= 2 and counts[c] >= 40:
            exp0 = pic.count_exposed(c)
            if 0 < exp0 < counts[c] and vals[0] <= exp0 and vals[0] + 6 < counts[c]:
                delta = min(vals[-1] - 5, max(4, (exp0 - vals[0]) + 4))
                if delta > 0 and vals[-1] - delta >= 5:
                    vals[0] += delta
                    vals[-1] -= delta
        for v in vals:
            length = rng.randint(min_len, max_len)
            specs.append({
                "color": c,
                "key": pic.palette[c],
                "value": v,
                "len": length,
            })
    return specs


def plan_strategic_exit_order(pic_data, specs, tray_slots, target_sacrifices, prefer_partial, rng):
    """
    Plans a 100% tray-safe exit order with deliberate unexposed-blocker sacrifices
    and partial-drain traps (ColorBlast/PixeNew DNA).
    Returns (exit_specs, achieved_sacrifices, achieved_peak_tray) or None.
    """
    for _try in range(40):
        pic = PictureSim(pic_data)
        tray = [None] * tray_slots
        pool = list(specs)
        rng.shuffle(pool)
        order = []
        sacrifices_done = 0
        peak_tray = 0
        ok = True

        # Choose which early steps to inject deliberate unexposed sacrifices!
        sacrifice_steps = set()
        if target_sacrifices == 1:
            sacrifice_steps.add(rng.choice([0, 1]))
        elif target_sacrifices >= 2:
            sacrifice_steps.add(0)
            sacrifice_steps.add(rng.choice([2, 3]))

        step = 0
        while pool:
            resolve_tray_instant(pic, tray)
            used = tray_occupied(tray)
            free = tray_slots - used
            if free <= 0:
                ok = False
                break

            full_drain = []
            partial = []
            unexposed = []
            for idx, sp in enumerate(pool):
                exp = pic.count_exposed(sp["color"])
                if exp == 0:
                    unexposed.append(idx)
                elif exp >= sp["value"]:
                    full_drain.append(idx)
                else:
                    partial.append(idx)

            chosen_idx = None

            # Deliberate unexposed sacrifice (ONLY when safe margin exists in tray!)
            if step in sacrifice_steps and unexposed and free >= 3:
                # Pick an unexposed color that is NOT the deepest impossible color if possible
                # Prefer one that has decent pixel count (will be uncovered in wave 1-2)
                cands = sorted(unexposed, key=lambda i: -pool[i]["value"])
                chosen_idx = rng.choice(cands[:min(3, len(cands))])
                sacrifices_done += 1
            elif free == 1:
                # Tight tray! Must pick full_drain or highest-exposure partial
                if full_drain:
                    chosen_idx = rng.choice(full_drain)
                elif partial:
                    chosen_idx = max(partial, key=lambda i: pic.count_exposed(pool[i]["color"]) - pool[i]["value"] * 0.2)
                else:
                    ok = False
                    break
            elif prefer_partial and free >= 2 and partial and (not full_drain or rng.random() < 0.65):
                # ColorBlast partial-drain tension!
                chosen_idx = rng.choice(partial)
            elif full_drain:
                chosen_idx = rng.choice(full_drain)
            elif partial:
                chosen_idx = max(partial, key=lambda i: pic.count_exposed(pool[i]["color"]))
            elif unexposed and free >= 2:
                chosen_idx = rng.choice(unexposed)
                sacrifices_done += 1
            else:
                ok = False
                break

            sp = pool.pop(chosen_idx)
            order.append(sp)
            if not tray_push(tray, sp["color"], sp["value"]):
                ok = False
                break
            peak_tray = max(peak_tray, tray_occupied(tray))
            resolve_tray_instant(pic, tray)
            step += 1

        if ok:
            resolve_tray_instant(pic, tray)
            if pic.pixels_left == 0 and tray_occupied(tray) == 0:
                return order, sacrifices_done, peak_tray
    return None


# ---------------------------------------------------------------------------
# 5. Gecko-Out Board Silhouette + Alcove Holes + Corridor-Blocking Placement
# ---------------------------------------------------------------------------
def is_connected(rows, cols, blocked):
    walkable = [(r, c) for r in range(rows) for c in range(cols) if (r, c) not in blocked]
    if len(walkable) <= 1:
        return True
    vis = {walkable[0]}
    q = deque([walkable[0]])
    while q:
        r, c = q.popleft()
        for dr, dc in DIRS4:
            nr, nc = r + dr, c + dc
            if 0 <= nr < rows and 0 <= nc < cols and (nr, nc) not in blocked and (nr, nc) not in vis:
                vis.add((nr, nc))
                q.append((nr, nc))
    return len(vis) == len(walkable)


def build_gecko_out_walls(rows, cols, corner_cutouts, internal_pillars, rng):
    walls = set()
    # 1. Outer corner cutouts (irregular portrait silhouette like Gecko Out)
    corners = [(0, 0), (0, cols - 1), (rows - 1, 0), (rows - 1, cols - 1)]
    border_adj = [
        (0, 1), (1, 0), (0, cols - 2), (1, cols - 1),
        (rows - 1, 1), (rows - 2, 0), (rows - 1, cols - 2), (rows - 2, cols - 1),
    ]
    pool_outer = corners + border_adj
    rng.shuffle(pool_outer)
    placed_outer = 0
    for cell in pool_outer:
        if placed_outer >= corner_cutouts:
            break
        if cell in walls:
            continue
        walls.add(cell)
        if is_connected(rows, cols, walls):
            placed_outer += 1
        else:
            walls.remove(cell)

    # 2. Internal pillars/dividers creating 1-2 wide corridors & alcoves
    inner = [(r, c) for r in range(1, rows - 1) for c in range(1, cols - 1) if (r, c) not in walls]
    rng.shuffle(inner)
    placed_in = 0
    for cell in inner:
        if placed_in >= internal_pillars:
            break
        walls.add(cell)
        if is_connected(rows, cols, walls):
            placed_in += 1
        else:
            walls.remove(cell)
    return walls


def wall_adj_score(r, c, rows, cols, walls):
    """Count adjacent walls or out-of-bounds borders (Gecko Out alcove affinity)."""
    cnt = 0
    for dr, dc in DIRS4:
        nr, nc = r + dr, c + dc
        if not (0 <= nr < rows and 0 <= nc < cols) or (nr, nc) in walls:
            cnt += 1
    return cnt


def place_alcove_holes(rows, cols, walls, hole_count, rng, interior_frac=0.0):
    """Place 70-85% of holes in corners/wall-alcoves (Gecko Out rule)."""
    holes = []
    hole_set = set()
    candidates = [(r, c) for r in range(rows) for c in range(cols) if (r, c) not in walls]

    for _ in range(hole_count):
        bury = rng.random() < interior_frac
        # Score candidates: strong bonus for >=2 adjacent walls/borders, avoid touching existing holes first
        scored = []
        for cell in candidates:
            if cell in hole_set:
                continue
            free_nb = sum(
                1 for dr, dc in DIRS4
                if 0 <= cell[0] + dr < rows and 0 <= cell[1] + dc < cols
                and (cell[0] + dr, cell[1] + dc) not in walls
                and (cell[0] + dr, cell[1] + dc) not in hole_set
            )
            if free_nb == 0:
                continue
            touches_hole = any(
                (cell[0] + dr, cell[1] + dc) in hole_set for dr, dc in DIRS4
            )
            w_adj = wall_adj_score(cell[0], cell[1], rows, cols, walls)
            # Check connectivity
            test_blk = walls | hole_set | {cell}
            if not is_connected(rows, cols, test_blk):
                continue
            score = w_adj * 3.0 - (2.5 if touches_hole else 0.0) + rng.random() * 1.5
            if bury:  # GekkoNew màn khó: 40–60% lỗ nằm sâu trong bảng
                score = -w_adj * 3.0 - (2.5 if touches_hole else 0.0) + rng.random() * 1.5
            scored.append((score, cell))

        if not scored:
            return None
        scored.sort(key=lambda x: -x[0])
        chosen = scored[0][1]
        holes.append(chosen)
        hole_set.add(chosen)
    return holes


def count_bends(cells):
    if len(cells) < 3:
        return 0
    bends = 0
    for i in range(1, len(cells) - 1):
        d1 = (cells[i][0] - cells[i - 1][0], cells[i][1] - cells[i - 1][1])
        d2 = (cells[i + 1][0] - cells[i][0], cells[i + 1][1] - cells[i][1])
        if d1 != d2:
            bends += 1
    return bends


def place_gecko_blocking_walk(
    rows, cols, hole_cell, target_len, min_len, max_wander,
    walls, hole_set, occ, target_block_cells, prefer_bends,
    reserved_hole_cells, anchor_tails, rng
):
    """
    Reverse-walk from hole_cell. Scores candidate walks to maximize:
    - Crossing target_block_cells (exit paths of later-exiting geckos!)
    - Distance from hole (cross-board pairing!)
    - Desired bend complexity (L/S/U/Coiled on mid/late levels)
    - Avoid sealing off the last free neighbor of holes still needing future geckos!
    - Optional anchor_tails: if non-empty (for 'linked' mechanic), rewards landing
      head or tail 4-adjacent to a different-color gecko's end!
    """
    start_nbs = []
    for dr, dc in DIRS4:
        nb = (hole_cell[0] + dr, hole_cell[1] + dc)
        if 0 <= nb[0] < rows and 0 <= nb[1] < cols and nb not in walls and nb not in hole_set and nb not in occ:
            start_nbs.append(nb)
    if not start_nbs:
        return None

    # Precompute which cells are the ONLY free exit neighbor of another pending hole
    critical_breath = set()
    for rh in reserved_hole_cells:
        if rh == hole_cell:
            continue
        f_nbs = [
            (rh[0] + dr, rh[1] + dc) for dr, dc in DIRS4
            if 0 <= rh[0] + dr < rows and 0 <= rh[1] + dc < cols
            and (rh[0] + dr, rh[1] + dc) not in walls
            and (rh[0] + dr, rh[1] + dc) not in hole_set
            and (rh[0] + dr, rh[1] + dc) not in occ
        ]
        if len(f_nbs) == 1:
            critical_breath.add(f_nbs[0])

    best = None
    best_score = -1e9
    sub_attempts = 55

    for sub in range(sub_attempts):
        desired_len = target_len if sub < 35 else min_len
        wander = rng.randint(1, max_wander) if max_wander >= 1 else 0
        if sub >= 38:
            wander = rng.randint(0, min(2, max_wander))
        desired_trail = desired_len + wander

        start = rng.choice(start_nbs)
        trail = [start]
        in_trail = {start}
        while len(trail) < desired_trail:
            last = trail[-1]
            nbs = []
            for dr, dc in DIRS4:
                nxt = (last[0] + dr, last[1] + dc)
                if 0 <= nxt[0] < rows and 0 <= nxt[1] < cols and nxt not in walls and nxt not in hole_set and nxt not in occ and nxt not in in_trail:
                    w = 1.0
                    if nxt in target_block_cells:
                        w += 2.5
                    if nxt in critical_breath:
                        w *= 0.08
                    if anchor_tails:
                        if any(abs(nxt[0] - at[0]) + abs(nxt[1] - at[1]) == 1 for at in anchor_tails):
                            w += 3.5
                    nbs.append((w, nxt))
            if not nbs:
                break
            total_w = sum(x[0] for x in nbs)
            pick = rng.random() * total_w
            chosen = nbs[-1][1]
            acc = 0.0
            for w, cell in nbs:
                acc += w
                if pick <= acc:
                    chosen = cell
                    break
            trail.append(chosen)
            in_trail.add(chosen)

        if len(trail) < desired_len:
            continue

        body_start = len(trail) - desired_len
        body = trail[body_start:]
        exit_path = list(reversed(trail[:body_start]))

        # Check if body seals off any still-needed hole completely
        body_set = set(body)
        sealed_penalty = 0.0
        for rh in reserved_hole_cells:
            if rh == hole_cell:
                continue
            rem_nb = sum(
                1 for dr, dc in DIRS4
                if 0 <= rh[0] + dr < rows and 0 <= rh[1] + dc < cols
                and (rh[0] + dr, rh[1] + dc) not in walls
                and (rh[0] + dr, rh[1] + dc) not in hole_set
                and (rh[0] + dr, rh[1] + dc) not in occ
                and (rh[0] + dr, rh[1] + dc) not in body_set
            )
            if rem_nb == 0:
                sealed_penalty += 200.0

        block_hits = sum(1 for c in body if c in target_block_cells)
        dist = abs(body[0][0] - hole_cell[0]) + abs(body[0][1] - hole_cell[1])
        bends = count_bends(body)
        bend_score = bends * (1.8 if prefer_bends else -0.4)
        anchor_bonus = 0.0
        if anchor_tails:
            if any(abs(body[0][0] - at[0]) + abs(body[0][1] - at[1]) == 1 or abs(body[-1][0] - at[0]) + abs(body[-1][1] - at[1]) == 1 for at in anchor_tails):
                anchor_bonus = 35.0

        score = block_hits * 6.0 + dist * 1.1 + bend_score + anchor_bonus - sealed_penalty + rng.random() * 0.5
        if score > best_score:
            best_score = score
            best = (body, exit_path)

    return best


# ---------------------------------------------------------------------------
# 6. Safe Mechanics Injection (Mirrors MechanicPlacer.cs)
# ---------------------------------------------------------------------------
def apply_mechanics(level_data, pic_data, orders, phase, wanted_mechs, tier, rng):
    """
    Injects each requested mechanic safely, verifying via verify_solution_order
    after every injection and rolling back if any check fails.
    Chỉ sửa bảng của phase `phase`; orders = danh sách thứ tự giải theo từng phase (orders[phase] bị sửa tại chỗ),
    còn kiểm chứng chạy cả màn với thứ tự phẳng.
    """
    applied = []
    order = orders[phase]
    pre = [x for o in orders[:phase] for x in o]
    suf = [x for o in orders[phase + 1:] for x in o]
    step_off = len(pre)  # bước phẳng -> bước trong phase

    def get_board():
        return level_data["board"] if phase == 0 else level_data["phases"][phase - 1]

    def full_order():
        return pre + order + suf
    board = get_board()
    palette_keys = [e["key"] for e in pic_data["palette"]]

    def commit_or_rollback(snap_board, snap_order):
        ok, _, _ = verify_solution_order(level_data, pic_data, full_order())
        if not ok:
            # Mutate in-place so local `board` references always stay in sync!
            get_board().clear()
            get_board().update(snap_board)
            order[:] = snap_order
            return False
        return True

    # Re-trace paths helper
    def get_traces():
        ok, _, info = verify_solution_order(level_data, pic_data, full_order())
        # Chỉ lấy vết của phase đang gắn; step đổi về bước trong phase (khớp `order`)
        return [dict(t, step=t["step"] - step_off) for t in info.get("traces", []) if t["phase"] == phase] if ok else []

    for mech in wanted_mechs:
        snap_b = copy.deepcopy(get_board())
        snap_o = list(order)
        board = get_board()

        if mech == "frozen_gecko":
            count_to_add = MECH_COUNT[tier]
            added = 0
            cands = [i for i, g in enumerate(board["geckos"]) if g["frozen"] == 0 and g["hidden"] == 0 and not g["lockColor"]]
            rng.shuffle(cands)
            for gid in cands:
                if added >= count_to_add:
                    break
                turn = order.index(gid) if gid in order else -1
                if turn < 2:
                    continue
                n_val = min(turn, rng.randint(2, 4 if tier in ("hard", "final") else 3))
                sb, so = copy.deepcopy(board), list(order)
                board["geckos"][gid]["frozen"] = n_val
                if commit_or_rollback(sb, so):
                    board = get_board()
                    added += 1
            if added > 0:
                applied.append(mech)

        elif mech == "hidden_color":
            count_to_add = MECH_COUNT[tier] + (1 if tier != "breather" else 0)  # ColorBlast: ~25% đơn vị ẩn màu / lồng
            added = 0
            cands = [i for i, g in enumerate(board["geckos"]) if g["hidden"] == 0 and g["frozen"] == 0]
            rng.shuffle(cands)
            for gid in cands:
                if added >= count_to_add:
                    break
                turn = order.index(gid) if gid in order else -1
                if turn < 2:
                    continue
                n_val = min(turn, rng.randint(2, 4 if tier in ("hard", "final") else 3))
                sb, so = copy.deepcopy(board), list(order)
                board["geckos"][gid]["hidden"] = n_val
                if commit_or_rollback(sb, so):
                    board = get_board()
                    added += 1
            if added > 0:
                applied.append(mech)

        elif mech == "lock_key":
            pairs = min(2, MECH_COUNT[tier])
            lock_colors = ["gold", "silver", "bronze"]
            added = 0
            for p_idx in range(pairs):
                lcol = lock_colors[p_idx]
                cands = [
                    i for i, g in enumerate(board["geckos"])
                    if not g["lockColor"] and not g["keyColor"] and g["frozen"] == 0
                    and (i in order and order.index(i) >= 2)
                ]
                rng.shuffle(cands)
                for locked_id in cands:
                    locked_turn = order.index(locked_id)
                    key_cands = [
                        order[t] for t in range(locked_turn)
                        if order[t] != locked_id
                        and not board["geckos"][order[t]]["keyColor"]
                        and not board["geckos"][order[t]]["lockColor"]
                    ]
                    if not key_cands:
                        continue
                    key_id = rng.choice(key_cands)
                    sb, so = copy.deepcopy(board), list(order)
                    board["geckos"][locked_id]["lockColor"] = lcol
                    board["geckos"][key_id]["keyColor"] = lcol
                    if commit_or_rollback(sb, so):
                        board = get_board()
                        added += 1
                        break
            if added > 0:
                applied.append(mech)

        elif mech == "frozen_hole":
            traces = get_traces()
            first_use = {}
            for tr in traces:
                if tr["hole_id"] not in first_use:
                    first_use[tr["hole_id"]] = tr["step"]
            cands = [(hid, t) for hid, t in first_use.items() if t >= 2 and board["holes"][hid]["frozen"] == 0]
            rng.shuffle(cands)
            count_to_add = MECH_COUNT[tier]
            added = 0
            for hid, t in cands:
                if added >= count_to_add:
                    break
                n_val = min(t, rng.randint(2, 4 if tier in ("hard", "final") else 3))
                sb, so = copy.deepcopy(board), list(order)
                board["holes"][hid]["frozen"] = n_val
                if commit_or_rollback(sb, so):
                    board = get_board()
                    added += 1
            if added > 0:
                applied.append(mech)

        elif mech == "rock":
            traces = get_traces()
            occ_static = set((w["r"], w["c"]) for w in board["walls"])
            occ_static |= set((h["r"], h["c"]) for h in board["holes"])
            for g in board["geckos"]:
                for c in g["cells"]:
                    occ_static.add((c["r"], c["c"]))
            for o in board["objects"]:
                for c in o["cells"]:
                    occ_static.add((c["r"], c["c"]))

            # Find empty cells that lie on a LATER step's exit path (>=2) and NOT on earlier steps!
            empty_cells = [
                (r, c) for r in range(board["rows"]) for c in range(board["cols"])
                if (r, c) not in occ_static
            ]
            # Score: prioritize cells that actually block a future gecko's path!
            scored = []
            for cell in empty_cells:
                first_t = None
                for tr in traces:
                    if cell in tr["path_cells"]:
                        first_t = tr["step"]
                        break
                if first_t is not None and first_t >= 2:
                    scored.append((10 + first_t, cell, min(first_t, 4)))
                elif first_t is None:
                    scored.append((1, cell, rng.randint(2, 3)))
            rng.shuffle(scored)
            scored.sort(key=lambda x: -x[0])
            count_to_add = MECH_COUNT[tier]
            added = 0
            for _, cell, n_val in scored:
                if added >= count_to_add:
                    break
                sb, so = copy.deepcopy(board), list(order)
                board["objects"].append({
                    "type": "rock",
                    "cells": [{"r": cell[0], "c": cell[1]}],
                    "n": n_val,
                })
                if commit_or_rollback(sb, so):
                    board = get_board()
                    occ_static.add(cell)
                    added += 1
            if added > 0:
                applied.append(mech)

        elif mech == "nested":
            traces = get_traces()
            # Pick a gecko with 1 seg and no inner yet, donate value from another gecko (or self!)
            cands = [i for i, g in enumerate(board["geckos"]) if len(g["segs"]) == 1 and not g["inner"]]
            rng.shuffle(cands)
            count_to_add = MECH_COUNT[tier] + (1 if tier != "breather" else 0)  # ColorBlast: ~25% đơn vị ẩn màu / lồng
            added = 0
            for gid in cands:
                if added >= count_to_add:
                    break
                # Find last step of gid in traces
                last_tr = None
                for tr in reversed(traces):
                    if tr["gecko_id"] == gid:
                        last_tr = tr
                        break
                if last_tr is None:
                    continue
                hid = last_tr["hole_id"]
                hole = board["holes"][hid]
                if hole.get("kind", "normal") == "perm":
                    continue
                # Find a donor gecko (preferably a different color, or same color) with value >= 20
                donors = [
                    j for j, dg in enumerate(board["geckos"])
                    if j != gid and len(dg["segs"]) == 1 and dg["segs"][0]["value"] >= 20
                ]
                if not donors:
                    donors = [gid] if board["geckos"][gid]["segs"][0]["value"] >= 20 else []
                rng.shuffle(donors)
                for d_idx in donors:
                    d_seg = board["geckos"][d_idx]["segs"][0]
                    inner_val = max(8, d_seg["value"] // 2)
                    if d_seg["value"] - inner_val < 5:
                        continue
                    inner_col = d_seg["color"]
                    uses_through = sum(1 for tr in traces[:last_tr["step"] + 1] if tr["hole_id"] == hid)
                    sb, so = copy.deepcopy(board), list(order)
                    board["geckos"][d_idx]["segs"][0]["value"] -= inner_val
                    board["geckos"][gid]["inner"].append({"color": inner_col, "value": inner_val})
                    ins_idx = min(uses_through, len(board["holes"][hid]["colors"]))
                    board["holes"][hid]["colors"].insert(ins_idx, inner_col)
                    order.insert(last_tr["step"] + 1, gid)
                    if commit_or_rollback(sb, so):
                        board = get_board()
                        traces = get_traces()
                        added += 1
                        break
            if added > 0:
                applied.append(mech)

        elif mech == "color_floor":
            traces = get_traces()
            wall_or_hole = set((w["r"], w["c"]) for w in board["walls"]) | set((h["r"], h["c"]) for h in board["holes"])
            existing_f = set((f["r"], f["c"]) for f in board["floors"])
            # Map each cell -> set of color indices of geckos starting on or passing through it
            cell_colors = {}
            for g in board["geckos"]:
                offset = 0
                for s in g["segs"]:
                    for k in range(s["len"]):
                        c = g["cells"][offset + k]
                        cell_colors.setdefault((c["r"], c["c"]), set()).add(s["color"])
                    offset += s["len"]
            for tr in traces:
                ck = palette_keys[tr["color"]]
                for cell in tr["path_cells"]:
                    cell_colors.setdefault(cell, set()).add(ck)

            # Pick cells used by EXACTLY ONE color (and not wall/hole/existing floor)
            by_color = {}
            for cell, cset in cell_colors.items():
                if len(cset) == 1 and cell not in wall_or_hole and cell not in existing_f:
                    ck = next(iter(cset))
                    by_color.setdefault(ck, []).append(cell)

            color_cands = sorted(by_color.items(), key=lambda kv: -len(kv[1]))
            added = 0
            for ck, cells in color_cands[:2]:
                rng.shuffle(cells)
                pick = cells[:min(3, len(cells))]
                if not pick:
                    continue
                sb, so = copy.deepcopy(board), list(order)
                for r, c in pick:
                    board["floors"].append({"r": r, "c": c, "color": ck})
                if commit_or_rollback(sb, so):
                    board = get_board()
                    added += len(pick)
                    if added >= (4 if tier in ("hard", "final") else 2):
                        break
            if added > 0:
                applied.append(mech)

        elif mech == "spawner":
            occ_static = set((w["r"], w["c"]) for w in board["walls"])
            occ_static |= set((h["r"], h["c"]) for h in board["holes"])
            for g in board["geckos"]:
                for c in g["cells"]:
                    occ_static.add((c["r"], c["c"]))
            for o in board["objects"]:
                for c in o["cells"]:
                    occ_static.add((c["r"], c["c"]))
            empty_cells = [
                (r, c) for r in range(board["rows"]) for c in range(board["cols"])
                if (r, c) not in occ_static
            ]
            rng.shuffle(empty_cells)
            # Find donor gecko with value >= 24
            donors = [
                (i, g["segs"][0]["color"], g["segs"][0]["value"])
                for i, g in enumerate(board["geckos"])
                if len(g["segs"]) == 1 and g["segs"][0]["value"] >= 24
            ]
            rng.shuffle(donors)
            spawn_ok = False
            for cell in empty_cells[:16]:
                if spawn_ok:
                    break
                for d_idx, d_col, d_val in donors[:5]:
                    sp_val = max(10, d_val // 3)
                    if d_val - sp_val < 8:
                        continue
                    # Pick a normal hole to append d_col
                    normal_holes = [hi for hi, h in enumerate(board["holes"]) if h.get("kind", "normal") == "normal"]
                    # Prefer hole already carrying d_col
                    normal_holes.sort(key=lambda hi: (0 if d_col in board["holes"][hi]["colors"] else 1))
                    if not normal_holes:
                        continue
                    target_hi = normal_holes[0]
                    sp_n = max(2, min(len(order) - 2, rng.randint(2, 4)))
                    sp_len = 2
                    spawned_gid = len(board["geckos"]) + sum(1 for o in board["objects"] if o["type"] == "spawner")
                    sb, so = copy.deepcopy(board), list(order)
                    board["geckos"][d_idx]["segs"][0]["value"] -= sp_val
                    board["holes"][target_hi]["colors"].append(d_col)
                    board["objects"].append({
                        "type": "spawner",
                        "cells": [{"r": cell[0], "c": cell[1]}],
                        "n": sp_n,
                        "spec": {"color": d_col, "value": sp_val, "len": sp_len},
                    })
                    order.append(spawned_gid)
                    if commit_or_rollback(sb, so):
                        board = get_board()
                        spawn_ok = True
                        break
            if spawn_ok:
                applied.append(mech)

        elif mech == "linked":
            # Find any pair (k1, k2) whose ends are 4-adjacent (1-seg geckos can be flipped safely!)
            pairs = []
            for k1, g1 in enumerate(board["geckos"]):
                if g1["inner"] or len(g1["segs"]) > 1:
                    continue
                e1s = [(False, (g1["cells"][-1]["r"], g1["cells"][-1]["c"])), (True, (g1["cells"][0]["r"], g1["cells"][0]["c"]))]
                for k2, g2 in enumerate(board["geckos"]):
                    if k1 == k2 or g2["inner"] or len(g2["segs"]) > 1:
                        continue
                    e2s = [(False, (g2["cells"][0]["r"], g2["cells"][0]["c"])), (True, (g2["cells"][-1]["r"], g2["cells"][-1]["c"]))]
                    for flip1, c1 in e1s:
                        for flip2, c2 in e2s:
                            if abs(c1[0] - c2[0]) + abs(c1[1] - c2[1]) == 1:
                                diff_col = 1 if g1["segs"][0]["color"] != g2["segs"][0]["color"] else 0
                                pairs.append((diff_col, k1, k2, flip1, flip2))
            rng.shuffle(pairs)
            pairs.sort(key=lambda x: -x[0])
            linked_ok = False
            for _, k1, k2, flip1, flip2 in pairs:
                sb, so = copy.deepcopy(board), list(order)
                g1 = board["geckos"][k1]
                g2 = board["geckos"][k2]
                if flip1:
                    g1["cells"].reverse()
                if flip2:
                    g2["cells"].reverse()
                g1["cells"].extend(g2["cells"])
                g1["segs"].extend(g2["segs"])
                g1["frozen"] = max(g1["frozen"], g2["frozen"])
                g1["hidden"] = max(g1["hidden"], g2["hidden"])
                if not g1["lockColor"] and g2["lockColor"]:
                    g1["lockColor"] = g2["lockColor"]
                if not g1["keyColor"] and g2["keyColor"]:
                    g1["keyColor"] = g2["keyColor"]
                board["geckos"].pop(k2)
                new_order = []
                for gid in order:
                    if gid == k2:
                        gid = k1
                    if gid > k2:
                        gid -= 1
                    new_order.append(gid)
                order[:] = new_order
                if commit_or_rollback(sb, so):
                    board = get_board()
                    linked_ok = True
                    break
            if linked_ok:
                applied.append(mech)

    return applied


# ---------------------------------------------------------------------------
# Độ phủ thân rắn / ô trống theo mức (GekkoNew: thường 0,70–0,85, boss ~0,9).
DENSITY = {"easy": 0.58, "breather": 0.64, "normal": 0.70, "hard": 0.74, "final": 0.76}
# Số ứng viên xuất ra Temp/levelresearch/cands để Unity chọn bằng bot C#.
ALT_COUNT = 8
CANDS_DIR = os.path.join(REPO_ROOT, "Temp", "levelresearch", "cands")

# Tỉ lệ lỗ nằm sâu trong bảng theo mức.
INTERIOR_HOLES = {"easy": 0.0, "breather": 0.2, "normal": 0.35, "hard": 0.5, "final": 0.5}
# T-116: tỉ lệ rắn mồi (ra muộn, đường thoát thông, màu lõi) mỗi phase theo mức.
DECOY_FRAC = {"easy": 0.0, "breather": 0.35, "normal": 0.45, "hard": 0.6, "final": 0.7}
# T-116: số lần bot chơi bừa được phép dò nước ra (đủ lớn để không còn "hết nước" giả).
BOT_STATES = 6000
TOP_K = 8  # số ứng viên được đánh giá lại 50 ván
# T-116b (feedback "khá dễ"): hạ đích ~10 điểm.
HARD_RWR = {5: 0.28, 10: 0.24, 15: 0.20, 20: 0.16, 25: 0.12}


def target_rwr(lv, tier):
    """Đích tỉ lệ thắng của bot chơi bừa (đường răng cưa, GDD 6.2)."""
    if tier == "easy":
        return 0.9
    if tier == "breather":
        return 0.55
    if tier == "final":
        return 0.08
    if tier == "hard":
        return HARD_RWR.get(lv, 0.2)
    return 0.45 - 0.008 * (lv - 4)


# Số lần gắn mỗi cơ chế theo mức.
MECH_COUNT = {"easy": 1, "breather": 1, "normal": 2, "hard": 3, "final": 3}

# 7. 30-Level Master Campaign Blueprint (Phuong an A — Sawtooth + 9 Mechanics)
# ---------------------------------------------------------------------------
# T-079: làm lại theo GekkoNew (bảng dày 0,75–0,85, thân 4–8, mỗi màu 1 lỗ, lỗ sâu trong bảng)
# + ColorBlast (nhiều đơn vị rắn nhỏ, ~25% giấu màu, lồng nhau). Bảng rộng theo hàng để kín bề ngang (BoardWiden).
# (corners, pillars, holes, sac) theo mức; bảng 7x8 nên corners/pillars nhỏ hơn bản cũ. holes = 0 -> tự tính theo từng phase.
CAMPAIGN_BLUEPRINT = [
    # (lv, pic, role, tier, hard, rows, cols, phases, minL, maxL, corners, pillars, holes, sac, intro, mechs)
    # phases = số gecko mỗi phase (1..3 phase, mỗi phase <= 7 gecko); tối đa 3 loại cơ chế mỗi màn.
    ( 1, "cb_001", "Tutorial 1", "easy", False, 5, 7, [5], 2, 3, 0, 0, 0, 0, [], []),
    ( 2, "cb_002", "Tutorial 2", "easy", False, 6, 8, [7], 3, 4, 0, 0, 0, 0, [], []),
    ( 3, "cb_003", "NEW FrozenG", "breather", False, 6, 8, [7], 3, 5, 2, 1, 0, 1, ["frozen_gecko"], ["frozen_gecko"]),
    ( 4, "cb_004", "Normal", "normal", False, 7, 8, [7], 3, 5, 3, 1, 0, 1, [], ["frozen_gecko"]),
    ( 5, "cb_005", "HARD Boss 1", "hard", True, 7, 8, [6,6], 3, 6, 3, 2, 0, 2, [], ["frozen_gecko"]),
    ( 6, "cb_006", "Breather+NEW", "breather", False, 7, 8, [7], 3, 5, 2, 1, 0, 1, ["hidden_color"], ["hidden_color"]),
    ( 7, "cb_007", "Normal", "normal", False, 7, 8, [6,5], 3, 6, 3, 1, 0, 1, [], ["hidden_color", "frozen_gecko"]),
    ( 8, "cb_008", "NEW Nested", "breather", False, 7, 8, [7], 3, 5, 2, 1, 0, 1, ["nested"], ["nested"]),
    ( 9, "cb_009", "Normal", "normal", False, 7, 8, [6,6], 3, 6, 3, 1, 0, 1, [], ["nested", "hidden_color"]),
    (10, "cb_010", "HARD Boss 2", "hard", True, 7, 8, [7,6], 3, 6, 3, 2, 0, 2, [], ["nested", "frozen_gecko", "hidden_color"]),
    (11, "cb_011", "Breather+NEW", "breather", False, 7, 8, [7], 3, 5, 2, 1, 0, 1, ["rock"], ["rock"]),
    (12, "cb_012", "Normal", "normal", False, 7, 8, [6,6], 3, 6, 3, 1, 0, 1, [], ["rock", "nested"]),
    (13, "cb_013", "NEW LockKey", "breather", False, 7, 8, [7], 3, 5, 2, 1, 0, 1, ["lock_key"], ["lock_key"]),
    (14, "cb_014", "Normal", "normal", False, 7, 8, [7,6], 3, 6, 3, 1, 0, 1, [], ["lock_key", "hidden_color"]),
    (15, "cb_015", "HARD Boss 3", "hard", True, 7, 8, [7,7], 3, 6, 3, 2, 0, 2, [], ["lock_key", "rock", "nested"]),
    (16, "cb_016", "Breather+NEW", "breather", False, 7, 8, [7], 3, 5, 2, 1, 0, 1, ["frozen_hole"], ["frozen_hole"]),
    (17, "cb_017", "Normal", "normal", False, 7, 8, [7,6], 3, 6, 3, 1, 0, 1, [], ["frozen_hole", "frozen_gecko", "nested"]),
    (18, "cb_018", "Normal", "normal", False, 7, 8, [7,7], 3, 6, 3, 1, 0, 1, [], ["lock_key", "hidden_color"]),
    (19, "cb_019", "NEW Floor", "breather", False, 7, 8, [7], 3, 5, 2, 1, 0, 1, ["color_floor"], ["color_floor"]),
    (20, "cb_020", "HARD Boss 4", "hard", True, 7, 8, [5,5,5], 3, 6, 3, 2, 0, 2, [], ["color_floor", "frozen_hole", "lock_key"]),
    (21, "cb_021", "Breather+NEW", "breather", False, 7, 8, [7], 3, 5, 2, 1, 0, 1, ["spawner"], ["spawner"]),
    (22, "cb_022", "Normal", "normal", False, 7, 8, [7,7], 3, 6, 3, 1, 0, 1, [], ["spawner", "rock", "hidden_color"]),
    (23, "cb_023", "Normal", "normal", False, 7, 8, [7,7], 3, 6, 3, 1, 0, 1, [], ["color_floor", "nested", "frozen_gecko"]),
    (24, "cb_024", "Escalation", "normal", False, 7, 8, [7,7], 3, 6, 3, 1, 0, 1, [], ["spawner", "lock_key", "frozen_hole"]),
    (25, "cb_025", "HARD Boss 5", "hard", True, 7, 8, [6,5,5], 3, 6, 3, 2, 0, 2, [], ["spawner", "color_floor", "nested"]),
    (26, "cb_026", "Breather+NEW", "breather", False, 7, 8, [7], 3, 5, 2, 1, 0, 1, ["linked"], ["linked"]),
    (27, "cb_027", "Normal", "normal", False, 7, 8, [7,7], 3, 6, 3, 1, 0, 1, [], ["linked", "rock", "frozen_hole"]),
    (28, "cb_028", "Normal", "normal", False, 7, 8, [7,7], 3, 6, 3, 1, 0, 1, [], ["linked", "nested", "lock_key"]),
    (29, "cb_029", "Escalation", "normal", False, 7, 8, [6,5,5], 3, 6, 3, 1, 0, 1, [], ["linked", "color_floor", "spawner"]),
    (30, "cb_030", "FINALE", "final", True, 7, 8, [6,6,5], 3, 6, 3, 2, 0, 2, [], ["lock_key", "nested", "linked"]),
]


def add_tutorials_if_needed(lv, level_data, pic_data, order):
    if lv == 1:
        g0 = order[0]
        g1 = order[1] if len(order) > 1 else order[0]
        col0 = level_data["board"]["geckos"][g0]["segs"][0]["color"]
        level_data["tutorial"] = [
            {
                "kind": "drag",
                "gecko": g0,
                "message": "Kéo tắc kè vào lỗ cùng màu để đưa lên khay",
                "highlightColor": "",
                "duration": 0.0,
            },
            {
                "kind": "info",
                "gecko": 0,
                "message": "Tắc kè sẽ bò lên ăn các ô cùng màu đang lộ ở đáy tranh!",
                "highlightColor": col0,
                "duration": 3.0,
            },
            {
                "kind": "drag",
                "gecko": g1,
                "message": "Tiếp tục đưa con tiếp theo vào lỗ cùng màu",
                "highlightColor": "",
                "duration": 0.0,
            },
        ]
    elif lv == 2:
        g0 = order[0]
        col0 = level_data["board"]["geckos"][g0]["segs"][0]["color"]
        level_data["tutorial"] = [
            {
                "kind": "info",
                "gecko": 0,
                "message": "Chỉ các ô ở hàng đáy đang sáng mới ăn được trước!",
                "highlightColor": col0,
                "duration": 0.0,
            },
            {
                "kind": "drag",
                "gecko": g0,
                "message": "Đưa tắc kè trùng màu đáy tranh vào lỗ trước để mở lớp màu bên trên",
                "highlightColor": "",
                "duration": 0.0,
            },
            {
                "kind": "info",
                "gecko": 0,
                "message": "Cẩn thận: đưa quá nhiều màu chưa lộ lên khay sẽ bị đầy 4 ô!",
                "highlightColor": "",
                "duration": 3.5,
            },
        ]


def verify_order_all_eat_modes(level_data, pic_data, order, max_allowed_peak=4):
    """Ensure the solution wins regardless of left/right/center/C#-row-major eating order in WormSim!"""
    for mode in (0, 1, 2, 3):
        board = MultiBoard(level_data, pic_data)
        pic = PictureSim(pic_data)
        tray = [None] * level_data.get("traySlots", 4)
        for gid in order:
            resolve_tray_instant(pic, tray, mode=mode)
            if tray_occupied(tray) >= len(tray):
                return False
            if not board.advance():
                return False
            exits = board.find_all_exits()
            chosen = next((m for m in exits if m["gecko_id"] == gid), None)
            if chosen is None:
                return False
            res = board.apply_exit_move(chosen)
            if res is None or not tray_push(tray, res[0], res[1]):
                return False
            if tray_occupied(tray) > max_allowed_peak:
                return False
            resolve_tray_instant(pic, tray, mode=mode)
        resolve_tray_instant(pic, tray, mode=mode)
        if pic.pixels_left != 0 or tray_occupied(tray) != 0 or not board.finished():
            return False
    return True


def build_phase_board(rows, cols, ph_exit, tier, min_len, corners, pillars, hole_count, need_linked, prefer_bends, rng, hidden_colors=()):
    """Dựng bảng 1 phase cho các spec `ph_exit` (thứ tự ra trước -> sau). Trả (board, order) hoặc None nếu lỗi."""
    n = len(ph_exit)
    # T-116 rắn mồi: dời vài rắn (ưu tiên màu lõi chưa lộ) xuống cuối thứ tự ra -> đặt sớm, giữ đường thoát thông
    n_decoy = round(DECOY_FRAC[tier] * n)
    if DECOY_FRAC[tier] > 0 and tier != "breather" and n >= 3:
        n_decoy = max(1, n_decoy)
    decoys = sorted(range(n), key=lambda i: (ph_exit[i]["color"] not in hidden_colors, rng.random()))[:n_decoy]
    ph_exit = [s for i, s in enumerate(ph_exit) if i not in decoys] + [ph_exit[i] for i in sorted(decoys)]
    # Reverse order for placement: placed[0] exits LAST, placed[-1] exits FIRST
    create_specs = list(reversed(ph_exit))
    keep_clear = set()  # đường thoát của rắn mồi: rắn đặt sau không được đè thân lên

    # Build Gecko Out walls & alcove holes
    walls = build_gecko_out_walls(rows, cols, corners, pillars, rng)
    num_colors = len({s["color"] for s in create_specs})
    actual_holes = max(num_colors, hole_count or math.ceil(n * 0.6))  # 0 = tự tính: ~0,6 lỗ / rắn
    hole_cells = place_alcove_holes(rows, cols, walls, actual_holes, rng, INTERIOR_HOLES[tier])
    if hole_cells is None:
        return None
    hole_set = set(hole_cells)

    # Assign holes to colors (each color gets >=1 hole)
    color_list = sorted({s["color"] for s in create_specs})
    rng.shuffle(color_list)
    hole_color_map = []
    color_to_holes = {c: [] for c in color_list}
    for c in color_list:
        color_to_holes[c].append(len(hole_color_map))
        hole_color_map.append(c)
    while len(hole_color_map) < actual_holes:
        # Give extra hole to color with highest gecko/hole ratio
        best_c = max(color_list, key=lambda c: sum(1 for s in create_specs if s["color"] == c) / len(color_to_holes[c]))
        color_to_holes[best_c].append(len(hole_color_map))
        hole_color_map.append(best_c)

    # Assign each gecko to a hole of its color (balanced)
    hole_uses = [0] * actual_holes
    assigned_hole = []
    for s in create_specs:
        cands = color_to_holes[s["color"]]
        min_u = min(hole_uses[h] for h in cands)
        tied = [h for h in cands if hole_uses[h] == min_u]
        picked = rng.choice(tied)
        assigned_hole.append(picked)
        hole_uses[picked] += 1

    # Fit body length budget to Gecko Out sweet spot (~58-62% of open cells)
    open_cells_budget = rows * cols - len(walls)
    max_body_budget = max(n * min_len, int(open_cells_budget * DENSITY[tier]))
    while sum(s["len"] for s in create_specs) > max_body_budget:
        shrinkable = [s for s in create_specs if s["len"] > min_len]
        if not shrinkable:
            break
        rng.choice(shrinkable)["len"] -= 1

    # Reverse-walk place all geckos with intentional corridor blocking
    occ = {}
    placed = []
    hole_queues = [[] for _ in range(actual_holes)]
    all_ok = True
    max_wander = 2 if tier == "easy" else (4 if tier == "breather" else (6 if tier == "normal" else 9))

    for k in range(n):
        sp = create_specs[k]
        hi = assigned_hole[k]
        # Holes still needed by future geckos k+1..n-1
        reserved_holes = {hole_cells[assigned_hole[j]] for j in range(k + 1, n)}
        # Target cells to block = exit paths of previously placed geckos (which exit AFTER k!)
        target_block = set()
        k0 = n_decoy  # rắn mồi (đặt đầu) không bị cố tình chặn
        if tier in ("normal", "hard", "final"):
            for prev in placed[k0:]:
                target_block.update(prev["exit_path"])
        elif tier == "breather" and k > n // 2:
            for prev in placed[-2:]:
                target_block.update(prev["exit_path"])

        anchor_tails = []
        if need_linked and k >= 1:
            for prev in placed:
                if prev["spec"]["color"] != sp["color"]:
                    anchor_tails.append(prev["cells"][-1])
                    anchor_tails.append(prev["cells"][0])

        res = place_gecko_blocking_walk(
            rows, cols, hole_cells[hi], sp["len"], min_len, 1 if k < n_decoy else max_wander,  # mồi: đường thoát ngắn
            walls | keep_clear, hole_set, occ, target_block, prefer_bends, reserved_holes, anchor_tails, rng
        )
        if res is None:
            all_ok = False
            break
        body, exit_path = res
        if k < n_decoy:
            keep_clear.update(exit_path)
        for c in body:
            occ[c] = k
        placed.append({"spec": sp, "cells": body, "exit_path": exit_path, "hole": hi})
        hole_queues[hi].append(sp["key"])

    if not all_ok:
        return None

    # Build LevelData dict
    holes_json = []
    for hi, hc in enumerate(hole_cells):
        q = hole_queues[hi]
        if not q:
            continue
        holes_json.append({
            "r": hc[0],
            "c": hc[1],
            "colors": list(reversed(q)),
            "kind": "normal",
            "frozen": 0,
        })

    geckos_json = []
    for p in placed:
        geckos_json.append({
            "cells": [{"r": c[0], "c": c[1]} for c in p["cells"]],
            "segs": [{"color": p["spec"]["key"], "value": p["spec"]["value"], "len": len(p["cells"])}],
            "frozen": 0,
            "lockColor": "",
            "keyColor": "",
            "hidden": 0,
            "inner": [],
        })

    board = {
        "rows": rows,
        "cols": cols,
        "walls": [{"r": r, "c": c} for r, c in sorted(walls)],
        "holes": holes_json,
        "geckos": geckos_json,
        "objects": [],
        "floors": [],
    }
    return board, list(range(n - 1, -1, -1))



def generate_single_level(spec_row):
    (lv, pic_id, role, tier, is_hard, rows, cols, phase_counts,
     min_len, max_len, corners, pillars, hole_count, target_sac,
     intro_mechs, wanted_mechs) = spec_row

    pic_path = os.path.join(PIC_DIR, f"{pic_id}.json")
    with open(pic_path, "r", encoding="utf-8") as f:
        pic_data = json.load(f)

    need_linked = "linked" in wanted_mechs
    prefer_bends = lv >= 6
    prefer_partial = tier in ("normal", "hard", "final")

    top = []  # (q_score, |rwr16 - đích|, ứng viên)
    tgt = target_rwr(lv, tier)  # T-116: đích tỉ lệ thắng của bot chơi bừa
    alts = []  # (q_score, level, order): Unity chọn lại bằng bot C# thật

    # Try multiple seeds to pick the best puzzle matching the target difficulty curve!
    num_trials = 400 if tier in ("hard", "final") else (120 if tier == "normal" else 30)  # T-116: nhiều ứng viên hơn để chọn sát đích
    seed_offset = int(os.environ.get("CAMPAIGN_SEED_OFFSET", "0"))
    for trial in range(num_trials):
        seed = lv * 10007 + (trial + seed_offset) * 313 + 42
        rng = random.Random(seed)

        gecko_specs = build_gecko_specs(pic_data, sum(phase_counts), min_len, max_len, tier, rng)
        plan = plan_strategic_exit_order(pic_data, gecko_specs, 4, target_sac, prefer_partial, rng)
        if plan is None:
            continue
        exit_specs, planned_sac, planned_peak = plan

        # Cắt thứ tự ra theo số gecko từng phase (ra trước = phase 1). Lệch số lượng (ít màu/ít pixel) -> dồn chênh vào phase cuối.
        counts = list(phase_counts)
        counts[-1] += len(exit_specs) - sum(counts)
        if counts[-1] < 1:
            continue

        actual_corners = corners if trial < num_trials * 2 // 3 else max(0, corners - 1)
        actual_pillars = pillars if trial < num_trials * 2 // 3 else max(0, pillars - 1)
        boards, orders = [], []
        start = 0
        sim_pic, sim_tray = PictureSim(pic_data), [None] * 4  # phát lại thứ tự ra để biết màu nào chưa lộ đầu mỗi phase
        for cnt in counts:
            resolve_tray_instant(sim_pic, sim_tray)
            hidden = {s["color"] for s in exit_specs[start:start + cnt] if sim_pic.count_exposed(s["color"]) == 0}
            for s in exit_specs[start:start + cnt]:
                tray_push(sim_tray, s["color"], s["value"])
                resolve_tray_instant(sim_pic, sim_tray)
            built = build_phase_board(rows, cols, exit_specs[start:start + cnt], tier, min_len,
                                      actual_corners, actual_pillars, hole_count, need_linked, prefer_bends, rng, hidden)
            if built is None:
                break
            boards.append(built[0])
            orders.append(built[1])
            start += cnt
        if len(boards) < len(counts):
            continue

        level_data = {
            "id": f"campaign_{lv:02d}",
            "pictureId": pic_id,
            "hard": is_hard,
            "introMechanics": list(intro_mechs),
            "traySlots": 4,
            "tutorial": [],
            "board": boards[0],
            "phases": boards[1:],
        }

        # Gắn cơ chế theo phase: intro luôn ở phase 1, còn lại chia vòng tròn; cái nào hỏng thì thử phase khác
        per_phase = [[] for _ in boards]
        for i, m in enumerate(wanted_mechs):
            per_phase[0 if m in intro_mechs else i % len(boards)].append(m)
        applied_mechs = []
        for k, ms in enumerate(per_phase):
            if ms:
                applied_mechs += apply_mechanics(level_data, pic_data, orders, k, ms, tier, rng)
        for m in wanted_mechs:
            if m in applied_mechs or m in intro_mechs:
                continue
            for k in range(len(boards)):
                if apply_mechanics(level_data, pic_data, orders, k, [m], tier, rng):
                    applied_mechs.append(m)
                    break
        if any(m not in applied_mechs for m in intro_mechs):
            # Must contain every announced intro mechanic!
            continue
        if len(applied_mechs) < len(wanted_mechs):
            continue
        order = [x for o in orders for x in o]  # thứ tự phẳng: id phase 1, rồi id phase 2 (đếm lại từ 0), ...

        # Verify final solution order across ALL 4 eating orders (WormSim safety)!
        ok, err, sol_info = verify_solution_order(level_data, pic_data, order)
        if not ok or not verify_order_all_eat_modes(level_data, pic_data, order, max_allowed_peak=4):
            continue

        # Chặn t=0 / slide đo trên phase 1 (phase sau chỉ hiện khi phase trước hết)
        b0 = BoardSim(level_data, pic_data)
        init_exits = b0.find_all_exits()
        if not init_exits:
            continue
        total_g = len(level_data["board"]["geckos"])
        blocked_ratio = 1.0 - (len(init_exits) / total_g)
        slide_unblocks = b0.count_slide_unblocks()

        # Độ phủ = trung bình các phase; ô trống = phase chật nhất
        occs, empties, hole_n, wall_n = [], [], 0, 0
        for bd in level_boards(level_data):
            open_cells = rows * cols - len(bd["walls"])
            gecko_cells = sum(len(g["cells"]) for g in bd["geckos"])
            occs.append(gecko_cells / max(1, open_cells))
            empties.append(open_cells - gecko_cells - len(bd["holes"]) - len(bd["objects"]))
            hole_n += len(bd["holes"])
            wall_n += len(bd["walls"])
        gecko_occ = sum(occs) / len(occs)
        empty_cells = min(empties)
        phase_geckos = [len(bd["geckos"]) for bd in level_boards(level_data)]

        # Run fast bot screening during search (16 runs); winning level gets full 50-run eval
        bots = run_bots(level_data, pic_data, random_runs=16, seed=seed + 7, bot_max_states=BOT_STATES)
        rwr = bots["random_win_rate"]
        pk = sol_info["peak_tray"]
        sac = sol_info["unexposed_sacrifices"]
        part = sol_info["partial_drains"]

        # Score candidate fit to target difficulty band!
        q_score = 0.0
        # khoảng cách tới đích (tgt) là phần nặng nhất của điểm
        if tier == "easy":
            q_score += 40.0 - abs(rwr - tgt) * 150.0 - abs(pk - 1.5) * 15.0 - sac * 20.0
        elif tier == "breather":
            # Welcoming NEW/Breather: 65-95% random win rate, peak tray 1-2 (never 4!), light spatial blocking
            q_score += 40.0 - abs(rwr - tgt) * 150.0 - max(0, pk - 3) * 24.0 + min(slide_unblocks, 3) * 3.5
            if bots["greedy_won"]:
                q_score += 12.0
        elif tier == "normal":
            # Smooth wave escalation: 35-65% random win rate (not brutally <15%!), peak tray 2-3, >=1 sacrifice + spatial slides
            q_score += 45.0 - abs(rwr - tgt) * 150.0
            q_score += min(sac, 2) * 14.0 + min(part, 4) * 3.5
            q_score += blocked_ratio * 24.0 + min(slide_unblocks, 3) * 6.0
            q_score -= abs(pk - 2.8) * 12.0
            q_score -= abs(gecko_occ - DENSITY[tier]) * 25.0
        elif tier in ("hard", "final"):
            # True Boss spike: LOW random win rate (5-25%), peak tray 3-4, >=1-2 unexposed sacrifices, high blocking!
            q_score += 65.0 - abs(rwr - tgt) * 150.0
            q_score += min(sac, 3) * 20.0 + min(part, 5) * 4.5
            q_score += blocked_ratio * 32.0 + min(slide_unblocks, 3) * 7.0
            q_score += (20.0 if pk >= 3 else -20.0)
            q_score -= abs(gecko_occ - DENSITY[tier]) * 30.0

        # Penalty if empty floor is too tight (<4 cells)
        if empty_cells < 4:
            q_score -= 30.0

        alts.append((q_score, copy.deepcopy(level_data), list(order)))
        cand = {
            "level": level_data,
            "order": order,
            "metrics": {
                "lv": lv,
                "id": level_data["id"],
                "pictureId": pic_id,
                "role": role,
                "tier": tier,
                "hard": is_hard,
                "board": f"{rows}x{cols}",
                "phases": phase_geckos,
                "geckos": sum(phase_geckos),
                "holes": hole_n,
                "walls": wall_n,
                "gecko_occ_pct": round(gecko_occ * 100, 1),
                "empty_cells": empty_cells,
                "blocked_t0_pct": round(blocked_ratio * 100, 1),
                "init_exits": len(init_exits),
                "slide_unblocks": slide_unblocks,
                "sol_peak_tray": pk,
                "sol_unexp_sacrifices": sac,
                "sol_partial_drains": part,
                "random_win_rate": rwr,
                "greedy_won": bots["greedy_won"],
                "intro": intro_mechs,
                "mechs": applied_mechs,
            },
        }
        top.append((q_score, abs(rwr - tgt), cand))

    if not top:
        raise RuntimeError(f"Failed to generate valid level {lv} ({pic_id}, mechs={wanted_mechs})")

    # T-116: sàng 16 ván còn nhiễu -> đánh giá lại 50 ván cho TOP_K ứng viên điểm cao nhất, chọn cái sát đích nhất
    top.sort(key=lambda x: -x[0])
    best_final = None
    for q_score, dist16, cand in top[:TOP_K]:
        fb = run_bots(cand["level"], pic_data, random_runs=50, seed=lv * 7919 + 99, bot_max_states=BOT_STATES)
        q50 = q_score + (dist16 - abs(fb["random_win_rate"] - tgt)) * 150.0
        if best_final is None or q50 > best_final[0]:
            best_final = (q50, cand, fb)
    _, best_candidate, final_bots = best_final
    best_candidate["metrics"]["random_win_rate"] = final_bots["random_win_rate"]
    best_candidate["metrics"]["greedy_won"] = final_bots["greedy_won"]

    add_tutorials_if_needed(lv, best_candidate["level"], pic_data, best_candidate["order"])
    alts.sort(key=lambda x: -x[0])
    best_candidate["alts"] = []
    for _, alt_level, alt_order in alts[:ALT_COUNT]:
        add_tutorials_if_needed(lv, alt_level, pic_data, alt_order)
        best_candidate["alts"].append({"level": alt_level, "order": alt_order})
    return best_candidate


def generate_with_fallback(spec_row):
    """Thử lại khi không sinh được: đổi seed, rồi hạ độ phủ, rồi bớt số lần gắn cơ chế, cuối cùng bớt 1 gecko ở phase cuối
    (rồi bỏ 1 cơ chế không phải intro). Khôi phục DENSITY / MECH_COUNT sau mỗi lần."""
    tier = spec_row[3]
    # (seed offset, giảm độ phủ, giảm số lần gắn, bớt gecko phase cuối, bỏ 1 cơ chế)
    relax = [(0, 0.0, 0, 0, 0), (1000, 0.0, 0, 0, 0), (2000, 0.04, 0, 0, 0), (3000, 0.08, 1, 0, 0),
             (4000, 0.12, 1, 0, 0), (5000, 0.12, 1, 1, 0), (6000, 0.12, 1, 1, 1)]
    last_err = None
    for offset, d_drop, m_drop, g_drop, mech_drop in relax:
        row = list(spec_row)
        if g_drop:
            row[7] = list(row[7])
            if row[7][-1] > 1:
                row[7][-1] -= 1
            elif len(row[7]) > 1:
                row[7].pop()
        if mech_drop:
            drop = [m for m in row[15] if m not in row[14]]
            if drop:
                row[15] = [m for m in row[15] if m != drop[-1]]
        old_d, old_m = DENSITY[tier], MECH_COUNT[tier]
        DENSITY[tier] = old_d - d_drop
        MECH_COUNT[tier] = max(1, old_m - m_drop)
        os.environ["CAMPAIGN_SEED_OFFSET"] = str(offset + int(os.environ.get("CAMPAIGN_BASE_OFFSET", "0")))
        try:
            res = generate_single_level(tuple(row))
            res["metrics"]["relax"] = [offset, d_drop, m_drop, g_drop, mech_drop]
            return res
        except RuntimeError as e:
            last_err = e
        finally:
            DENSITY[tier], MECH_COUNT[tier] = old_d, old_m
    # Nấc cuối: bỏ rắn mồi (giữ đường thoát làm hỏng vài màn giới thiệu cơ chế, vd màn 13 khóa chìa).
    old_decoy = DECOY_FRAC[tier]
    if old_decoy > 0:
        DECOY_FRAC[tier] = 0.0
        os.environ["CAMPAIGN_SEED_OFFSET"] = str(int(os.environ.get("CAMPAIGN_BASE_OFFSET", "0")))
        try:
            res = generate_single_level(tuple(spec_row))
            res["metrics"]["relax"] = ["no_decoy"]
            return res
        except RuntimeError as e:
            last_err = e
        finally:
            DECOY_FRAC[tier] = old_decoy
    raise last_err


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    only_lvs = None
    seed_offset = 0
    for arg in sys.argv[1:]:
        if arg.startswith("--only="):
            only_lvs = {int(x) for x in arg.split("=", 1)[1].split(",") if x.strip()}
        elif arg.startswith("--offset="):
            seed_offset = int(arg.split("=", 1)[1])

    manifest_by_lv = {}
    if only_lvs and os.path.exists(MANIFEST_PATH):
        with open(MANIFEST_PATH, "r", encoding="utf-8") as f:
            for item in json.load(f):
                manifest_by_lv[item["metrics"]["lv"]] = item

    rows_to_run = [r for r in CAMPAIGN_BLUEPRINT if only_lvs is None or r[0] in only_lvs]
    print(f"{'Lv':>2} {'Pic':6} {'Role':12} {'Size':4} {'G':>2} {'Occ%':>5} {'Blk%':>5} {'Sld':>3} {'PkT':>3} {'Sac':>3} {'Prt':>3} {'RndW%':>6} {'Grd':>3} {'Intro / Mechs'}", flush=True)
    print("-" * 115, flush=True)
    workers = min(8, len(rows_to_run), os.cpu_count() or 4)
    with ProcessPoolExecutor(max_workers=max(1, workers)) as ex:
        results = list(ex.map(generate_with_fallback, rows_to_run))
    for res in results:
        lvl = res["level"]
        m = res["metrics"]
        out_path = os.path.join(OUT_DIR, f"{lvl['id']}.json")
        with open(out_path, "w", encoding="utf-8") as f:
            json.dump(lvl, f, indent=4, ensure_ascii=False)
        os.makedirs(CANDS_DIR, exist_ok=True)
        base = os.environ.get("CAMPAIGN_BASE_OFFSET", "0")
        with open(os.path.join(CANDS_DIR, f"{lvl['id']}_b{base}.json"), "w", encoding="utf-8") as f:
            json.dump(res["alts"], f, ensure_ascii=False)
        manifest_by_lv[m["lv"]] = {
            "id": lvl["id"],
            "pictureId": lvl["pictureId"],
            "solutionOrder": res["order"],
            "metrics": m,
        }
        intro_tag = f"NEW:{','.join(m['intro'])} " if m["intro"] else ""
        mech_tag = ",".join(m["mechs"]) if m["mechs"] else "core"
        print(
            f"{m['lv']:2d} {m['pictureId']:6} {m['role']:12} {m['board']:4} {m['geckos']:2d} "
            f"{m['gecko_occ_pct']:5.1f} {m['blocked_t0_pct']:5.1f} {m['slide_unblocks']:3d} "
            f"{m['sol_peak_tray']:3d} {m['sol_unexp_sacrifices']:3d} {m['sol_partial_drains']:3d} "
            f"{m['random_win_rate']*100:5.1f}% {'OK' if m['greedy_won'] else 'NO':>3}  {intro_tag}[{mech_tag}]",
            flush=True,
        )

    manifest = [manifest_by_lv[k] for k in sorted(manifest_by_lv.keys())]
    with open(MANIFEST_PATH, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2, ensure_ascii=False)
    print(f"\nUpdated {len(results)} level(s); manifest now has {len(manifest)}/30 levels -> {MANIFEST_PATH}", flush=True)


if __name__ == "__main__":
    main()
