#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
Boss Attack 2D 手绘特效生成器  (Dual-world Corridor)
=====================================================

程序化生成一套"手绘"风格的 Boss 攻击 2D 特效序列帧，替换/并列于
Assets/Art/Boss/BossAttack/2D 里原有的发光风格素材。

三套效果（与原 2D 一一对应，世界尺寸完全一致，可直接换 prefab）：
  Attack1  粗激光破坏光线        2000x100  PPU 10  -> 200x10 单位   6 帧
  Attack2  方形蓝色矩阵爆炸       600x600  PPU 10  ->  60x60 单位   6 帧
  Attack3  金色激光攻击横截面     300x300  PPU 30  ->  10x10 单位   6 帧

手绘感来自四件事：
  1. 抖动墨线      —— 每条线沿法线做平滑噪声扰动，线宽带收笔/起笔锥度，双描一遍
  2. 排线/交叉排线 —— 用平行抖线填充区域，模拟钢笔阴影
  3. 水彩晕染      —— 色块模糊 + 低频噪声调制透明度，边缘不规则、色浓不均
  4. 纸张颗粒      —— 最终在着色区域叠加细颗粒，模拟纸纹吃色
另外每帧用独立种子重画（"boil"），得到手绘动画特有的线条呼吸感。

用法:
  python boss_attack_handdrawn.py                     # 生成全部，默认输出到 Assets/Art/Boss/BossAttack/2D_HandDrawn
  python boss_attack_handdrawn.py --only 2            # 只生成 Attack2
  python boss_attack_handdrawn.py --seed 7 --out <dir>
  python boss_attack_handdrawn.py --sheet             # 另外输出审阅用的接触表
  python boss_attack_handdrawn.py --help
"""

import argparse
import json
import math
import os
import sys
import time

import numpy as np
from PIL import Image, ImageDraw

# ----------------------------------------------------------------------------
# 基础工具
# ----------------------------------------------------------------------------

def gauss_blur(mask, radius):
    """对 (h,w) float32 [0,1] 做高斯模糊，返回同形状 float32。"""
    if radius <= 0:
        return mask
    img = Image.fromarray(np.clip(mask * 255.0, 0, 255).astype(np.uint8), mode="L")
    img = img.filter(ImageFilter_Gaussian(radius))
    return np.asarray(img, dtype=np.float32) / 255.0


def ImageFilter_Gaussian(radius):
    from PIL import ImageFilter
    return ImageFilter.GaussianBlur(radius)


def _upsample(g, h, w):
    """双线性放大一个 (c0,c1) 随机格到 (h,w)。"""
    c0, c1 = g.shape
    ys = np.linspace(0, c0 - 1, h, dtype=np.float32)
    xs = np.linspace(0, c1 - 1, w, dtype=np.float32)
    y0 = np.clip(np.floor(ys).astype(np.int32), 0, c0 - 2); ty = (ys - y0)[:, None]
    x0 = np.clip(np.floor(xs).astype(np.int32), 0, c1 - 2); tx = (xs - x0)[None, :]
    a = g[np.ix_(y0, x0)]
    b = g[np.ix_(y0, x0 + 1)]
    c = g[np.ix_(y0 + 1, x0)]
    d = g[np.ix_(y0 + 1, x0 + 1)]
    top = a * (1 - tx) + b * tx
    bot = c * (1 - tx) + d * tx
    return top * (1 - ty) + bot * ty


def noise2d(h, w, seed, cells=6, octaves=3, persistence=0.5):
    """平滑 2D 噪声，均值约 0。低频场在小分辨率上算完再放大一次（性能关键路径）。"""
    need = max(64, cells * (2 ** (octaves - 1)) * 4)
    factor = max(1, int(math.ceil(max(h, w) / float(need))))
    hh, ww = max(4, h // factor), max(4, w // factor)
    rng = np.random.default_rng(seed)
    total = np.zeros((hh, ww), np.float32)
    amp, norm = 1.0, 0.0
    for o in range(octaves):
        cell = max(2, cells * (2 ** o))
        g = rng.normal(size=(cell + 2, cell + 2)).astype(np.float32)
        total += amp * _upsample(g, hh, ww)
        norm += amp
        amp *= persistence
    total /= norm
    if (hh, ww) != (h, w):
        total = _upsample(total, h, w)
    return total


def smoothnoise1d(n, seed, octaves=3, persistence=0.5):
    """平滑 1D 噪声，长度 n。"""
    rng = np.random.default_rng(seed)
    total = np.zeros(n, np.float32)
    amp, norm = 1.0, 0.0
    for o in range(octaves):
        cell = 4 * (2 ** o) + 2
        g = rng.normal(size=cell).astype(np.float32)
        xs = np.linspace(0, cell - 1, n, dtype=np.float32)
        total += amp * np.interp(xs, np.arange(cell, dtype=np.float32), g)
        norm += amp
        amp *= persistence
    # 平滑掉线性插值拐角
    k = max(3, n // 40)
    if k > 2 and n > k:
        ker = np.ones(k, np.float32) / k
        total = np.convolve(total, ker, mode="same")
    return total / max(norm, 1e-6)


def hex_rgb(s):
    s = s.lstrip("#")
    return (int(s[0:2], 16) / 255.0, int(s[2:4], 16) / 255.0, int(s[4:6], 16) / 255.0)


def mix(c1, c2, t):
    return (c1[0] + (c2[0] - c1[0]) * t,
            c1[1] + (c2[1] - c1[1]) * t,
            c1[2] + (c2[2] - c1[2]) * t)


def shade(c, k):
    """k<1 变暗，k>1 提亮。"""
    return (min(c[0] * k, 1.0), min(c[1] * k, 1.0), min(c[2] * k, 1.0))


# ----------------------------------------------------------------------------
# 路径
# ----------------------------------------------------------------------------

def path_line(p0, p1, n=None):
    p0 = np.asarray(p0, np.float32); p1 = np.asarray(p1, np.float32)
    if n is None:
        n = max(2, int(np.linalg.norm(p1 - p0) / 3.0))
    t = np.linspace(0, 1, n, dtype=np.float32)[:, None]
    return p0 * (1 - t) + p1 * t


def path_arc(c, r, a0_deg, a1_deg, n=None):
    a0, a1 = math.radians(a0_deg), math.radians(a1_deg)
    if n is None:
        n = max(4, int(abs(a1 - a0) * r / 2.0))
    a = np.linspace(a0, a1, n, dtype=np.float32)
    return np.stack([c[0] + np.cos(a) * r, c[1] + np.sin(a) * r], axis=1)


def path_wobble(pts, seed, amp, scale=1.0):
    """沿法线方向用平滑噪声扰动路径。amp 单位与坐标一致。"""
    pts = np.asarray(pts, np.float32)
    n = len(pts)
    if n < 3 or amp <= 0:
        return pts
    tang = np.gradient(pts, axis=0)
    ln = np.linalg.norm(tang, axis=1, keepdims=True)
    ln[ln < 1e-6] = 1.0
    tang = tang / ln
    nrm = np.stack([-tang[:, 1], tang[:, 0]], axis=1)
    off = smoothnoise1d(n, seed, octaves=3, persistence=0.55) * amp * scale
    return pts + nrm * off[:, None]


def path_taper(n, w0, w1, mode="both"):
    """线宽锥度：both=两端收，start/end 单端收。

    注意：必须用 float64 且对 sin 结果取 max(0)。numpy 2.x 的弱标量语义下
    np.pi * float32 会退化成 float32，float32 的 π 略大于真 π，t=1 时
    sin 得到负数，负底数开 0.45 次方 = NaN，线宽变 NaN 会让多边形被填成实心块。
    """
    t = np.linspace(0.0, 1.0, n, dtype=np.float64)
    if mode == "both":
        k = np.clip(np.sin(np.pi * t), 0.0, None) ** 0.45
    elif mode == "start":
        k = np.clip(t, 0.0, 1.0) ** 0.6
    elif mode == "end":
        k = np.clip(1.0 - t, 0.0, 1.0) ** 0.6
    else:
        k = np.ones(n, np.float64)
    out = (w0 + (w1 - w0) * t) * (0.35 + 0.65 * k)
    return np.maximum(out, 0.15).astype(np.float32)


# ----------------------------------------------------------------------------
# 笔画绘制（在超采样画布上出 mask）
# ----------------------------------------------------------------------------

def stroke_small(size, pts, widths, round_cap=True):
    """只在实际包围盒内画折线，返回 (uint8 mask, x0, y0)；空返回 None。

    全画布层面的绘制是性能杀手：一个 3px 的刻度线不该开 1200x1200 的图。
    """
    W, H = size
    pts = np.asarray(pts, np.float32)
    widths = np.asarray(widths, np.float32)
    if pts.ndim == 1:
        pts = pts[None, :]
    if widths.ndim == 0:
        widths = np.full(len(pts), float(widths), np.float32)
    elif widths.size == 1 and len(pts) > 1:
        widths = np.full(len(pts), float(widths.reshape(-1)[0]), np.float32)
    elif widths.size != len(pts):
        widths = np.interp(np.linspace(0, 1, len(pts)),
                           np.linspace(0, 1, widths.size), widths.reshape(-1)).astype(np.float32)
    if len(pts) == 0:
        return None
    ok = np.isfinite(pts).all(axis=1) & np.isfinite(widths)
    if not ok.all():
        pts = pts[ok]
        widths = widths[ok]
        if len(pts) == 0:
            return None
    pad = float(np.max(widths)) * 0.5 + 2.0
    x0 = int(max(0, math.floor(float(pts[:, 0].min()) - pad)))
    x1 = int(min(W, math.ceil(float(pts[:, 0].max()) + pad) + 1))
    y0 = int(max(0, math.floor(float(pts[:, 1].min()) - pad)))
    y1 = int(min(H, math.ceil(float(pts[:, 1].max()) + pad) + 1))
    if x1 <= x0 or y1 <= y0:
        return None
    img = Image.new("L", (x1 - x0, y1 - y0), 0)
    d = ImageDraw.Draw(img)
    p = pts - np.array([x0, y0], np.float32)
    if len(p) == 1:
        r = max(widths[0], 1.0) * 0.5
        d.ellipse([p[0, 0] - r, p[0, 1] - r, p[0, 0] + r, p[0, 1] + r], fill=255)
        return img, x0, y0
    tang = np.gradient(p, axis=0)
    ln = np.linalg.norm(tang, axis=1, keepdims=True)
    ln[ln < 1e-6] = 1.0
    tang = tang / ln
    nrm = np.stack([-tang[:, 1], tang[:, 0]], axis=1)
    half = (widths[:len(p)] * 0.5)[:, None]
    poly = np.vstack([p + nrm * half, (p - nrm * half)[::-1]])
    poly = np.nan_to_num(poly, nan=-9999.0, posinf=9999.0, neginf=-9999.0)
    d.polygon([tuple(q) for q in poly], fill=255)
    if round_cap:
        for q, wd in ((p[0], widths[0]), (p[-1], widths[len(p) - 1])):
            r = max(wd, 1.0) * 0.5
            d.ellipse([q[0] - r, q[1] - r, q[0] + r, q[1] + r], fill=255)
    return img, x0, y0


def stroke_mask(size, pts, widths, round_cap=True):
    """整幅 (h,w) uint8 mask 版本（给需要全尺寸的区域运算用）。"""
    W, H = size
    out = Image.new("L", (W, H), 0)
    got = stroke_small(size, pts, widths, round_cap)
    if got is not None:
        img, x0, y0 = got
        out.paste(img, (x0, y0))
    return out


def add_stroke(acc, size, pts, widths, val=1.0):
    """把一条笔画叠加进累积 mask（零分配、只写包围盒）。用于成批的小笔画。"""
    got = stroke_small(size, pts, widths)
    if got is None:
        return acc
    img, x0, y0 = got
    a = np.asarray(img, np.float32) * (val / 255.0)
    h, w = a.shape
    sub = acc[y0:y0 + h, x0:x0 + w]
    if sub.shape == a.shape:
        np.maximum(sub, a, out=sub)
    return acc


def add_poly(acc, size, pts, val=1.0):
    """把多边形叠加进累积 mask。"""
    W, H = size
    pts = np.asarray(pts, np.float32)
    if not np.all(np.isfinite(pts)):
        return acc
    pad = 2
    x0 = int(max(0, math.floor(pts[:, 0].min()) - pad)); x1 = int(min(W, math.ceil(pts[:, 0].max()) + pad + 1))
    y0 = int(max(0, math.floor(pts[:, 1].min()) - pad)); y1 = int(min(H, math.ceil(pts[:, 1].max()) + pad + 1))
    if x1 <= x0 or y1 <= y0:
        return acc
    img = Image.new("L", (x1 - x0, y1 - y0), 0)
    ImageDraw.Draw(img).polygon([tuple(q) for q in (pts - np.array([x0, y0], np.float32))], fill=255)
    a = np.asarray(img, np.float32) * (val / 255.0)
    h, w = a.shape
    sub = acc[y0:y0 + h, x0:x0 + w]
    if sub.shape == a.shape:
        np.maximum(sub, a, out=sub)
    return acc


def ink_line(ink, size, pts, width, seed, wob=1.6, passes=2, taper="both",
             w_end=None, alpha=1.0, amp_scale=1.0):
    """手绘墨线：抖 + 双描。"""
    pts = np.asarray(pts, np.float32)
    n = len(pts)
    if n < 1:
        return
    w_end = width if w_end is None else w_end
    for p in range(passes):
        pp = path_wobble(pts, seed + p * 7331, wob * amp_scale, 1.0) if n > 2 else pts
        widths = path_taper(n, width, w_end, taper)
        widths = widths * np.maximum(0.25, 1.0 + 0.18 * smoothnoise1d(n, seed + p * 97 + 5))
        got = stroke_small(size, pp, widths)
        if got is None:
            continue
        img, x0, y0 = got
        ink.paint_mask(np.asarray(img, np.float32) / 255.0, ink.ink,
                       alpha * (1.0 if p == 0 else 0.72), offset=(x0, y0))


def hatch(region_mask, size, angle_deg, spacing, width, seed, wob=0.9):
    """在 region_mask>0.5 的区域里排线，返回 float mask。"""
    W, H = size
    img = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(img)
    a = math.radians(angle_deg)
    dx, dy = math.cos(a), math.sin(a)
    px, py = -dy, dx
    cx, cy = W * 0.5, H * 0.5
    diag = math.hypot(W, H)
    k = int(diag / spacing) + 2
    rng = np.random.default_rng(seed)
    for i in range(-k, k):
        off = i * spacing
        bx, by = cx + px * off, cy + py * off
        p0 = (bx - dx * diag, by - dy * diag)
        p1 = (bx + dx * diag, by + dy * diag)
        jx = rng.normal() * 1.6
        p0 = (p0[0] + px * jx, p0[1] + py * jx)
        p1 = (p1[0] + px * jx, p1[1] + py * jx)
        w = max(1.0, width * (0.7 + 0.6 * rng.random()))
        d.line([p0, p1], fill=255, width=int(round(w)))
    arr = np.asarray(img, np.float32) / 255.0
    return arr * np.clip(region_mask, 0, 1)


def brush_field(size, region, count, angle_deg, lmin, lmax, wmin, wmax, seed,
                angle_jitter=10.0):
    """在 region 内部随机撒短笔触，返回 mask。

    比"平行长排线"更像手绘：长直线会被读成条纹，短笔触才像笔刷拖痕。
    region 用 >0.5 的位置建索引，采样是 O(count) 而不是 O(画布)。
    """
    H, W = size
    ys, xs = np.nonzero(region > 0.5)
    acc = np.zeros((H, W), np.float32)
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
        pts = np.array([[x - ca * L, y - sa * L],
                        [x, y],
                        [x + ca * L, y + sa * L]], np.float32)
        w = rng.uniform(wmin, wmax)
        add_stroke(acc, size, pts, [w * 0.35, w, w * 0.35])
    return acc


# ----------------------------------------------------------------------------
# 画布
# ----------------------------------------------------------------------------

class Ink:
    """在超采样分辨率上累加 rgb + alpha 的画布。"""

    def __init__(self, w, h):
        self.w = w
        self.h = h
        self.rgb = np.zeros((h, w, 3), np.float32)
        self.a = np.zeros((h, w), np.float32)
        self.ink = (0.25, 0.05, 0.05)

    # --- 合成 ---
    def paint_mask(self, mask, color, alpha=1.0, offset=(0, 0)):
        """把 mask 覆盖区域按 alpha 合成到画布上。

        只在实际非零包围盒内做浮点运算：效果图里有几百条小笔画，
        全尺寸合成会把单帧耗时从几秒拉到几十秒。
        """
        if alpha <= 0.002:
            return
        mask = np.asarray(mask, np.float32)
        if mask.ndim == 3:
            mask = mask[..., 0]
        if mask.size == 0:
            return
        ox, oy = int(offset[0]), int(offset[1])
        if ox != 0 or oy != 0 or mask.shape != (self.h, self.w):
            # 局部 mask：直接贴到对应子区域
            h, w = mask.shape
            ys0, xs0 = max(0, oy), max(0, ox)
            ys1 = min(self.h, oy + h)
            xs1 = min(self.w, ox + w)
            if ys1 <= ys0 or xs1 <= xs0:
                return
            mask = mask[ys0 - oy:ys1 - oy, xs0 - ox:xs1 - ox]
            sub_a = self.a[ys0:ys1, xs0:xs1]
            sub_rgb = self.rgb[ys0:ys1, xs0:xs1]
        else:
            nz = mask > 0.004
            if not nz.any():
                return
            rows = nz.any(axis=1)
            cols = nz.any(axis=0)
            ys0 = int(np.argmax(rows)); ys1 = len(rows) - int(np.argmax(rows[::-1]))
            xs0 = int(np.argmax(cols)); xs1 = len(cols) - int(np.argmax(cols[::-1]))
            mask = mask[ys0:ys1, xs0:xs1]
            sub_a = self.a[ys0:ys1, xs0:xs1]
            sub_rgb = self.rgb[ys0:ys1, xs0:xs1]

        sa = np.clip(mask, 0.0, 1.0) * float(alpha)
        if not np.any(sa > 0.002):
            return
        da = sub_a
        out_a = sa + da * (1.0 - sa)
        inv = 1.0 / np.maximum(out_a, 1e-6)
        w_sa = (sa * inv)[..., None]
        w_da = (da * (1.0 - sa) * inv)[..., None]
        if isinstance(color, tuple):
            col = np.array(color, np.float32)
        else:
            col = np.asarray(color, np.float32)
            if col.ndim == 3:
                col = col[ys0:ys1, xs0:xs1] if col.shape[0] == self.h else col
        np.copyto(sub_rgb, col * w_sa + sub_rgb * w_da, casting="unsafe")
        np.copyto(sub_a, out_a, casting="unsafe")

    def paint_pil(self, pil_mask, color, alpha=1.0):
        m = np.asarray(pil_mask, np.float32) / 255.0
        self.paint_mask(m, color, alpha)

    # --- 水彩块：形状 mask -> 模糊 + 噪声调制 ---
    def wash(self, shape_mask, color, alpha=1.0, blur=6.0, seed=0, mottle=0.5,
             cells=7, bleed=1.0):
        m = np.clip(shape_mask, 0, 1)
        if blur > 0:
            m = gauss_blur(m, blur)
        if mottle > 0:
            n = noise2d(self.h, self.w, seed, cells=cells, octaves=3)
            n = np.clip(1.0 + n * mottle, 0.15, 1.9)
            m = np.clip(m * n, 0, 1)
        if bleed != 1.0:
            m = m ** bleed
        # 色浓不均：亮部略提亮
        if isinstance(color, tuple):
            n2 = noise2d(self.h, self.w, seed + 4127, cells=cells * 2, octaves=2)
            k = np.clip(1.0 + n2 * 0.16, 0.8, 1.25)[..., None]
            col = np.clip(np.array(color, np.float32) * k, 0, 1)
            self.paint_mask(m, col, alpha)
        else:
            self.paint_mask(m, color, alpha)

    # --- 收尾 ---
    def resolve(self, w, h, grain=0.7, grain_seed=17):
        s_x = self.w // w
        s_y = self.h // h
        pm = self.rgb * self.a[..., None]
        a_ds = self.a[:h * s_y, :w * s_x].reshape(h, s_y, w, s_x).mean(axis=(1, 3))
        pm_ds = pm[:h * s_y, :w * s_x].reshape(h, s_y, w, s_x, 3).mean(axis=(1, 3))
        rgb = pm_ds / np.maximum(a_ds[..., None], 1e-6)
        rgb = np.clip(rgb, 0, 1)
        if grain > 0:
            g = noise2d(h, w, grain_seed, cells=max(24, w // 12), octaves=2, persistence=0.7)
            k = np.clip(1.0 + g * 0.055 * grain, 0.9, 1.1)[..., None]
            rgb = np.clip(rgb * k, 0, 1)
            a_ds = np.clip(a_ds * np.clip(1.0 + g * 0.05 * grain, 0.9, 1.08), 0, 1)
        out = np.zeros((h, w, 4), np.uint8)
        out[..., :3] = (rgb * 255.0 + 0.5).astype(np.uint8)
        out[..., 3] = (a_ds * 255.0 + 0.5).astype(np.uint8)
        return Image.fromarray(out, mode="RGBA")


# ----------------------------------------------------------------------------
# 形状搭建
# ----------------------------------------------------------------------------

def band_mask(size, center_pts, half_h):
    """沿中心线、上下各 half_h 的带子 mask。half_h 可为标量或每点数组。"""
    W, H = size
    pts = np.asarray(center_pts, np.float32)
    n = len(pts)
    if np.isscalar(half_h):
        hh = np.full(n, float(half_h), np.float32)
    else:
        hh = np.asarray(half_h, np.float32)
    tang = np.gradient(pts, axis=0)
    ln = np.linalg.norm(tang, axis=1, keepdims=True); ln[ln < 1e-6] = 1.0
    tang = tang / ln
    nrm = np.stack([-tang[:, 1], tang[:, 0]], axis=1)
    poly = np.vstack([pts + nrm * hh[:, None], (pts - nrm * hh[:, None])[::-1]])
    img = Image.new("L", (W, H), 0)
    ImageDraw.Draw(img).polygon([tuple(p) for p in poly], fill=255)
    return np.asarray(img, np.float32) / 255.0


def circle_mask(size, c, r, sigma=0.0):
    W, H = size
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    d = np.hypot(xx - c[0], yy - c[1])
    m = np.clip((r - d) / max(r * 0.06, 0.8) + 0.5, 0, 1)
    if sigma > 0:
        m = gauss_blur(m, sigma)
    return m


def ring_mask(size, c, r, thick, soft=1.0):
    W, H = size
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    d = np.hypot(xx - c[0], yy - c[1])
    inner = r - thick * 0.5
    outer = r + thick * 0.5
    m = np.clip((d - inner) / max(soft, 0.8) + 0.5, 0, 1) * np.clip((outer - d) / max(soft, 0.8) + 0.5, 0, 1)
    return m


def rect_mask(size, c, half, soft=1.0):
    W, H = size
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    dx = np.abs(xx - c[0]) - half
    dy = np.abs(yy - c[1]) - half
    m = np.clip((-(np.maximum(dx, dy))) / max(soft, 0.8) + 0.5, 0, 1)
    return m


def poly_mask(size, pts):
    W, H = size
    img = Image.new("L", (W, H), 0)
    ImageDraw.Draw(img).polygon([tuple(p) for p in pts], fill=255)
    return np.asarray(img, np.float32) / 255.0


# ----------------------------------------------------------------------------
# 调色
# ----------------------------------------------------------------------------

PAL = {
    1: dict(  # 粗激光破坏光线：朱红 / 橙 / 奶油白芯
        wash=hex_rgb("#E8391B"), mid=hex_rgb("#F4692A"), hot=hex_rgb("#FFB347"),
        core=hex_rgb("#FFF3DC"), white=(1.0, 1.0, 1.0), ink=hex_rgb("#5E1409"),
    ),
    2: dict(  # 方形蓝色矩阵爆炸：钴蓝 / 青 / 冰白
        wash=hex_rgb("#2B7BD6"), mid=hex_rgb("#37B4F0"), hot=hex_rgb("#9BEBFF"),
        core=hex_rgb("#EAFBFF"), white=(1.0, 1.0, 1.0), ink=hex_rgb("#0A2352"),
    ),
    3: dict(  # 金色激光横截面：金 / 琥珀 / 白热
        wash=hex_rgb("#F2A61E"), mid=hex_rgb("#FFC93F"), hot=hex_rgb("#FFE79A"),
        core=hex_rgb("#FFF9E2"), white=(1.0, 1.0, 1.0), ink=hex_rgb("#553200"),
    ),
}


# ----------------------------------------------------------------------------
# Attack 1 —— 粗激光破坏光线
# ----------------------------------------------------------------------------

def build_attack1(frame, frames, seed, w, h, S):
    P = PAL[1]
    SW, SH = w * S, h * S
    ink = Ink(SW, SH); ink.ink = P["ink"]
    cx_y = SH * 0.5
    f = frame / max(frames - 1, 1)
    phase = frame / frames

    # --- 每帧呼吸曲线 ---
    core_hh = np.array([9, 13, 17, 20, 17, 11], np.float32)[frame] * S
    body_hh = np.array([21, 27, 32, 36, 32, 25], np.float32)[frame] * S
    wash_hh = np.array([34, 40, 44, 47, 44, 37], np.float32)[frame] * S
    boil = seed + frame * 9176

    n = 900
    xs = np.linspace(-0.02 * SW, 1.02 * SW, n, dtype=np.float32)

    # --- 中心线（右手端略收束，像冲击点） ---
    drift = smoothnoise1d(n, boil + 11) * 1.6 * S
    centre = np.stack([xs, cx_y + drift], axis=1)

    # --- 1. 外层水彩光晕 ---
    hh_wash = wash_hh * (0.85 + 0.35 * smoothnoise1d(n, boil + 21))
    m = band_mask((SW, SH), centre, hh_wash)
    ink.wash(m, P["wash"], alpha=0.55, blur=9 * S, seed=boil + 31, mottle=0.55, cells=8, bleed=1.35)

    # --- 2. 火焰外舔（固定位置，长度随帧脉动；合成一张 mask 后一次水彩） ---
    rng = np.random.default_rng(seed + 5000)
    lick_acc = np.zeros((SH, SW), np.float32)
    for i in range(30):
        x = SW * (0.02 + 0.96 * rng.random())
        side = 1.0 if rng.random() > 0.5 else -1.0
        base = body_hh * (0.72 + 0.5 * rng.random()) * 0.92
        ln = (10 + 26 * rng.random()) * S * (0.75 + 0.5 * f)
        wd = (3.0 + 4.0 * rng.random()) * S
        r = rng.random()
        p0 = np.array([x, cx_y + side * base * 0.92], np.float32)
        p1 = np.array([x + (r - 0.5) * 34 * S, cx_y + side * (base + ln)], np.float32)
        mid = (p0 + p1) * 0.5 + np.array([(r - 0.5) * 12 * S, side * ln * 0.22], np.float32)
        pts = np.vstack([p0, mid, p1]).astype(np.float32)
        pts = path_wobble(pts, boil + int(x), 2.2 * S * 0.15)
        wd_arr = path_taper(3, wd, wd * 0.15, "end")
        add_stroke(lick_acc, (SW, SH), pts, wd_arr)
    ink.wash(lick_acc, mix(P["mid"], P["hot"], 0.35), alpha=0.60, blur=2.4 * S,
             seed=boil + 33, mottle=0.32, bleed=0.9)

    # --- 3. 光束主体（实色 + 笔刷拖痕） ---
    body_centre = np.stack([xs, cx_y + drift * 0.8], axis=1)
    hh_body = body_hh * (0.86 + 0.28 * smoothnoise1d(n, boil + 41))
    m_body = band_mask((SW, SH), body_centre, hh_body)
    ink.wash(m_body, P["mid"], alpha=0.95, blur=1.6 * S, seed=boil + 51, mottle=0.4, cells=10, bleed=0.7)
    # 笔刷拖痕：顺光束方向的短笔触（长直线排线会被看成横条纹）
    bf = brush_field((SW, SH), m_body, 560, 4.0, 26 * S, 96 * S, 1.8 * S, 4.4 * S, boil + 61)
    ink.paint_mask(gauss_blur(bf, 0.9 * S), shade(P["wash"], 0.76), 0.30)
    bf2 = brush_field((SW, SH), np.clip(m_body - 0.5, 0, 1) * 2.0, 340, -16.0,
                      18 * S, 74 * S, 1.4 * S, 3.2 * S, boil + 67)
    ink.paint_mask(gauss_blur(bf2, 0.8 * S), shade(P["mid"], 1.14), 0.26)

    # --- 4. 上下墨线 ---
    for side in (-1.0, 1.0):
        edge = np.stack([xs, cx_y + drift * 0.8 + side * hh_body * 0.97], axis=1)
        ink_line(ink, (SW, SH), edge, 5.2 * S, boil + (7 if side > 0 else 8),
                 wob=2.4 * S, passes=2, taper="both", w_end=1.6 * S, alpha=0.88)

    # --- 5. 白热芯 + 内细线 ---
    core_centre = np.stack([xs, cx_y + drift * 0.7], axis=1)
    hh_core = core_hh * (0.70 + 0.42 * smoothnoise1d(n, boil + 71)
                         + 0.14 * smoothnoise1d(n, boil + 73))
    m_core = band_mask((SW, SH), core_centre, hh_core)
    ink.wash(m_core, P["core"], alpha=0.98, blur=1.2 * S, seed=boil + 81, mottle=0.18, cells=14, bleed=0.55)
    # 芯内白热细线（注意：ink_line 只会画墨色，白线要走 mask 通道）
    thin_pts = path_wobble(np.stack([xs, cx_y + drift * 0.6], axis=1), boil + 91, 2.0 * S)
    thin_acc = np.zeros((SH, SW), np.float32)
    add_stroke(thin_acc, (SW, SH), thin_pts,
               path_taper(n, max(2.4 * S, core_hh * 0.30), max(1.6 * S, core_hh * 0.18), "none"))
    ink.paint_mask(gauss_blur(thin_acc, 0.6 * S), P["white"], 0.97)
    # 芯上热流笔触（沿光束方向的高光短划）
    hf = brush_field((SW, SH), np.clip(m_core - 0.5, 0, 1) * 2.0, 360, 2.0,
                     10 * S, 44 * S, 1.2 * S, 3.0 * S, boil + 93)
    ink.paint_mask(gauss_blur(hf, 0.7 * S), P["white"], 0.85)

    # --- 6. 械齿轮（对齐参考：中段小齿 + 右端大齿） ---
    for (gx, gr, teeth, ang0) in ((0.715, 22.0, 8, 0.0), (0.925, 38.0, 11, 18.0)):
        gc = (SW * gx, cx_y)
        rr = gr * S
        rot = ang0 + 360.0 * phase
        # 外圈
        ink_line(ink, (SW, SH), path_arc(gc, rr, 0, 360), 3.6 * S, boil + int(gx * 1000) + 3,
                 wob=1.5 * S, passes=2, taper="none", alpha=0.85)
        # 齿
        for t in range(teeth):
            a = rot + 360.0 * t / teeth
            p0 = (gc[0] + math.cos(math.radians(a)) * rr * 0.96,
                  gc[1] + math.sin(math.radians(a)) * rr * 0.96)
            p1 = (gc[0] + math.cos(math.radians(a)) * rr * 1.26,
                  gc[1] + math.sin(math.radians(a)) * rr * 1.26)
            ink_line(ink, (SW, SH), np.array([p0, p1], np.float32), 3.4 * S,
                     boil + t * 31 + int(gx * 100), wob=0.6 * S, passes=1, taper="both", alpha=0.8)
        # 内圈 + 中心
        ink_line(ink, (SW, SH), path_arc(gc, rr * 0.62, 0, 360), 2.4 * S,
                 boil + int(gx * 500) + 9, wob=1.2 * S, passes=1, taper="none", alpha=0.75)
        ink_line(ink, (SW, SH), path_arc(gc, rr * 0.24, 0, 360), 2.2 * S,
                 boil + int(gx * 700) + 13, wob=0.8 * S, passes=1, taper="none", alpha=0.7)
        # 辐条
        for t in range(4):
            a = rot + 90.0 * t + 22.0
            p0 = (gc[0] + math.cos(math.radians(a)) * rr * 0.26,
                  gc[1] + math.sin(math.radians(a)) * rr * 0.26)
            p1 = (gc[0] + math.cos(math.radians(a)) * rr * 0.60,
                  gc[1] + math.sin(math.radians(a)) * rr * 0.60)
            ink_line(ink, (SW, SH), np.array([p0, p1], np.float32), 2.0 * S,
                     boil + t * 17, wob=0.5 * S, passes=1, taper="both", alpha=0.6)

    # --- 7. 右端冲击爆点 ---
    burst_c = (SW * 0.985, cx_y)
    rng3 = np.random.default_rng(seed + 7000)
    burst_acc = np.zeros((SH, SW), np.float32)
    for i in range(20):
        a = rng3.random() * 360.0
        ln = (16 + 46 * rng3.random()) * S * (0.7 + 0.6 * f)
        p0 = burst_c
        p1 = (burst_c[0] + math.cos(math.radians(a)) * ln, burst_c[1] + math.sin(math.radians(a)) * ln)
        add_stroke(burst_acc, (SW, SH), np.array([p0, p1], np.float32),
                   path_taper(2, 4.2 * S, 0.5 * S, "end"))
    ink.paint_mask(gauss_blur(burst_acc, 0.8 * S), P["hot"], 0.8)

    # --- 8. 碎屑与墨点（成批累积，只做两三次合成） ---
    rng4 = np.random.default_rng(seed + 8100)
    dots_ink = np.zeros((SH, SW), np.float32)
    dots_white = np.zeros((SH, SW), np.float32)
    for i in range(80):
        x = SW * rng4.random()
        y = cx_y + (rng4.random() - 0.5) * wash_hh * 2.1
        r = (0.8 + 2.6 * rng4.random()) * S
        tgt = dots_ink if rng4.random() > 0.45 else dots_white
        add_stroke(tgt, (SW, SH), np.array([[x, y]], np.float32), [r * 2.2])
    ink.paint_mask(dots_ink, P["ink"], 0.55)
    ink.paint_mask(dots_white, P["white"], 0.60)
    # 碎块三角
    shard_fill = np.zeros((SH, SW), np.float32)
    for i in range(16):
        x = SW * (0.62 + 0.38 * rng4.random())
        y = cx_y + (rng4.random() - 0.5) * wash_hh * 1.7
        s = (4 + 9 * rng4.random()) * S
        a = rng4.random() * 360.0
        pts = []
        for k in range(3):
            aa = math.radians(a + 120 * k)
            pts.append((x + math.cos(aa) * s, y + math.sin(aa) * s))
        add_poly(shard_fill, (SW, SH), np.array(pts, np.float32))
        ink_line(ink, (SW, SH), np.array(pts + [pts[0]], np.float32), 1.8 * S, boil + i * 13,
                 wob=0.4 * S, passes=1, taper="none", alpha=0.6)
    ink.paint_mask(shard_fill, P["hot"], 0.5)

    return ink.resolve(w, h, grain=1.0, grain_seed=seed + 3)


# ----------------------------------------------------------------------------
# Attack 2 —— 方形蓝色矩阵爆炸
# ----------------------------------------------------------------------------

def build_attack2(frame, frames, seed, w, h, S):
    P = PAL[2]
    SW, SH = w * S, h * S
    ink = Ink(SW, SH); ink.ink = P["ink"]
    c = (SW * 0.5, SH * 0.5)
    f = frame / max(frames - 1, 1)
    phase = frame / frames
    boil = seed + frame * 5231

    # 方形能量前锋半边长（final px -> super）
    r_final = np.array([96, 150, 204, 246, 270, 282], np.float32)[frame]
    R = r_final * S
    shatter = frame >= 4

    # --- 1. 手绘稿纸网格 ---
    grid_from, grid_to = 26.0 * S, (w - 26.0) * S
    cells = 9
    grid_alpha = 0.28 + 0.22 * min(1.0, (frame + 1) / 3.0)
    for i in range(cells + 1):
        t = i / cells
        x = grid_from + (grid_to - grid_from) * t
        y = grid_from + (grid_to - grid_from) * t
        ink_line(ink, (SW, SH), np.array([[x, grid_from], [x, grid_to]], np.float32),
                 1.5 * S, boil + i * 7, wob=1.5 * S, passes=1, taper="none", alpha=grid_alpha)
        ink_line(ink, (SW, SH), np.array([[grid_from, y], [grid_to, y]], np.float32),
                 1.5 * S, boil + i * 7 + 311, wob=1.5 * S, passes=1, taper="none", alpha=grid_alpha)
    # 网格交点小十字
    for i in range(cells + 1):
        for j in range(cells + 1):
            x = grid_from + (grid_to - grid_from) * i / cells
            y = grid_from + (grid_to - grid_from) * j / cells
            s = 2.2 * S
            m = np.asarray(stroke_mask((SW, SH), [[x - s, y], [x + s, y]], [1.2 * S]), np.float32) / 255.0
            m = np.maximum(m, np.asarray(stroke_mask((SW, SH), [[x, y - s], [x, y + s]], [1.2 * S]), np.float32) / 255.0)
            ink.paint_mask(m, P["ink"], 0.20)

    # --- 2. 网格单元点火（按亮度分 4 档累积，统一水彩；单元随机缺角/留空） ---
    rng = np.random.default_rng(seed + 900)
    span = grid_to - grid_from
    cs = span / cells
    tier_masks = [np.zeros((SH, SW), np.float32) for _ in range(4)]
    notch_acc = np.zeros((SH, SW), np.float32)
    for i in range(cells):
        for j in range(cells):
            x0 = grid_from + i * cs
            y0 = grid_from + j * cs
            cxx, cyy = x0 + cs * 0.5, y0 + cs * 0.5
            d = max(abs(cxx - c[0]), abs(cyy - c[1]))
            if d > R * 0.94:
                continue
            lit = 1.0 - (d / max(R, 1.0)) * 0.60
            lit = float(np.clip(lit + rng.normal() * 0.20, 0.05, 1.0))
            if rng.random() < 0.16:      # 留空：矩阵里有灭掉的格
                continue
            tier = int(np.clip(lit * 3.99, 0, 3))
            pad = cs * (0.06 + 0.07 * rng.random())
            add_poly(tier_masks[tier], (SW, SH), np.array([
                (x0 + pad, y0 + pad), (x0 + cs - pad, y0 + pad),
                (x0 + cs - pad, y0 + cs - pad), (x0 + pad, y0 + cs - pad)], np.float32))
            # 随机削掉一角（四种角随机，避免所有格子长得一样）
            if rng.random() > 0.45:
                ck = rng.integers(0, 4)
                corners = [
                    [(x0 + cs * 0.58, y0), (x0 + cs, y0), (x0 + cs, y0 + cs * 0.38)],
                    [(x0 + cs * 0.42, y0), (x0, y0), (x0, y0 + cs * 0.38)],
                    [(x0 + cs * 0.58, y0 + cs), (x0 + cs, y0 + cs), (x0 + cs, y0 + cs * 0.62)],
                    [(x0 + cs * 0.42, y0 + cs), (x0, y0 + cs), (x0, y0 + cs * 0.62)],
                ]
                add_poly(notch_acc, (SW, SH), np.array(corners[ck], np.float32))
            # 单元内小方框墨线
            if rng.random() > 0.60:
                ink_line(ink, (SW, SH), np.array([[x0 + pad, y0 + pad], [x0 + cs - pad, y0 + pad],
                                                  [x0 + cs - pad, y0 + cs - pad], [x0 + pad, y0 + cs - pad],
                                                  [x0 + pad, y0 + pad]], np.float32),
                         1.5 * S, boil + i * 31 + j * 17, wob=0.9 * S, passes=1, taper="none", alpha=0.32)
    for ti in range(4):
        m = np.clip(tier_masks[ti] - notch_acc * 0.9, 0, 1)
        if ti < 2:
            alpha = 0.16 + 0.16 * ti
            col = mix(P["wash"], P["mid"], 0.15 + 0.3 * ti)
        else:
            alpha = 0.40 + 0.30 * (ti - 2)
            col = mix(P["mid"], P["hot"], 0.2 + 0.5 * (ti - 2))
        ink.wash(m, col, alpha=alpha, blur=1.5 * S, seed=boil + ti * 37, mottle=0.45, bleed=0.8)
        # 格子内部的笔触
        bfm = brush_field((SW, SH), m, 70 + 40 * ti, -34.0, 8 * S, 26 * S, 1.2 * S, 2.6 * S,
                          boil + ti * 53)
        ink.paint_mask(gauss_blur(bfm, 0.6 * S), shade(P["hot"] if ti >= 2 else P["mid"], 1.15), 0.30)

    # --- 3. 方形能量前锋（发光带：四段累积后统一水彩，墨线仍逐段） ---
    band_w = np.array([10, 15, 20, 23, 20, 14], np.float32)[frame] * S
    acc_outer = np.zeros((SH, SW), np.float32)
    acc_bright = np.zeros((SH, SW), np.float32)
    acc_white = np.zeros((SH, SW), np.float32)
    for k in range(4):
        hh = R
        hw = R
        # k: 0=top,1=right,2=bottom,3=left
        if k == 0:
            p0 = (c[0] - hw, c[1] - hh); p1 = (c[0] + hw, c[1] - hh)
        elif k == 1:
            p0 = (c[0] + hw, c[1] - hh); p1 = (c[0] + hw, c[1] + hh)
        elif k == 2:
            p0 = (c[0] + hw, c[1] + hh); p1 = (c[0] - hw, c[1] + hh)
        else:
            p0 = (c[0] - hw, c[1] + hh); p1 = (c[0] - hw, c[1] - hh)
        p0 = np.array(p0, np.float32); p1 = np.array(p1, np.float32)
        d = p1 - p0
        L = float(np.linalg.norm(d))
        if L < 1e-3:
            continue
        u = d / L
        from_gap = (frame - 3) * 0.16 if shatter else 0.0
        q0 = p0 + u * (L * from_gap)
        q1 = p1 - u * (L * (from_gap * 1.15))
        if np.linalg.norm(q1 - q0) < 8 * S:
            continue
        pts = path_wobble(np.vstack([np.linspace(q0[0], q1[0], 60),
                                     np.linspace(q0[1], q1[1], 60)]).T.astype(np.float32),
                          boil + k * 137, 1.4 * S)
        np.maximum(acc_outer, band_mask((SW, SH), pts, band_w * 1.9), out=acc_outer)
        np.maximum(acc_bright, band_mask((SW, SH), pts, band_w * 0.78), out=acc_bright)
        np.maximum(acc_white, band_mask((SW, SH), pts, band_w * 0.30), out=acc_white)
        # 双墨线
        for side in (-1.0, 1.0):
            tang = np.gradient(pts, axis=0)
            ln2 = np.linalg.norm(tang, axis=1, keepdims=True); ln2[ln2 < 1e-6] = 1.0
            tang = tang / ln2
            nrm = np.stack([-tang[:, 1], tang[:, 0]], axis=1)
            ep = pts + nrm * side * band_w * 0.95
            ink_line(ink, (SW, SH), ep, 3.0 * S, boil + k * 41 + int(side) + 100,
                     wob=1.6 * S, passes=2, taper="both", w_end=1.0 * S, alpha=0.85)
    ink.wash(acc_outer, P["mid"], alpha=0.40, blur=6 * S, seed=boil + 19, mottle=0.45, bleed=1.2)
    ink.wash(acc_bright, P["hot"], alpha=0.95, blur=1.2 * S, seed=boil + 23, mottle=0.26, bleed=0.7)
    ink.wash(acc_white, P["white"], alpha=0.95, blur=0.8 * S, seed=boil + 29, mottle=0.14, bleed=0.5)

    # --- 4. 四角方括号 ---
    br = 46.0 * S * (0.55 + 0.45 * f)
    for (sx, sy) in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        corner = np.array([c[0] + sx * R * 1.02, c[1] + sy * R * 1.02], np.float32)
        p1 = corner + np.array([-sx * br, 0], np.float32)
        p2 = corner + np.array([0, -sy * br], np.float32)
        ink_line(ink, (SW, SH), np.array([p1, corner, p2], np.float32), 6.0 * S,
                 boil + int(corner[0]) + int(corner[1]), wob=1.4 * S, passes=2,
                 taper="both", w_end=2.0 * S, alpha=0.9)

    # --- 5. 中心爆发（先铺放射笔触，再压机芯） ---
    core_r = np.array([30, 38, 44, 46, 42, 34], np.float32)[frame] * S
    rot = 360.0 * phase
    rng0 = np.random.default_rng(seed + 1100)
    burst = np.zeros((SH, SW), np.float32)
    for i in range(36):
        a = rng0.random() * 360.0
        r0 = core_r * (0.9 + 0.3 * rng0.random())
        r1 = core_r * (2.2 + 1.6 * rng0.random()) * (0.7 + 0.5 * f)
        p0 = (c[0] + math.cos(math.radians(a)) * r0, c[1] + math.sin(math.radians(a)) * r0)
        p1 = (c[0] + math.cos(math.radians(a)) * r1, c[1] + math.sin(math.radians(a)) * r1)
        add_stroke(burst, (SW, SH), np.array([p0, p1], np.float32),
                   path_taper(2, (4.5 + 4.0 * rng0.random()) * S, 0.5 * S, "end"))
    ink.wash(burst, P["hot"], alpha=0.34, blur=3.0 * S, seed=boil + 79, mottle=0.35, bleed=0.9)

    # --- 5b. 中心机芯（方形齿轮/光圈） ---
    # 中心实心方
    m = rect_mask((SW, SH), c, core_r * 0.62, soft=1.4 * S)
    ink.wash(m, P["core"], alpha=0.95, blur=1.6 * S, seed=boil + 77, mottle=0.2, bleed=0.6)
    ink_line(ink, (SW, SH), np.array([[c[0] - core_r * 0.62, c[1] - core_r * 0.62],
                                      [c[0] + core_r * 0.62, c[1] - core_r * 0.62],
                                      [c[0] + core_r * 0.62, c[1] + core_r * 0.62],
                                      [c[0] - core_r * 0.62, c[1] + core_r * 0.62],
                                      [c[0] - core_r * 0.62, c[1] - core_r * 0.62]], np.float32),
             3.6 * S, boil + 81, wob=1.0 * S, passes=2, taper="none", alpha=0.9)
    # 8 齿
    for t in range(8):
        a = rot + 45.0 * t
        rr0, rr1 = core_r * 0.66, core_r * (1.02 + 0.06 * math.sin(math.radians(a * 3)))
        p0 = (c[0] + math.cos(math.radians(a)) * rr0, c[1] + math.sin(math.radians(a)) * rr0)
        p1 = (c[0] + math.cos(math.radians(a)) * rr1, c[1] + math.sin(math.radians(a)) * rr1)
        ink_line(ink, (SW, SH), np.array([p0, p1], np.float32), 4.4 * S,
                 boil + t * 23, wob=0.6 * S, passes=1, taper="both", alpha=0.85)
    # 斜向十字
    for a in (45.0, 135.0):
        q0 = (c[0] + math.cos(math.radians(a + rot)) * core_r * 0.2,
              c[1] + math.sin(math.radians(a + rot)) * core_r * 0.2)
        q1 = (c[0] + math.cos(math.radians(a + rot)) * core_r * 0.55,
              c[1] + math.sin(math.radians(a + rot)) * core_r * 0.55)
        ink_line(ink, (SW, SH), np.array([q0, q1], np.float32), 2.2 * S,
                 boil + int(a), wob=0.4 * S, passes=1, taper="both", alpha=0.7)
    # 中心白热 + 外扩辉光
    ink.wash(circle_mask((SW, SH), c, core_r * 0.26, sigma=1.6 * S), P["white"],
             alpha=0.9, blur=2.2 * S, seed=boil + 91, mottle=0.1, bleed=0.6)
    ink.wash(circle_mask((SW, SH), c, core_r * 0.95, sigma=3.5 * S), P["hot"],
             alpha=0.26, blur=6 * S, seed=boil + 93, mottle=0.3, bleed=1.1)

    # --- 6. 碎裂：外飞小方 + 裂纹 ---
    if shatter:
        rng2 = np.random.default_rng(seed + 1300)
        frag_acc = np.zeros((SH, SW), np.float32)
        for i in range(30):
            a = rng2.random() * 360.0
            dist = R * (1.02 + 0.30 * rng2.random())
            x = c[0] + math.cos(math.radians(a)) * dist
            y = c[1] + math.sin(math.radians(a)) * dist
            s = (5 + 13 * rng2.random()) * S
            pts = np.array([(x - s, y - s), (x + s, y - s * 0.7), (x + s * 0.75, y + s)], np.float32)
            add_poly(frag_acc, (SW, SH), pts)
            ink_line(ink, (SW, SH), np.vstack([pts, pts[:1]]), 1.6 * S,
                     boil + i * 11, wob=0.4 * S, passes=1, taper="none", alpha=0.55)
        ink.paint_mask(frag_acc * 0.85, P["hot"], 0.55)
        # 从中心向外裂纹（只在最后一帧明显）
        if frame == frames - 1:
            for i in range(10):
                a = 36.0 * i + 13.0
                p0 = (c[0] + math.cos(math.radians(a)) * core_r,
                      c[1] + math.sin(math.radians(a)) * core_r)
                p1 = (c[0] + math.cos(math.radians(a)) * R * 1.02,
                      c[1] + math.sin(math.radians(a)) * R * 1.02)
                ink_line(ink, (SW, SH), np.array([p0, p1], np.float32), 2.6 * S,
                         boil + i * 41, wob=2.0 * S, passes=1, taper="end",
                         w_end=0.6 * S, alpha=0.55)

    # --- 7. 粒子 ---
    rng3 = np.random.default_rng(seed + 2000)
    part_w = np.zeros((SH, SW), np.float32)
    part_h = np.zeros((SH, SW), np.float32)
    for i in range(100):
        a = rng3.random() * 360.0
        r = R * (0.5 + 0.9 * rng3.random())
        x = c[0] + math.cos(math.radians(a)) * r
        y = c[1] + math.sin(math.radians(a)) * r
        s = (0.9 + 2.4 * rng3.random()) * S
        tgt = part_w if rng3.random() > 0.5 else part_h
        add_stroke(tgt, (SW, SH), np.array([[x, y]], np.float32), [s * 2.0])
    ink.paint_mask(part_w, P["white"], 0.62)
    ink.paint_mask(part_h, P["hot"], 0.48)

    return ink.resolve(w, h, grain=1.0, grain_seed=seed + 5)


# ----------------------------------------------------------------------------
# Attack 3 —— 金色激光攻击横截面
# ----------------------------------------------------------------------------

def build_attack3(frame, frames, seed, w, h, S):
    P = PAL[3]
    SW, SH = w * S, h * S
    ink = Ink(SW, SH); ink.ink = P["ink"]
    c = (SW * 0.5, SH * 0.5)
    f = frame / max(frames - 1, 1)
    phase = frame / frames
    boil = seed + frame * 3307

    # 半径（final px，画布半径 150）：外晕 / 主环带中心 / 熔核 / 环带宽
    r_out = np.array([124, 131, 136, 139, 136, 127], np.float32)[frame] * S
    r_band = np.array([95, 103, 109, 113, 109, 101], np.float32)[frame] * S
    r_core = np.array([31, 36, 41, 44, 40, 33], np.float32)[frame] * S
    band_w = np.array([24, 28, 33, 35, 33, 27], np.float32)[frame] * S
    rot = 360.0 * phase

    # --- 1. 外圈水彩光晕（放射状笔触合成一张 mask） ---
    halo = circle_mask((SW, SH), c, r_out, sigma=12 * S)
    halo = np.clip(halo * (0.75 + 0.35 * np.clip(noise2d(SH, SW, boil + 61, cells=5) + 1.0, 0, 2)), 0, 1)
    ink.wash(halo, P["wash"], alpha=0.42, blur=12 * S, seed=boil + 71, mottle=0.45, cells=6, bleed=1.5)
    # 放射状晕
    rng = np.random.default_rng(seed + 300)
    ray_acc = np.zeros((SH, SW), np.float32)
    for i in range(30):
        a = rng.random() * 360.0
        ln = r_out * (1.0 + 0.30 * rng.random())
        p0 = (c[0] + math.cos(math.radians(a)) * r_band * 0.95,
              c[1] + math.sin(math.radians(a)) * r_band * 0.95)
        p1 = (c[0] + math.cos(math.radians(a)) * ln, c[1] + math.sin(math.radians(a)) * ln)
        wd = (2.2 + 4.4 * rng.random()) * S
        add_stroke(ray_acc, (SW, SH), np.array([p0, p1], np.float32),
                   path_taper(2, wd, 0.3 * S, "end"))
    ink.wash(ray_acc, P["mid"], alpha=0.38, blur=2.6 * S, seed=boil + 73, mottle=0.38, bleed=0.9)

    # --- 2. 主环带（金色实心 + 排线） ---
    m_band = ring_mask((SW, SH), c, r_band, band_w, soft=1.6 * S)
    # 环带外缘不规则
    wob_ring = noise2d(SH, SW, boil + 83, cells=9, octaves=3)
    m_band = np.clip(m_band * (0.72 + 0.5 * np.clip(wob_ring * 0.5 + 0.8, 0, 2)), 0, 1)
    ink.wash(m_band, P["mid"], alpha=0.95, blur=1.8 * S, seed=boil + 91, mottle=0.42, cells=9, bleed=0.75)
    # 环带内的笔刷纹理（短笔触，比平行排线更像手绘）
    bfm = brush_field((SW, SH), m_band, 420, 52.0, 10 * S, 34 * S, 1.4 * S, 3.2 * S, boil + 97)
    ink.paint_mask(gauss_blur(bfm, 0.8 * S), shade(P["wash"], 0.80), 0.32)
    bfm2 = brush_field((SW, SH), m_band, 200, 12.0, 8 * S, 26 * S, 1.2 * S, 2.6 * S, boil + 99)
    ink.paint_mask(gauss_blur(bfm2, 0.7 * S), shade(P["hot"], 1.05), 0.26)

    # --- 3. 环带双墨线 ---
    for rr in (r_band - band_w * 0.52, r_band + band_w * 0.52):
        ink_line(ink, (SW, SH), path_arc(c, rr, 0, 360), 3.4 * S, boil + int(rr),
                 wob=2.0 * S, passes=2, taper="none", alpha=0.88)
    # 局部断开：把几段墨线抠掉，得到手绘"断笔"的感觉（短、细，只断墨线不断色块）
    rng2 = np.random.default_rng(seed + 700)
    for i in range(5):
        a0 = rng2.random() * 360.0
        rr = r_band + band_w * 0.52 * (1 if rng2.random() > 0.5 else -1)
        pts = path_arc(c, rr, a0, a0 + 4 + 6 * rng2.random(), 16)
        got = stroke_small((SW, SH), pts, [3.4 * S] * len(pts))
        if got:
            img, x0, y0 = got
            m = np.asarray(img, np.float32) / 255.0
            bh, bw = m.shape
            ink.a[y0:y0 + bh, x0:x0 + bw] *= (1.0 - m * 0.75)
    # 环带高光弧（亮色，走 mask 通道）
    hi_acc = np.zeros((SH, SW), np.float32)
    for a0, ln in ((200, 70), (20, 46)):
        add_stroke(hi_acc, (SW, SH), path_arc(c, r_band - band_w * 0.16, a0, a0 + ln, 60),
                   path_taper(60, 4.2 * S, 1.0 * S, "both"))
    ink.paint_mask(gauss_blur(hi_acc, 0.7 * S), P["white"], 0.80)

    # --- 4. 截面刻度环（横截面图的读数齿） ---
    ticks = 48
    r_t0, r_t1 = r_band + band_w * 0.60, r_band + band_w * 0.60 + 9 * S
    for i in range(ticks):
        a = rot * 0.35 + 360.0 * i / ticks
        long = (i % 4 == 0)
        rr1 = r_t1 + (5 * S if long else 0)
        p0 = (c[0] + math.cos(math.radians(a)) * r_t0, c[1] + math.sin(math.radians(a)) * r_t0)
        p1 = (c[0] + math.cos(math.radians(a)) * rr1, c[1] + math.sin(math.radians(a)) * rr1)
        ink_line(ink, (SW, SH), np.array([p0, p1], np.float32), (2.6 if long else 1.7) * S,
                 boil + i * 13, wob=0.5 * S, passes=1, taper="both", alpha=0.80)

    # --- 5. 光圈叶片（机构感，呼应参考里的齿轮；压淡以免抢掉熔核） ---
    blades = 6
    r_i0, r_i1 = r_band - band_w * 0.62, r_band - band_w * 1.35
    for i in range(blades):
        a0 = rot + 360.0 * i / blades
        a1 = a0 + 360.0 / blades * 0.78
        pts = []
        for t in np.linspace(0, 1, 22):
            a = math.radians(a0 + (a1 - a0) * t)
            rr = r_i0 + (r_i1 - r_i0) * t
            pts.append((c[0] + math.cos(a) * rr, c[1] + math.sin(a) * rr))
        ink_line(ink, (SW, SH), np.array(pts, np.float32), 2.2 * S,
                 boil + i * 31, wob=1.0 * S, passes=1, taper="both", alpha=0.42)

    # --- 6. 内环 ---
    ink_line(ink, (SW, SH), path_arc(c, r_i1 * 0.98, 0, 360), 3.0 * S,
             boil + 131, wob=1.8 * S, passes=2, taper="none", alpha=0.82)
    # 内环排线（暗部）
    m_inner = ring_mask((SW, SH), c, r_i1 * 0.80, band_w * 0.9, soft=1.4 * S)
    hm2 = hatch(m_inner, (SW, SH), -40, 5.5 * S, 1.5 * S, boil + 137)
    ink.paint_mask(gauss_blur(hm2, 0.9 * S), shade(P["wash"], 0.65), 0.26)

    # --- 7. 熔核 ---
    core_m = circle_mask((SW, SH), c, r_core, sigma=2.2 * S)
    core_m = np.clip(core_m * (0.82 + 0.4 * np.clip(noise2d(SH, SW, boil + 149, cells=7) + 1.0, 0, 2)), 0, 1)
    ink.wash(core_m, mix(P["hot"], P["core"], 0.55), alpha=0.85, blur=2.0 * S,
             seed=boil + 151, mottle=0.3, cells=8, bleed=0.6)
    ink_line(ink, (SW, SH), path_arc(c, r_core * 1.04, 0, 360), 2.6 * S,
             boil + 157, wob=1.4 * S, passes=2, taper="none", alpha=0.80)
    # 核心放射裂纹（细一点，别做成风车叶片）
    rng3 = np.random.default_rng(seed + 1700)
    for i in range(9):
        a = 40.0 * i + 9.0 + rng3.normal() * 5
        p0 = (c[0] + math.cos(math.radians(a)) * r_core * 0.55,
              c[1] + math.sin(math.radians(a)) * r_core * 0.55)
        p1 = (c[0] + math.cos(math.radians(a)) * r_band * (0.78 + 0.12 * rng3.random()),
              c[1] + math.sin(math.radians(a)) * r_band * (0.78 + 0.12 * rng3.random()))
        ink_line(ink, (SW, SH), np.array([p0, p1], np.float32), (1.6 + 1.6 * rng3.random()) * S,
                 boil + i * 47, wob=1.6 * S, passes=1, taper="end", w_end=0.4 * S, alpha=0.52)
    # 核心白点
    ink.wash(circle_mask((SW, SH), c, r_core * 0.30, sigma=1.2 * S), P["white"],
             alpha=0.95, blur=1.6 * S, seed=boil + 163, mottle=0.08, bleed=0.5)

    # --- 8. 火花与墨点（成批） ---
    rng4 = np.random.default_rng(seed + 2100)
    dots_w = np.zeros((SH, SW), np.float32)
    dots_i = np.zeros((SH, SW), np.float32)
    for i in range(90):
        a = rng4.random() * 360.0
        r = r_band * (0.9 + 0.75 * rng4.random())
        x = c[0] + math.cos(math.radians(a)) * r
        y = c[1] + math.sin(math.radians(a)) * r
        s = (0.9 + 2.6 * rng4.random()) * S
        tgt = dots_w if rng4.random() > 0.55 else dots_i
        add_stroke(tgt, (SW, SH), np.array([[x, y]], np.float32), [s * 2.0])
    ink.paint_mask(dots_w, P["white"], 0.62)
    ink.paint_mask(dots_i, P["ink"], 0.50)

    return ink.resolve(w, h, grain=1.0, grain_seed=seed + 7)


# ----------------------------------------------------------------------------
# 配置与导出
# ----------------------------------------------------------------------------

EFFECTS = {
    1: dict(name="Attack1", frames=6, w=2000, h=100, S=3, ppu=10, fps=14,
            builder=build_attack1, title="粗激光破坏光线",
            desc="横向贯通屏幕的粗激光：水彩光晕 + 墨线勾边 + 白热芯 + 手绘齿轮与碎屑"),
    2: dict(name="Attack2", frames=6, w=600, h=600, S=3, ppu=10, fps=14,
            builder=build_attack2, title="方形蓝色矩阵爆炸",
            desc="方形矩阵能量场：稿纸网格 + 单元点火 + 方形发光前锋 + 四角方括号 + 碎裂"),
    3: dict(name="Attack3", frames=6, w=300, h=300, S=4, ppu=30, fps=14,
            builder=build_attack3, title="金色激光攻击横截面",
            desc="激光束的迎面截面：同心环带 + 截面刻度 + 光圈叶片 + 熔核裂纹（10x10 世界单位不变）"),
}


def generate(only, out_root, seed, quiet=False):
    made = []
    for key in sorted(EFFECTS):
        cfg = EFFECTS[key]
        if only and key not in only:
            continue
        sub = os.path.join(out_root, cfg["name"])
        os.makedirs(sub, exist_ok=True)
        t0 = time.time()
        for fr in range(cfg["frames"]):
            img = cfg["builder"](fr, cfg["frames"], seed + key * 100003, cfg["w"], cfg["h"], cfg["S"])
            fp = os.path.join(sub, "%s_HD_%02d.png" % (cfg["name"], fr))
            img.save(fp, "PNG", optimize=True)
            made.append(fp)
            if not quiet:
                print("  [%s] frame %d/%d -> %s (%.2fs)" %
                      (cfg["name"], fr + 1, cfg["frames"], os.path.basename(fp), time.time() - t0))
    return made


def contact_sheet(out_root, path, only=None, bg="#F3EEE4", dark=False):
    rows = []
    for key in sorted(EFFECTS):
        cfg = EFFECTS[key]
        if only and key not in only:
            continue
        sub = os.path.join(out_root, cfg["name"])
        tiles = []
        for fr in range(cfg["frames"]):
            fp = os.path.join(sub, "%s_HD_%02d.png" % (cfg["name"], fr))
            if not os.path.exists(fp):
                continue
            im = Image.open(fp).convert("RGBA")
            # 缩放到目标长边
            maxw = 300 if key != 1 else 620
            k = min(maxw / im.width, 150 / im.height if key == 1 else 1e9)
            if key != 1:
                k = maxw / im.width
            nw, nh = max(1, int(im.width * k)), max(1, int(im.height * k))
            im = im.resize((nw, nh), Image.LANCZOS)
            tiles.append(im)
        if tiles:
            rows.append(tiles)

    pad = 10
    col_w = []
    total_w = 0
    for tiles in rows:
        row_w = sum(t.width for t in tiles) + pad * (len(tiles) + 1)
        total_w = max(total_w, row_w)
        col_w.append(row_w)
    total_h = sum(max(t.height for t in tiles) for tiles in rows) + pad * (len(rows) + 1)
    bgc = (18, 18, 22, 255) if dark else tuple(int(bg[i:i + 2], 16) for i in (1, 3, 5)) + (255,)
    sheet = Image.new("RGBA", (total_w, total_h), bgc)
    y = pad
    for tiles in rows:
        row_h = max(t.height for t in tiles)
        x = pad
        for t in tiles:
            sheet.alpha_composite(t, (x, y + (row_h - t.height) // 2))
            x += t.width + pad
        y += row_h + pad
    sheet.save(path, "PNG", optimize=True)
    return path


def write_manifest(out_root, made, seed, extra=None, dest_dir=None):
    files = []
    for fp in made:
        rel = os.path.relpath(fp, out_root).replace("\\", "/")
        files.append({"path": rel, "bytes": os.path.getsize(fp)})
    doc = {
        "generator": "Tools/VfxGen/boss_attack_handdrawn.py",
        "seed": seed,
        "style": "hand-drawn (抖墨线 + 排线 + 水彩晕染 + 纸纹, 每帧重画 boil)",
        "effects": {str(k): {kk: vv for kk, vv in EFFECTS[k].items() if kk != "builder"}
                    for k in EFFECTS},
        "files": files,
        "totalBytes": sum(f["bytes"] for f in files),
    }
    if extra:
        doc.update(extra)
    mp = os.path.join(dest_dir or out_root, "manifest.json")
    with open(mp, "w", encoding="utf-8") as fh:
        json.dump(doc, fh, ensure_ascii=False, indent=2)
    return mp


def main(argv=None):
    ap = argparse.ArgumentParser(
        description="Boss Attack 2D 手绘特效生成器（输出 PNG 序列帧，供 Unity 作为 Sprite 导入）")
    ap.add_argument("--out", default="Assets/Art/Boss/BossAttack/2D_HandDrawn",
                    help="输出目录（项目内相对路径或绝对路径）")
    ap.add_argument("--project", default=None, help="项目根目录（默认按脚本位置推断）")
    ap.add_argument("--only", nargs="*", type=int, default=None,
                    help="只生成指定编号（1 2 / 3），默认全部")
    ap.add_argument("--seed", type=int, default=20260214, help="随机种子（决定手绘抖动）")
    ap.add_argument("--sheet", action="store_true", help="额外输出审阅用接触表")
    ap.add_argument("--sheet-only", action="store_true", help="只重建接触表（复用已有 PNG）")
    ap.add_argument("--preview-out", default=None,
                    help="接触表/清单输出目录（默认脚本旁的 previews/；不要放进 Assets，否则会进包体）")
    ap.add_argument("--no-manifest", action="store_true", help="不写 manifest.json")
    ap.add_argument("--quiet", action="store_true")
    args = ap.parse_args(argv)

    root = args.project
    if root is None:
        here = os.path.dirname(os.path.abspath(__file__))
        root = os.path.abspath(os.path.join(here, "..", ".."))
    out = args.out if os.path.isabs(args.out) else os.path.join(root, args.out)
    out = os.path.abspath(out)
    os.makedirs(out, exist_ok=True)

    pdir = None
    if args.preview_out:
        pdir = args.preview_out if os.path.isabs(args.preview_out) else os.path.join(root, args.preview_out)
    if not pdir:
        # 默认放在脚本旁边的 previews/，不要落进 Assets（那会被 Unity 当贴图导进包体）
        pdir = os.path.join(os.path.dirname(os.path.abspath(__file__)), "previews")
    pdir = os.path.abspath(pdir)
    os.makedirs(pdir, exist_ok=True)

    extra = {}
    if args.sheet_only:
        if not args.only:
            print("接触表: %s" % contact_sheet(out, os.path.join(pdir, "_preview_paper.png"), None, dark=False))
            print("接触表: %s" % contact_sheet(out, os.path.join(pdir, "_preview_dark.png"), None, dark=True))
        else:
            print("接触表: %s" % contact_sheet(out, os.path.join(pdir, "_preview_paper.png"), args.only, dark=False))
            print("接触表: %s" % contact_sheet(out, os.path.join(pdir, "_preview_dark.png"), args.only, dark=True))
        return 0

    print("输出目录: %s" % out)
    t0 = time.time()
    made = generate(args.only, out, args.seed, quiet=args.quiet)
    print("生成 %d 张，用时 %.1fs" % (len(made), time.time() - t0))

    if args.sheet:
        s1 = contact_sheet(out, os.path.join(pdir, "_preview_paper.png"), args.only, dark=False)
        s2 = contact_sheet(out, os.path.join(pdir, "_preview_dark.png"), args.only, dark=True)
        print("接触表: %s" % s1)
        print("接触表: %s" % s2)
        extra["previews"] = [os.path.basename(s1), os.path.basename(s2)]

    if not args.no_manifest:
        mp = write_manifest(out, made, args.seed, extra, dest_dir=pdir)
        print("清单: %s" % mp)

    print("完成。")
    return 0


if __name__ == "__main__":
    sys.exit(main())
