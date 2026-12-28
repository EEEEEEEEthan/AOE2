from pathlib import Path
from struct import iter_unpack, unpack_from
from collections import defaultdict

def 统计(路径):
    数据 = 路径.read_bytes()
    横宽, 纵深, 高度 = unpack_from('<iii', 数据, 32)
    宽 = 横宽+4
    面 = 宽*(高度+4)
    格 = bytearray(面*(纵深+4))
    for 序 in range(len(格)):
        if 序%宽 in (0,宽-1) or 序%面//宽 in (0,高度+3) or 序//面 in (0,纵深+3):
            格[序] = 2
    体素 = list(iter_unpack('4B',数据[60:-1036]))
    def 位置(横,纵,高):
        return 横+2+宽*(高+2)+面*(纵+2)
    for 横,纵,高,色 in 体素:
        格[位置(横,纵,高)] = 2
    栈 = [1+宽+面]
    while 栈:
        点 = 栈.pop()
        for 邻 in (点+1,点-1,点+宽,点-宽,点+面,点-面):
            if not 格[邻]:
                格[邻] = 1
                栈.append(邻)
    分层 = defaultdict(set)
    for 横,纵,高,色 in 体素:
        点 = 位置(横,纵,高)
        for 步,层,列,行 in ((1,横,高,纵),(宽,高,横,纵),(面,纵,横,高)):
            for 方向 in (步,-步):
                if 格[点+方向] == 1:
                    分层[方向,层,色].add((列,行))
    数量 = 0
    for 格子 in 分层.values():
        for 列,行 in sorted(格子):
            if (列,行) not in 格子:
                continue
            末 = 列
            while (末,行) in 格子:
                末 += 1
            while all((号,行) in 格子 for 号 in range(列,末)):
                for 号 in range(列,末):
                    格子.remove((号,行))
                行 += 1
            数量 += 2
    print(路径.stem, (横宽,纵深,高度), 数量, sum(色==1 for *_,色 in 体素))

for 路径 in (Path(__file__).resolve().parent.parent/'assets/vox').glob('中国城镇中心*.vox'):
    统计(路径)
