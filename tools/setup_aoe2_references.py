#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""生成 .references/：仅 md/json（链接+外观要点），不下载原作二进制。"""

from __future__ import annotations

import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
REF = ROOT / ".references"

# wiki 外观图直链（Fandom static /revision/latest）；仅写入 md/json，不落二进制
# 建筑优先用 wiki 上的 DE 外观大图（不是 UI 小图标 / 错链）
BUILDINGS = [
	(
		"城镇中心",
		"TownCenter",
		"https://ageofempires.fandom.com/wiki/Town_Center_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/3/35/AoE2DE_Dark_Age_Town_Center.png/revision/latest",
		"4×4 大厅+屋顶，暗黑时代木构。",
	),
	(
		"房屋",
		"House",
		"https://ageofempires.fandom.com/wiki/House_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/d/db/House_Feudal_DE_AoE2DE.png/revision/latest",
		"2×2 矮屋+茅草坡顶。",
	),
	(
		"兵营",
		"Barracks",
		"https://ageofempires.fandom.com/wiki/Barracks_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/1/11/Barracks_Feudal_DE_AoE2DE.png/revision/latest",
		"训练棚+旗杆，开敞院落。",
	),
	(
		"石墙",
		"Wall",
		"https://ageofempires.fandom.com/wiki/Stone_Wall_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/2/25/Stone_Wall_DE_AoE2DE.png/revision/latest",
		"石砌墙段，1×1。",
	),
	(
		"箭塔",
		"Tower",
		"https://ageofempires.fandom.com/wiki/Watch_Tower_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/0/06/Watch_Tower_DE_AoE2DE.png/revision/latest",
		"高塔射口，石/木。",
	),
	(
		"市场",
		"Market",
		"https://ageofempires.fandom.com/wiki/Market_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/a/a6/Market_Feudal_DE_AoE2DE.png/revision/latest",
		"摊棚+尖顶。",
	),
	(
		"农田",
		"Farm",
		"https://ageofempires.fandom.com/wiki/Farm_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/9/98/FarmDE.png/revision/latest",
		"田埂网格作物，极矮。",
	),
	(
		"码头",
		"Dock",
		"https://ageofempires.fandom.com/wiki/Dock_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/6/64/Dock_Feudal_DE_AoE2DE.png/revision/latest",
		"水边木码头。",
	),
	(
		"伐木场",
		"LumberCamp",
		"https://ageofempires.fandom.com/wiki/Lumber_Camp_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/3/3c/LumberCamp_DE_AoE2DE.png/revision/latest",
		"开敞木棚+原木堆。",
	),
	(
		"磨坊",
		"Mill",
		"https://ageofempires.fandom.com/wiki/Mill_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/e/e5/Mill_Feudal_DE_AoE2DE.png/revision/latest",
		"石/木基+风车叶。",
	),
	(
		"采矿营",
		"MiningCamp",
		"https://ageofempires.fandom.com/wiki/Mining_Camp_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/6/65/MiningCamp_DE_AoE2DE.png/revision/latest",
		"木棚+矿石堆。",
	),
	(
		"木栅栏",
		"PalisadeWall",
		"https://ageofempires.fandom.com/wiki/Palisade_Wall_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/d/d8/Palisade_wall_aoe2de.png/revision/latest",
		"尖顶木桩墙。",
	),
	(
		"城门",
		"Gate",
		"https://ageofempires.fandom.com/wiki/Gate_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/f/f6/Gate_aoe2de.png/revision/latest",
		"可开关城门段。",
	),
	(
		"加固墙",
		"FortifiedWall",
		"https://ageofempires.fandom.com/wiki/Fortified_Wall_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/6/69/Fortified_Wall_DE_AoE2DE.png/revision/latest",
		"加厚石墙。",
	),
	(
		"靶场",
		"ArcheryRange",
		"https://ageofempires.fandom.com/wiki/Archery_Range_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/4/46/ArcheryRange_Feudal_DE_AoE2DE.png/revision/latest",
		"木棚靶场。",
	),
	(
		"马厩",
		"Stable",
		"https://ageofempires.fandom.com/wiki/Stable_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/b/b7/Stable_Feudal_DE_AoE2DE.png/revision/latest",
		"马厩棚屋。",
	),
	(
		"铁匠铺",
		"Blacksmith",
		"https://ageofempires.fandom.com/wiki/Blacksmith_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/d/d6/Blacksmith_Feudal_DE_AoE2DE.png/revision/latest",
		"石炉烟囱+砧。",
	),
	(
		"修道院",
		"Monastery",
		"https://ageofempires.fandom.com/wiki/Monastery_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/5/56/Monastery_DE_AoE2DE.png/revision/latest",
		"石砌教堂体量。",
	),
	(
		"大学",
		"University",
		"https://ageofempires.fandom.com/wiki/University_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/6/65/University_Castle_DE_AoE2DE.png/revision/latest",
		"穹顶/尖顶学馆。",
	),
	(
		"城堡",
		"Castle",
		"https://ageofempires.fandom.com/wiki/Castle_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/3/36/Castle_aoe2DE.png/revision/latest",
		"大型石堡角楼。",
	),
	(
		"攻城武器工厂",
		"SiegeWorkshop",
		"https://ageofempires.fandom.com/wiki/Siege_Workshop_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/4/4f/SiegeWorkshop_DE_AoE2DE.png/revision/latest",
		"开敞木作大棚。",
	),
	(
		"奇观",
		"Wonder",
		"https://ageofempires.fandom.com/wiki/Wonder_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/4/44/Wonder_aoe2DE.png/revision/latest",
		"文明标志性巨构。",
	),
]

UNITS = [
	(
		"村民",
		"Villager",
		"https://ageofempires.fandom.com/wiki/Villager_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/6/68/MaleVillDE.jpg/revision/latest",
		"短衣、工具，无盔。",
	),
	(
		"剑士",
		"Swordsman",
		"https://ageofempires.fandom.com/wiki/Militia_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/3/3a/MilitiaDE.png/revision/latest",
		"民兵/剑士线基础外观。",
	),
	(
		"长枪兵",
		"Spearman",
		"https://ageofempires.fandom.com/wiki/Spearman_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/5/5b/Spearman_aoe2DE.png/revision/latest",
		"持长矛步兵。",
	),
	(
		"弓兵",
		"Archer",
		"https://ageofempires.fandom.com/wiki/Archer_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/d/dd/Archer_aoe2DE.png/revision/latest",
		"持弓轻甲。",
	),
	(
		"骑士",
		"Knight",
		"https://ageofempires.fandom.com/wiki/Knight_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/7/7e/Knight_aoe2DE.png/revision/latest",
		"着甲骑兵。",
	),
	(
		"侦察骑兵",
		"Scout",
		"https://ageofempires.fandom.com/wiki/Scout_Cavalry_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/d/d0/Scoutcavalry_aoe2DE.png/revision/latest",
		"轻装骑马。",
	),
	(
		"骆驼兵",
		"Camel",
		"https://ageofempires.fandom.com/wiki/Camel_Rider_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/f/ff/Camelrider_aoe2DE.png/revision/latest",
		"骆驼骑手。",
	),
	(
		"散兵",
		"Skirmisher",
		"https://ageofempires.fandom.com/wiki/Skirmisher_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/1/11/Skirmisher_aoe2DE.png/revision/latest",
		"持投矛轻装。",
	),
	(
		"僧侣",
		"Monk",
		"https://ageofempires.fandom.com/wiki/Monk_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/e/e9/Monk_aoe2DE.png/revision/latest",
		"袍服无甲。",
	),
	(
		"贸易车",
		"TradeCart",
		"https://ageofempires.fandom.com/wiki/Trade_Cart_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/5/54/Tradecart_aoe2DE.png/revision/latest",
		"双轮货车。",
	),
	(
		"冲车",
		"BatteringRam",
		"https://ageofempires.fandom.com/wiki/Battering_Ram_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/c/c3/Battering_ram_aoe2DE.png/revision/latest",
		"带顶木冲车。",
	),
	(
		"投石车",
		"Mangonel",
		"https://ageofempires.fandom.com/wiki/Mangonel_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/4/43/Mangonel_aoe2DE.png/revision/latest",
		"扭力投石机。",
	),
	(
		"投石机",
		"Trebuchet",
		"https://ageofempires.fandom.com/wiki/Trebuchet",
		"https://static.wikia.nocookie.net/ageofempires/images/3/31/Trebuchet_aoe2DE.png/revision/latest",
		"配重投石机。",
	),
	(
		"弩炮",
		"Scorpion",
		"https://ageofempires.fandom.com/wiki/Scorpion_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/7/7d/Scorpion_aoe2DE.png/revision/latest",
		"车载弩炮。",
	),
	(
		"火枪手",
		"HandCannoneer",
		"https://ageofempires.fandom.com/wiki/Hand_Cannoneer",
		"https://static.wikia.nocookie.net/ageofempires/images/4/47/Hand_cannoneer_aoe2DE.png/revision/latest",
		"手持火门枪。",
	),
	(
		"火炮",
		"BombardCannon",
		"https://ageofempires.fandom.com/wiki/Bombard_Cannon",
		"https://static.wikia.nocookie.net/ageofempires/images/8/80/Bombard_cannon_aoe2DE.png/revision/latest",
		"轮式火炮。",
	),
	(
		"骑射手",
		"CavalryArcher",
		"https://ageofempires.fandom.com/wiki/Cavalry_Archer_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/b/b1/Cavalryarcher_aoe2DE.png/revision/latest",
		"马上弓手。",
	),
	(
		"渔船",
		"FishingShip",
		"https://ageofempires.fandom.com/wiki/Fishing_Ship_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/f/f4/FishingShipDE.png/revision/latest",
		"小型渔船。",
	),
	(
		"运输船",
		"TransportShip",
		"https://ageofempires.fandom.com/wiki/Transport_Ship_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/d/db/Transportship_aoe2DE.png/revision/latest",
		"运兵船。",
	),
	(
		"战舰",
		"Warship",
		"https://ageofempires.fandom.com/wiki/War_Galley_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/a/aa/War_galley_aoe2DE.png/revision/latest",
		"加莱战舰。",
	),
	(
		"喷火船",
		"FireShip",
		"https://ageofempires.fandom.com/wiki/Fire_Ship_(Age_of_Empires_II)",
		"https://static.wikia.nocookie.net/ageofempires/images/5/5d/Fireship_aoe2DE.png/revision/latest",
		"喷火船首。",
	),
	(
		"爆破船",
		"DemolitionShip",
		"https://ageofempires.fandom.com/wiki/Demolition_Ship",
		"https://static.wikia.nocookie.net/ageofempires/images/4/4c/Demoship_aoe2DE.png/revision/latest",
		"炸药船。",
	),
	(
		"贸易船",
		"TradeShip",
		"https://ageofempires.fandom.com/wiki/Trade_Cog",
		"https://static.wikia.nocookie.net/ageofempires/images/8/88/Trade_cog_aoe2DE.png/revision/latest",
		"贸易柯克船。",
	),
	(
		"炮船",
		"CannonGalleon",
		"https://ageofempires.fandom.com/wiki/Cannon_Galleon",
		"https://static.wikia.nocookie.net/ageofempires/images/4/4e/Cannon_galleon_aoe2DE.png/revision/latest",
		"舷炮帆船。",
	),
]


def write_md(path: Path, kind: str, name: str, ident: str, wiki: str, image: str, look: str) -> None:
	path.write_text(
		"\n".join(
			[
				f"# {name}",
				"",
				f"- 类型：{kind}",
				f"- 项目标识：`{ident}`",
				f"- AOE2 对照：{name}",
				f"- Wiki：{wiki}",
				f"- 参考图链接：{image}",
				f"- 外观要点：{look}",
				"",
				"## 版权",
				"",
				"- 《Age of Empires II / Definitive Edition》版权归 Microsoft / World's Edge / Forgotten Empires 等权利方。",
				"- 本文件只记录公开 wiki 链接与外观文字，**不存储、不提交原作二进制**。",
				"- 仅供本地体素建模对照；不得把原作资源打进发布包。",
				"",
			]
		),
		encoding="utf-8",
		newline="\n",
	)


def main() -> int:
	REF.mkdir(parents=True, exist_ok=True)
	(REF / "建筑").mkdir(exist_ok=True)
	(REF / "单位").mkdir(exist_ok=True)
	(REF / "README.md").write_text(
		"""# AOE2 原作参考（仅链接与说明）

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
""",
		encoding="utf-8",
		newline="\n",
	)

	rows = [
		"# 覆盖清单",
		"",
		"| 分类 | 项目名 | 标识 | 参考图链接 |",
		"| --- | --- | --- | --- |",
	]
	manifest: dict = {"buildings": [], "units": [], "policy": "markdown_links_only_no_binaries"}

	for name, ident, wiki, image, look in BUILDINGS:
		base = REF / "建筑" / name
		base.mkdir(parents=True, exist_ok=True)
		write_md(base / "外观要点.md", "建筑", name, ident, wiki, image, look)
		rows.append(f"| 建筑 | {name} | `{ident}` | {image} |")
		manifest["buildings"].append(
			{"name": name, "id": ident, "wiki": wiki, "image_url": image}
		)

	for name, ident, wiki, image, look in UNITS:
		base = REF / "单位" / name
		base.mkdir(parents=True, exist_ok=True)
		write_md(base / "外观要点.md", "单位", name, ident, wiki, image, look)
		rows.append(f"| 单位 | {name} | `{ident}` | {image} |")
		manifest["units"].append(
			{"name": name, "id": ident, "wiki": wiki, "image_url": image}
		)

	rows += [
		"",
		"## 说明",
		"",
		"- 建筑来自 `BuildingTypes`；单位覆盖可生产家族基础兵与船/僧侣/贸易等。",
		"- 升级变体（长剑士、圣骑士等）可共用同系 wiki 外观，未逐条拆目录。",
		"- 原作二进制默认不进仓；用 `python tools/download_aoe2_references.py` 仅落本地。",
		"",
	]
	(REF / "覆盖清单.md").write_text("\n".join(rows) + "\n", encoding="utf-8", newline="\n")
	(REF / "映射清单.json").write_text(
		json.dumps(manifest, ensure_ascii=False, indent=2) + "\n",
		encoding="utf-8",
		newline="\n",
	)
	print(f"建筑 {len(BUILDINGS)}，单位 {len(UNITS)} → {REF}")
	return 0


if __name__ == "__main__":
	raise SystemExit(main())
