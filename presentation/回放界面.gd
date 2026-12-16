class_name 回放界面
extends Node

## 回放只读界面：复用对局顶栏与选择面板的格式化逻辑，只展示资源、时钟、分数、
## 小地图与选中单位信息，不创建命令卡，也不派发任何指令。

const 顶栏脚本 = preload("res://presentation/hud顶栏.gd")
const 选择面板脚本 = preload("res://presentation/hud选择面板.gd")
const 胜利进度脚本 = preload("res://presentation/hud胜利进度.gd")
const 分数表头 := ["玩家", "总分", "军事", "经济", "科技"]
const 选择面板单行高度 := 124.0
const 选择面板多行高度 := 164.0
const 面板底部间距 := 160.0

# 实体种类与建筑状态由 GameBridge 注入，供 hud顶栏 / hud选择面板 复用读取。
var _kind_unit := 0
var _kind_villager := 0
var _kind_building := 0
var _kind_transport_ship := 0
var _state_foundation := 0
var _gate_state_closed := 0
var _gate_state_open := 0
var _gate_state_locked := 0
var _unit_trebuchet := 0

var _bridge: GameBridge
var _camera: IsoCamera
var _minimap: Minimap
var _顶栏
var _选择面板
var _胜利进度
var _记分行: Array = []
var _记分签名 := ""
var _已连小地图信号 := false
var _迷雾: PackedByteArray = PackedByteArray()
var _迷雾版本 := -2


func _ready() -> void:
	_顶栏 = 顶栏脚本.new(self)
	_选择面板 = 选择面板脚本.new(self)
	_胜利进度 = 胜利进度脚本.new(self, 70.0)


## 绑定回放桥接与镜头：重建小地图地图尺寸/地形并连接左键跳转；不连接右键指令。
func setup(桥接: GameBridge, 摄像机: IsoCamera) -> void:
	_bridge = 桥接
	_camera = 摄像机
	_kind_unit = int(桥接.KindUnit)
	_kind_villager = int(桥接.KindVillager)
	_kind_building = int(桥接.KindBuilding)
	_kind_transport_ship = int(桥接.KindTransportShip)
	_state_foundation = int(桥接.BuildingStateFoundation)
	_gate_state_closed = int(桥接.GateStateClosed)
	_gate_state_open = int(桥接.GateStateOpen)
	_gate_state_locked = int(桥接.GateStateLocked)
	_unit_trebuchet = int(桥接.UnitTypeTrebuchet)
	_minimap = get_node("%Minimap") as Minimap
	_minimap.setup(摄像机, 桥接)
	var 宽: int = 桥接.TerrainWidth
	var 高: int = 桥接.TerrainHeight
	if 宽 <= 0 or 高 <= 0:
		宽 = 桥接.GridWidth
		高 = 桥接.GridHeight
	_minimap.set_map_size(宽, 高)
	_minimap.set_terrain(桥接.TerrainTypes())
	if not _已连小地图信号:
		_minimap.jump_requested.connect(_当小地图跳转)
		_已连小地图信号 = true
	_记分签名 = ""


## 刷新只读界面：顶栏（观察玩家资源/人口/时钟/分数）、小地图、选择面板、玩家分数对比。
func 刷新(选中条目: Array, 观察玩家编号: int, 着色队伍: int) -> void:
	if _bridge == null:
		return
	var 玩家列表: Array = _bridge.PlayerStates()
	_顶栏.更新顶栏(_按编号取玩家(玩家列表, 观察玩家编号), int(_bridge.ReplayTick))
	_选择面板.显示选择(选中条目)
	_约束选择面板高度(选中条目.size())
	var 视野版本: int = int(_bridge.视野版本)
	if 视野版本 != _迷雾版本:
		_迷雾版本 = 视野版本
		_迷雾 = _bridge.视野状态()
	_minimap.更新快照(_bridge.SnapshotBatch(), _迷雾, 着色队伍, 视野版本)
	_刷新分数表(玩家列表)
	_胜利进度.更新(_bridge)


## 人口达上限等提示在回放中不弹窗，避免干扰观看。
func push_notification(_text: String) -> void:
	pass


func _按编号取玩家(玩家列表: Array, 编号: int) -> Dictionary:
	for 玩家: Dictionary in 玩家列表:
		if int(玩家.get("team", -1)) == 编号:
			return 玩家
	if not 玩家列表.is_empty():
		return 玩家列表[0]
	return {}


## 选择面板脚本会按对局主界面的底部布局改写 offset_top；回放底部被播放条占用，
## 这里统一改回播放条上方的锚点高度。
func _约束选择面板高度(选中数量: int) -> void:
	var 面板 := get_node("%SelectionPanel") as PanelContainer
	var 高度 := 选择面板单行高度 if 选中数量 <= 1 else 选择面板多行高度
	面板.offset_bottom = -面板底部间距
	面板.offset_top = -面板底部间距 - 高度


func _当小地图跳转(世界位置: Vector2) -> void:
	if _camera == null:
		return
	_camera.focus = Vector3(世界位置.x, 0.0, 世界位置.y)
	_camera.refresh_view()


func _刷新分数表(玩家列表: Array) -> void:
	var 签名 := str(玩家列表.size())
	for 玩家: Dictionary in 玩家列表:
		签名 += "|" + str(玩家.get("name", ""))
	if 签名 != _记分签名:
		_记分签名 = 签名
		_重建分数表(玩家列表)
	for 索引 in mini(玩家列表.size(), _记分行.size()):
		var 行: Array = _记分行[索引]
		var 玩家: Dictionary = 玩家列表[索引]
		行[0].text = str(玩家.get("name", ""))
		行[0].add_theme_color_override("font_color", PlayerColors.color_of(int(玩家.get("team", 0))))
		行[1].text = str(int(玩家.get("score", 0)))
		行[2].text = str(int(玩家.get("score_military", 0)))
		行[3].text = str(int(玩家.get("score_economy", 0)))
		行[4].text = str(int(玩家.get("score_tech", 0)))


func _重建分数表(玩家列表: Array) -> void:
	var 表格 := get_node("%分数表格") as GridContainer
	for 子节点 in 表格.get_children():
		子节点.queue_free()
	_记分行.clear()
	for 名称 in 分数表头:
		var 表头 := Label.new()
		表头.text = tr(名称)
		表头.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		表头.add_theme_color_override("font_color", Color("c6ccd4"))
		表格.add_child(表头)
	for _玩家: Dictionary in 玩家列表:
		var 行: Array = []
		for _列 in 分数表头.size():
			var 标签 := Label.new()
			标签.custom_minimum_size = Vector2(64, 0)
			标签.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
			表格.add_child(标签)
			行.append(标签)
		行[0].horizontal_alignment = HORIZONTAL_ALIGNMENT_LEFT
		_记分行.append(行)
