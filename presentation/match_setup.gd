extends Node
## 对局参数与预加载结果的跨场景中转站。
## 菜单先配置参数，加载场景据此生成对局，再把准备好的桥接与地形交给对局场景，
## 避免对局场景在 _ready 里同步重建成千上万的格子而黑屏。

const DEFAULT_SEED := 20261127
const DEFAULT_PLAYER_COUNT := 2
const ARABIA_MAP_TYPE := 0
const ISLANDS_MAP_TYPE := 1
const ARABIA_MAP_NAME := "阿拉伯"
const ISLANDS_MAP_NAME := "群岛"
const DEFAULT_MAP_WIDTH := 64
const DEFAULT_MAP_HEIGHT := 64
const DEFAULT_STARTING_WOOD := 500
const DEFAULT_STARTING_FOOD := 200
const DEFAULT_STARTING_GOLD := 100
const DEFAULT_STARTING_STONE := 200
const DEFAULT_STARTING_AGE := 0

var config: Dictionary = {
	"seed": DEFAULT_SEED,
	"player_count": DEFAULT_PLAYER_COUNT,
	"map_type": ARABIA_MAP_TYPE,
	"map_name": ARABIA_MAP_NAME,
	"map_path": "",
	"map_width": DEFAULT_MAP_WIDTH,
	"map_height": DEFAULT_MAP_HEIGHT,
	"tutorial_id": "",
	"ai_difficulty": 1,
	"civ_ids": PackedInt32Array([0, 0]),
	"player_teams": PackedInt32Array([0, 1, 2, 3]),
	"victory_rules": 1,
	"starting_wood": DEFAULT_STARTING_WOOD,
	"starting_food": DEFAULT_STARTING_FOOD,
	"starting_gold": DEFAULT_STARTING_GOLD,
	"starting_stone": DEFAULT_STARTING_STONE,
	"starting_age": DEFAULT_STARTING_AGE,
}
var _standard_victory_rules := -1

var _prepared_bridge: Node = null
var _prepared_world: Node = null
var _network: Node = null
var _pending_save_path := ""


func _ready() -> void:
	config["ai_difficulty"] = _settings_difficulty()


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
		"ai_difficulty": _settings_difficulty(),
		"civ_ids": PackedInt32Array([0, 0]),
		"player_teams": PackedInt32Array([0, 1, 2, 3]),
		"victory_rules": standard_victory_rules(),
		"starting_wood": DEFAULT_STARTING_WOOD,
		"starting_food": DEFAULT_STARTING_FOOD,
		"starting_gold": DEFAULT_STARTING_GOLD,
		"starting_stone": DEFAULT_STARTING_STONE,
		"starting_age": DEFAULT_STARTING_AGE,
	}


## 后端「标准」胜利条件的位掩码。表现层不写死，避免与 MatchConfig.Standard 漂移。
func standard_victory_rules() -> int:
	if _standard_victory_rules < 0:
		var bridge := GameBridge.new()
		_standard_victory_rules = bridge.StandardVictoryRules
		bridge.free()
	return _standard_victory_rules


## 读档入口：记录待加载的对局存档路径，由对局场景在启动时消费。
func set_pending_save(path: String) -> void:
	_pending_save_path = path


func has_pending_save() -> bool:
	return not _pending_save_path.is_empty()


func take_pending_save() -> String:
	var path := _pending_save_path
	_pending_save_path = ""
	return path


## 新对局默认难度取自选项里的“默认难度”。选项索引 0/1/2 与 AiDifficulty 的
## Easy/Normal/Hard 一一对应，直接透传；Settings 缺失时回退普通难度。
func _settings_difficulty() -> int:
	var store := get_node_or_null("/root/Settings") as SettingsStore
	if store == null:
		return 1
	return clampi(int(store.value("game", "difficulty")), 0, 2)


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
