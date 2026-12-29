"""传入黑暗、封建原图及可选的帝王原图路径，生成原图、回投、半透明叠图。"""
from pathlib import Path
from struct import iter_unpack, unpack_from
from sys import argv
from PIL import Image, ImageDraw, ImageFilter

目录 = Path(__file__).resolve().parent
画布 = Image.new("RGB", (3000, 1344))
换色画布 = Image.new("RGB", (3000, 1344))
预览色 = ((58, 68, 220), (255, 201, 48), (224, 48, 40))
全览 = Image.new("RGB", (2000, 1344), (111, 126, 61))
for 行, 名称 in enumerate(("黑暗", "封建", "城堡", "帝王")):
    if 行 >= 2:
        原图 = Image.new("RGB", (1000, 672))
    else:
        原图 = Image.open(argv[行+1]).convert("RGB")
        if 行:
            原图 = 原图.crop((30, 188, 280, 356))
        原图 = 原图.resize((1000, 672 if 行 else 624), Image.Resampling.BICUBIC)
    数据 = (目录.parent / f"assets/vox/中国城镇中心_{名称}时代.vox").read_bytes()
    尺寸 = unpack_from("<iii", 数据, 32)
    assert 尺寸[:2] == (64, 64)
    模型 = {(横, 纵, 高): 色 for 横, 纵, 高, 色 in iter_unpack("4B", 数据[60:-1036])}
    print(名称, 尺寸, len(模型))
    色表 = 数据[-1024:]
    assert 1 in 模型.values() and not {35, 36, 46}.intersection(模型.values())
    if 行 == 3:
        # 仅用于检查体块遮挡，平行光沿高度向左投影。
        阴影 = Image.new("L", 原图.size)
        投影笔 = ImageDraw.Draw(阴影)
        光深 = {}
        for 横, 纵, 高 in 模型:
            光线 = (横-高//3, 纵+高//6)
            光深[光线] = max(高, 光深.get(光线, -1))
            落横, 落纵 = 光线
            左, 上 = 500+6*(落横-落纵), 328+3*(落横+落纵)
            投影笔.ellipse((左-8, 上-4, 左+8, 上+4), fill=145)
        阴影 = 阴影.filter(ImageFilter.GaussianBlur(6))
    for 列, 玩家色 in enumerate(预览色 if 行 < 2 else 预览色[:2] if 行 == 3 else 预览色[:1]):
        色表 = bytes(玩家色) + 色表[3:]
        图 = Image.new("RGB", 原图.size, (111, 126, 61))
        if 行 == 3:
            图.paste((30, 23, 22), (0, 0), 阴影)
        笔 = ImageDraw.Draw(图)
        for 横, 纵, 高 in sorted(模型, key=sum):
            左 = (500 if 行 else 520)+6*(横-纵)
            上 = (328 if 行 else 232)+3*(横+纵)-7.348*高
            色 = 4*(模型[横, 纵, 高]-1)
            for 邻, 亮, 面 in (
                ((横+1, 纵, 高), .85, [(0,0),(3,-1.5),(3,2.17),(0,3.67)]),
                ((横, 纵+1, 高), .58, [(0,0),(-3,-1.5),(-3,2.17),(0,3.67)]),
                ((横, 纵, 高+1), 1.08, [(0,0),(3,-1.5),(0,-3),(-3,-1.5)])):
                if 邻 not in 模型:
                    if 行 == 3:
                        遮挡 = 光深[横-高//3, 纵+高//6] - 高
                        if 遮挡 > 2:
                            亮 *= .61
                        elif 色 in (196, 200, 204):
                            亮 = .9 + .13*(亮 > .8)
                    笔.polygon([(左+2*甲, 上+2*乙) for 甲, 乙 in 面], tuple(min(255, round(值*亮)) for 值 in 色表[色:色+3]))
        if 行 == 3 and 列 == 1 and len(argv) > 3:
            参考 = Image.open(argv[3]).convert("RGB")
            投影 = Image.new("RGB", (908, 681), (111, 126, 61))
            投影.paste(图, (-57, 22))
            投影 = 投影.resize(参考.size, 1)
            对照 = Image.new("RGB", (参考.width*3, 参考.height))
            for 序, 单图 in enumerate((参考, 投影, Image.blend(参考, 投影, .5))):
                对照.paste(单图, (参考.width*序, 0))
            对照.save(目录 / "帝王回投对照.png")
        if 列 == 0:
            全览.paste(图, (行%2*1000, 行//2*672))
        if 行 >= 2:
            continue
        换色画布.paste(图, (列*1000, 行*672))
        if 列 == 行:
            参考配色图 = 图
    if 行 >= 2:
        continue
    图 = 参考配色图
    for 列, 图片 in enumerate((原图, 图, Image.blend(图, 原图, .5))):
        画布.paste(图片, (列*1000, 行*672))
画布.resize((2250, 1008), 1).save(目录 / "木构回投对照.png")
换色画布.resize((1500, 672), 1).save(目录 / "玩家换色.png")
全览.resize((1200, 806), 1).save(目录 / "中国城镇中心对比16.png")
