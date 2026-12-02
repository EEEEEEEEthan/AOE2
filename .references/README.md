# AOE2 原作参考（仅链接与说明）

对照《帝国时代2》原作为本仓库已定义建筑/单位提供体素建模参考。

## 策略

- **不把原作二进制进 git**
- 每个实体一个中文目录 + `外观要点.md`（wiki / 参考图直链 + 外观要点）
- 汇总：`覆盖清单.md`、`映射清单.json`

## 本地下载参考图

```bash
python tools/download_aoe2_references.py
python tools/download_aoe2_references.py --units-only
python tools/download_aoe2_references.py --buildings-only
```

图片写入各实体 `参考图/<中文名>.<扩展名>`（已 gitignore）。
