class_name 小地图社交
extends RefCounted

## 小地图与社交职责：地图模式按钮、定位循环（城镇中心/军事/受袭事件/闲置单位）、
## 城镇警钟、聊天与地图信号。

var 控制器
var _idle_cursor := 0
var _idle_military_cursor := 0
var _定位游标: Dictionary = {}


func 初始化(控制节点) -> void:
	控制器 = 控制节点


func _绑定小地图按钮() -> void:
	_连接按钮("MapModeTerrainButton", _设置小地图模式.bind(Minimap.地图模式.地形))
	_连接按钮("MapModeDiplomacyButton", _设置小地图模式.bind(Minimap.地图模式.外交))
	_连接按钮("MapModeEconomyButton", _设置小地图模式.bind(Minimap.地图模式.经济))
	_连接按钮("LocateTownCenterButton", _定位城镇中心)
	_连接按钮("LocateIdleVillagerButton", _select_next_idle_villager)
	_连接按钮("定位闲置军事", _select_next_idle_military)
	_连接按钮("LocateMilitaryButton", _定位军事建筑)
	_连接按钮("LocatePrevEventButton", _定位受袭事件.bind(-1))
	_连接按钮("LocateNextEventButton", _定位受袭事件.bind(1))


func _连接按钮(节点名: String, 回调: Callable) -> void:
	var button = 控制器.get_node_or_null("%" + 节点名) as Button
	if button != null:
		button.pressed.connect(回调)


func _设置小地图模式(模式: int) -> void:
	控制器.minimap.设置地图模式(模式)
	var 名称 := "地形"
	if 模式 == Minimap.地图模式.外交:
		名称 = "外交"
	elif 模式 == Minimap.地图模式.经济:
		名称 = "经济"
	控制器.hud.set_notice("小地图视图：%s" % 名称)


func _定位城镇中心() -> void:
	var 列表: Array = []
	for 下标 in 控制器._实体.数量():
		if 控制器._实体.类别(下标) != 控制器._kind_building or 控制器._实体.阵营(下标) != 控制器._my_team:
			continue
		if 控制器._实体.建筑类型(下标) == int(控制器.bridge.BuildingTypeTownCenter):
			列表.append(下标)
	_循环定位建筑(列表, "城镇中心")


func _定位军事建筑() -> void:
	var 列表: Array = []
	for 下标 in 控制器._实体.数量():
		if 控制器._实体.类别(下标) != 控制器._kind_building or 控制器._实体.阵营(下标) != 控制器._my_team:
			continue
		if 控制器.bridge.BuildingIsMilitary(控制器._实体.建筑类型(下标)):
			列表.append(下标)
	_循环定位建筑(列表, "军事建筑")


func _循环定位建筑(列表: Array, 名称: String) -> void:
	if 列表.is_empty():
		_定位游标.erase(名称)
		控制器.hud.set_notice("未找到%s" % 名称)
		return
	列表.sort_custom(func(a, b): return 控制器._实体.编号(a) < 控制器._实体.编号(b))
	var 游标 := int(_定位游标.get(名称, 0))
	if 游标 >= 列表.size():
		游标 = 0
	var 下标: int = 列表[游标]
	_定位游标[名称] = 游标 + 1
	控制器._jump_to(_建筑中心(下标))
	控制器.hud.set_notice("已定位%s（%d / %d）" % [名称, 游标 + 1, 列表.size()])


func _建筑中心(下标: int) -> Vector2:
	return Vector2(
		控制器._实体.横坐标(下标) + float(控制器._实体.占地宽(下标)) * 0.5,
		控制器._实体.纵坐标(下标) + float(控制器._实体.占地高(下标)) * 0.5)


## 事件循环按受袭时间排序：方向 +1 下一个、-1 上一个，越界时环绕。
func _定位受袭事件(方向: int) -> void:
	var 记录: Array = 控制器.minimap.受袭记录()
	if 记录.is_empty():
		_定位游标.erase("受袭事件")
		控制器.hud.set_notice("暂无受袭事件")
		return
	var 游标 := int(_定位游标.get("受袭事件", -1))
	if 方向 > 0:
		游标 = (游标 + 1) % 记录.size()
	else:
		游标 = (游标 - 1) if 游标 > 0 else 记录.size() - 1
	_定位游标["受袭事件"] = 游标
	var 事件: Dictionary = 记录[游标]
	控制器._jump_to(Vector2(float(事件["x"]), float(事件["y"])))
	控制器.hud.set_notice("受袭事件（%d / %d）" % [游标 + 1, 记录.size()])


func _select_next_idle_villager() -> void:
	var ids: Array = 控制器.bridge.IdleVillagerIds()
	if ids.is_empty():
		_idle_cursor = 0
		控制器.hud.set_notice("暂无闲置村民")
		return
	if _idle_cursor >= ids.size():
		_idle_cursor = 0
	var id := int(ids[_idle_cursor])
	_idle_cursor += 1
	控制器.selection.set_ids([id])
	控制器.world_view.set_selection(控制器.selection.ids)
	控制器._push_hud()
	if 控制器._实体.有编号(id):
		控制器._jump_to(控制器._坐标(id))
	控制器.hud.set_notice("已定位闲置村民（%d / %d）" % [_idle_cursor, ids.size()])


func _select_next_idle_military() -> void:
	var ids: Array = 控制器.bridge.IdleMilitaryIds()
	if ids.is_empty():
		_idle_military_cursor = 0
		控制器.hud.set_notice("暂无闲置军事单位")
		return
	if _idle_military_cursor >= ids.size():
		_idle_military_cursor = 0
	var id := int(ids[_idle_military_cursor])
	_idle_military_cursor += 1
	控制器.selection.set_ids([id])
	控制器.world_view.set_selection(控制器.selection.ids)
	控制器._push_hud()
	if 控制器._实体.有编号(id):
		控制器._jump_to(控制器._坐标(id))
	控制器.hud.set_notice("已定位闲置军事单位（%d / %d）" % [_idle_military_cursor, ids.size()])


func _toggle_town_bell(enabled: bool) -> void:
	控制器.bridge.TownBell(not enabled)
	控制器.hud.set_notice("城镇警钟：%s" % ("召集村民进城镇中心" if enabled else "解除并恢复工作"))


func _发送聊天(channel: int, text: String) -> void:
	控制器.bridge.SendChat(channel, text)
	var 频道 := "队伍" if channel == 1 else "全体"
	控制器.hud.push_chat_line("[你][%s] %s" % [频道, text])


func _发送地图信号() -> void:
	var cell = 控制器.光标.格坐标(控制器.get_viewport().get_mouse_position())
	if cell.x < 0:
		cell = Vector2i(floori(控制器.camera.focus.x), floori(控制器.camera.focus.z))
	控制器.bridge.SendMapSignal(cell.x, cell.y)
	_显示地图信号(cell.x + 0.5, cell.y + 0.5, PlayerColors.color_of(控制器._my_team))
	控制器.hud.set_notice("已发送地图信号")


func _同步社交消息() -> void:
	for 消息 in 控制器.bridge.DrainChat():
		var 频道 := "队伍" if int(消息["channel"]) == 1 else "全体"
		控制器.hud.push_chat_line("[%s][%s] %s" % [消息["sender_name"], 频道, 消息["text"]])
	for 信号 in 控制器.bridge.DrainMapSignals():
		_显示地图信号(float(信号["x"]) + 0.5, float(信号["y"]) + 0.5, PlayerColors.color_of(int(信号["sender"])))


func _显示地图信号(world_x: float, world_y: float, color: Color) -> void:
	控制器.overlay.显示地图信号(world_x, world_y, color)
	控制器.minimap.show_signal(world_x, world_y, color)
