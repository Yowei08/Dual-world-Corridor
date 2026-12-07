"""
make_hud_nohp.py —— 把血条皮肤图里"烤死"的 HP 数字擦掉，生成派生图。

背景：PlayerHudColdEmpty.png / PlayerHudWarmEmpty.png 上画着静态的 "HP 3/3"，
数字永远不会变。运行时要在同一位置叠一个动态 Text，所以先把这行字从图里擦干净，
原始美术图不动（输出 <原名>_NoHP.png）。

做法：**按颜色挑出文字笔画再擦**，不用矩形一刀切 —— 暖色版的头像花环正好贴着
文字左边，矩形擦会啃掉花环。流程：
  ① 在"电池上方 / 头像右侧"的区域里，按各自肤色挑出文字像素
  ② 膨胀 2px 去掉抗锯齿毛边
  ③ 只把这些像素的 alpha 清零

用法：
  python make_hud_nohp.py <Resources/UI 目录>
"""

import os
import sys
import numpy as np
from PIL import Image

# 每张皮肤：文字的判定区域（比例）+ 文字颜色判定
SKINS = {
    "PlayerHudColdEmpty.png": dict(
        region=(0.52, 0.14, 0.95, 0.35),
        # 冷色是灰字：三个通道接近、亮度中等
        kind="grey",
    ),
    "PlayerHudWarmEmpty.png": dict(
        region=(0.52, 0.14, 0.95, 0.35),
        # 暖色是金字：偏橙、R 明显高于 B
        kind="gold",
    ),
}

DILATE = 2   # 膨胀像素，吃掉描边/抗锯齿


def dilate(mask, r):
    out = mask.copy()
    for dy in range(-r, r + 1):
        for dx in range(-r, r + 1):
            if dx == 0 and dy == 0:
                continue
            out |= np.roll(np.roll(mask, dy, axis=0), dx, axis=1)
    return out


def erase(src_path, region, kind):
    im = Image.open(src_path).convert("RGBA")
    a = np.array(im)
    h, w = a.shape[:2]

    R = a[:, :, 0].astype(int)
    G = a[:, :, 1].astype(int)
    B = a[:, :, 2].astype(int)
    A = a[:, :, 3].astype(int)

    if kind == "grey":
        spread = np.maximum(np.maximum(R, G), B) - np.minimum(np.minimum(R, G), B)
        textish = (A > 40) & (spread < 30) & (R > 60) & (R < 190)
    else:
        # 暖色：只要"偏暖且不是绿"就算文字（金字、包括描边和被压暗的边缘）。
        # 花环是绿/白，不会被选中；文字框内实测只有 96 个绿像素，会原样保留。
        textish = (A > 15) & ((R - B) > 18) & (R > 110)

    x0, y0, x1, y1 = (int(region[0] * w), int(region[1] * h), int(region[2] * w), int(region[3] * h))
    region_mask = np.zeros_like(textish)
    region_mask[y0:y1, x0:x1] = True

    target = textish & region_mask
    before = int(target.sum())

    if before == 0:
        print("跳过（区域里没找到文字像素）:", os.path.basename(src_path))
        return None

    target = dilate(target, DILATE) & region_mask

    a[target, 3] = 0
    out = Image.fromarray(a, "RGBA")

    dst_path = src_path[:-4] + "_NoHP.png"
    out.save(dst_path)

    ys, xs = np.where(target)
    print("erase %-26s 文字像素=%d 擦除后框=(%d,%d)-(%d,%d) → %s"
          % (os.path.basename(src_path), before, xs.min(), ys.min(), xs.max(), ys.max(),
             os.path.basename(dst_path)))
    return dst_path


def main():
    folder = sys.argv[1] if len(sys.argv) > 1 else "."

    for name, cfg in SKINS.items():
        src = os.path.join(folder, name)
        if not os.path.exists(src):
            print("跳过（不存在）:", src)
            continue
        erase(src, cfg["region"], cfg["kind"])


if __name__ == "__main__":
    main()
