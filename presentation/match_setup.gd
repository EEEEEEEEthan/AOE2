extends Node
## 对局参数与预加载结果的跨场景中转站。
## 菜单先配置参数，加载场景据此生成对局，再把准备好的桥接与地形交给对局场景，
## 避免对局场景在 _ready 里同步重建成千上万的格子而黑屏。

const DEFAULT_SEED := 20261127
const DEFAULT_PLAYER_COUNT := 2
const ARABIA_MAP_TYPE := 0
const ISLANDS_MAP_TYPE := 1
const BLACK_FOREST_MAP_TYPE := 2
const ARENA_MAP_TYPE := 3
const ARABIA_MAP_NAME := "阿拉伯"
const ISLANDS_MAP_NAME := "群岛"
const BLACK_FOREST_MAP_NAME := "黑森林"
const ARENA_MAP_NAME := "竞技场"
const DEFAULT_MAP_WIDTH := 64
const DEFAULT_MAP_HEIGHT := 64
const DEFAULT_STARTING_WOOD := 200
const DEFAULT_STARTING_FOOD := 200
const DEFAULT_STARTING_GOLD := 100
const DEFAULT_STARTING_STONE := 200
const DEFAULT_STARTING_AGE := 0
## 地图尺寸、起始资源与起始时代的可选档位，单人对局设置与多人大厅共用，避免两处各写一套常量。
const MAP_SIZES := [Vector2i(48, 48), Vector2i(64, 64), Vector2i(96, 96)]
const MAP_SIZE_NAMES := ["小（48×48）", "中（64×64）", "大（96×96）"]
const STARTING_RESOURCE_PRESETS := [
	[200, 200, 100, 200],
	[100, 100, 50, 100],
	[1000, 500, 300, 400],
	[20000, 20000, 20000, 20000],
]
const STARTING_RESOURCE_NAMES := ["标准", "低", "高", "极多"]
const STARTING_AGES := [0, 1, 2, 3]
const STARTING_AGE_NAMES := ["黑暗时代", "封建时代", "城堡时代", "帝王时代"]
## 「随机文明」哨兵编号，与后端 CivilizationCatalog.随机文明 对齐；开局前按对局种子解析。
const 随机文明 := -1
## 游戏模式：选中后给起始资源、起始时代与胜利条件套用一套预设，之后仍可逐项微调。
## 模式身份随大厅协议、存档与录像保存，供设置界面回显；具体数值以各分项字段为准。
const GAME_MODE_STANDARD := 0
const GAME_MODE_DEATH_MATCH := 1
const GAME_MODE_WONDER_RACE := 2
const GAME_MODE_REGICIDE := 3
const GAME_MODES := [GAME_MODE_STANDARD, GAME_MODE_DEATH_MATCH, GAME_MODE_WONDER_RACE, GAME_MODE_REGICIDE]
const GAME_MODE_NAMES := ["标准（随机地图）", "死亡竞赛", "奇观竞赛", "弑君"]
## 每个模式套用的预设：资源档位取 STARTING_RESOURCE_PRESETS 下标，胜利条件 -1 表示后端「标准」掩码。
const GAME_MODE_PRESETS := {
	GAME_MODE_STANDARD: {"资源档位": 0, "起始时代": 0, "胜利条件": -1},
	GAME_MODE_DEATH_MATCH: {"资源档位": 3, "起始时代": 0, "胜利条件": -1},
	GAME_MODE_WONDER_RACE: {"资源档位": 2, "起始时代": 0, "胜利条件": 4},
	GAME_MODE_REGICIDE: {"资源档位": 0, "起始时代": 0, "胜利条件": 2},
}
## 「显示地图」档位：普通战争迷雾 / 已探索 / 全部可见，取值与后端 VisionMode 一一对应。
const VISIBILITY_NORMAL := 0
const VISIBILITY_EXPLORED := 1
const VISIBILITY_FULL := 2
const VISIBILITIES := [VISIBILITY_NORMAL, VISIBILITY_EXPLORED, VISIBILITY_FULL]
const VISIBILITY_NAMES := ["普通（战争迷雾）", "已探索", "全部可见"]
## 人口上限档位沿用原作标准选项，默认 200；单人对局设置与多人大厅共用。
const 默认人口上限 := 200
const 人口上限档位 := [75, 125, 150, 200, 250, 300, 500]

var config: Dictionary = {
	"seed": DEFAULT_SEED,
	"player_count": DEFAULT_PLAYER_COUNT,
	"map_type": ARABIA_MAP_TYPE,
	"map_name": ARABIA_MAP_NAME,
	"map_path": "",
	"map_width": DEFAULT_MAP_WIDTH,
	"map_height": DEFAULT_MAP_HEIGHT,
	"tutorial_id": "",
	"campaign_mission": "",
	"ai_difficulty": 2,
	"civ_ids": PackedInt32Array([随机文明, 随机文明]),
	"player_teams": PackedInt32Array([0, 1, 2, 3]),
	"玩家颜色": PackedInt32Array([0, 1, 2, 3, 4, 5, 6, 7]),
	"victory_rules": 1,
	"starting_wood": DEFAULT_STARTING_WOOD,
	"starting_food": DEFAULT_STARTING_FOOD,
	"starting_gold": DEFAULT_STARTING_GOLD,
	"starting_stone": DEFAULT_STARTING_STONE,
	"starting_age": DEFAULT_STARTING_AGE,
	"visibility": VISIBILITY_NORMAL,
	"population_cap": 默认人口上限,
	"game_mode": GAME_MODE_STANDARD,
	"game_speed": 1,
}
var _standard_victory_rules := -1
var _available_victory_rules := -1

var _prepared_bridge: Node = null
var _prepared_world: Node = null
var _network: Node = null
var _pending_save_path := ""


func _ready() -> void:
	config["ai_difficulty"] = _settings_difficulty()
	config["game_speed"] = _默认游戏速度下标()


func reset_config() -> void:
	_pending_save_path = ""
	config = {
		"seed": DEFAULT_SEED,
		"player_count": DEFAULT_PLAYER_COUNT,
		"map_type": ARABIA_MAP_TYPE,
		"map_name": ARABIA_MAP_NAME,
		"map_path": "",
		"map_width": DEFAULT_MAP_WIDTH,
		"map_height": DEFAULT_MAP_HEIGHT,
		"tutorial_id": "",
		"campaign_mission": "",
		"ai_difficulty": _settings_difficulty(),
		"civ_ids": PackedInt32Array([随机文明, 随机文明]),
		"player_teams": PackedInt32Array([0, 1, 2, 3]),
		"玩家颜色": PackedInt32Array([0, 1, 2, 3, 4, 5, 6, 7]),
		"victory_rules": standard_victory_rules(),
		"starting_wood": DEFAULT_STARTING_WOOD,
		"starting_food": DEFAULT_STARTING_FOOD,
		"starting_gold": DEFAULT_STARTING_GOLD,
		"starting_stone": DEFAULT_STARTING_STONE,
		"starting_age": DEFAULT_STARTING_AGE,
		"visibility": VISIBILITY_NORMAL,
		"population_cap": 默认人口上限,
		"game_mode": GAME_MODE_STANDARD,
		"game_speed": _默认游戏速度下标(),
	}


## 后端「标准」胜利条件的位掩码。表现层不写死，避免与 MatchConfig.Standard 漂移。
func standard_victory_rules() -> int:
	if _standard_victory_rules < 0:
		var bridge := GameBridge.new()
		_standard_victory_rules = bridge.StandardVictoryRules
		bridge.free()
	return _standard_victory_rules


## 后端可达胜利条件的位掩码（含弑君），与「标准」默认掩码区分。
func available_victory_rules() -> int:
	if _available_victory_rules < 0:
		var bridge := GameBridge.new()
		_available_victory_rules = bridge.AvailableVictoryRules
		bridge.free()
	return _available_victory_rules


## 全部胜利条件的位值与显示名，按界面展示顺序排列。
## 实际可选集合由后端可达掩码过滤得出，大厅与单人设置共用，避免两处各写一套常量。
const 胜利条件顺序 := [
	{"值": 1, "名称": "征服"},
	{"值": 4, "名称": "奇观"},
	{"值": 16, "名称": "分数"},
	{"值": 2, "名称": "弑君"},
	{"值": 8, "名称": "圣物"},
]


## 当前可实际达成的胜利条件位值，按展示顺序返回。
func 可达胜利条件() -> Array:
	var mask := available_victory_rules()
	var 结果: Array = []
	for 项: Dictionary in 胜利条件顺序:
		if (mask & int(项["值"])) != 0:
			结果.append(int(项["值"]))
	return 结果


## 与「可达胜利条件」一一对应的显示名，按同样顺序返回。
func 可达胜利条件名称() -> Array:
	var mask := available_victory_rules()
	var 结果: Array = []
	for 项: Dictionary in 胜利条件顺序:
		if (mask & int(项["值"])) != 0:
			结果.append(str(项["名称"]))
	return 结果


## 模式 id 对应的显示名，未知 id 回退标准模式，避免设置界面出现空项。
func game_mode_name(mode: int) -> String:
	var index := GAME_MODES.find(mode)
	return str(GAME_MODE_NAMES[index]) if index >= 0 else str(GAME_MODE_NAMES[0])


## 模式 id 对应的预设；未知 id 回退标准预设。
func game_mode_preset(mode: int) -> Dictionary:
	return GAME_MODE_PRESETS.get(mode, GAME_MODE_PRESETS[GAME_MODE_STANDARD])


## 以下「配置值 → 档位下标/显示名」是纯函数，加载页与设置对话框统一调用，
## 表现层不再各自遍历预设数组，避免数组顺序调整时多处漏改。
## 反查下标未知时返回 -1，由调用方决定降级；显示名则内置既有降级文案。

## 按宽高反查地图尺寸档位下标，未知返回 -1。
func 尺寸下标(width: int, height: int) -> int:
	for index in MAP_SIZES.size():
		var size: Vector2i = MAP_SIZES[index]
		if size.x == width and size.y == height:
			return index
	return -1


## 地图尺寸显示名，未知档位回退「宽×高」。
func 尺寸名称(width: int, height: int) -> String:
	var index := 尺寸下标(width, height)
	return tr(MAP_SIZE_NAMES[index]) if index >= 0 else "%d×%d" % [width, height]


## 按木食金石四值反查起始资源档位下标，未知返回 -1。
func 起始资源下标值(wood: int, food: int, gold: int, stone: int) -> int:
	for index in STARTING_RESOURCE_PRESETS.size():
		var preset: Array = STARTING_RESOURCE_PRESETS[index]
		if int(preset[0]) == wood and int(preset[1]) == food \
				and int(preset[2]) == gold and int(preset[3]) == stone:
			return index
	return -1


## 从对局配置反查起始资源档位下标，未知返回 -1。
func 起始资源下标(config: Dictionary) -> int:
	return 起始资源下标值(
		int(config.get("starting_wood", DEFAULT_STARTING_WOOD)),
		int(config.get("starting_food", DEFAULT_STARTING_FOOD)),
		int(config.get("starting_gold", DEFAULT_STARTING_GOLD)),
		int(config.get("starting_stone", DEFAULT_STARTING_STONE)))


## 起始资源显示名，未知档位回退自定义数值。
func 起始资源名称(config: Dictionary) -> String:
	var index := 起始资源下标(config)
	if index >= 0:
		return tr(STARTING_RESOURCE_NAMES[index])
	return tr("自定义（木%d 食%d 金%d 石%d）") % [
		int(config.get("starting_wood", DEFAULT_STARTING_WOOD)),
		int(config.get("starting_food", DEFAULT_STARTING_FOOD)),
		int(config.get("starting_gold", DEFAULT_STARTING_GOLD)),
		int(config.get("starting_stone", DEFAULT_STARTING_STONE)),
	]


## 按起始时代值反查档位下标，未知返回 -1。
func 起始时代下标(age: int) -> int:
	return STARTING_AGES.find(age)


## 起始时代显示名，未知档位回退首项。
func 起始时代名称(age: int) -> String:
	var index := 起始时代下标(age)
	return tr(STARTING_AGE_NAMES[index]) if index >= 0 else tr(STARTING_AGE_NAMES[0])


## 按显示地图（可见性）值反查档位下标，未知返回 -1。
func 显示地图下标(visibility: int) -> int:
	return VISIBILITIES.find(visibility)


## 显示地图（可见性）显示名，未知档位回退首项。
func 显示地图名称(visibility: int) -> String:
	var index := 显示地图下标(visibility)
	return tr(VISIBILITY_NAMES[index]) if index >= 0 else tr(VISIBILITY_NAMES[0])


## 读档入口：记录待加载的对局存档路径，由对局场景在启动时消费。
func set_pending_save(path: String) -> void:
	_pending_save_path = path


func has_pending_save() -> bool:
	return not _pending_save_path.is_empty()


func take_pending_save() -> String:
	var path := _pending_save_path
	_pending_save_path = ""
	return path


## 新对局默认难度取自选项里的“默认难度”。选项索引 0..4 与 AiDifficulty 的
## 最易/简单/普通/困难/最难 一一对应，直接透传；Settings 缺失时回退普通难度。
func _settings_difficulty() -> int:
	var store := get_node_or_null("/root/Settings") as SettingsStore
	if store == null:
		return 2
	return clampi(int(store.value("game", "difficulty")), 0, SettingsStore.DIFFICULTY_LABELS.size() - 1)


## 新对局默认游戏速度取自选项里的“默认游戏速度”档位下标；Settings 缺失时回退 1×。
func _默认游戏速度下标() -> int:
	var store := get_node_or_null("/root/Settings") as SettingsStore
	if store == null:
		return 1
	return clampi(int(store.value("game", "game_speed")), 0, SettingsStore.GAME_SPEED_LABELS.size() - 1)


## 本局游戏速度档位下标，优先读对局配置，缺失或越界时回退全局默认。
func 游戏速度下标() -> int:
	return clampi(int(config.get("game_speed", _默认游戏速度下标())), 0, SettingsStore.GAME_SPEED_LABELS.size() - 1)


## 选项里的「默认游戏速度」档位下标，供不经过对局设置对话框的入口（如读档）使用。
func 全局默认游戏速度下标() -> int:
	return _默认游戏速度下标()


func has_prepared() -> bool:
	return _prepared_bridge != null and _prepared_world != null


func set_prepared(bridge: Node, world: Node) -> void:
	_prepared_bridge = bridge
	_prepared_world = world


## 取出已生成的对局桥接并脱离旧父节点，交给对局场景重新挂载。
func take_bridge() -> Node:
	var bridge := _prepared_bridge
	_prepared_bridge = null
	_detach(bridge)
	return bridge


func take_world() -> Node:
	var world := _prepared_world
	_prepared_world = null
	_detach(world)
	return world


func clear() -> void:
	_prepared_bridge = null
	_prepared_world = null


func _detach(node: Node) -> void:
	if node != null and node.get_parent() != null:
		node.get_parent().remove_child(node)


## 大厅把已连上的多人网络节点交给对局场景持有，避免切场景时断线。
func set_network(network: Node) -> void:
	_network = network


func has_network() -> bool:
	return _network != null


func take_network() -> Node:
	var network := _network
	_network = null
	_detach(network)
	return network


func clear_network() -> void:
	_network = null
