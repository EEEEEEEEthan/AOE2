extends Control

const LOADING_SCENE := "res://presentation/loading.tscn"
const MATCH_SCENE := "res://presentation/main.tscn"
const MAP_EDITOR_SCENE := "res://tools/map_editor.tscn"
const REPLAY_SCENE := "res://presentation/replay.tscn"
const LOAD_GAME_SCENE := "res://presentation/load_game.tscn"
const LOBBY_SCENE := "res://presentation/lobby.tscn"
const OPTIONS_SCENE := "res://presentation/options.tscn"
const MATCH_SETUP_SCENE := "res://presentation/match_setup_dialog.tscn"
const PROFILE_SCENE := "res://presentation/个人资料.tscn"
const TECH_TREE_SCENE := "res://presentation/科技树.tscn"
const CIVILOPEDIA_SCENE := "res://presentation/文明百科.tscn"
const ACHIEVEMENTS_SCENE := "res://presentation/成就.tscn"
const CAMPAIGN_SCENE := "res://presentation/战役.tscn"
const TUTORIAL_ID := "tutorial_valley"
const DEDICATED_FEATURE := "dedicated_server"
const SERVER_ARGUMENT := "--server"

var _tech_tree: 科技树
var _tech_tree_bridge: GameBridge
var _文明百科: 文明百科
var _文明百科桥: GameBridge
var _个人资料: 个人资料
var _成就界面: 成就界面


func _ready() -> void:
	var 设置 := get_node_or_null("/root/Settings") as SettingsStore
	if 设置 != null:
		设置.bind_static_texts(self)
	_show_page(%MainPage)
	if _is_dedicated():
		_enter_dedicated_match.call_deferred()


func _enter_dedicated_match() -> void:
	get_tree().change_scene_to_file(MATCH_SCENE)


## 二级菜单只显示一页，其余页面隐藏，保证一级入口不再平铺。
func _show_page(page: Control) -> void:
	for candidate in [%MainPage, %SinglePlayerPage, %LearnPage]:
		candidate.visible = candidate == page


func _on_single_player_pressed() -> void:
	_show_page(%SinglePlayerPage)


func _on_learn_pressed() -> void:
	_show_page(%LearnPage)


func _on_back_to_main_pressed() -> void:
	_show_page(%MainPage)


func _on_standard_game_pressed() -> void:
	MatchSetup.reset_config()
	_open_match_setup()


## 先让玩家选择人数与文明，确认后再进入加载场景生成对局。
func _open_match_setup() -> void:
	var dialog: Node = load(MATCH_SETUP_SCENE).instantiate()
	add_child(dialog)
	dialog.confirmed.connect(_on_match_setup_confirmed)


func _on_match_setup_confirmed() -> void:
	get_tree().change_scene_to_file(LOADING_SCENE)


func _on_map_editor_pressed() -> void:
	get_tree().change_scene_to_file(MAP_EDITOR_SCENE)


func _on_custom_map_pressed() -> void:
	%CustomMapDialog.popup_centered_ratio(0.7)


func _on_custom_map_selected(path: String) -> void:
	MatchSetup.reset_config()
	MatchSetup.config["map_path"] = path
	MatchSetup.config["map_name"] = path.get_file().get_basename()
	_open_match_setup()


func _on_replay_pressed() -> void:
	get_tree().change_scene_to_file(REPLAY_SCENE)


func _on_load_game_pressed() -> void:
	get_tree().change_scene_to_file(LOAD_GAME_SCENE)


func _on_multiplayer_pressed() -> void:
	get_tree().change_scene_to_file(LOBBY_SCENE)


func _on_tech_tree_pressed() -> void:
	if _tech_tree == null:
		_tech_tree = load(TECH_TREE_SCENE).instantiate() as 科技树
		add_child(_tech_tree)
		_tech_tree.已关闭.connect(_on_tech_tree_closed)
	if _tech_tree_bridge == null:
		_tech_tree_bridge = GameBridge.new()
		add_child(_tech_tree_bridge)
	_tech_tree.打开(_tech_tree_bridge)


## 关闭科技树后释放临时数据桥，避免菜单里多挂一个模拟节点。
func _on_tech_tree_closed() -> void:
	if _tech_tree_bridge != null:
		_tech_tree_bridge.queue_free()
		_tech_tree_bridge = null


func _on_civilopedia_pressed() -> void:
	if _文明百科 == null:
		_文明百科 = load(CIVILOPEDIA_SCENE).instantiate() as 文明百科
		add_child(_文明百科)
		_文明百科.已关闭.connect(_on_civilopedia_closed)
	if _文明百科桥 == null:
		_文明百科桥 = GameBridge.new()
		add_child(_文明百科桥)
	_文明百科.打开(_文明百科桥)


## 关闭百科后释放临时数据桥，避免菜单里多挂一个模拟节点。
func _on_civilopedia_closed() -> void:
	if _文明百科桥 != null:
		_文明百科桥.queue_free()
		_文明百科桥 = null


func _on_campaign_pressed() -> void:
	get_tree().change_scene_to_file(CAMPAIGN_SCENE)


## 成就界面为全屏浮层：打开时实例化一次，关闭后释放，避免常驻多一个场景。
func _on_achievements_pressed() -> void:
	if _成就界面 == null:
		_成就界面 = load(ACHIEVEMENTS_SCENE).instantiate() as 成就界面
		add_child(_成就界面)
		_成就界面.closed.connect(_on_achievements_closed)
	_成就界面.show()


func _on_achievements_closed() -> void:
	_成就界面 = null


## 新手教程原藏在战役里，现由「学习 / 教学」入口直接开始。
func _on_tutorial_pressed() -> void:
	MatchSetup.reset_config()
	MatchSetup.config["tutorial_id"] = TUTORIAL_ID
	MatchSetup.config["map_name"] = "新手教程"
	MatchSetup.config["ai_difficulty"] = -1
	get_tree().change_scene_to_file(LOADING_SCENE)


func _on_options_pressed() -> void:
	var options: Node = load(OPTIONS_SCENE).instantiate()
	add_child(options)


## 个人资料：展示长期对局统计并提供玩家名编辑，复用同一份「玩家档案」持久化。
func _on_profile_pressed() -> void:
	if _个人资料 == null:
		_个人资料 = load(PROFILE_SCENE).instantiate() as 个人资料
		add_child(_个人资料)
	_个人资料.打开()


func _on_quit_pressed() -> void:
	get_tree().quit()


func _is_dedicated() -> bool:
	return OS.has_feature(DEDICATED_FEATURE) or (SERVER_ARGUMENT in OS.get_cmdline_user_args())
