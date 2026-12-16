class_name 战役数据
extends RefCounted
## 战役的唯一数据来源：只含一个「新手战役」章节，三关按顺序解锁。
## 每关配置覆盖项直接对应 MatchSetup.config 的键，进入任务时逐项套用。

const 章节名称 := "新手战役"
const 章节简介 := "从阿拉伯的荒野起步，一步步建立你的帝国。"


## 任务定义（不含解锁状态），顺序即解锁顺序。
## id 用于玩家档案持久化，名称/简介与目标/提示供界面与加载页展示，配置逐项覆盖 MatchSetup.config。
func 任务定义() -> Array:
	return [
		{
			"id": "campaign_novice_1",
			"名称": "初出茅庐",
			"简介": "在阿拉伯的荒野站稳脚跟，击败唯一的对手。",
			"目标": [
				"建造一座兵营",
				"累计采集 300 单位资源",
				"击败 3 名敌军",
				"坚守阵地 30 秒",
			],
			"提示": "敌军在东北方扎营，先发展经济并建造兵营，再迎击来犯之敌。",
			"配置": {
				"player_count": 2,
				"map_type": MatchSetup.ARABIA_MAP_TYPE,
				"map_name": MatchSetup.ARABIA_MAP_NAME,
				"map_width": 48,
				"map_height": 48,
				"ai_difficulty": 1,
				"civ_ids": [1, 2],
				"player_teams": [0, 1, 2, 3],
				"victory_rules": 1,
				"starting_wood": MatchSetup.DEFAULT_STARTING_WOOD,
				"starting_food": MatchSetup.DEFAULT_STARTING_FOOD,
				"starting_gold": MatchSetup.DEFAULT_STARTING_GOLD,
				"starting_stone": MatchSetup.DEFAULT_STARTING_STONE,
				"starting_age": 0,
				"game_mode": MatchSetup.GAME_MODE_STANDARD,
			},
		},
		{
			"id": "campaign_novice_2",
			"名称": "拓土开疆",
			"简介": "在更大的阿拉伯地图上，同时抵挡两名对手。",
			"目标": [
				"派一名单位抵达地图中央的集会点",
				"击败 8 名敌军",
				"累计采集 600 单位资源",
			],
			"提示": "派单位探明地图中央会引来敌军援军，提前扩充军队再前进。",
			"配置": {
				"player_count": 3,
				"map_type": MatchSetup.ARABIA_MAP_TYPE,
				"map_name": MatchSetup.ARABIA_MAP_NAME,
				"map_width": 64,
				"map_height": 64,
				"ai_difficulty": 2,
				"civ_ids": [1, 2, 3],
				"player_teams": [0, 1, 2, 3],
				"victory_rules": 1,
				"starting_wood": MatchSetup.DEFAULT_STARTING_WOOD,
				"starting_food": MatchSetup.DEFAULT_STARTING_FOOD,
				"starting_gold": MatchSetup.DEFAULT_STARTING_GOLD,
				"starting_stone": MatchSetup.DEFAULT_STARTING_STONE,
				"starting_age": 0,
				"game_mode": MatchSetup.GAME_MODE_STANDARD,
			},
		},
		{
			"id": "campaign_novice_3",
			"名称": "帝国崛起",
			"简介": "在黑森林深处修建奇观，成就一代帝国。",
			"目标": [
				"累计采集 800 单位资源",
				"击败 6 名敌军",
				"修建一座奇观",
				"守护奇观 20 秒",
			],
			"提示": "奇观落成后会引来三路敌军，守军与资源都要提前储备。",
			"配置": {
				"player_count": 4,
				"map_type": MatchSetup.BLACK_FOREST_MAP_TYPE,
				"map_name": MatchSetup.BLACK_FOREST_MAP_NAME,
				"map_width": 96,
				"map_height": 96,
				"ai_difficulty": 3,
				"civ_ids": [1, 2, 3, 4],
				"player_teams": [0, 1, 2, 3],
				"victory_rules": 4,
				"starting_wood": 1000,
				"starting_food": 500,
				"starting_gold": 300,
				"starting_stone": 400,
				"starting_age": 0,
				"game_mode": MatchSetup.GAME_MODE_WONDER_RACE,
			},
		},
	]
