#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""生成 .references/：仅 md/json（链接+外观要点），不下载原作二进制。"""

from __future__ import annotations

import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
REF = ROOT / ".references"

# wiki 缩略图直链（Fandom static）；仅作本地对照链接写入 md
IMG = {
	"town_center": "https://static.wikia.nocookie.net/ageofempires/images/6/68/Towncenter_aoe2DE.png/revision/latest",
	"house": "https://static.wikia.nocookie.net/ageofempires/images/3/37/House_aoe2DE.png/revision/latest",
	"barracks": "https://static.wikia.nocookie.net/ageofempires/images/5/50/Barracks_aoe2DE.png/revision/latest",
	"wall": "https://static.wikia.nocookie.net/ageofempires/images/d/d8/Palisade_wall_aoe2de.png/revision/latest",
	"tower": "https://static.wikia.nocookie.net/ageofempires/images/6/6b/Watch_Tower_icon_AoE2DE.png/revision/latest",
	"market": "https://static.wikia.nocookie.net/ageofempires/images/3/3b/Market_aoe2DE.png/revision/latest",
	"farm": "https://static.wikia.nocookie.net/ageofempires/images/9/98/FarmDE.png/revision/latest",
	"dock": "https://static.wikia.nocookie.net/ageofempires/images/4/49/Dock_aoe2de.png/revision/latest",
	"lumber_camp": "https://static.wikia.nocookie.net/ageofempires/images/2/28/Lumber_camp_aoe2de.png/revision/latest",
	"mill": "https://static.wikia.nocookie.net/ageofempires/images/5/5a/Mill_aoe2de.png/revision/latest",
	"mining_camp": "https://static.wikia.nocookie.net/ageofempires/images/3/32/Mining_camp_aoe2de.png/revision/latest",
	"palisade_wall": "https://static.wikia.nocookie.net/ageofempires/images/d/d8/Palisade_wall_aoe2de.png/revision/latest",
	"gate": "https://static.wikia.nocookie.net/ageofempires/images/f/f6/Gate_aoe2de.png/revision/latest",
	"fortified_wall": "https://static.wikia.nocookie.net/ageofempires/images/d/d8/Palisade_wall_aoe2de.png/revision/latest",
	"archery_range": "https://static.wikia.nocookie.net/ageofempires/images/4/42/Archery_range_aoe2DE.png/revision/latest",
	"stable": "https://static.wikia.nocookie.net/ageofempires/images/2/2d/Stable_aoe2DE.png/revision/latest",
	"blacksmith": "https://static.wikia.nocookie.net/ageofempires/images/6/64/Blacksmith_aoe2de.png/revision/latest",
	"monastery": "https://static.wikia.nocookie.net/ageofempires/images/7/78/MonasteryAoe2DE.png/revision/latest",
	"university": "https://static.wikia.nocookie.net/ageofempires/images/9/92/University_AoE2_DE.png/revision/latest",
	"castle": "https://static.wikia.nocookie.net/ageofempires/images/4/44/Wonder_aoe2DE.png/revision/latest",
	"siege_workshop": "https://static.wikia.nocookie.net/ageofempires/images/5/50/Barracks_aoe2DE.png/revision/latest",
	"wonder": "https://static.wikia.nocookie.net/ageofempires/images/4/44/Wonder_aoe2DE.png/revision/latest",
	"villager": "https://static.wikia.nocookie.net/ageofempires/images/6/68/MaleVillDE.jpg/revision/latest",
	"boar": "https://static.wikia.nocookie.net/ageofempires/images/e/e3/Boar_aoe2DE.png/revision/latest",
	"tree": "https://static.wikia.nocookie.net/ageofempires/images/1/17/Tree_icon_AoEDE.png/revision/latest",
	"soldier": "https://static.wikia.nocookie.net/ageofempires/images/6/68/MaleVillDE.jpg/revision/latest",
}

BUILDINGS = [
	("城镇中心", "TownCenter", "town_center", "https://ageofempires.fandom.com/wiki/Town_Center_(Age_of_Empires_II)", "4×4 大厅+屋顶，暗黑时代木构。"),
	("房屋", "House", "house", "https://ageofempires.fandom.com/wiki/House_(Age_of_Empires_II)", "2×2 矮屋+茅草坡顶。"),
	("兵营", "Barracks", "barracks", "https://ageofempires.fandom.com/wiki/Barracks_(Age_of_Empires_II)", "训练棚+旗杆，开敞院落。"),
	("石墙", "Wall", "wall", "https://ageofempires.fandom.com/wiki/Stone_Wall_(Age_of_Empires_II)", "石砌墙段，1×1。"),
	("箭塔", "Tower", "tower", "https://ageofempires.fandom.com/wiki/Watch_Tower_(Age_of_Empires_II)", "高塔射口，石/木。"),
	("市场", "Market", "market", "https://ageofempires.fandom.com/wiki/Market_(Age_of_Empires_II)", "摊棚+尖顶。"),
	("农田", "Farm", "farm", "https://ageofempires.fandom.com/wiki/Farm_(Age_of_Empires_II)", "田埂网格作物，极矮。"),
	("码头", "Dock", "dock", "https://ageofempires.fandom.com/wiki/Dock_(Age_of_Empires_II)", "水边木码头。"),
	("伐木场", "LumberCamp", "lumber_camp", "https://ageofempires.fandom.com/wiki/Lumber_Camp_(Age_of_Empires_II)", "开敞木棚+原木堆。"),
	("磨坊", "Mill", "mill", "https://ageofempires.fandom.com/wiki/Mill_(Age_of_Empires_II)", "石/木基+风车叶。"),
	("采矿营", "MiningCamp", "mining_camp", "https://ageofempires.fandom.com/wiki/Mining_Camp_(Age_of_Empires_II)", "木棚+矿石堆。"),
	("木栅栏", "PalisadeWall", "palisade_wall", "https://ageofempires.fandom.com/wiki/Palisade_Wall_(Age_of_Empires_II)", "尖顶木桩墙。"),
	("城门", "Gate", "gate", "https://ageofempires.fandom.com/wiki/Gate_(Age_of_Empires_II)", "可开关城门段。"),
	("加固墙", "FortifiedWall", "fortified_wall", "https://ageofempires.fandom.com/wiki/Fortified_Wall_(Age_of_Empires_II)", "加厚石墙。"),
	("靶场", "ArcheryRange", "archery_range", "https://ageofempires.fandom.com/wiki/Archery_Range_(Age_of_Empires_II)", "木棚靶场。"),
	("马厩", "Stable", "stable", "https://ageofempires.fandom.com/wiki/Stable_(Age_of_Empires_II)", "马厩棚屋。"),
	("铁匠铺", "Blacksmith", "blacksmith", "https://ageofempires.fandom.com/wiki/Blacksmith_(Age_of_Empires_II)", "石炉烟囱+砧。"),
	("修道院", "Monastery", "monastery", "https://ageofempires.fandom.com/wiki/Monastery_(Age_of_Empires_II)", "石砌教堂体量。"),
	("大学", "University", "university", "https://ageofempires.fandom.com/wiki/University_(Age_of_Empires_II)", "穹顶/尖顶学馆。"),
	("城堡", "Castle", "castle", "https://ageofempires.fandom.com/wiki/Castle_(Age_of_Empires_II)", "大型石堡角楼。"),
	("攻城武器工厂", "SiegeWorkshop", "siege_workshop", "https://ageofempires.fandom.com/wiki/Siege_Workshop_(Age_of_Empires_II)", "开敞木作大棚。"),
	("奇观", "Wonder", "wonder", "https://ageofempires.fandom.com/wiki/Wonder_(Age_of_Empires_II)", "文明标志性巨构。"),
]

# 单位：中文名, 英文键/wiki slug 近似, 图键, wiki, 外观
UNITS = [
	("村民", "Villager", "villager", "https://ageofempires.fandom.com/wiki/Villager_(Age_of_Empires_II)", "短衣、工具，无盔。"),
	("剑士", "Swordsman", "soldier", "https://ageofempires.fandom.com/wiki/Militia_(Age_of_Empires_II)", "民兵/剑士线基础外观。"),
	("长枪兵", "Spearman", "soldier", "https://ageofempires.fandom.com/wiki/Spearman_(Age_of_Empires_II)", "持长矛步兵。"),
	("弓兵", "Archer", "soldier", "https://ageofempires.fandom.com/wiki/Archer_(Age_of_Empires_II)", "持弓轻甲。"),
	("骑士", "Knight", "soldier", "https://ageofempires.fandom.com/wiki/Knight_(Age_of_Empires_II)", "着甲骑兵。"),
	("侦察骑兵", "Scout", "soldier", "https://ageofempires.fandom.com/wiki/Scout_Cavalry_(Age_of_Empires_II)", "轻装骑马。"),
	("骆驼兵", "Camel", "soldier", "https://ageofempires.fandom.com/wiki/Camel_Rider_(Age_of_Empires_II)", "骆驼骑手。"),
	("散兵", "Skirmisher", "soldier", "https://ageofempires.fandom.com/wiki/Skirmisher_(Age_of_Empires_II)", "持投矛轻装。"),
	("僧侣", "Monk", "soldier", "https://ageofempires.fandom.com/wiki/Monk_(Age_of_Empires_II)", "袍服无甲。"),
	("贸易车", "TradeCart", "soldier", "https://ageofempires.fandom.com/wiki/Trade_Cart_(Age_of_Empires_II)", "双轮货车。"),
	("冲车", "BatteringRam", "soldier", "https://ageofempires.fandom.com/wiki/Battering_Ram_(Age_of_Empires_II)", "带顶木冲车。"),
	("投石车", "Mangonel", "soldier", "https://ageofempires.fandom.com/wiki/Mangonel_(Age_of_Empires_II)", "扭力投石机。"),
	("投石机", "Trebuchet", "soldier", "https://ageofempires.fandom.com/wiki/Trebuchet_(Age_of_Empires_II)", "配重投石机。"),
	("弩炮", "Scorpion", "soldier", "https://ageofempires.fandom.com/wiki/Scorpion_(Age_of_Empires_II)", "车载弩炮。"),
	("火枪手", "HandCannoneer", "soldier", "https://ageofempires.fandom.com/wiki/Hand_Cannoneer", "手持火门枪。"),
	("火炮", "BombardCannon", "soldier", "https://ageofempires.fandom.com/wiki/Bombard_Cannon", "轮式火炮。"),
	("骑射手", "CavalryArcher", "soldier", "https://ageofempires.fandom.com/wiki/Cavalry_Archer_(Age_of_Empires_II)", "马上弓手。"),
	("渔船", "FishingShip", "soldier", "https://ageofempires.fandom.com/wiki/Fishing_Ship_(Age_of_Empires_II)", "小型渔船。"),
	("运输船", "TransportShip", "soldier", "https://ageofempires.fandom.com/wiki/Transport_Ship_(Age_of_Empires_II)", "运兵船。"),
	("战舰", "Warship", "soldier", "https://ageofempires.fandom.com/wiki/War_Galley_(Age_of_Empires_II)", "加莱战舰。"),
	("喷火船", "FireShip", "soldier", "https://ageofempires.fandom.com/wiki/Fire_Ship_(Age_of_Empires_II)", "喷火船首。"),
	("爆破船", "DemolitionShip", "soldier", "https://ageofempires.fandom.com/wiki/Demolition_Ship_(Age_of_Empires_II)", "炸药船。"),
	("贸易船", "TradeShip", "soldier", "https://ageofempires.fandom.com/wiki/Trade_Cog_(Age_of_Empires_II)", "贸易柯克船。"),
	("炮船", "CannonGalleon", "soldier", "https://ageofempires.fandom.com/wiki/Cannon_Galleon", "舷炮帆船。"),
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

```
.references\\下载参考图.bat
```

或：`python tools/download_aoe2_references.py`

图片写入各实体 `参考图/`（已 gitignore）。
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

	for name, ident, img_key, wiki, look in BUILDINGS:
		base = REF / "建筑" / name
		base.mkdir(parents=True, exist_ok=True)
		image = IMG[img_key]
		write_md(base / "外观要点.md", "建筑", name, ident, wiki, image, look)
		rows.append(f"| 建筑 | {name} | `{ident}` | {image} |")
		manifest["buildings"].append(
			{"name": name, "id": ident, "wiki": wiki, "image_url": image}
		)

	for name, ident, img_key, wiki, look in UNITS:
		base = REF / "单位" / name
		base.mkdir(parents=True, exist_ok=True)
		image = IMG[img_key]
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
		"- 原作二进制默认不进仓；用下载脚本仅落本地。",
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
