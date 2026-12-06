#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
Boss Attack 3D 手绘特效贴图生成器  (Dual-world Corridor)
=========================================================

沿用 boss_attack_handdrawn.py 的手绘笔触库（抖墨线 / 短笔触场 / 水彩晕染 / 纸纹），
产出 3D 特效用的贴图：光束长条（可无缝横向平铺）、爆点/炮口/光环卡片、粒子精灵。

输出：Assets/Art/Boss/BossAttack/3D_HandDrawn/Textures/
审阅：Tools/VfxGen/previews/3d_textures_*.png

用法:
  python handdrawn_3d_tex.py --help
  python handdrawn_3d_tex.py              # 生成全部
  python handdrawn_3d_tex.py --only beam  # 只生成光束类
  python handdrawn_3d_tex.py --sheet      # 额外输出审阅图
"""

import argparse
import math
import os
import sys
import time

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import boss_attack_handdrawn as H  # noqa: E402


# ----------------------------------------------------------------------------
# 平铺辅助：把笔画在 x 方向画出环绕副本，保证 512 宽的光束贴图左右无缝
# ----------------------------------------------------------------------------

def add_stroke_wrapped(acc, size, pts, widths, val=1.0):
    W = size[0]
    pts = np.asarray(pts, np.float32)
    for dx in (0.0, -W, W):
        H.add_stroke(acc, size, pts + np.array([dx, 0.0], np.float32), widths, val)
    return acc


def add_poly_wrapped(acc, size, pts, val=1.0):
    W = size[0]
    pts = np.asarray(pts, np.float32)
    for dx in (0.0, -W, W):
        H.add_poly(acc, size, pts + np.array([dx, 0.0], np.float32), val)
    return acc


def brush_field_wrapped(size, region, count, angle_deg, lmin, lmax, wmin, wmax, seed,
                        angle_jitter=10.0):
    """brush_field 的平铺版：采样在整幅上，笔画画三份。"""
    W, Hh = size
    ys, xs = np.nonzero(region > 0.5)
    acc = np.zeros((Hh, W), np.float32)
    if len(xs) == 0:
        return acc
    rng = np.random.default_rng(seed)
    idx = rng.integers(0, len(xs), size=int(count))
    a0 = math.radians(angle_deg)
    for k in idx:
        x = float(xs[k]); y = float(ys[k])
        a = a0 + math.radians(rng.normal() * angle_jitter)
        L = rng.uniform(lmin, lmax) * 0.5
        ca, sa = math.cos(a), math.sin(a)
        pts = np.array([[x - ca * L, y - sa * L], [x, y], [x + ca * L, y + sa * L]], np.float32)
        w = rng.uniform(wmin, wmax)
        add_stroke_wrapped(acc, size, pts, [w * 0.35, w, w * 0.35])
    return acc


# ----------------------------------------------------------------------------
# 调色
# ----------------------------------------------------------------------------

C = dict(
    ink=H.hex_rgb("#5E1409"),
    red=H.hex_rgb("#E8391B"),
    orange=H.hex_rgb("#F4692A"),
    hot=H.hex_rgb("#FFB347"),
    cream=H.hex_rgb("#FFF3DC"),
    white=(1.0, 1.0, 1.0),
    ink_blue=H.hex_rgb("#0A2352"),
    blue=H.hex_rgb("#2B7BD6"),
    cyan=H.hex_rgb("#37B4F0"),
    ice=H.hex_rgb("#9BEBFF"),
    ice_white=H.hex_rgb("#EAFBFF"),
    ink_gold=H.hex_rgb("#553200"),
    gold=H.hex_rgb("#F2A61E"),
    amber=H.hex_rgb("#FFC93F"),
    pale_gold=H.hex_rgb("#FFE79A"),
    ink_dark=H.hex_rgb("#1A1210"),
)


def radial_falloff(h, w, c, r, power=2.2, soft=0.0):
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    d = np.hypot(xx - c[0], yy - c[1]) / max(r, 1e-3)
    d = np.clip(d, 0, 1.6)
    a = np.clip(1.0 - d, 0, 1) ** power
    if soft > 0:
        a = H.gauss_blur(a, soft)
    return a


# ----------------------------------------------------------------------------
# 1) 光束长条（横向可平铺）
# ----------------------------------------------------------------------------

def tex_beam_core(w, h, S, seed):
    """粗激光主体：白热芯 + 橙红外壳，横向无缝。"""
    SW, SH = w * S, h * S
    ink = H.Ink(SW, SH)
    cy = SH * 0.5
    n = 400
    xs = np.linspace(0, SW, n, dtype=np.float32)

    # 上下轮廓（用整数周期的正弦保证左右相位一致）
    t = np.linspace(0, 2 * math.pi, n, dtype=np.float32)
    edge = (0.5 * np.sin(t * 3 + 0.7) + 0.32 * np.sin(t * 7 + 2.1) + 0.18 * np.sin(t * 13 + 0.3))
    body_hh = SH * 0.34 * (0.9 + 0.16 * edge)
    core_hh = SH * 0.17 * (0.86 + 0.20 * edge)

    centre = np.stack([xs, np.full(n, cy, np.float32)], axis=1)

    # 外壳
    m_body = H.band_mask((SW, SH), centre, body_hh)
    ink.wash(m_body, C["orange"], alpha=0.95, blur=1.6 * S, seed=seed + 11, mottle=0.4, cells=9, bleed=0.7)
    bf = brush_field_wrapped((SW, SH), m_body, 260, 3.0, 26 * S, 90 * S, 1.6 * S, 4.0 * S, seed + 13)
    ink.paint_mask(H.gauss_blur(bf, 0.8 * S), H.shade(C["red"], 0.78), 0.32)

    # 白热芯
    m_core = H.band_mask((SW, SH), centre, core_hh)
    ink.wash(m_core, C["cream"], alpha=0.97, blur=1.2 * S, seed=seed + 17, mottle=0.16, cells=13, bleed=0.6)
    hf = brush_field_wrapped((SW, SH), np.clip(m_core - 0.5, 0, 1) * 2.0, 200, 2.0,
                             14 * S, 54 * S, 1.2 * S, 2.8 * S, seed + 19)
    ink.paint_mask(H.gauss_blur(hf, 0.6 * S), C["white"], 0.85)

    # 芯线
    thin = np.zeros((SH, SW), np.float32)
    add_stroke_wrapped(thin, (SW, SH), centre, [max(2.0 * S, core_hh.mean() * 0.24)] * n)
    ink.paint_mask(H.gauss_blur(thin, 0.5 * S), C["white"], 0.9)

    # 上下墨线
    for side in (-1.0, 1.0):
        e = np.stack([xs, cy + side * body_hh * 0.95], axis=1)
        acc = np.zeros((SH, SW), np.float32)
        add_stroke_wrapped(acc, (SW, SH), e, H.path_taper(n, 4.4 * S, 4.4 * S, "none"))
        ink.paint_mask(H.gauss_blur(acc, 0.5 * S), C["ink"], 0.62)

    return ink.resolve(w, h, grain=0.9, grain_seed=seed + 3)


def tex_beam_edge(w, h, S, seed):
    """光束边缘墨线层：墨线压在贴图上下边缘，映射到四边形时正好勾住光束轮廓。"""
    SW, SH = w * S, h * S
    ink = H.Ink(SW, SH)
    cy = SH * 0.5
    n = 420
    xs = np.linspace(0, SW, n, dtype=np.float32)
    t = np.linspace(0, 2 * math.pi, n, dtype=np.float32)
    wob = 0.5 * np.sin(t * 5 + 1.3) + 0.30 * np.sin(t * 9 + 0.4) + 0.2 * np.sin(t * 17 + 2.6)

    for side in (-1.0, 1.0):
        y = cy + side * (SH * 0.44 + SH * 0.035 * wob)
        acc = np.zeros((SH, SW), np.float32)
        add_stroke_wrapped(acc, (SW, SH), np.stack([xs, y], axis=1),
                           H.path_taper(n, 4.6 * S, 4.6 * S, "none"))
        ink.paint_mask(np.clip(acc, 0, 1), C["ink"], 0.92)

    # 外侧窄带里的短排线（手绘阴影，映射到光束上下边缘）
    edge_band = np.zeros((SH, SW), np.float32)
    for side in (-1.0, 1.0):
        lo = cy + side * SH * 0.30
        hi = cy + side * SH * 0.46
        y0, y1 = int(min(lo, hi)), int(max(lo, hi))
        edge_band[y0:y1, :] = 1.0
    hf = brush_field_wrapped((SW, SH), edge_band, 420, 74.0, 6 * S, 20 * S, 1.4 * S, 3.0 * S, seed + 23)
    ink.paint_mask(np.clip(hf - 0.3, 0, 1) * 1.6, C["ink"], 0.26)

    return ink.resolve(w, h, grain=0.8, grain_seed=seed + 5)


def tex_beam_tear(w, h, S, seed):
    """撕裂亮线：细长高光，给光束加"速度感"，横向无缝。"""
    SW, SH = w * S, h * S
    ink = H.Ink(SW, SH)
    cy = SH * 0.5
    rng = np.random.default_rng(seed + 31)
    acc = np.zeros((SH, SW), np.float32)
    for i in range(46):
        y = cy + (rng.random() - 0.5) * SH * 0.62
        x0 = rng.random() * SW
        L = (30 + 150 * rng.random()) * S * 0.5
        pts = np.array([[x0 - L, y], [x0, y + (rng.random() - 0.5) * 4 * S], [x0 + L, y]], np.float32)
        add_stroke_wrapped(acc, (SW, SH), pts,
                           H.path_taper(3, (1.6 + 2.6 * rng.random()) * S, 0.5 * S, "both"))
    ink.paint_mask(H.gauss_blur(acc, 0.6 * S), C["cream"], 0.95)
    return ink.resolve(w, h, grain=0.6, grain_seed=seed + 7)


# ----------------------------------------------------------------------------
# 2) 圆形卡片
# ----------------------------------------------------------------------------

def tex_halo(w, h, S, seed, col=None):
    """柔光晕：加法混合用的圆盘。col 可换色系（暖/冷）。"""
    c0 = (col or {}).get("body", C["cream"])
    SW, SH = w * S, h * S
    ink = H.Ink(SW, SH)
    c = (SW * 0.5, SH * 0.5)
    base = radial_falloff(SH, SW, c, SW * 0.5, power=2.6)
    n = H.noise2d(SH, SW, seed + 41, cells=6)
    base = np.clip(base * (0.85 + 0.28 * np.clip(n + 1.0, 0, 2)), 0, 1)
    ink.wash(base, c0, alpha=0.95, blur=3.0 * S, seed=seed + 43, mottle=0.3, bleed=1.2)
    return ink.resolve(w, h, grain=0.5, grain_seed=seed + 9)


def tex_beam_glow(w, h, S, seed, col=None):
    """光束柔光层：横向可平铺的柔光带。

    关键：纵向必须用高斯剖面，让不透明度在贴图上下边缘衰减到 0，
    否则四边形会把光带切成硬边色块。
    """
    c0 = (col or {}).get("body", C["hot"])
    SW, SH = w * S, h * S
    ink = H.Ink(SW, SH)
    yy = np.arange(SH, dtype=np.float32)[:, None]
    sigma = SH * 0.135
    prof = np.exp(-0.5 * ((yy - SH * 0.5) / sigma) ** 2)
    # 强制在贴图上下边缘把不透明度压到 0：高斯尾部即使只有 0.5%，
    # 在纯黑背景上也会显出一条矩形轮廓（加法混合下尤其明显）。
    v = yy / max(SH - 1, 1)
    fade = np.clip(v / 0.10, 0, 1) * np.clip((1.0 - v) / 0.10, 0, 1)
    prof = prof * (fade * fade * (3.0 - 2.0 * fade))
    # 横向低频起伏（整数周期 -> 左右无缝）
    t = np.linspace(0, 2 * math.pi, SW, dtype=np.float32)[None, :]
    flick = 1.0 + 0.18 * np.sin(t * 3 + 0.6) + 0.10 * np.sin(t * 7 + 1.9)
    m = np.clip(prof * flick, 0, 1.2)
    ink.wash(m, c0, alpha=0.9, blur=2.0 * S, seed=seed + 201, mottle=0.35, bleed=1.6)
    return ink.resolve(w, h, grain=0.4, grain_seed=seed + 31)


def tex_impact(w, h, S, seed, col=None):
    """爆点：放射尖刺 + 白热核心 + 墨点碎屑。col 可换色系。"""
    P = col or {}
    c_wash = P.get("wash", C["orange"])
    c_hot = P.get("hot", C["hot"])
    c_ink = P.get("ink", C["ink"])
    SW, SH = w * S, h * S
    ink = H.Ink(SW, SH); ink.ink = c_ink
    c = (SW * 0.5, SH * 0.5)
    rng = np.random.default_rng(seed + 51)

    ink.wash(radial_falloff(SH, SW, c, SW * 0.46, power=2.4), c_wash,
             alpha=0.55, blur=6 * S, seed=seed + 53, mottle=0.5, bleed=1.3)

    spikes = np.zeros((SH, SW), np.float32)
    for i in range(26):
        a = 360.0 * i / 26 + rng.normal() * 4
        r0 = SW * (0.04 + 0.05 * rng.random())
        r1 = SW * (0.24 + 0.24 * rng.random())
        p0 = (c[0] + math.cos(math.radians(a)) * r0, c[1] + math.sin(math.radians(a)) * r0)
        p1 = (c[0] + math.cos(math.radians(a)) * r1, c[1] + math.sin(math.radians(a)) * r1)
        H.add_stroke(spikes, (SW, SH), np.array([p0, p1], np.float32),
                     H.path_taper(2, (7 + 8 * rng.random()) * S, 0.4 * S, "end"))
    ink.paint_mask(H.gauss_blur(spikes, 1.0 * S), c_hot, 0.85)

    ink.wash(radial_falloff(SH, SW, c, SW * 0.17, power=1.6, soft=1.5 * S), C["white"],
             alpha=0.98, blur=2.0 * S, seed=seed + 57, mottle=0.12, bleed=0.6)

    ring = np.zeros((SH, SW), np.float32)
    H.add_stroke(ring, (SW, SH), H.path_arc(c, SW * 0.24, 0, 360, 200),
                 H.path_taper(200, 3.2 * S, 3.2 * S, "none"))
    ink.paint_mask(H.gauss_blur(ring, 0.6 * S), c_ink, 0.65)

    dots = np.zeros((SH, SW), np.float32)
    for i in range(70):
        a = rng.random() * 360.0
        rr = SW * (0.08 + 0.40 * rng.random())
        p = (c[0] + math.cos(math.radians(a)) * rr, c[1] + math.sin(math.radians(a)) * rr)
        H.add_stroke(dots, (SW, SH), np.array([p], np.float32), [(1.2 + 3.0 * rng.random()) * S * 2])
    ink.paint_mask(dots, c_ink, 0.5)
    return ink.resolve(w, h, grain=0.9, grain_seed=seed + 11)


def tex_muzzle(w, h, S, seed):
    """炮口：八芒星 + 双环，朝 -X 发射时贴在枪口。"""
    SW, SH = w * S, h * S
    ink = H.Ink(SW, SH); ink.ink = C["ink"]
    c = (SW * 0.5, SH * 0.5)
    rng = np.random.default_rng(seed + 61)

    ink.wash(radial_falloff(SH, SW, c, SW * 0.42, power=2.8), C["hot"],
             alpha=0.6, blur=5 * S, seed=seed + 63, mottle=0.45, bleed=1.3)

    star = np.zeros((SH, SW), np.float32)
    for i in range(8):
        a = 45.0 * i + 6.0
        L = SW * (0.34 if i % 2 == 0 else 0.22)
        p1 = (c[0] + math.cos(math.radians(a)) * L, c[1] + math.sin(math.radians(a)) * L)
        H.add_stroke(star, (SW, SH), np.array([c, p1], np.float32),
                     H.path_taper(2, 10 * S * (0.8 + 0.4 * rng.random()), 0.4 * S, "end"))
    ink.paint_mask(H.gauss_blur(star, 1.2 * S), C["cream"], 0.9)

    for (rr, wd, al) in ((0.30, 3.4, 0.75), (0.40, 2.4, 0.55)):
        ring = np.zeros((SH, SW), np.float32)
        H.add_stroke(ring, (SW, SH), H.path_arc(c, SW * rr, 0, 360, 180),
                     H.path_taper(180, wd * S, wd * S, "none"))
        ink.paint_mask(H.gauss_blur(ring, 0.7 * S), C["ink"], al)

    ink.wash(radial_falloff(SH, SW, c, SW * 0.13, power=1.4, soft=1.2 * S), C["white"],
             alpha=0.95, blur=1.6 * S, seed=seed + 67, mottle=0.1, bleed=0.6)
    return ink.resolve(w, h, grain=0.9, grain_seed=seed + 13)


def tex_ring(w, h, S, seed, col=None):
    """冲击波环：手绘圆环 + 排线 + 火花。col 可换色系。"""
    P = col or {}
    c_wash = P.get("wash", C["orange"])
    c_dark = P.get("dark", H.shade(C["red"], 0.8))
    c_ink = P.get("ink", C["ink"])
    c_hot = P.get("hot", C["hot"])
    SW, SH = w * S, h * S
    ink = H.Ink(SW, SH); ink.ink = c_ink
    c = (SW * 0.5, SH * 0.5)
    r = SW * 0.40
    bw = SW * 0.10

    ink.wash(H.ring_mask((SW, SH), c, r, bw, soft=1.4 * S), c_wash,
             alpha=0.85, blur=2.0 * S, seed=seed + 71, mottle=0.42, bleed=0.8)
    bf = H.brush_field((SW, SH), H.ring_mask((SW, SH), c, r, bw, soft=1.4 * S),
                       300, 60.0, 10 * S, 30 * S, 1.4 * S, 3.0 * S, seed + 73)
    ink.paint_mask(H.gauss_blur(bf, 0.8 * S), c_dark, 0.3)

    for rr, wd, al in ((r - bw * 0.55, 3.6, 0.9), (r + bw * 0.55, 3.6, 0.9),
                       (r + bw * 1.35, 2.0, 0.5)):
        acc = np.zeros((SH, SW), np.float32)
        H.add_stroke(acc, (SW, SH), H.path_arc(c, rr, 0, 360, 260),
                     H.path_taper(260, wd * S, wd * S, "none"))
        ink.paint_mask(np.clip(acc, 0, 1), c_ink, al)

    rng = np.random.default_rng(seed + 79)
    ticks = np.zeros((SH, SW), np.float32)
    for i in range(40):
        a = 9.0 * i + rng.normal() * 3
        rr0 = r + bw * (0.6 if i % 3 else -0.6)
        rr1 = rr0 + (8 + 10 * rng.random()) * S
        p0 = (c[0] + math.cos(math.radians(a)) * rr0, c[1] + math.sin(math.radians(a)) * rr0)
        p1 = (c[0] + math.cos(math.radians(a)) * rr1, c[1] + math.sin(math.radians(a)) * rr1)
        H.add_stroke(ticks, (SW, SH), np.array([p0, p1], np.float32), [2.0 * S, 1.0 * S])
    ink.paint_mask(ticks, c_hot, 0.6)
    return ink.resolve(w, h, grain=0.9, grain_seed=seed + 15)


# 冷色系（攻击2 的蓝色矩阵）
COOL = dict(wash=C["blue"], dark=H.shade(C["blue"], 0.75), ink=C["ink_blue"],
            hot=C["ice"], body=C["ice"])
# 金色系（攻击3）
GOLDSET = dict(wash=C["gold"], dark=H.shade(C["gold"], 0.75), ink=C["ink_gold"],
               hot=C["pale_gold"], body=C["amber"])


def tex_ring_cool(w, h, S, seed):
    return tex_ring(w, h, S, seed, col=COOL)


def tex_impact_cool(w, h, S, seed):
    return tex_impact(w, h, S, seed, col=COOL)


def tex_halo_cool(w, h, S, seed):
    return tex_halo(w, h, S, seed, col=COOL)


def tex_halo_gold(w, h, S, seed):
    return tex_halo(w, h, S, seed, col=GOLDSET)


def tex_beam_glow_gold(w, h, S, seed):
    return tex_beam_glow(w, h, S, seed, col=GOLDSET)


def tex_cross(w, h, S, seed):
    """激光横截面：金色同心环带 + 熔核（3D 里贴在光束正面）。"""
    SW, SH = w * S, h * S
    ink = H.Ink(SW, SH); ink.ink = C["ink_gold"]
    c = (SW * 0.5, SH * 0.5)

    ink.wash(radial_falloff(SH, SW, c, SW * 0.48, power=2.2), C["gold"],
             alpha=0.5, blur=8 * S, seed=seed + 81, mottle=0.5, bleed=1.3)

    band = H.ring_mask((SW, SH), c, SW * 0.32, SW * 0.11, soft=1.5 * S)
    ink.wash(band, C["amber"], alpha=0.95, blur=1.6 * S, seed=seed + 83, mottle=0.4, cells=9, bleed=0.8)
    bf = H.brush_field((SW, SH), band, 320, 52.0, 10 * S, 32 * S, 1.4 * S, 3.0 * S, seed + 85)
    ink.paint_mask(H.gauss_blur(bf, 0.8 * S), H.shade(C["gold"], 0.8), 0.3)

    for rr, wd, al in ((SW * 0.27, 3.4, 0.88), (SW * 0.375, 3.4, 0.88), (SW * 0.18, 2.4, 0.7)):
        acc = np.zeros((SH, SW), np.float32)
        H.add_stroke(acc, (SW, SH), H.path_arc(c, rr, 0, 360, 240),
                     H.path_taper(240, wd * S, wd * S, "none"))
        ink.paint_mask(np.clip(acc, 0, 1), C["ink_gold"], al)

    # 熔核
    ink.wash(radial_falloff(SH, SW, c, SW * 0.11, power=1.5, soft=1.4 * S),
             H.mix(C["pale_gold"], C["cream"], 0.5), alpha=0.95, blur=2.0 * S,
             seed=seed + 87, mottle=0.25, bleed=0.7)

    # 刻度
    rng = np.random.default_rng(seed + 89)
    ticks = np.zeros((SH, SW), np.float32)
    for i in range(36):
        a = 10.0 * i
        rr0 = SW * 0.395
        rr1 = rr0 + (7 if i % 3 else 13) * S
        p0 = (c[0] + math.cos(math.radians(a)) * rr0, c[1] + math.sin(math.radians(a)) * rr0)
        p1 = (c[0] + math.cos(math.radians(a)) * rr1, c[1] + math.sin(math.radians(a)) * rr1)
        H.add_stroke(ticks, (SW, SH), np.array([p0, p1], np.float32), [2.2 * S, 1.0 * S])
    ink.paint_mask(ticks, C["ink_gold"], 0.7)
    return ink.resolve(w, h, grain=0.9, grain_seed=seed + 17)


def tex_matrix_panel(w, h, S, seed):
    """方形矩阵面板：给 3D 立方壳的六个面。"""
    SW, SH = w * S, h * S
    ink = H.Ink(SW, SH); ink.ink = C["ink_blue"]
    rng = np.random.default_rng(seed + 91)
    cells = 7
    inset = SW * 0.06
    span = SW - inset * 2
    cs = span / cells

    # 面板底色
    ink.wash(H.rect_mask((SW, SH), (SW * 0.5, SH * 0.5), SW * 0.5 - inset * 0.4, soft=1.5 * S),
             C["blue"], alpha=0.30, blur=3 * S, seed=seed + 93, mottle=0.45, bleed=1.0)

    # 点亮格子
    lit = np.zeros((SH, SW), np.float32)
    for i in range(cells):
        for j in range(cells):
            if rng.random() < 0.42:
                continue
            x0 = inset + i * cs
            y0 = inset + j * cs
            pad = cs * 0.10
            H.add_poly(lit, (SW, SH), np.array([
                (x0 + pad, y0 + pad), (x0 + cs - pad, y0 + pad),
                (x0 + cs - pad, y0 + cs - pad), (x0 + pad, y0 + cs - pad)], np.float32))
    ink.wash(lit, H.mix(C["cyan"], C["ice"], 0.4), alpha=0.55, blur=1.4 * S,
             seed=seed + 95, mottle=0.4, bleed=0.85)
    bf = H.brush_field((SW, SH), lit, 260, -32.0, 8 * S, 26 * S, 1.2 * S, 2.6 * S, seed + 97)
    ink.paint_mask(H.gauss_blur(bf, 0.6 * S), C["ice_white"], 0.35)

    # 网格墨线
    for i in range(cells + 1):
        x = inset + i * cs
        y = inset + i * cs
        for pts in (np.array([[x, inset], [x, inset + span]], np.float32),
                    np.array([[inset, y], [inset + span, y]], np.float32)):
            acc = np.zeros((SH, SW), np.float32)
            H.add_stroke(acc, (SW, SH), H.path_wobble(pts, seed + i * 7, 1.2 * S),
                         [2.4 * S, 2.4 * S])
            ink.paint_mask(np.clip(acc, 0, 1), C["ink_blue"], 0.55)

    # 面板外框 + 角括号
    frame = np.zeros((SH, SW), np.float32)
    H.add_stroke(frame, (SW, SH), np.array([
        (inset, inset), (SW - inset, inset), (SW - inset, SH - inset),
        (inset, SH - inset), (inset, inset)], np.float32), [4.0 * S] * 5)
    ink.paint_mask(np.clip(frame, 0, 1), C["ink_blue"], 0.85)

    br = SW * 0.16
    for (sx, sy) in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        cx = SW * 0.5 + sx * (SW * 0.5 - inset * 0.5)
        cy = SH * 0.5 + sy * (SH * 0.5 - inset * 0.5)
        acc = np.zeros((SH, SW), np.float32)
        H.add_stroke(acc, (SW, SH), np.array([
            (cx - sx * br, cy), (cx, cy), (cx, cy - sy * br)], np.float32),
            [6.0 * S, 6.0 * S, 6.0 * S])
        ink.paint_mask(np.clip(acc, 0, 1), C["ice"], 0.9)
    return ink.resolve(w, h, grain=0.9, grain_seed=seed + 19)


# ----------------------------------------------------------------------------
# 3) 粒子精灵
# ----------------------------------------------------------------------------

def tex_spark(w, h, S, seed):
    """火花：横向拉长的亮条，给 Stretch 渲染模式用。"""
    SW, SH = w * S, h * S
    ink = H.Ink(SW, SH)
    cy = SH * 0.5
    acc = np.zeros((SH, SW), np.float32)
    n = 40
    xs = np.linspace(SW * 0.04, SW * 0.96, n, dtype=np.float32)
    t = np.linspace(-1, 1, n, dtype=np.float32)
    band = SH * 0.16 * (1 - np.abs(t) ** 1.6)
    H.add_stroke(acc, (SW, SH), np.stack([xs, np.full(n, cy, np.float32)], axis=1),
                 np.maximum(band, 0.6 * S))
    ink.paint_mask(H.gauss_blur(acc, 1.0 * S), C["white"], 0.95)
    ink.paint_mask(H.gauss_blur(acc, 3.0 * S), C["hot"], 0.55)
    return ink.resolve(w, h, grain=0.5, grain_seed=seed + 21)


def tex_ember(w, h, S, seed):
    """余烬：圆形暖光点。"""
    SW, SH = w * S, h * S
    ink = H.Ink(SW, SH)
    c = (SW * 0.5, SH * 0.5)
    ink.wash(radial_falloff(SH, SW, c, SW * 0.48, power=2.4, soft=1.0 * S), C["hot"],
             alpha=0.9, blur=1.6 * S, seed=seed + 101, mottle=0.2, bleed=0.8)
    ink.wash(radial_falloff(SH, SW, c, SW * 0.18, power=1.6, soft=1.0 * S), C["white"],
             alpha=0.9, blur=1.2 * S, seed=seed + 103, mottle=0.1, bleed=0.6)
    return ink.resolve(w, h, grain=0.6, grain_seed=seed + 23)


def tex_inkdot(w, h, S, seed):
    """墨点：硬边小圆点，做碎屑/墨滴。"""
    SW, SH = w * S, h * S
    ink = H.Ink(SW, SH)
    c = (SW * 0.5, SH * 0.5)
    m = radial_falloff(SH, SW, c, SW * 0.42, power=0.5, soft=1.0 * S)
    m = np.clip(m * (0.9 + 0.25 * np.clip(H.noise2d(SH, SW, seed + 107, cells=5) + 1, 0, 2)), 0, 1)
    ink.paint_mask(m, C["ink_dark"], 0.9)
    return ink.resolve(w, h, grain=1.0, grain_seed=seed + 25)


def tex_smoke(w, h, S, seed):
    """墨烟：不规则水彩团，外深内浅。"""
    SW, SH = w * S, h * S
    ink = H.Ink(SW, SH)
    c = (SW * 0.5, SH * 0.5)
    bb = radial_falloff(SH, SW, c, SW * 0.5, power=1.5)
    n = H.noise2d(SH, SW, seed + 109, cells=5, octaves=3)
    m = np.clip(bb * (0.70 + 0.55 * np.clip(n * 0.6 + 0.9, 0, 2)), 0, 1)
    ink.wash(m, C["ink_dark"], alpha=0.75, blur=4.0 * S, seed=seed + 111, mottle=0.5, bleed=1.1)
    inner = radial_falloff(SH, SW, c, SW * 0.26, power=2.0)
    ink.wash(inner, H.shade(C["ink_dark"], 1.6), alpha=0.4, blur=4 * S,
             seed=seed + 113, mottle=0.4, bleed=1.2)
    return ink.resolve(w, h, grain=1.0, grain_seed=seed + 27)


def tex_cell(w, h, S, seed):
    """矩阵小方块：给碎片粒子。"""
    SW, SH = w * S, h * S
    ink = H.Ink(SW, SH); ink.ink = C["ink_blue"]
    inset = SW * 0.10
    m = H.rect_mask((SW, SH), (SW * 0.5, SH * 0.5), SW * 0.5 - inset, soft=1.2 * S)
    ink.wash(m, H.mix(C["cyan"], C["ice"], 0.4), alpha=0.85, blur=1.2 * S,
             seed=seed + 121, mottle=0.4, bleed=0.9)
    acc = np.zeros((SH, SW), np.float32)
    H.add_stroke(acc, (SW, SH), np.array([
        (inset, inset), (SW - inset, inset), (SW - inset, SH - inset),
        (inset, SH - inset), (inset, inset)], np.float32), [3.2 * S] * 5)
    ink.paint_mask(np.clip(acc, 0, 1), C["ink_blue"], 0.85)
    return ink.resolve(w, h, grain=0.8, grain_seed=seed + 29)


# ----------------------------------------------------------------------------
# 清单与导出
# ----------------------------------------------------------------------------

TEXTURES = [
    # name,             w,    h,   S, builder
    ("T_HD_BeamCore", 512, 128, 3, tex_beam_core),
    ("T_HD_BeamEdge", 512, 96, 3, tex_beam_edge),
    ("T_HD_BeamTear", 512, 64, 3, tex_beam_tear),
    ("T_HD_BeamGlow", 512, 128, 3, tex_beam_glow),
    ("T_HD_BeamGlowGold", 512, 128, 3, tex_beam_glow_gold),
    ("T_HD_Halo", 128, 128, 3, tex_halo),
    ("T_HD_HaloCool", 128, 128, 3, tex_halo_cool),
    ("T_HD_HaloGold", 128, 128, 3, tex_halo_gold),
    ("T_HD_Impact", 256, 256, 3, tex_impact),
    ("T_HD_ImpactCool", 256, 256, 3, tex_impact_cool),
    ("T_HD_Muzzle", 256, 256, 3, tex_muzzle),
    ("T_HD_Ring", 256, 256, 3, tex_ring),
    ("T_HD_RingCool", 256, 256, 3, tex_ring_cool),
    ("T_HD_Cross", 256, 256, 3, tex_cross),
    ("T_HD_MatrixPanel", 256, 256, 3, tex_matrix_panel),
    ("T_HD_Spark", 64, 64, 3, tex_spark),
    ("T_HD_Ember", 32, 32, 4, tex_ember),
    ("T_HD_InkDot", 32, 32, 4, tex_inkdot),
    ("T_HD_Smoke", 128, 128, 3, tex_smoke),
    ("T_HD_Cell", 64, 64, 3, tex_cell),
]

GROUPS = {
    "beam": {"T_HD_BeamCore", "T_HD_BeamEdge", "T_HD_BeamTear", "T_HD_BeamGlow",
             "T_HD_BeamGlowGold"},
    "card": {"T_HD_Halo", "T_HD_HaloCool", "T_HD_HaloGold", "T_HD_Impact", "T_HD_ImpactCool",
             "T_HD_Muzzle", "T_HD_Ring", "T_HD_RingCool", "T_HD_Cross", "T_HD_MatrixPanel"},
    "fx": {"T_HD_Spark", "T_HD_Ember", "T_HD_InkDot", "T_HD_Smoke", "T_HD_Cell"},
}


def sheet(src_dir, dst_dir, only=None):
    """审阅图：所有贴图拼一张（纸底 + 深色底各一张），写到 Assets 之外。"""
    from PIL import ImageDraw
    items = []
    for (name, w, h, S, _) in TEXTURES:
        if only is not None and name not in only:
            continue
        if os.path.exists(os.path.join(src_dir, name + ".png")):
            items.append(name)
    pad = 12
    cols = 5
    cell = 200
    rows = (len(items) + cols - 1) // cols
    W = cols * cell + pad * (cols + 1)
    Hh = rows * (cell + 22) + pad
    made = []
    for bg_name, bg in (("paper", (243, 238, 228, 255)), ("dark", (18, 18, 22, 255))):
        img = Image.new("RGBA", (W, Hh), bg)
        d = ImageDraw.Draw(img)
        for i, name in enumerate(items):
            r, c = divmod(i, cols)
            t = Image.open(os.path.join(src_dir, name + ".png")).convert("RGBA")
            k = min((cell - 8) / t.width, (cell - 8) / t.height, 4.0)
            t = t.resize((max(1, int(t.width * k)), max(1, int(t.height * k))), Image.LANCZOS)
            x = pad + c * cell + (cell - t.width) // 2
            y = pad + r * (cell + 22) + (cell - t.height) // 2
            img.alpha_composite(t, (x, y))
            d.text((pad + c * cell + 6, pad + r * (cell + 22) + cell + 4), name,
                   fill=(250, 250, 250, 255) if bg_name == "dark" else (40, 30, 25, 255))
        fp = os.path.join(dst_dir, "_3d_textures_%s.png" % bg_name)
        img.save(fp, "PNG", optimize=True)
        made.append(fp)
    return made


def main(argv=None):
    ap = argparse.ArgumentParser(description="Boss 3D 手绘特效贴图生成器")
    ap.add_argument("--out", default="Assets/Art/Boss/BossAttack/3D_HandDrawn/Textures")
    ap.add_argument("--project", default=None)
    ap.add_argument("--only", nargs="*", default=None, choices=list(GROUPS.keys()))
    ap.add_argument("--seed", type=int, default=20260214)
    ap.add_argument("--sheet", action="store_true")
    ap.add_argument("--quiet", action="store_true")
    args = ap.parse_args(argv)

    root = args.project or os.path.abspath(os.path.join(HERE, "..", ".."))
    out = args.out if os.path.isabs(args.out) else os.path.join(root, args.out)
    out = os.path.abspath(out)
    os.makedirs(out, exist_ok=True)
    pdir = os.path.join(HERE, "previews")
    os.makedirs(pdir, exist_ok=True)

    want = None
    if args.only:
        want = set()
        for g in args.only:
            want |= GROUPS[g]

    print("输出: %s" % out)
    t0 = time.time()
    n = 0
    for i, (name, w, h, S, fn) in enumerate(TEXTURES):
        if want is not None and name not in want:
            continue
        img = fn(w, h, S, args.seed + i * 1009)
        p = os.path.join(out, name + ".png")
        img.save(p, "PNG", optimize=True)
        n += 1
        if not args.quiet:
            print("  %-18s %4dx%-4d %6.1f KB  (%.2fs)" % (name, w, h, os.path.getsize(p) / 1024,
                                                          time.time() - t0))
    print("生成 %d 张，用时 %.1fs" % (n, time.time() - t0))

    if args.sheet:
        for fp in sheet(out, pdir, want):
            print("审阅图: %s" % fp)
    return 0


if __name__ == "__main__":
    sys.exit(main())
