# AOE2 原作参考（仅链接与说明）

对照《帝国时代2》原作为本仓库已定义建筑/单位提供体素建模参考。本目录只有两个入口：
本说明与机器可读的 `映射清单.json`（字段：`name` / `id` / `wiki` / `image_url` / `look`）。

## 策略

- **不把原作二进制进 git**，只登记公开 wiki 链接与外观文字。
- 单一数据源 `映射清单.json`：建筑/单位逐条记录 wiki、参考图直链与外观要点，供脚本与建模对照读取，不再按实体散落同名 md。
- 新增或修改实体时改 `tools/setup_aoe2_references.py` 的 `BUILDINGS` / `UNITS` 后重跑本脚本。

## 本地下载参考图

```bash
python tools/download_aoe2_references.py
python tools/download_aoe2_references.py --units-only
python tools/download_aoe2_references.py --buildings-only
```

脚本读 `映射清单.json`，图片写入 `建筑|单位/<中文名>/参考图/<中文名>.<扩展名>`（已 gitignore）。

## 版权

- 《Age of Empires II / Definitive Edition》版权归 Microsoft / World's Edge / Forgotten Empires 等权利方。
- 本目录只记录公开 wiki 链接与外观文字，**不存储、不提交原作二进制**。
- 仅供本地体素建模对照；不得把原作资源打进发布包。
