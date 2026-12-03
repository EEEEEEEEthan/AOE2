#!/usr/bin/env python3
"""生成项目自建的体素单位/建筑 .vox（MagicaVoxel 格式），供表现层解析渲染。

不读取任何原作素材；模型全部由本脚本用方块拼出。调色板索引 1 是阵营色占位，
渲染时会被替换成己方/敌方队伍色。
"""

from __future__ import annotations

import struct
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "assets" / "vox"

PALETTE = {
    1: (220, 60, 50),     # 阵营色占位（渲染时替换）
    2: (220, 174, 132),   # 肤色
    3: (107, 71, 41),     # 木材
    4: (46, 46, 52),      # 深色布
    5: (61, 128, 51),     # 叶绿
    6: (140, 140, 150),   # 石
    7: (153, 61, 46),     # 瓦顶红
    8: (178, 184, 196),   # 钢
    9: (230, 230, 230),   # 白
    10: (200, 164, 77),   # 金
    11: (120, 80, 40),    # 马棕
    12: (186, 154, 98),   # 驼褐
    13: (74, 48, 28),     # 深木
    14: (232, 124, 32),   # 火橙
    15: (58, 60, 66),     # 枪铁
    16: (226, 214, 190),  # 帆布
    17: (120, 60, 140),   # 僧袍
    18: (160, 32, 32),    # 深红旗
    19: (198, 168, 118),  # 茅草/兽皮顶
    20: (148, 118, 78),   # 风化原木
    21: (92, 58, 32),     # 树皮/绳
    22: (200, 48, 40),    # 浆果红
    23: (210, 178, 96),   # 茅草黄
    24: (72, 68, 70),     # 瓦深灰
    25: (228, 220, 204),  # 白墙
    26: (236, 170, 64),   # 暖光
}


def box(voxels, x0, x1, y0, y1, z0, z1, color):
    for x in range(x0, x1 + 1):
        for y in range(y0, y1 + 1):
            for z in range(z0, z1 + 1):
                voxels[(x, y, z)] = color


def put(voxels, x, y, z, color):
    voxels[(x, y, z)] = color


def 原木柱(voxels, x, y, z0, z1, 粗=1):
    """粗原木立柱，略不规则。"""
    box(voxels, x, x + 粗, y, y + 粗, z0, z1, 20)
    put(voxels, x, y, z1, 21)
    if 粗 >= 1:
        put(voxels, x + 粗, y + 粗, (z0 + z1) // 2, 13)


def 人字坡顶(voxels, x0, x1, y0, y1, 檐高, 脊高, 顶色, 檐色):
    """沿 Y 向的人字坡顶；檐边铺阵营色布条。"""
    半宽 = (x1 - x0) / 2.0
    中线 = (x0 + x1) / 2.0
    for x in range(x0, x1 + 1):
        距 = abs(x - 中线) / max(半宽, 1.0)
        z顶 = int(round(脊高 - 距 * (脊高 - 檐高)))
        for y in range(y0, y1 + 1):
            put(voxels, x, y, z顶, 顶色)
            if z顶 - 1 >= 檐高:
                put(voxels, x, y, z顶 - 1, 顶色)
        put(voxels, x, y0, 檐高, 檐色)
        put(voxels, x, y1, 檐高, 檐色)
        if x in (x0, x1):
            for y in range(y0, y1 + 1):
                put(voxels, x, y, 檐高, 檐色)


def 贴体素(目标, 源, ox=0, oy=0, oz=0):
    for (x, y, z), color in 源.items():
        目标[(x + ox, y + oy, z + oz)] = color


def _噪声(n: int) -> int:
    n = (n ^ (n >> 16)) * 0x45D9F3B
    n = (n ^ (n >> 16)) * 0x45D9F3B
    return (n ^ (n >> 16)) & 0x7FFFFFFF


def _兽皮色(x: int, y: int, z: int) -> int:
    """兽皮色：以 19 为主，偶发浅驼，避免花斑。"""
    h = _噪声(x * 73856093 ^ y * 19349663 ^ z * 83492791)
    return 12 if (h % 11) == 0 else 19


def _搭兽皮顶(x最大, y最大, 柱列x, 柱列y, 柱顶=14, 檐高=14, 脊基=18, 端内收=4):
    """兽皮脊顶共用：柱 + 满铺顶 + 两端内倾三角 + 阵营色檐。"""
    v = {}
    中线 = x最大 * 0.5
    半宽 = max(x最大 * 0.5, 1.0)
    for x in 柱列x:
        for y in 柱列y:
            原木柱(v, x, y, 0, 柱顶, 1)
            box(v, x, min(x + 1, x最大), y, min(y + 1, y最大), 0, 0, 13)
    for y in 柱列y:
        box(v, 0, x最大, y, min(y + 1, y最大), 柱顶, 柱顶, 20)

    for y in range(0, y最大 + 1):
        脊高 = 脊基 + (_噪声(y * 97 + 11) % 2)
        for x in range(0, x最大 + 1):
            t = abs(x - 中线) / 半宽
            圆 = 1.0 - (t ** 1.35)
            z顶 = int(round(檐高 + 圆 * (脊高 - 檐高)))
            if (_噪声(x * 131 + y * 17) % 9) == 0 and t < 0.4:
                z顶 += 1
            for dz in (0, -1):
                zz = z顶 + dz
                if zz < 檐高:
                    continue
                put(v, x, y, zz, _兽皮色(x, y, zz))
            if x in (0, x最大) or t > 0.9:
                put(v, x, y, 檐高, 1)

    高差 = max(脊基 - 檐高, 1)
    for 端y, 朝向 in ((0, 1), (y最大, -1)):
        for x in range(0, x最大 + 1):
            put(v, x, 端y, 檐高, 1)
            put(v, x, 端y, 檐高 + 1, _兽皮色(x, 端y, 檐高 + 1))
        for z in range(檐高 + 1, 脊基 + 1):
            th = (z - 檐高) / float(高差)
            yy = int(round(端y + 朝向 * th * 端内收))
            yy = max(0, min(y最大, yy))
            半 = 半宽 * max(0.18, 1.0 - th * 0.92)
            x0 = max(0, int(round(中线 - 半)))
            x1 = min(x最大, int(round(中线 + 半)))
            yy_prev = int(round(端y + 朝向 * max(0, z - 1 - 檐高) / float(高差) * 端内收))
            yy_prev = max(0, min(y最大, yy_prev))
            for x in range(x0, x1 + 1):
                put(v, x, yy, z, _兽皮色(x, yy, z))
                if yy != yy_prev:
                    put(v, x, yy_prev, z, _兽皮色(x, yy_prev, z))
    return v


def 搭棚(ox=0, oy=0, oz=0, 横放=False):
    """零件：兽皮棚 1×2（16×32）/横放 2×1。柱贴格边；顶盖柱且不越 tile。独立资产，组装进城镇中心。"""
    # 柱贴 1×2 tile 边界：短边 x=0/14，长向 y=0、格缝 15、末端 30
    v = _搭兽皮顶(
        x最大=15, y最大=31,
        柱列x=(0, 14), 柱列y=(0, 15, 30),
    )
    if 横放:
        v = {(y, x, z): c for (x, y, z), c in v.items()}
    if ox or oy or oz:
        out = {}
        贴体素(out, v, ox, oy, oz)
        return out
    return v


def 搭浆果桶():
    """零件：棚下浆果桶（独立 .vox；组装进城镇中心完整 mesh）。"""
    v = {}
    box(v, 0, 2, 0, 2, 0, 2, 21)
    box(v, 0, 2, 0, 2, 3, 4, 22)
    put(v, 1, 1, 4, 22)
    return v


def 搭野草():
    """零件：地上野草簇（独立 .vox；组装进城镇中心完整 mesh）。"""
    v = {}
    box(v, 0, 1, 0, 1, 0, 2, 5)
    put(v, 0, 1, 2, 5)
    return v


def build_villager():
    v = {}
    box(v, 1, 3, 1, 2, 0, 1, 4)
    box(v, 1, 3, 1, 3, 2, 4, 1)
    box(v, 0, 0, 1, 2, 2, 4, 2)
    box(v, 4, 4, 1, 2, 2, 4, 2)
    box(v, 1, 3, 1, 3, 5, 6, 2)
    box(v, 1, 3, 1, 3, 7, 7, 1)
    return v


def build_soldier():
    v = {}
    box(v, 1, 3, 1, 2, 0, 2, 4)
    box(v, 1, 3, 1, 3, 3, 5, 8)
    box(v, 1, 3, 1, 3, 3, 3, 1)
    box(v, 0, 0, 1, 2, 3, 4, 8)
    box(v, 4, 4, 1, 2, 3, 4, 8)
    box(v, 1, 3, 1, 3, 6, 7, 2)
    box(v, 1, 3, 1, 3, 8, 8, 1)
    box(v, 5, 5, 1, 1, 0, 9, 3)
    box(v, 5, 5, 1, 1, 10, 10, 8)
    return v


def build_tree():
    v = {}
    box(v, 2, 3, 2, 3, 0, 3, 3)
    box(v, 1, 4, 1, 4, 3, 5, 5)
    box(v, 0, 5, 0, 5, 5, 6, 5)
    box(v, 1, 4, 1, 4, 7, 7, 5)
    return v


def build_town_center():
    v = {}
    box(v, 0, 6, 0, 6, 0, 1, 6)
    for x in range(7):
        for y in range(7):
            if x in (0, 6) or y in (0, 6):
                box(v, x, x, y, y, 1, 4, 6)
    box(v, 0, 6, 0, 6, 5, 5, 7)
    box(v, 1, 5, 1, 5, 6, 6, 7)
    box(v, 3, 3, 0, 0, 1, 2, 1)
    box(v, 0, 6, 3, 3, 4, 4, 10)
    return v


# 建筑按 1 格 = 16 体素建模，尺寸贴合 BuildingTypes 的占地，渲染时按 1/16 缩放即与 footprint 对齐。
# 城镇中心（暗黑时代）iso 方位，4×4 占地原生精细：
#   相机在 +X+Y+Z：Y 小=远(12 点)，Y 大=近(6 点空地)
#   12 点：2×2 主楼高台（移动阻挡主体）
#   9 / 3 点：各 1×2 同款棚（复用 搭棚）
#   主楼顶：复用 搭棚(横放=True)（32×16，与满铺 2×2 甲板同宽）
#   6 点：空地
def _绕点逆时针90(源, cx, cy):
    """水平面绕 (cx,cy) 逆时针 90°（z 不变）。"""
    out = {}
    for (x, y, z), color in 源.items():
        dx, dy = x - cx, y - cy
        out[(int(round(cx - dy)), int(round(cy + dx)), z)] = color
    return out


def _绕点旋转180(源, cx, cy):
    """水平面绕 (cx,cy) 旋转 180°（z 不变）。"""
    out = {}
    for (x, y, z), color in 源.items():
        out[(int(round(2 * cx - x)), int(round(2 * cy - y)), z)] = color
    return out


def build_town_center_hall():
    """运行时城镇中心：零件（棚/浆果桶/野草/主楼）组装成一块完整 mesh。"""
    v = {}
    # —— 零件组装（棚、桶、草均为独立可导出资产）——
    # 左棚 格 (0,2)-(0,3)
    贴体素(v, 搭棚(), 0, 32, 0)
    贴体素(v, 搭浆果桶(), 4, 40, 0)
    贴体素(v, 搭浆果桶(), 9, 52, 0)
    # 右棚 格 (3,0)-(3,1)
    贴体素(v, 搭棚(), 48, 0, 0)
    贴体素(v, 搭浆果桶(), 52, 8, 0)
    贴体素(v, 搭浆果桶(), 57, 20, 0)
    # 地上野草（6 点空地一带）
    for gx, gy in ((24, 50), (32, 54), (40, 58), (28, 48)):
        贴体素(v, 搭野草(), gx, gy, 0)

    # 12 点主楼：占格 (0,0)-(1,1) 满铺 32×32；一层高度对齐两侧棚（柱顶/檐高=14）
    mx0, my0 = 0, 0
    边0, 边1 = mx0, mx0 + 31  # 0..31 = 满 2 格
    一层 = 14  # 与 搭棚 柱顶/檐高一致：甲板顶面
    柱顶z = 一层 - 1
    梁下, 梁上 = 一层 - 2, 一层 - 1
    板下, 板上 = 一层 - 1, 一层
    台面 = 一层 + 1  # 栏杆/道具/顶棚落点
    主楼 = {}
    for x, y in (
        (边0 + 1, 边0 + 1), (边1 - 2, 边0 + 1),
        (边0 + 1, 边1 - 2), (边1 - 2, 边1 - 2),
    ):
        原木柱(主楼, x, y, 0, 柱顶z, 2)
        box(主楼, max(边0, x - 1), min(边1, x + 3), max(边0, y - 1), min(边1, y + 3), 0, 1, 13)
    for x, y in (
        (mx0 + 15, 边0 + 1), (边0 + 1, my0 + 15),
        (边1 - 2, my0 + 15), (mx0 + 15, 边1 - 2),
    ):
        原木柱(主楼, x, y, 0, 柱顶z, 1)
    for t in range(0, 柱顶z - 2):
        put(主楼, 边0 + 3 + t, 边0 + 2, 2 + t, 21)
        put(主楼, 边1 - 3 - t, 边0 + 2, 2 + t, 21)
        put(主楼, 边0 + 3 + t, 边1 - 2, 2 + t, 21)
        put(主楼, 边1 - 3 - t, 边1 - 2, 2 + t, 21)
    box(主楼, 边0, 边1, 边0 + 1, 边0 + 2, 梁下, 梁上, 13)
    box(主楼, 边0, 边1, 边1 - 2, 边1 - 1, 梁下, 梁上, 13)
    box(主楼, 边0 + 1, 边0 + 2, 边0, 边1, 梁下, 梁上, 13)
    box(主楼, 边1 - 2, 边1 - 1, 边0, 边1, 梁下, 梁上, 13)
    for y in range(边0, 边1 + 1):
        色 = 3 if (y % 2 == 0) else 20
        box(主楼, 边0, 边1, y, y, 板下, 板下, 色)
    box(主楼, 边0, 边1, 边0, 边1, 板上, 板上, 3)

    for x in range(边0, 边1 + 1):
        if mx0 + 7 <= x <= mx0 + 12:  # 直梯口
            continue
        h = 台面 + 1 + ((x * 3) % 4)
        box(主楼, x, x, 边1, 边1, 台面, h, 20)
        put(主楼, x, 边1, h, 21)
    for x in range(边0, 边1 + 1):
        box(主楼, x, x, 边0, 边0, 台面, 台面 + 1 + ((x * 5) % 3), 20)
    for y in range(边0 + 1, 边1):
        box(主楼, 边0, 边0, y, y, 台面, 台面 + 1 + ((y * 2) % 3), 20)
        box(主楼, 边1, 边1, y, y, 台面, 台面 + 1 + ((y * 7) % 4), 20)

    box(主楼, mx0 + 6, mx0 + 13, my0 + 20, my0 + 27, 台面, 台面, 9)
    put(主楼, mx0 + 6, my0 + 20, 台面, 11)
    put(主楼, mx0 + 13, my0 + 27, 台面, 11)
    box(主楼, mx0 + 18, mx0 + 26, my0 + 18, my0 + 26, 台面, 台面, 11)
    put(主楼, mx0 + 18, my0 + 18, 台面, 13)
    for sx, sy in ((mx0 + 8, my0 + 22), (mx0 + 12, my0 + 25)):
        box(主楼, sx, sx + 2, sy, sy + 2, 台面, 台面 + 3, 16)
        put(主楼, sx + 1, sy + 1, 台面 + 3, 12)
    box(主楼, mx0 + 20, mx0 + 25, my0 + 21, my0 + 26, 台面, 台面 + 2, 21)

    # 直梯：贴高台近缘（+Y）；略偏左；顶端齐甲板
    梯y = 边1 - 1
    梯左, 梯右 = mx0 + 8, mx0 + 11
    for z in range(0, 台面):
        put(主楼, 梯左, 梯y, z, 20)
        put(主楼, 梯右, 梯y, z, 20)
        put(主楼, 梯左, 梯y + 1 if 梯y + 1 <= 边1 else 梯y, z, 13)
        put(主楼, 梯右, 梯y + 1 if 梯y + 1 <= 边1 else 梯y, z, 13)
        if z % 2 == 0:
            box(主楼, 梯左, 梯右, 梯y, 梯y, z, z, 3)
            put(主楼, 梯左, 梯y, z, 13)
            put(主楼, 梯右, 梯y, z, 13)

    # 顶棚：复用兽皮棚零件横放，贴远缘落在甲板上（长轴 32 与甲板同宽）
    贴体素(主楼, 搭棚(横放=True), mx0, my0, 台面)

    cx, cy = mx0 + 15.5, my0 + 15.5
    旋转后 = _绕点旋转180(_绕点逆时针90(主楼, cx, cy), cx, cy)
    for (x, y, z), color in 旋转后.items():
        if 0 <= x <= 63 and 0 <= y <= 63:
            v[(x, y, z)] = color
    return v


def _茅草色(x: int, y: int, z: int) -> int:
    """灰褐厚茅草（对照封建/城堡原作，忌亮黄）。"""
    h = _噪声(x * 91 ^ y * 57 ^ z * 13)
    if (h % 9) == 0:
        return 12
    if (h % 5) == 0:
        return 20
    if (h % 7) == 0:
        return 21
    return 19


def _瓦色(x: int, y: int, z: int) -> int:
    """东亚灰/蓝瓦：深灰为主，偶发青灰钢色。"""
    h = _噪声(x * 41 ^ y * 73 ^ z * 19)
    if (h % 6) == 0:
        return 8
    if (h % 5) == 0:
        return 15
    return 24


def _深檐色(x: int, y: int, z: int) -> int:
    """城堡深褐茅草/木瓦顶。"""
    h = _噪声(x * 53 ^ y * 97 ^ z * 29)
    if (h % 6) == 0:
        return 21
    if (h % 5) == 0:
        return 3
    return 13


def _钩饰(v, x: int, y: int, z: int):
    put(v, x, y, z, 13)
    put(v, x, y, z + 1, 13)
    put(v, x - 1, y, z + 1, 10)
    put(v, x + 1, y, z + 1, 10)


def _四坡顶(v, x0, x1, y0, y1, 檐高, 脊高, 色函数, 飞檐=False, 脊木=True):
    """歇山/攒尖四坡顶；飞檐在角部抬升。对照帝王原作双层重檐。"""
    cx = (x0 + x1) / 2.0
    cy = (y0 + y1) / 2.0
    hx = max((x1 - x0) / 2.0, 1.0)
    hy = max((y1 - y0) / 2.0, 1.0)
    for x in range(x0, x1 + 1):
        for y in range(y0, y1 + 1):
            tx = abs(x - cx) / hx
            ty = abs(y - cy) / hy
            t = max(tx, ty)
            z顶 = int(round(脊高 - t * (脊高 - 檐高)))
            if 飞檐 and t > 0.78:
                z顶 += 1
            if 飞檐 and tx > 0.72 and ty > 0.72:
                z顶 += 1
            put(v, x, y, z顶, 色函数(x, y, z顶))
            if z顶 - 1 >= 檐高:
                put(v, x, y, z顶 - 1, 色函数(x, y, z顶 - 1))
            if t < 0.14 and 脊木:
                put(v, x, y, z顶 + 1, 13)
    if 脊木:
        icx, icy = int(round(cx)), int(round(cy))
        box(v, icx - 1, icx + 1, icy - 1, icy + 1, 脊高 + 1, 脊高 + 2, 13)


def _人字茅草顶(v, x0, x1, y0, y1, 檐高, 脊高):
    """封建 kayabuki 人字茅草；脊压原木。"""
    中线 = (x0 + x1) / 2.0
    半宽 = max((x1 - x0) / 2.0, 1.0)
    for x in range(x0, x1 + 1):
        t = abs(x - 中线) / 半宽
        z顶 = int(round(脊高 - t * (脊高 - 檐高)))
        for y in range(y0, y1 + 1):
            put(v, x, y, z顶, _茅草色(x, y, z顶))
            if z顶 - 1 >= 檐高:
                put(v, x, y, z顶 - 1, _茅草色(x, y, z顶 - 1))
            if z顶 - 2 >= 檐高 and t < 0.55:
                put(v, x, y, z顶 - 2, _茅草色(x, y, z顶 - 2))
            if t < 0.14:
                put(v, x, y, z顶 + 1, 13)
    cx = int(round(中线))
    for y in range(y0, y1 + 1, 3):
        box(v, cx - 1, cx + 1, y, y, 脊高 + 1, 脊高 + 1, 13)
    for y in (y0, y1):
        box(v, cx - 2, cx + 2, y, y, 脊高 + 1, 脊高 + 2, 13)


def _人字深檐顶(v, x0, x1, y0, y1, 檐高, 脊高, 飞檐=True):
    """城堡深褐双坡；角部略起翘。"""
    中线 = (x0 + x1) / 2.0
    半宽 = max((x1 - x0) / 2.0, 1.0)
    for x in range(x0, x1 + 1):
        t = abs(x - 中线) / 半宽
        z顶 = int(round(脊高 - t * (脊高 - 檐高)))
        if 飞檐 and t > 0.78:
            z顶 += 1
        for y in range(y0, y1 + 1):
            zz = z顶
            if 飞檐 and t > 0.86 and (y <= y0 + 1 or y >= y1 - 1):
                zz += 1
            put(v, x, y, zz, _深檐色(x, y, zz))
            if zz - 1 >= 檐高:
                put(v, x, y, zz - 1, _深檐色(x, y, zz - 1))
            if t < 0.12:
                put(v, x, y, zz + 1, 13)
    box(v, int(round(中线)) - 1, int(round(中线)) + 1, y0, y0, 脊高 + 1, 脊高 + 2, 13)
    box(v, int(round(中线)) - 1, int(round(中线)) + 1, y1, y1, 脊高 + 1, 脊高 + 2, 13)


def _人字瓦顶(v, x0, x1, y0, y1, 檐高, 脊高, 钩=True, 飞檐=False):
    """侧棚用人字瓦；主楼改用四坡。"""
    中线 = (x0 + x1) / 2.0
    半宽 = max((x1 - x0) / 2.0, 1.0)
    for x in range(x0, x1 + 1):
        t = abs(x - 中线) / 半宽
        z顶 = int(round(脊高 - t * (脊高 - 檐高)))
        if 飞檐 and t > 0.8:
            z顶 += 1
        for y in range(y0, y1 + 1):
            put(v, x, y, z顶, _瓦色(x, y, z顶))
            if z顶 - 1 >= 檐高:
                put(v, x, y, z顶 - 1, _瓦色(x, y, z顶 - 1))
            if t < 0.1:
                put(v, x, y, z顶 + 1, 13)
    if 钩:
        _钩饰(v, int(round(中线)), y0, 脊高 + 1)
        _钩饰(v, int(round(中线)), y1, 脊高 + 1)


def 搭木桶():
    v = {}
    box(v, 0, 2, 0, 2, 0, 3, 13)
    box(v, 0, 2, 0, 2, 1, 1, 21)
    box(v, 0, 2, 0, 2, 3, 3, 20)
    return v


def 搭石碑():
    v = {}
    box(v, 0, 2, 0, 1, 0, 1, 6)
    box(v, 0, 2, 0, 1, 2, 8, 6)
    put(v, 1, 0, 5, 1)
    put(v, 1, 0, 6, 25)
    return v


def 搭藤蔓():
    """零件：缠柱藤蔓（对照城堡/帝王原作）。"""
    v = {}
    for z in range(0, 12):
        put(v, 0, 0, z, 5)
        if z % 2 == 0:
            put(v, 1, 0, z, 5)
            put(v, 0, 1, z, 5)
        if z % 3 == 0:
            put(v, 1, 1, z + 1, 5)
    return v


def _石铺台(v, x0, x1, y0, y1, z0=0, z1=0):
    """灰石板台基（帝王金标）。"""
    for x in range(x0, x1 + 1):
        for y in range(y0, y1 + 1):
            for z in range(z0, z1 + 1):
                put(v, x, y, z, 6 if ((x // 2) + (y // 2)) % 2 == 0 else 9)


def _白墙木骨(v, x0, x1, y0, y1, z0, z1, 门洞=None, 步=4):
    """白墙 + 深木格栅开间。"""
    box(v, x0, x1, y0, y0 + 1, z0, z1, 25)
    box(v, x0, x0 + 1, y0, y1, z0, z1, 25)
    box(v, x1 - 1, x1, y0, y1, z0, z1, 25)
    box(v, x0, x1, y1 - 1, y1, z0, z1, 25)
    for x in range(x0, x1 + 1, 步):
        box(v, x, min(x + 1, x1), y0, y0 + 1, z0, z1, 13)
        box(v, x, min(x + 1, x1), y1 - 1, y1, z0, z1, 13)
    for y in range(y0, y1 + 1, 步):
        box(v, x0, x0 + 1, y, min(y + 1, y1), z0, z1, 13)
        box(v, x1 - 1, x1, y, min(y + 1, y1), z0, z1, 13)
    # 腰梁
    中 = (z0 + z1) // 2
    box(v, x0, x1, y0, y0 + 1, 中, 中, 13)
    box(v, x0, x1, y1 - 1, y1, 中, 中, 13)
    if 门洞 is not None:
        a, b = 门洞
        for x in range(a, b + 1):
            for z in range(z0, min(z0 + 7, z1 + 1)):
                v.pop((x, y1 - 1, z), None)
                v.pop((x, y1, z), None)


def _阵营檐带(v, x0, x1, y0, y1, z):
    box(v, x0, x1, y0, y0 + 1, z, z + 1, 1)
    box(v, x0, x1, y1 - 1, y1, z, z + 1, 1)
    box(v, x0, x0 + 1, y0, y1, z, z + 1, 1)
    box(v, x1 - 1, x1, y0, y1, z, z + 1, 1)


def _灯笼角(v, 点列, z):
    for x, y in 点列:
        put(v, x, y, z, 1)
        put(v, x, y, z + 1, 1)
        put(v, x, y, z + 2, 10)


def 搭黑暗茅草棚(ox=0, oy=0, oz=0, 横放=False):
    """黑暗侧棚：与 main 兽皮棚同源（搭棚）。"""
    return 搭棚(ox=ox, oy=oy, oz=oz, 横放=横放)


def 搭茅草棚(ox=0, oy=0, oz=0, 横放=False):
    """零件：封建 1×2 灰褐茅草披厦；6 粗柱贴格边。"""
    v = {}
    x最大, y最大 = 15, 31
    for x in (0, 14):
        for y in (0, 15, 30):
            box(v, x, x + 1, y, y + 1, 0, 0, 13)
            原木柱(v, x, y, 1, 12, 1)
            box(v, x, x + 1, y, y + 1, 1, 12, 13)
    for y in (0, 15, 30):
        box(v, 0, x最大, y, min(y + 1, y最大), 12, 12, 13)
    _人字茅草顶(v, 0, x最大, 0, y最大, 13, 20)
    if 横放:
        v = {(y, x, z): c for (x, y, z), c in v.items()}
    if ox or oy or oz:
        out = {}
        贴体素(out, v, ox, oy, oz)
        return out
    return v


def 搭木瓦棚(ox=0, oy=0, oz=0, 横放=False):
    """零件：城堡 1×2 深褐茅草披厦 + 灯笼。"""
    v = {}
    x最大, y最大 = 15, 31
    for x in (0, 14):
        for y in (0, 15, 30):
            box(v, x, x + 1, y, y + 1, 0, 1, 13)
            原木柱(v, x, y, 2, 13, 1)
            box(v, x, x + 1, y, y + 1, 2, 13, 13)
    for y in (0, 15, 30):
        box(v, 0, x最大, y, min(y + 1, y最大), 13, 13, 13)
    _人字深檐顶(v, 0, x最大, 0, y最大, 14, 21, 飞檐=True)
    _灯笼角(v, ((1, 1), (14, 1), (1, 30), (14, 30)), 15)
    if 横放:
        v = {(y, x, z): c for (x, y, z), c in v.items()}
    if ox or oy or oz:
        out = {}
        贴体素(out, v, ox, oy, oz)
        return out
    return v


def 搭飞檐棚(ox=0, oy=0, oz=0, 横放=False):
    """零件：帝王 1×2 灰瓦飞檐披厦；粗柱 + 石础。"""
    v = {}
    x最大, y最大 = 15, 31
    _石铺台(v, 0, x最大, 0, y最大, 0, 1)
    for x in (0, 14):
        for y in (0, 15, 30):
            box(v, x, x + 1, y, y + 1, 2, 3, 6)
            原木柱(v, x, y, 4, 14, 1)
            box(v, x, x + 1, y, y + 1, 4, 14, 13)
    for y in (0, 15, 30):
        box(v, 0, x最大, y, min(y + 1, y最大), 14, 14, 13)
    _人字瓦顶(v, 0, x最大, 0, y最大, 15, 23, 钩=False, 飞檐=True)
    _阵营檐带(v, 0, x最大, 0, 1, 14)
    _阵营檐带(v, 0, x最大, 30, y最大, 14)
    _灯笼角(v, ((1, 1), (14, 1), (1, 30), (14, 30)), 16)
    if 横放:
        v = {(y, x, z): c for (x, y, z), c in v.items()}
    if ox or oy or oz:
        out = {}
        贴体素(out, v, ox, oy, oz)
        return out
    return v


def 搭中国封建主楼():
    """对照封建 kayabuki：粗柱抬升、深木浅墙、茅草双层、阵营腰线、直梯。"""
    v = {}
    边0, 边1 = 0, 31
    台 = 10
    for x, y in ((3, 3), (27, 3), (3, 27), (27, 27), (15, 3), (3, 15), (27, 15), (15, 27)):
        box(v, x, x + 1, y, y + 1, 0, 1, 13)
        原木柱(v, x, y, 2, 台, 1)
        box(v, x, x + 1, y, y + 1, 2, 台, 13)
    box(v, 边0 + 2, 边1 - 2, 边0 + 2, 边1 - 2, 台, 台, 13)
    # 浅墙 + 深木开间
    box(v, 边0 + 5, 边1 - 5, 边0 + 5, 边0 + 6, 台 + 1, 台 + 11, 16)
    box(v, 边0 + 5, 边0 + 6, 边0 + 5, 边1 - 5, 台 + 1, 台 + 11, 16)
    box(v, 边1 - 6, 边1 - 5, 边0 + 5, 边1 - 5, 台 + 1, 台 + 11, 16)
    box(v, 边0 + 5, 边1 - 5, 边1 - 6, 边1 - 5, 台 + 1, 台 + 11, 16)
    for x in range(边0 + 5, 边1 - 4, 5):
        box(v, x, x + 1, 边0 + 5, 边0 + 6, 台 + 1, 台 + 11, 13)
        box(v, x, x + 1, 边1 - 6, 边1 - 5, 台 + 1, 台 + 11, 13)
    _阵营檐带(v, 边0 + 5, 边1 - 5, 边0 + 5, 边1 - 5, 台 + 1)
    for x in range(边0 + 12, 边0 + 20):
        for z in range(台 + 1, 台 + 8):
            v.pop((x, 边1 - 6, z), None)
            v.pop((x, 边1 - 5, z), None)
    for z in range(0, 台 + 1):
        box(v, 14, 17, 边1 - 2, 边1 - 1, z, z, 13)
        if z % 2 == 0:
            box(v, 14, 17, 边1 - 2, 边1 - 2, z, z, 20)
    _人字茅草顶(v, 边0 + 1, 边1 - 1, 边0 + 1, 边1 - 1, 台 + 12, 台 + 20)
    _人字茅草顶(v, 边0 + 7, 边1 - 7, 边0 + 7, 边1 - 7, 台 + 19, 台 + 28)
    return v


def 搭中国城堡主楼():
    """对照城堡：粗柱抬升白墙、深褐双层顶、阵营檐带与灯笼、直梯。"""
    v = {}
    边0, 边1 = 0, 31
    台 = 11
    for x, y in ((3, 3), (27, 3), (3, 27), (27, 27), (15, 3), (3, 15), (27, 15), (15, 27)):
        box(v, x, x + 1, y, y + 1, 0, 1, 13)
        原木柱(v, x, y, 2, 台, 1)
        box(v, x, x + 1, y, y + 1, 2, 台, 13)
    box(v, 边0 + 2, 边1 - 2, 边0 + 2, 边1 - 2, 台, 台, 13)
    _白墙木骨(v, 边0 + 5, 边1 - 5, 边0 + 5, 边1 - 5, 台 + 1, 台 + 11, 门洞=(12, 19), 步=5)
    _阵营檐带(v, 边0 + 5, 边1 - 5, 边0 + 5, 边1 - 5, 台 + 10)
    put(v, 11, 边0 + 5, 台 + 6, 26)
    put(v, 21, 边0 + 5, 台 + 6, 26)
    for z in range(0, 台 + 1):
        box(v, 14, 17, 边1 - 2, 边1 - 1, z, z, 13)
        if z % 2 == 0:
            box(v, 14, 17, 边1 - 2, 边1 - 2, z, z, 20)
    _四坡顶(v, 边0 + 1, 边1 - 1, 边0 + 1, 边1 - 1, 台 + 12, 台 + 19, _深檐色, 飞檐=True)
    _四坡顶(v, 边0 + 7, 边1 - 7, 边0 + 7, 边1 - 7, 台 + 18, 台 + 28, _深檐色, 飞檐=True)
    _灯笼角(v, ((边0 + 2, 边0 + 2), (边1 - 2, 边0 + 2), (边0 + 2, 边1 - 2), (边1 - 2, 边1 - 2)), 台 + 13)
    box(v, 15, 16, 15, 16, 台 + 29, 台 + 30, 13)
    return v


def 搭中国帝王主楼():
    """对照帝王原作：石基、开敞粗柱廊、白墙三开间、双层四坡灰瓦飞檐、金顶、檐带灯笼。"""
    v = {}
    边0, 边1 = 0, 31
    _石铺台(v, 边0, 边1, 边0, 边1, 0, 2)
    台面 = 14  # 与侧棚檐高对齐
    # 粗柱廊：角柱 2×2
    for x, y in ((2, 2), (28, 2), (2, 28), (28, 28)):
        box(v, x, x + 2, y, y + 2, 2, 3, 6)
        box(v, x, x + 2, y, y + 2, 4, 台面, 13)
    for x, y in ((15, 2), (2, 15), (28, 15), (15, 28)):
        box(v, x, x + 1, y, y + 1, 2, 3, 6)
        box(v, x, x + 1, y, y + 1, 4, 台面, 13)
    box(v, 边0 + 1, 边1 - 1, 边0 + 1, 边1 - 1, 台面, 台面, 13)
    # 上层白墙更宽更矮（对照原作稳重比例）
    _白墙木骨(v, 边0 + 3, 边1 - 3, 边0 + 3, 边1 - 3, 台面 + 1, 台面 + 8, 门洞=(11, 20), 步=5)
    _阵营檐带(v, 边0 + 3, 边1 - 3, 边0 + 3, 边1 - 3, 台面 + 7)
    put(v, 9, 边0 + 3, 台面 + 4, 26)
    put(v, 22, 边0 + 3, 台面 + 4, 26)
    # 下层披檐：宽而低；上层攒尖：收窄
    _四坡顶(v, 边0, 边1, 边0, 边1, 台面 + 9, 台面 + 14, _瓦色, 飞檐=True)
    _阵营檐带(v, 边0, 边1, 边0, 边1, 台面 + 9)
    _四坡顶(v, 边0 + 5, 边1 - 5, 边0 + 5, 边1 - 5, 台面 + 14, 台面 + 22, _瓦色, 飞檐=True)
    box(v, 14, 17, 14, 17, 台面 + 23, 台面 + 24, 13)
    box(v, 15, 16, 15, 16, 台面 + 25, 台面 + 26, 10)
    _灯笼角(
        v,
        ((边0 + 1, 边0 + 1), (边1 - 1, 边0 + 1), (边0 + 1, 边1 - 1), (边1 - 1, 边1 - 1),
         (边0 + 6, 边0 + 6), (边1 - 6, 边0 + 6), (边0 + 6, 边1 - 6), (边1 - 6, 边1 - 6)),
        台面 + 10,
    )
    return v


def _组装中国时代城镇中心(主楼函数, 棚函数, 用木桶=True, 用浆果=False, 用藤蔓=False, 整石基=False):
    """棚零件 + 主楼旋转；12 点主楼、3/9 棚、6 点空地。"""
    v = {}
    if 整石基:
        _石铺台(v, 0, 63, 0, 47, 0, 1)
    棚 = 棚函数()
    贴体素(v, 棚, 0, 32, 0)
    贴体素(v, 棚, 48, 0, 0)
    if 用木桶:
        贴体素(v, 搭木桶(), 6, 44, 0)
        贴体素(v, 搭木桶(), 54, 10, 0)
        贴体素(v, 搭木桶(), 20, 36, 0)
        贴体素(v, 搭木桶(), 36, 20, 0)
        贴体素(v, 搭木桶(), 10, 38, 0)
        贴体素(v, 搭木桶(), 50, 14, 0)
    if 用浆果:
        贴体素(v, 搭浆果桶(), 4, 40, 0)
        贴体素(v, 搭浆果桶(), 9, 52, 0)
        贴体素(v, 搭浆果桶(), 52, 8, 0)
        贴体素(v, 搭浆果桶(), 57, 20, 0)
    if 用藤蔓:
        贴体素(v, 搭藤蔓(), 48, 0, 2)
        贴体素(v, 搭藤蔓(), 2, 32, 2)
    for gx, gy in ((24, 50), (32, 54), (40, 58), (28, 48)):
        贴体素(v, 搭野草(), gx, gy, 0)
    楼 = 主楼函数()
    cx, cy = 15.5, 15.5
    旋转后 = _绕点旋转180(_绕点逆时针90(楼, cx, cy), cx, cy)
    for (x, y, z), color in 旋转后.items():
        if 0 <= x <= 63 and 0 <= y <= 63:
            v[(x, y, z)] = color
    return v


def build_town_center_dark_chinese():
    """黑暗：与 origin/main 城镇中心同源（高脚甲板 + 兽皮棚）。"""
    return build_town_center_hall()


def build_town_center_feudal_chinese():
    return _组装中国时代城镇中心(搭中国封建主楼, 搭茅草棚, 用木桶=True)


def build_town_center_castle_chinese():
    return _组装中国时代城镇中心(搭中国城堡主楼, 搭木瓦棚, 用木桶=True, 用藤蔓=True)


def build_town_center_imperial_chinese():
    return _组装中国时代城镇中心(搭中国帝王主楼, 搭飞檐棚, 用木桶=True, 用藤蔓=True, 整石基=True)



def build_wonder():
    v = {}
    # 5x5 占地（40x40 基础体素），台阶式基座托起金色穹顶。
    box(v, 0, 39, 0, 39, 0, 3, 6)     # stone platform
    box(v, 2, 37, 2, 37, 4, 6, 6)
    box(v, 5, 34, 5, 34, 7, 9, 1)     # team-colored terrace
    box(v, 6, 33, 6, 33, 10, 28, 6)   # main drum
    box(v, 6, 33, 6, 33, 24, 24, 10)  # gold band
    for x0, x1, y0, y1 in (
        (4, 11, 4, 11), (28, 35, 4, 11), (4, 11, 28, 35), (28, 35, 28, 35),
    ):
        box(v, x0, x1, y0, y1, 10, 36, 6)  # corner towers
        box(v, x0, x1, y0, y1, 34, 36, 1)  # tower caps
    for inset, z in ((4, 29), (7, 31), (10, 33), (13, 35), (16, 37), (19, 38)):
        box(v, inset, 39 - inset, inset, 39 - inset, z, z, 10)  # gold dome steps
    box(v, 19, 20, 19, 20, 39, 49, 10)  # spire
    box(v, 18, 21, 18, 21, 50, 52, 1)   # team-colored finial
    return v


def build_house():
    v = {}
    box(v, 0, 15, 0, 15, 0, 1, 6)   # stone footing
    box(v, 1, 14, 1, 14, 2, 8, 1)   # team-colored walls
    box(v, 0, 15, 0, 15, 9, 9, 7)   # roof eave
    box(v, 2, 13, 2, 13, 10, 10, 7)
    box(v, 5, 10, 5, 10, 11, 11, 7)
    box(v, 6, 9, 1, 1, 2, 6, 3)     # wooden door
    box(v, 3, 4, 1, 1, 4, 5, 10)    # windows
    box(v, 11, 12, 1, 1, 4, 5, 10)
    return v


def build_barracks():
    v = {}
    box(v, 0, 23, 0, 23, 0, 1, 6)   # stone footing
    box(v, 1, 22, 1, 22, 2, 9, 1)   # team-colored walls
    box(v, 0, 1, 0, 1, 2, 10, 6)    # corner towers
    box(v, 22, 23, 0, 1, 2, 10, 6)
    box(v, 0, 1, 22, 23, 2, 10, 6)
    box(v, 22, 23, 22, 23, 2, 10, 6)
    box(v, 0, 23, 0, 23, 10, 10, 7)  # roof eave
    box(v, 3, 20, 3, 20, 11, 11, 7)
    box(v, 8, 15, 8, 15, 12, 12, 7)
    box(v, 9, 14, 1, 1, 2, 7, 3)     # gate
    box(v, 1, 22, 1, 22, 9, 9, 10)   # gold trim
    return v


def build_wall():
    v = {}
    box(v, 0, 7, 0, 7, 0, 6, 6)      # stone body
    box(v, 0, 7, 3, 4, 4, 5, 1)      # team-colored band
    for x0, x1, y0, y1 in ((0, 1, 0, 1), (6, 7, 0, 1), (0, 1, 6, 7), (6, 7, 6, 7), (3, 4, 3, 4)):
        box(v, x0, x1, y0, y1, 7, 9, 6)  # crenellations
    return v


def build_tower():
    v = {}
    # 1x1 占地：基础 8 体素，upscale 后 16 体素即一格。
    box(v, 0, 7, 0, 7, 0, 1, 6)      # footing
    box(v, 1, 6, 1, 6, 2, 10, 6)     # shaft
    box(v, 1, 6, 1, 6, 10, 10, 1)    # team-colored band
    box(v, 0, 7, 0, 7, 11, 11, 6)    # platform
    for x0, x1, y0, y1 in (
        (0, 1, 0, 1), (6, 7, 0, 1), (0, 1, 6, 7), (6, 7, 6, 7),
        (3, 4, 0, 0), (3, 4, 7, 7), (0, 0, 3, 4), (7, 7, 3, 4),
    ):
        box(v, x0, x1, y0, y1, 12, 13, 6)  # battlements
    return v


def build_market():
    v = {}
    box(v, 0, 31, 0, 23, 0, 1, 6)    # stone platform
    for x in (1, 30):
        for y in (1, 22):
            box(v, x, x, y, y, 2, 8, 3)  # wooden posts
    box(v, 0, 31, 0, 23, 9, 10, 1)   # team-colored canopy
    box(v, 0, 31, 10, 12, 9, 10, 10)  # gold canopy stripe
    box(v, 4, 10, 4, 10, 2, 4, 3)    # crates
    box(v, 20, 27, 4, 10, 2, 5, 3)
    box(v, 13, 18, 3, 8, 2, 3, 8)    # goods counter
    return v


def build_farm():
    v = {}
    box(v, 0, 23, 0, 23, 0, 0, 3)    # tilled soil (3x3 footprint)
    for y in range(2, 23, 4):
        box(v, 2, 21, y, y + 1, 1, 1, 10)  # golden wheat rows
    for x in range(2, 23, 4):
        box(v, x, x + 1, 2, 21, 1, 1, 5)  # green sprouts between rows
    for x, y in ((0, 0), (23, 0), (0, 23), (23, 23)):
        box(v, x, x, y, y, 1, 2, 1)  # team-colored corner stakes
    return v


def build_palisade_wall():
    v = {}
    for x in (0, 2, 4, 6):
        box(v, x, x + 1, 3, 4, 0, 7, 3)
    box(v, 0, 7, 3, 4, 2, 2, 3)
    box(v, 0, 7, 3, 4, 5, 6, 1)
    return v


def build_gate(door):
    v = {}
    box(v, 0, 1, 1, 6, 0, 9, 6)
    box(v, 6, 7, 1, 6, 0, 9, 6)
    box(v, 0, 1, 1, 6, 4, 5, 1)
    box(v, 6, 7, 1, 6, 4, 5, 1)
    if door:
        box(v, 0, 7, 1, 6, 7, 9, 6)
        box(v, 2, 5, 3, 4, 0, 6, 3)
        box(v, 2, 5, 3, 4, 3, 3, 10)
    return v


def build_gate_closed():
    return build_gate(True)


def build_gate_open():
    return build_gate(False)


def build_fortified_wall():
    v = {}
    box(v, 0, 7, 0, 7, 0, 8, 6)
    box(v, 0, 7, 3, 4, 4, 5, 1)
    for x0, x1, y0, y1 in (
        (0, 1, 0, 1), (3, 4, 0, 1), (6, 7, 0, 1),
        (0, 1, 6, 7), (3, 4, 6, 7), (6, 7, 6, 7),
    ):
        box(v, x0, x1, y0, y1, 9, 10, 6)
    return v


def build_dock():
    v = {}
    # 3x3 占地：靠水一侧是木栈桥，靠岸一侧是带顶的码头小屋。
    box(v, 0, 23, 0, 23, 0, 1, 3)       # 木栈桥甲板
    for x in (1, 7, 15, 22):
        for y in (1, 12, 22):
            box(v, x, x, y, y, 0, 2, 13)  # 立柱
    box(v, 0, 9, 14, 23, 2, 8, 3)        # 小屋墙
    box(v, 0, 10, 13, 23, 9, 9, 7)       # 屋顶
    box(v, 2, 7, 13, 13, 2, 6, 2)        # 门洞
    box(v, 0, 23, 0, 0, 2, 4, 13)        # 栏杆
    box(v, 12, 20, 2, 10, 2, 3, 13)      # 货物堆
    box(v, 13, 19, 3, 9, 4, 4, 3)
    return v


def build_lumber_camp():
    v = {}
    # 2x2 占地：林间小屋与成堆原木。
    box(v, 0, 15, 0, 15, 0, 0, 3)        # 泥地
    box(v, 1, 8, 2, 10, 1, 5, 3)         # 小屋墙
    box(v, 0, 9, 1, 11, 6, 6, 7)         # 屋顶
    box(v, 2, 4, 1, 1, 1, 4, 13)         # 门
    for y in (11, 13):
        box(v, 9, 15, y, y + 1, 1, 2, 11)  # 原木堆
    box(v, 10, 14, 12, 14, 3, 4, 11)
    return v


def build_mill():
    v = {}
    # 2x2 占地：风车房体 + 四叶风车。
    box(v, 0, 15, 0, 15, 0, 0, 5)
    box(v, 4, 11, 4, 11, 1, 10, 6)       # 石砌塔身
    box(v, 4, 11, 4, 11, 6, 6, 3)        # 木腰线
    box(v, 3, 12, 3, 12, 11, 11, 7)      # 顶盖
    box(v, 6, 9, 3, 3, 1, 5, 3)          # 门
    box(v, 7, 8, 4, 4, 7, 13, 3)         # 风车主轴
    for dx, dz in ((0, 1), (1, 0), (0, -1), (-1, 0)):
        x0 = 7 + dx * 4
        y0 = 4 + dz * 4
        box(v, min(7, x0), max(7, x0), min(4, y0), max(4, y0), 8, 12, 9)  # 风车叶
    return v


def build_mining_camp():
    v = {}
    # 2x2 占地：矿洞口、矿车与矿石堆。
    box(v, 0, 15, 0, 15, 0, 0, 5)
    box(v, 1, 7, 1, 7, 1, 6, 6)          # 矿洞石框
    box(v, 2, 6, 2, 6, 1, 5, 15)         # 洞内阴影
    box(v, 1, 7, 1, 7, 7, 7, 3)          # 木梁
    for x in (2, 6):
        box(v, x, x, 1, 1, 1, 6, 3)
    box(v, 9, 13, 9, 13, 1, 2, 15)       # 矿车
    box(v, 9, 13, 9, 13, 3, 3, 6)
    box(v, 3, 7, 10, 14, 1, 2, 10)       # 金矿堆
    box(v, 9, 14, 2, 6, 1, 2, 8)         # 石堆
    return v


def build_archery_range():
    v = {}
    # 3x3 占地：训练场 + 箭靶 + 遮棚。
    box(v, 0, 23, 0, 23, 0, 0, 3)
    box(v, 1, 10, 2, 21, 1, 8, 1)        # 射箭廊棚
    box(v, 0, 11, 1, 22, 9, 9, 7)
    box(v, 1, 10, 12, 22, 1, 6, 2)       # 侧墙
    for y in (4, 10, 16):
        box(v, 17, 17, y, y, 1, 6, 3)     # 靶架
        box(v, 16, 19, y - 1, y + 1, 5, 7, 9)  # 靶面
        box(v, 17, 18, y, y, 6, 6, 7)     # 靶心
    box(v, 20, 22, 2, 4, 1, 3, 3)        # 箭桶
    return v


def build_stable():
    v = {}
    # 3x3 占地：马厩长棚 + 围栏 + 马匹。
    box(v, 0, 23, 0, 23, 0, 0, 3)
    box(v, 1, 20, 2, 9, 1, 7, 3)         # 木棚
    box(v, 0, 21, 1, 10, 8, 8, 7)        # 棚顶
    box(v, 2, 19, 2, 2, 1, 5, 15)        # 内侧阴影
    for x in (2, 8, 14, 20):
        box(v, x, x, 2, 2, 1, 7, 3)
    box(v, 1, 21, 12, 12, 1, 2, 13)      # 围栏横杆
    for x in range(2, 21, 5):
        box(v, x, x, 12, 12, 1, 4, 13)
    box(v, 3, 7, 15, 19, 1, 3, 11)       # 马身
    box(v, 7, 9, 16, 17, 4, 6, 11)       # 马颈
    box(v, 9, 10, 16, 17, 5, 6, 11)      # 马头
    for x in (3, 7):
        box(v, x, x, 15, 16, 1, 1, 11)
        box(v, x, x, 18, 19, 1, 1, 11)
    return v


def build_blacksmith():
    v = {}
    # 3x3 占地：铁匠铺、炉火与铁砧。
    box(v, 0, 23, 0, 23, 0, 0, 5)
    box(v, 1, 14, 2, 15, 1, 8, 6)        # 石屋
    box(v, 0, 15, 1, 16, 9, 9, 7)        # 屋顶
    box(v, 3, 6, 16, 16, 1, 6, 3)        # 门
    box(v, 9, 13, 4, 8, 1, 3, 15)        # 熔炉
    box(v, 10, 12, 5, 7, 3, 3, 14)       # 炉火
    box(v, 17, 20, 6, 9, 1, 1, 15)       # 铁砧底
    box(v, 17, 19, 7, 8, 2, 2, 8)        # 铁砧面
    box(v, 16, 16, 14, 16, 1, 5, 3)      # 武器架
    box(v, 16, 16, 15, 15, 4, 8, 8)
    return v


def build_monastery():
    v = {}
    # 4x4 占地：修道院教堂与钟楼。
    box(v, 0, 31, 0, 31, 0, 1, 6)
    box(v, 4, 27, 4, 27, 2, 12, 9)       # 主殿
    box(v, 2, 29, 2, 29, 13, 13, 7)      # 屋顶
    box(v, 6, 25, 6, 25, 14, 14, 7)
    box(v, 10, 21, 6, 6, 15, 15, 7)
    box(v, 6, 25, 6, 25, 5, 5, 10)       # 金饰带
    box(v, 24, 31, 0, 7, 2, 22, 6)       # 钟楼
    box(v, 24, 31, 0, 7, 23, 23, 7)
    box(v, 26, 29, 2, 2, 6, 9, 15)       # 钟
    box(v, 13, 18, 2, 2, 2, 8, 3)        # 大门
    box(v, 15, 16, 2, 2, 6, 10, 10)      # 十字
    box(v, 14, 17, 2, 2, 8, 8, 10)
    return v


def build_university():
    v = {}
    # 4x4 占地：学院主楼与观星台。
    box(v, 0, 31, 0, 31, 0, 1, 6)
    box(v, 2, 29, 6, 29, 2, 11, 9)       # 主楼
    box(v, 0, 31, 4, 31, 12, 12, 7)      # 屋顶
    box(v, 4, 27, 8, 27, 13, 13, 7)
    box(v, 2, 29, 6, 6, 4, 4, 10)        # 金饰
    box(v, 12, 19, 2, 2, 2, 7, 3)        # 大门
    box(v, 25, 31, 0, 7, 2, 20, 6)       # 观星塔
    box(v, 24, 31, 0, 8, 21, 21, 7)
    box(v, 26, 30, 2, 6, 15, 19, 10)     # 星盘
    box(v, 27, 29, 3, 5, 16, 18, 15)
    box(v, 4, 9, 2, 7, 2, 4, 3)          # 书堆
    return v


def build_castle():
    v = {}
    # 5x5 占地：厚城墙、角楼、主堡与城门。
    box(v, 0, 39, 0, 39, 0, 2, 6)
    box(v, 2, 37, 2, 37, 3, 3, 6)
    box(v, 2, 37, 2, 37, 4, 12, 6)       # 外墙
    box(v, 2, 37, 2, 37, 6, 6, 1)        # 队伍色腰线
    for x0, x1, y0, y1 in (
        (0, 9, 0, 9), (30, 39, 0, 9), (0, 9, 30, 39), (30, 39, 30, 39),
    ):
        box(v, x0, x1, y0, y1, 3, 22, 6)  # 角楼
        box(v, x0, x1, y0, y1, 18, 20, 1)
        box(v, x0 + 1, x1 - 1, y0 + 1, y1 - 1, 23, 23, 7)
    for x in range(2, 38, 5):
        box(v, x, x + 1, 2, 3, 13, 14, 6)  # 城垛
        box(v, x, x + 1, 36, 37, 13, 14, 6)
    box(v, 12, 27, 12, 27, 4, 20, 9)     # 主堡
    box(v, 10, 29, 10, 29, 21, 21, 7)
    box(v, 13, 26, 13, 26, 22, 22, 7)
    box(v, 15, 24, 15, 24, 23, 23, 7)
    box(v, 17, 22, 17, 22, 24, 24, 10)   # 金顶
    box(v, 16, 23, 2, 2, 4, 14, 3)       # 城门
    box(v, 15, 24, 2, 2, 12, 15, 1)      # 门楼
    box(v, 19, 20, 2, 2, 15, 19, 10)     # 旗杆
    box(v, 20, 22, 2, 2, 18, 19, 18)     # 旗帜
    return v


def build_siege_workshop():
    v = {}
    # 3x3 占地：敞棚工坊、木材与半成品攻城器。
    box(v, 0, 23, 0, 23, 0, 0, 3)
    box(v, 2, 21, 2, 21, 1, 7, 3)        # 木棚
    box(v, 1, 22, 1, 22, 8, 8, 7)        # 棚顶
    for x in (2, 10, 18, 21):
        box(v, x, x, 2, 3, 1, 8, 13)      # 立柱
        box(v, x, x, 20, 21, 1, 8, 13)
    box(v, 4, 12, 4, 8, 1, 2, 13)        # 木材
    box(v, 4, 12, 4, 8, 3, 4, 3)
    box(v, 15, 20, 4, 9, 1, 1, 15)       # 铁件
    box(v, 15, 18, 5, 8, 2, 2, 8)
    for x in (15, 19):
        for y in (4, 8):
            box(v, x, x + 2, y, y + 2, 1, 1, 4)  # 轮子
    box(v, 14, 21, 10, 13, 1, 3, 13)     # 半成品车身
    box(v, 16, 19, 11, 12, 4, 4, 1)
    return v


# 单位按 1 格 = 16 体素建模（与建筑同口径），先在小尺度拼块，再统一 upscale 到 16 体素/格。
def _add_weapon(v, weapon):
    if weapon == "sword":
        box(v, 5, 5, 1, 2, 3, 9, 8)
        box(v, 4, 5, 1, 2, 3, 3, 3)
    elif weapon == "greatsword":
        box(v, 5, 5, 1, 2, 3, 11, 8)
        box(v, 4, 5, 1, 2, 3, 3, 10)
    elif weapon == "spear":
        box(v, 5, 5, 2, 2, 0, 12, 3)
        box(v, 5, 5, 2, 2, 13, 15, 8)
    elif weapon == "halberd":
        box(v, 5, 5, 2, 2, 0, 12, 3)
        box(v, 6, 6, 2, 2, 10, 12, 8)
        box(v, 5, 5, 2, 2, 13, 14, 8)
    elif weapon == "bow":
        for z in range(4, 10):
            x = 5 if z not in (6, 7) else 6
            box(v, x, x, 2, 2, z, z, 3)
        box(v, 6, 6, 2, 2, 6, 7, 9)
    elif weapon == "crossbow":
        box(v, 3, 7, 2, 2, 6, 6, 3)
        box(v, 4, 6, 1, 1, 6, 6, 8)
        box(v, 7, 7, 2, 2, 6, 6, 8)
    elif weapon == "javelin":
        box(v, 5, 5, 2, 2, 3, 9, 3)
        box(v, 5, 5, 2, 2, 10, 11, 8)
    elif weapon == "gun":
        box(v, 4, 7, 2, 2, 6, 6, 15)
        box(v, 7, 7, 2, 2, 7, 7, 15)
    elif weapon == "staff":
        box(v, 5, 5, 2, 2, 0, 11, 3)


def build_infantry(body, head, weapon, metal=8, shield=None, helmet=None, cloth=4):
    v = {}
    box(v, 1, 3, 1, 2, 0, 2, cloth)          # 腿
    box(v, 1, 3, 1, 2, 3, 6, body)           # 躯干
    box(v, 1, 3, 1, 2, 4, 4, 1)              # 阵营色胸带
    box(v, 0, 0, 1, 2, 3, 5, body)           # 左臂
    box(v, 4, 4, 1, 2, 3, 5, body)           # 右臂
    box(v, 1, 3, 1, 2, 7, 8, head)           # 头
    box(v, 1, 3, 1, 2, 9, 9, helmet if helmet is not None else metal)
    _add_weapon(v, weapon)
    if shield is not None:
        box(v, 0, 0, 1, 3, 2, 5, shield)     # 左盾
    return v


def build_cavalry(hide, body, head, weapon="sword", trim=1, heave=False):
    v = {}
    box(v, 1, 6, 1, 3, 1, 4, hide)           # 马身
    box(v, 4, 6, 1, 2, 5, 6, hide)           # 马颈
    box(v, 6, 7, 1, 2, 5, 6, hide)           # 马头
    box(v, 0, 0, 2, 2, 2, 4, hide)           # 马尾
    for x in (1, 5):
        box(v, x, x, 1, 1, 0, 1, hide)       # 前后腿
        box(v, x, x, 3, 3, 0, 1, hide)
    box(v, 2, 4, 1, 3, 5, 5, body)           # 骑手座
    box(v, 2, 4, 1, 2, 6, 9, body)           # 骑手躯干
    box(v, 2, 4, 1, 2, 7, 7, trim)           # 阵营色
    box(v, 2, 4, 1, 2, 10, 11, head)         # 头
    box(v, 2, 4, 1, 2, 12, 12, 8)            # 盔
    box(v, 0, 0, 1, 2, 6, 8, body)
    _add_weapon(v, weapon)
    if heave:
        box(v, 2, 4, 1, 2, 5, 5, trim)
    return v


def build_camel():
    v = {}
    box(v, 1, 6, 1, 3, 2, 5, 12)             # 骆驼身
    box(v, 3, 5, 1, 3, 6, 6, 12)             # 驼峰
    box(v, 4, 6, 1, 2, 6, 7, 12)             # 颈
    box(v, 6, 7, 1, 2, 6, 7, 12)             # 头
    for x in (1, 5):
        box(v, x, x, 1, 1, 0, 1, 12)
        box(v, x, x, 3, 3, 0, 1, 12)
    box(v, 2, 4, 1, 2, 7, 9, 2)              # 骑手
    box(v, 2, 4, 1, 2, 8, 8, 1)
    box(v, 2, 4, 1, 2, 10, 10, 2)
    _add_weapon(v, "spear")
    return v


def build_cavalry_archer(elite: bool = False):
    """马上弓手：轻装骑手 + 弓，对照 wiki 骑射手外观。"""
    hide = 11
    body = 10 if elite else 3
    v = build_cavalry(hide, body, 2, weapon="bow", trim=1, heave=elite)
    box(v, 5, 5, 0, 0, 8, 10, 9)  # 箭囊
    return v


def build_battering_ram():
    v = {}
    box(v, 0, 9, 1, 4, 0, 1, 6)              # 底盘
    box(v, 2, 8, 1, 4, 2, 4, 3)              # 车棚
    box(v, 1, 9, 0, 5, 5, 5, 1)              # 阵营色顶棚
    box(v, 0, 7, 2, 3, 2, 2, 13)             # 撞木
    box(v, 7, 8, 2, 3, 2, 2, 15)             # 撞头
    for x in (1, 7):
        box(v, x, x + 1, 0, 0, 0, 1, 4)      # 轮
    return v


def build_mangonel():
    v = {}
    box(v, 0, 9, 1, 4, 0, 1, 3)              # 底座
    for x in (1, 7):
        box(v, x, x + 1, 0, 0, 0, 1, 4)
    box(v, 1, 3, 1, 4, 2, 6, 3)              # 支架
    box(v, 4, 8, 2, 3, 6, 7, 3)              # 抛臂
    box(v, 8, 8, 2, 3, 8, 9, 6)              # 配重勺
    box(v, 8, 8, 2, 3, 8, 8, 10)
    return v


def build_trebuchet():
    v = {}
    box(v, 0, 11, 1, 5, 0, 1, 3)             # 长底座
    box(v, 1, 1, 1, 5, 2, 8, 3)              # 前立架
    box(v, 9, 9, 1, 5, 2, 8, 3)              # 后立架
    box(v, 1, 9, 2, 4, 8, 8, 3)              # 横梁
    box(v, 4, 4, 3, 3, 2, 12, 3)             # 抛臂
    box(v, 2, 3, 2, 4, 12, 13, 6)            # 配重
    box(v, 1, 5, 0, 0, 0, 1, 4)
    return v


def build_bombard_cannon():
    v = {}
    box(v, 0, 9, 1, 4, 1, 2, 3)              # 炮架
    box(v, 1, 8, 2, 3, 3, 3, 15)             # 炮管
    box(v, 7, 8, 2, 3, 3, 3, 8)
    box(v, 0, 9, 2, 3, 0, 0, 4)
    for x in (1, 7):
        box(v, x, x + 1, 0, 0, 0, 1, 6)
    return v


def build_scorpion():
    v = {}
    box(v, 0, 9, 1, 4, 0, 1, 3)              # 底座
    box(v, 1, 4, 1, 4, 2, 5, 3)              # 机架
    box(v, 5, 5, 1, 4, 4, 4, 3)
    box(v, 0, 7, 2, 3, 5, 5, 8)              # 弩臂
    box(v, 0, 7, 2, 3, 5, 5, 9)
    box(v, 6, 9, 2, 3, 5, 5, 8)              # 弩箭
    for x in (1, 6):
        box(v, x, x, 0, 0, 0, 1, 4)
    return v


def build_ship(kind):
    v = {}
    # 船体沿 X 方向，首尾收窄；船身在水面上下各留一点。
    box(v, 1, 10, 1, 5, 0, 1, 13)            # 船底
    box(v, 0, 11, 2, 4, 2, 2, 3)             # 甲板
    box(v, 0, 0, 2, 4, 1, 2, 13)             # 船首
    box(v, 11, 11, 2, 4, 1, 2, 13)
    box(v, 1, 10, 1, 1, 2, 3, 3)             # 船舷
    box(v, 1, 10, 5, 5, 2, 3, 3)
    if kind == "transport":
        box(v, 2, 9, 2, 4, 2, 2, 3)
        box(v, 3, 8, 2, 4, 3, 3, 1)
    else:
        box(v, 5, 6, 2, 4, 3, 9, 3)          # 桅杆
        box(v, 3, 8, 2, 4, 9, 9, 16)         # 横帆
        box(v, 5, 6, 2, 4, 10, 10, 1)        # 队伍色帆顶
    if kind == "warship":
        box(v, 2, 9, 2, 4, 4, 4, 1)
        box(v, 9, 10, 2, 4, 5, 8, 8)         # 船首撞角
    elif kind == "trade":
        box(v, 2, 4, 2, 4, 3, 4, 10)         # 货物
        box(v, 7, 9, 2, 4, 3, 4, 3)
    elif kind == "fishing":
        box(v, 2, 9, 2, 4, 3, 3, 16)         # 渔网
        box(v, 8, 9, 2, 4, 2, 5, 3)
    elif kind == "fire":
        box(v, 0, 0, 2, 4, 3, 5, 14)         # 船首火盆
        box(v, 9, 11, 2, 4, 3, 4, 14)
    elif kind == "demolition":
        box(v, 3, 8, 2, 4, 3, 4, 4)          # 火药桶
        box(v, 4, 7, 2, 4, 5, 5, 14)
    elif kind == "cannon":
        box(v, 2, 5, 2, 4, 3, 3, 15)         # 火炮
        box(v, 6, 6, 2, 4, 4, 5, 15)
    return v


def build_monk():
    v = {}
    box(v, 1, 3, 1, 2, 0, 4, 17)             # 长袍
    box(v, 1, 3, 1, 2, 5, 7, 17)
    box(v, 1, 3, 1, 2, 5, 5, 1)
    box(v, 2, 3, 1, 2, 8, 9, 2)              # 头
    box(v, 2, 3, 1, 2, 9, 9, 17)             # 兜帽
    box(v, 0, 0, 1, 2, 3, 6, 17)
    box(v, 4, 4, 1, 2, 3, 6, 17)
    _add_weapon(v, "staff")
    box(v, 0, 0, 3, 3, 4, 5, 10)             # 经书
    return v


def build_trade_cart():
    v = {}
    box(v, 0, 3, 1, 4, 1, 3, 3)              # 驴身
    box(v, 3, 4, 1, 2, 4, 4, 3)              # 头
    for x in (0, 3):
        box(v, x, x, 1, 1, 0, 0, 3)
        box(v, x, x, 4, 4, 0, 0, 3)
    box(v, 5, 10, 1, 5, 1, 3, 3)             # 货厢
    box(v, 5, 10, 1, 5, 4, 4, 1)             # 阵营色篷布
    box(v, 5, 10, 1, 1, 2, 3, 10)            # 货物
    for x in (6, 9):
        box(v, x, x + 1, 0, 0, 0, 1, 4)      # 车轮
    return v


def upscale(voxels: dict, factor: int = 2) -> dict:
    """把模型升到 16 体素/格：每个体素扩成 factor³ 块，世界尺寸不变、分辨率翻倍。"""
    scaled = {}
    for (x, y, z), color in voxels.items():
        for dx in range(factor):
            for dy in range(factor):
                for dz in range(factor):
                    scaled[(x * factor + dx, y * factor + dy, z * factor + dz)] = color
    return scaled


def write_vox(path: Path, voxels: dict) -> None:
    xs = [p[0] for p in voxels]
    ys = [p[1] for p in voxels]
    zs = [p[2] for p in voxels]
    size = (max(xs) + 1, max(ys) + 1, max(zs) + 1)

    xyzi = struct.pack("<i", len(voxels))
    for (x, y, z), color in sorted(voxels.items()):
        xyzi += struct.pack("<4B", x, y, z, color)

    rgba = bytearray()
    for index in range(256):
        r, g, b = PALETTE.get(index + 1, (0, 0, 0))
        a = 255 if index + 1 in PALETTE else 0
        rgba += struct.pack("<4B", r, g, b, a)

    def chunk(name: bytes, content: bytes) -> bytes:
        return name + struct.pack("<ii", len(content), 0) + content

    size_chunk = chunk(b"SIZE", struct.pack("<iii", *size))
    xyzi_chunk = chunk(b"XYZI", xyzi)
    rgba_chunk = chunk(b"RGBA", bytes(rgba))
    children = size_chunk + xyzi_chunk + rgba_chunk
    main = b"MAIN" + struct.pack("<ii", 0, len(children)) + children
    path.write_bytes(b"VOX " + struct.pack("<i", 150) + main)


def main() -> None:
    OUT.mkdir(parents=True, exist_ok=True)
    # 文件名一律中文，与 .references 实体名对齐；升级变体另有专属外观。
    models = {
        "村民.vox": build_villager(),
        "士兵.vox": build_soldier(),
        "树.vox": build_tree(),
        "城镇中心投放.vox": build_town_center(),
        "城镇中心.vox": build_town_center_dark_chinese(),  # 黑暗时代完整 mesh（中国东亚）
        "城镇中心_黑暗时代.vox": build_town_center_dark_chinese(),
        "城镇中心_封建时代.vox": build_town_center_feudal_chinese(),
        "城镇中心_城堡时代.vox": build_town_center_castle_chinese(),
        "城镇中心_帝王时代.vox": build_town_center_imperial_chinese(),
        "兽皮棚.vox": 搭棚(),
        "黑暗茅草棚.vox": 搭黑暗茅草棚(),
        "茅草棚.vox": 搭茅草棚(),
        "木瓦棚.vox": 搭木瓦棚(),
        "飞檐棚.vox": 搭飞檐棚(),
        "浆果桶.vox": 搭浆果桶(),
        "木桶.vox": 搭木桶(),
        "石碑.vox": 搭石碑(),
        "野草.vox": 搭野草(),
        "奇观.vox": build_wonder(),
        "房屋.vox": build_house(),
        "兵营.vox": build_barracks(),
        "石墙.vox": build_wall(),
        "箭塔.vox": build_tower(),
        "市场.vox": build_market(),
        "农田.vox": build_farm(),
        "木栅栏.vox": build_palisade_wall(),
        "城门.vox": build_gate_closed(),
        "城门开启.vox": build_gate_open(),
        "加固墙.vox": build_fortified_wall(),
        "码头.vox": build_dock(),
        "伐木场.vox": build_lumber_camp(),
        "磨坊.vox": build_mill(),
        "采矿营.vox": build_mining_camp(),
        "靶场.vox": build_archery_range(),
        "马厩.vox": build_stable(),
        "铁匠铺.vox": build_blacksmith(),
        "修道院.vox": build_monastery(),
        "大学.vox": build_university(),
        "城堡.vox": build_castle(),
        "攻城武器工厂.vox": build_siege_workshop(),
        # 步兵线
        "剑士.vox": build_infantry(8, 2, "sword", shield=1),
        "长枪兵.vox": build_infantry(3, 2, "spear", shield=1),
        "武装步兵.vox": build_infantry(8, 2, "sword", shield=6),
        "长剑士.vox": build_infantry(8, 2, "sword", shield=10),
        "双手剑士.vox": build_infantry(8, 2, "greatsword"),
        "冠军剑士.vox": build_infantry(8, 2, "greatsword", shield=10),
        "长矛兵.vox": build_infantry(3, 2, "spear", metal=8),
        "戟兵.vox": build_infantry(3, 2, "halberd", metal=8),
        # 弓弩线
        "弓兵.vox": build_infantry(3, 2, "bow", cloth=4),
        "长弓兵.vox": build_infantry(3, 2, "bow", metal=10),
        "弩兵.vox": build_infantry(3, 2, "crossbow", metal=8),
        "强弩兵.vox": build_infantry(3, 2, "crossbow", metal=10),
        "散兵.vox": build_infantry(3, 2, "javelin", cloth=5),
        "精锐散兵.vox": build_infantry(3, 2, "javelin", metal=10, cloth=5),
        "火枪手.vox": build_infantry(4, 2, "gun", metal=15),
        # 骑兵线
        "骑士.vox": build_cavalry(11, 8, 2, "sword"),
        "侦察骑兵.vox": build_cavalry(11, 3, 2, "sword"),
        "轻骑兵.vox": build_cavalry(11, 3, 2, "spear"),
        "骑兵.vox": build_cavalry(11, 8, 2, "sword", trim=10),
        "圣骑士.vox": build_cavalry(11, 8, 2, "sword", trim=10, heave=True),
        "骆驼兵.vox": build_camel(),
        "骑射手.vox": build_cavalry_archer(False),
        "重装骑射手.vox": build_cavalry_archer(True),
        # 攻城与火药
        "冲车.vox": build_battering_ram(),
        "投石车.vox": build_mangonel(),
        "投石机.vox": build_trebuchet(),
        "火炮.vox": build_bombard_cannon(),
        "弩炮.vox": build_scorpion(),
        "重型弩炮.vox": build_scorpion(),
        # 水域与特殊
        "运输船.vox": build_ship("transport"),
        "贸易船.vox": build_ship("trade"),
        "渔船.vox": build_ship("fishing"),
        "战舰.vox": build_ship("warship"),
        "喷火船.vox": build_ship("fire"),
        "爆破船.vox": build_ship("demolition"),
        "炮船.vox": build_ship("cannon"),
        "僧侣.vox": build_monk(),
        "贸易车.vox": build_trade_cart(),
    }
    # 清理旧英文文件名，避免双份并存
    for old in OUT.glob("*.vox"):
        if old.name not in models:
            old.unlink(missing_ok=True)
    # 已按 16 体素/格原生精细建模的不升采样；其余仍 2× 放大到同口径。
    原生精细 = {
        "城镇中心.vox", "城镇中心_黑暗时代.vox", "城镇中心_封建时代.vox",
        "城镇中心_城堡时代.vox", "城镇中心_帝王时代.vox",
        "兽皮棚.vox", "茅草棚.vox", "木瓦棚.vox", "飞檐棚.vox",
        "浆果桶.vox", "木桶.vox", "石碑.vox", "野草.vox",
    }
    for name, voxels in models.items():
        if name not in 原生精细:
            voxels = upscale(voxels)
        write_vox(OUT / name, voxels)
        print(f"{name}: {len(voxels)} voxels")


if __name__ == "__main__":
    main()
