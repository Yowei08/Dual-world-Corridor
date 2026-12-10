#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
Boss 三阶段护盾特效生成器  (Dual-world Corridor)
================================================

沿用 boss_attack_handdrawn.py 的手绘笔触库，产出：

一、2D 序列帧（八帧循环，512x512 @ PPU 25.6 = 直径 20 单位）
    Assets/Art/Boss/BossProtect_HandDrawn/2D/{Green,Yellow,Red}/<Color>_HD_00..07.png
    三色对应 Boss 三阶段血量：3=绿 / 2=黄 / 1=红。血量越低裂痕越多、越"残"。

二、3D 用贴图（球壳 / 格栅 / 柔光 / 光尘）
    Assets/Art/Boss/BossProtect_HandDrawn/3D/Textures/*.png

用法:
  python handdrawn_shield.py --help
  python handdrawn_shield.py                  # 生成全部
  python handdrawn_shield.py --only 2d        # 只出 2D 序列帧
  python handdrawn_shield.py --only tex       # 只出 3D 贴图
  python handdrawn_shield.py --sheet          # 额外输出审阅图
"""

import argparse
import math
import os
import sys
import time

import numpy as np
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import boss_attack_handdrawn as H  # noqa: E402


# ----------------------------------------------------------------------------
# 调色：三阶段
# ----------------------------------------------------------------------------

def hexc(s):
    return H.hex_rgb(s)


STAGES = {
    "Green": dict(
        title="血量3", body=hexc("#4ED86A"), dark=hexc("#1B7A34"),
        hot=hexc("#C9FFD6"), ink=hexc("#12401F"), cracks=1, crackw=0.85,
    ),
    "Yellow": dict(
        title="血量2", body=hexc("#F2C230"), dark=hexc("#A87812"),
        hot=hexc("#FFE9A8"), ink=hexc("#4A3305"), cracks=5, crackw=1.15,
    ),
    "Red": dict(
        title="血量1", body=hexc("#E8482B"), dark=hexc("#96230F"),
        hot=hexc("#FFB694"), ink=hexc("#561409"), cracks=9, crackw=1.35,
    ),
}
ORDER = ["Green", "Yellow", "Red"]

FRAMES_2D = 8


# ----------------------------------------------------------------------------
# 平铺辅助（两轴环绕）
# ----------------------------------------------------------------------------

def add_wrapped(acc, size, pts, widths, val=1.0):
    W, Hh = size
    pts = np.asarray(pts, np.float32)
    for dx in (-W, 0, W):
        for dy in (-Hh, 0, Hh):
            H.add_stroke(acc, size, pts + np.array([dx, dy], np.float32), widths, val)
    return acc


def stroke_wrapped_taper(acc, size, pts, w0, w1, mode="both"):
    n = len(pts)
    add_wrapped(acc, size, pts, H.path_taper(n, w0, w1, mode))
    return acc


# ----------------------------------------------------------------------------
# 一、2D 护盾序列帧
# ----------------------------------------------------------------------------

def build_shield_2d(color, frame, seed, w, h, S):
    P = STAGES[color]
    SW, SH = w * S, h * S
    ink = H.Ink(SW, SH); ink.ink = P["ink"]
    c = (SW * 0.5, SH * 0.5)
    phase = frame / float(FRAMES_2D)
    boil = seed + frame * 7331

    # 呼吸 / 旋转
    pulse = 1.0 + 0.022 * math.sin(phase * 2 * math.pi)
    r_out = w * S * 0.455 * pulse
    r_ring = w * S * 0.395 * pulse
    ring_w = w * S * 0.058
    rot = 360.0 * phase

    # 1. 外层水彩光晕
    halo = H.circle_mask((SW, SH), c, r_out, sigma=8 * S)
    nmod = H.noise2d(SH, SW, boil + 11, cells=5, octaves=3)
    halo = np.clip(halo * (0.80 + 0.35 * np.clip(nmod + 1.0, 0, 2)), 0, 1)
    ink.wash(halo, P["body"], alpha=0.36, blur=12 * S, seed=boil + 13, mottle=0.5, cells=6, bleed=1.5)

    # 2. 内层极淡填充（像个罩子）
    ink.wash(H.circle_mask((SW, SH), c, r_ring * 0.96, sigma=6 * S), P["body"],
             alpha=0.05, blur=9 * S, seed=boil + 17, mottle=0.55, bleed=1.3)

    # 3. 主环带
    band = H.ring_mask((SW, SH), c, r_ring, ring_w, soft=1.5 * S)
    band = np.clip(band * (0.80 + 0.40 * np.clip(
        H.noise2d(SH, SW, boil + 19, cells=8) + 1.0, 0, 2)), 0, 1)
    ink.wash(band, P["body"], alpha=0.88, blur=1.8 * S, seed=boil + 23, mottle=0.42, cells=9, bleed=0.8)
    bf = H.brush_field((SW, SH), band, 360, 40.0 + rot, 10 * S, 34 * S, 1.4 * S, 3.2 * S, boil + 29)
    ink.paint_mask(H.gauss_blur(bf, 0.8 * S), H.shade(P["dark"], 0.85), 0.32)

    # 4. 环带双墨线（带断笔）
    for rr, wd, al in ((r_ring - ring_w * 0.55, 3.8, 0.92),
                       (r_ring + ring_w * 0.55, 3.8, 0.92)):
        pts = H.path_arc(c, rr, rot * 0.25, rot * 0.25 + 360, 300)
        acc = np.zeros((SH, SW), np.float32)
        H.add_stroke(acc, (SW, SH), pts, H.path_taper(len(pts), wd * S, wd * S, "none"))
        ink.paint_mask(np.clip(acc, 0, 1), P["ink"], al)

    # 断笔：抠掉几段
    rng0 = np.random.default_rng(seed + 31)
    for i in range(5):
        a0 = rng0.random() * 360.0
        rr = r_ring + ring_w * 0.55 * (1 if i % 2 else -1)
        pts = H.path_arc(c, rr, a0, a0 + 5 + 7 * rng0.random(), 18)
        got = H.stroke_small((SW, SH), pts, [3.6 * S] * len(pts))
        if got:
            img, x0, y0 = got
            m = np.asarray(img, np.float32) / 255.0
            bh, bw = m.shape
            ink.a[y0:y0 + bh, x0:x0 + bw] *= (1.0 - m * 0.8)

    # 5. 六根辐条（随帧旋转）
    for i in range(6):
        a = rot + 60.0 * i
        p0 = (c[0] + math.cos(math.radians(a)) * r_ring * 0.30,
              c[1] + math.sin(math.radians(a)) * r_ring * 0.30)
        p1 = (c[0] + math.cos(math.radians(a)) * r_ring * 0.94,
              c[1] + math.sin(math.radians(a)) * r_ring * 0.94)
        pts = np.array([p0, p1], np.float32)
        pts = H.path_wobble(pts, boil + i * 37, 1.6 * S)
        acc = np.zeros((SH, SW), np.float32)
        H.add_stroke(acc, (SW, SH), pts, H.path_taper(len(pts), 3.0 * S, 1.4 * S, "end"))
        ink.paint_mask(np.clip(acc, 0, 1), P["ink"], 0.62)

    # 6. 内六边形（反向慢转）
    hexr = r_ring * 0.52
    hp = [(c[0] + math.cos(math.radians(-rot * 0.5 + 60 * i)) * hexr,
           c[1] + math.sin(math.radians(-rot * 0.5 + 60 * i)) * hexr) for i in range(6)]
    hp.append(hp[0])
    acc = np.zeros((SH, SW), np.float32)
    pts = np.array(hp, np.float32)
    H.add_stroke(acc, (SW, SH), pts, H.path_taper(len(pts), 2.8 * S, 2.8 * S, "none"))
    ink.paint_mask(np.clip(acc, 0, 1), P["ink"], 0.55)

    # 7. 芯部光斑
    ink.wash(H.circle_mask((SW, SH), c, r_ring * 0.26, sigma=5 * S), P["hot"],
             alpha=0.55, blur=7 * S, seed=boil + 41, mottle=0.35, bleed=1.2)

    # 8. 裂痕（阶段越残越多）
    rng = np.random.default_rng(seed + 43)
    crack_acc = np.zeros((SH, SW), np.float32)
    for i in range(P["cracks"]):
        a = rng.random() * 360.0 + rot * 0.3
        r0 = r_ring * (0.45 + 0.2 * rng.random())
        r1 = r_ring * (0.92 + 0.1 * rng.random())
        seg = []
        nseg = 4
        for k in range(nseg + 1):
            t = k / float(nseg)
            rr = r0 + (r1 - r0) * t
            aa = math.radians(a + rng.normal() * 7 * t)
            seg.append((c[0] + math.cos(aa) * rr, c[1] + math.sin(aa) * rr))
        seg = np.array(seg, np.float32)
        H.add_stroke(crack_acc, (SW, SH), seg,
                     H.path_taper(len(seg), 3.4 * S * P["crackw"], 0.6 * S, "end"))
    ink.paint_mask(np.clip(crack_acc, 0, 1), P["ink"], 0.72)

    # 9. 环带高光弧
    hi = np.zeros((SH, SW), np.float32)
    for a0, ln in ((205 + rot * 0.25, 62), (25 + rot * 0.25, 40)):
        H.add_stroke(hi, (SW, SH), H.path_arc(c, r_ring - ring_w * 0.15, a0, a0 + ln, 50),
                     H.path_taper(50, 4.0 * S, 1.2 * S, "both"))
    ink.paint_mask(H.gauss_blur(hi, 0.8 * S), P["hot"], 0.85)

    # 10. 光尘
    rng2 = np.random.default_rng(seed + 47)
    motes = np.zeros((SH, SW), np.float32)
    for i in range(70):
        a = rng2.random() * 360.0
        rr = r_ring * (1.02 + 0.22 * rng2.random())
        p = (c[0] + math.cos(math.radians(a)) * rr, c[1] + math.sin(math.radians(a)) * rr)
        H.add_stroke(motes, (SW, SH), np.array([p], np.float32),
                     [(1.0 + 2.4 * rng2.random()) * S * 2])
    ink.paint_mask(motes, P["hot"], 0.65)

    return ink.resolve(w, h, grain=0.9, grain_seed=seed + 53)


# ----------------------------------------------------------------------------
# 二、3D 球壳贴图
# ----------------------------------------------------------------------------

def tex_shield_hex(w, h, S, seed):
    """六边形格栅（两轴可平铺）：3D 球壳的主体图案。"""
    SW, SH = w * S, h * S
    ink = H.Ink(SW, SH); ink.ink = hexc("#26303F")
    rng = np.random.default_rng(seed + 61)
    r = SW / 8.0
    dx = 1.5 * r
    dy = math.sqrt(3.0) * r

    hex_acc = np.zeros((SH, SW), np.float32)
    fill_acc = np.zeros((SH, SW), np.float32)
    cols = int(SW / dx) + 3
    rows = int(SH / dy) + 3
    for i in range(cols):
        for j in range(rows):
            cx = i * dx
            cy = j * dy + (dy * 0.5 if i % 2 else 0.0)
            pts = [(cx + math.cos(math.radians(60 * k + 30)) * r * 0.86,
                    cy + math.sin(math.radians(60 * k + 30)) * r * 0.86) for k in range(6)]
            ring = np.array(pts + [pts[0]], np.float32)
            stroke_wrapped_taper(hex_acc, (SW, SH), ring, 2.6 * S, 2.6 * S, "none")
            # 部分格子填充
            if rng.random() > 0.62:
                H.add_poly(fill_acc, (SW, SH), np.array(pts, np.float32))
                # 平铺：四个方向的副本
                for ox in (-SW, SW):
                    H.add_poly(fill_acc, (SW, SH), np.array(pts, np.float32) + np.array([ox, 0], np.float32))
                for oy in (-SH, SH):
                    H.add_poly(fill_acc, (SW, SH), np.array(pts, np.float32) + np.array([0, oy], np.float32))

    ink.wash(np.clip(fill_acc, 0, 1), hexc("#E6F2FF"), alpha=0.40, blur=1.6 * S,
             seed=seed + 63, mottle=0.45, bleed=0.9)
    ink.paint_mask(np.clip(hex_acc, 0, 1), hexc("#2A3442"), 0.80)

    # 内部笔触
    bf = H.brush_field((SW, SH), np.clip(fill_acc, 0, 1), 200, -35.0,
                       8 * S, 24 * S, 1.2 * S, 2.6 * S, seed + 67)
    ink.paint_mask(H.gauss_blur(bf, 0.6 * S), hexc("#FFFFFF"), 0.34)
    return ink.resolve(w, h, grain=0.7, grain_seed=seed + 71)


def tex_shield_lattice(w, h, S, seed):
    """斜向格栅（两轴可平铺）：叠在六边形上的细网。"""
    SW, SH = w * S, h * S
    ink = H.Ink(SW, SH); ink.ink = hexc("#2A3442")
    acc = np.zeros((SH, SW), np.float32)
    step = SW / 8.0
    diag = math.hypot(SW, SH)
    for k in range(-16, 17):
        for ang in (45.0, -45.0):
            a = math.radians(ang)
            ca, sa = math.cos(a), math.sin(a)
            ox = k * step
            p0 = (SW * 0.5 + ox - ca * diag, SH * 0.5 - sa * diag)
            p1 = (SW * 0.5 + ox + ca * diag, SH * 0.5 + sa * diag)
            stroke_wrapped_taper(acc, (SW, SH), np.array([p0, p1], np.float32), 1.6 * S, 1.6 * S, "none")
    ink.paint_mask(np.clip(acc, 0, 1), hexc("#33404F"), 0.62)
    return ink.resolve(w, h, grain=0.6, grain_seed=seed + 73)


def tex_shield_soft(w, h, S, seed):
    """柔光斑：球壳内侧的雾状填充。"""
    SW, SH = w * S, h * S
    ink = H.Ink(SW, SH)
    n = H.noise2d(SH, SW, seed + 79, cells=5, octaves=3)
    base = np.clip(0.5 + 0.5 * n, 0, 1) * 0.9 + 0.1
    base = H.gauss_blur(base, 4 * S)
    ink.wash(base, hexc("#F0F8FF"), alpha=0.75, blur=6 * S, seed=seed + 83, mottle=0.4, bleed=1.2)
    return ink.resolve(w, h, grain=0.6, grain_seed=seed + 85)


def tex_shield_mote(w, h, S, seed):
    """光尘：环绕球壳的粒子精灵。"""
    SW, SH = w * S, h * S
    ink = H.Ink(SW, SH)
    c = (SW * 0.5, SH * 0.5)
    m = np.clip(1.0 - np.hypot(np.arange(SW)[None, :] - c[0],
                               np.arange(SH)[:, None] - c[1]) / (SW * 0.5), 0, 1) ** 2.2
    ink.wash(m, hexc("#FFFFFF"), alpha=0.95, blur=1.4 * S, seed=seed + 89, mottle=0.2, bleed=0.7)
    return ink.resolve(w, h, grain=0.5, grain_seed=seed + 91)


# ----------------------------------------------------------------------------
# 导出
# ----------------------------------------------------------------------------

TEXTURES = [
    ("T_HD_ShieldHex", 256, 256, 3, tex_shield_hex),
    ("T_HD_ShieldLattice", 256, 256, 3, tex_shield_lattice),
    ("T_HD_ShieldSoft", 128, 128, 3, tex_shield_soft),
    ("T_HD_ShieldMote", 32, 32, 4, tex_shield_mote),
]


def sheet_2d(out_dir, dst_dir):
    rows = []
    for color in ORDER:
        tiles = []
        for f in range(FRAMES_2D):
            p = os.path.join(out_dir, "2D", color, "%s_HD_%02d.png" % (color, f))
            if os.path.exists(p):
                tiles.append(Image.open(p).convert("RGBA").resize((128, 128), Image.LANCZOS))
        if tiles:
            rows.append(tiles)
    if not rows:
        return []
    pad = 8
    W = pad + sum(t.width + pad for t in rows[0])
    Hh = pad + sum(tiles[0].height + pad for tiles in rows)
    made = []
    for name, bg in (("paper", (243, 238, 228, 255)), ("dark", (18, 18, 22, 255))):
        img = Image.new("RGBA", (max(W, 40), max(Hh, 40)), bg)
        y = pad
        for tiles in rows:
            x = pad
            for t in tiles:
                img.alpha_composite(t, (x, y))
                x += t.width + pad
            y += tiles[0].height + pad
        fp = os.path.join(dst_dir, "_shield_2d_%s.png" % name)
        img.save(fp, "PNG", optimize=True)
        made.append(fp)
    return made


def sheet_tex(src_dir, dst_dir):
    items = [t[0] for t in TEXTURES if os.path.exists(os.path.join(src_dir, t[0] + ".png"))]
    if not items:
        return []
    pad, cell, cols = 10, 180, 4
    rows = (len(items) + cols - 1) // cols
    W = cols * cell + pad * (cols + 1)
    Hh = rows * cell + pad * (rows + 1)
    made = []
    for name, bg in (("paper", (243, 238, 228, 255)), ("dark", (18, 18, 22, 255))):
        img = Image.new("RGBA", (W, Hh), bg)
        for i, it in enumerate(items):
            r, c = divmod(i, cols)
            t = Image.open(os.path.join(src_dir, it + ".png")).convert("RGBA")
            k = min((cell - 8) / t.width, (cell - 8) / t.height, 4.0)
            t = t.resize((max(1, int(t.width * k)), max(1, int(t.height * k))), Image.LANCZOS)
            img.alpha_composite(t, (pad + c * cell + (cell - t.width) // 2,
                                    pad + r * cell + (cell - t.height) // 2))
        fp = os.path.join(dst_dir, "_shield_tex_%s.png" % name)
        img.save(fp, "PNG", optimize=True)
        made.append(fp)
    return made


def main(argv=None):
    ap = argparse.ArgumentParser(description="Boss 三阶段护盾手绘特效生成器")
    ap.add_argument("--out", default="Assets/Art/Boss/BossProtect_HandDrawn")
    ap.add_argument("--project", default=None)
    ap.add_argument("--only", nargs="*", default=None, choices=["2d", "tex"])
    ap.add_argument("--seed", type=int, default=20260214)
    ap.add_argument("--sheet", action="store_true")
    ap.add_argument("--quiet", action="store_true")
    args = ap.parse_args(argv)

    root = args.project or os.path.abspath(os.path.join(HERE, "..", ".."))
    out = args.out if os.path.isabs(args.out) else os.path.join(root, args.out)
    out = os.path.abspath(out)
    tex_out = os.path.join(out, "3D", "Textures")
    pdir = os.path.join(HERE, "previews")
    os.makedirs(pdir, exist_ok=True)

    want2d = args.only is None or "2d" in args.only
    wanttex = args.only is None or "tex" in args.only

    t0 = time.time()
    n = 0
    if want2d:
        for color in ORDER:
            d = os.path.join(out, "2D", color)
            os.makedirs(d, exist_ok=True)
            for f in range(FRAMES_2D):
                img = build_shield_2d(color, f, args.seed + ORDER.index(color) * 50021,
                                      512, 512, 2)
                p = os.path.join(d, "%s_HD_%02d.png" % (color, f))
                img.save(p, "PNG", optimize=True)
                n += 1
            if not args.quiet:
                print("  %-7s 8 帧完成  (%.1fs)" % (color, time.time() - t0))

    if wanttex:
        os.makedirs(tex_out, exist_ok=True)
        for i, (name, w, h, S, fn) in enumerate(TEXTURES):
            img = fn(w, h, S, args.seed + 7 + i * 1009)
            p = os.path.join(tex_out, name + ".png")
            img.save(p, "PNG", optimize=True)
            n += 1
            if not args.quiet:
                print("  %-20s %4dx%-4d %6.1f KB" % (name, w, h, os.path.getsize(p) / 1024))

    print("生成 %d 张，用时 %.1fs" % (n, time.time() - t0))
    if args.sheet:
        for fp in sheet_2d(out, pdir) + sheet_tex(tex_out, pdir):
            print("审阅图: %s" % fp)
    return 0


if __name__ == "__main__":
    sys.exit(main())
