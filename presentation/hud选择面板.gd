extends RefCounted
## 选择面板：选择标题/详情、单选头像、多选图标阵列，以及单位提示文本的格式化。
## 对外只接收选择快照，不持有选择状态。

const SELECTION_ICON_LIMIT := 48
const SELECTION_ICON_SIZE := 28.0
const SELECTION_PANEL_HEIGHT_SINGLE := -140.0
const SELECTION_PANEL_HEIGHT_MULTI := -180.0
const TICKS_PER_SECOND := 30.0
const TREBUCHET_STATE_UNPACKING := 1
const TREBUCHET_STATE_UNPACKED := 2
const TREBUCHET_STATE_PACKING := 3
const STANCE_NAMES := ["进攻", "防御", "坚守", "不还击"]
## 护甲类名称下标与内核 UnitArmorClass 常量一一对应：步兵/弓兵/骑兵/建筑/船/骑射手。
const 护甲类名称 := ["步兵", "弓兵", "骑兵", "建筑", "船", "骑射手"]

var _hud
var _selection_icons_signature = ""


func _init(hud) -> void:
	_hud = hud


func 显示选择(selection: Array) -> void:
	_更新选择头像(selection)
	if selection.is_empty():
		(_hud.get_node("%SelectionTitle") as Label).text = tr("未选择单位")
		(_hud.get_node("%SelectionDetail") as Label).text = tr("左键点选或拖拽框选己方单位") + "\n" + tr("右键下达移动、攻击或采集指令")
		return
	if selection.size() == 1:
		var entry: Dictionary = selection[0]
		(_hud.get_node("%SelectionTitle") as Label).text = str(entry["name"])
		var lines: PackedStringArray = [tr("生命 %d / %d") % [entry["hp"], entry["max_hp"]]]
		if int(entry.get("is_king", 0)) != 0:
			lines.append(tr("国王：阵亡后本方立即淘汰"))
		if int(entry["kind"]) == _hud._kind_building:
			lines.append(_建筑状态文本(entry))
			var training = _建筑训练文本(entry)
			if not training.is_empty():
				lines.append(training)
		elif int(entry["kind"]) == _hud._kind_transport_ship:
			lines.append(_运输船乘员文本(entry))
		elif int(entry["kind"]) == _hud._kind_villager:
			lines.append_array(_村民状态文本(entry))
		elif int(entry["kind"]) == _hud._kind_unit and int(entry.get("garrison_capacity", 0)) > 0:
			lines.append(_驻军文本(entry))
		lines.append_array(_属性文本(entry))
		var 姿态文本 := _姿态文本(entry)
		if not 姿态文本.is_empty():
			lines.append(姿态文本)
		(_hud.get_node("%SelectionDetail") as Label).text = "\n".join(lines)
		return
	var counts: Dictionary = {}
	for entry: Dictionary in selection:
		var name: String = str(entry["name"])
		counts[name] = int(counts.get(name, 0)) + 1
	var parts: PackedStringArray = []
	for name: String in counts:
		parts.append("%s × %d" % [name, counts[name]])
	(_hud.get_node("%SelectionTitle") as Label).text = tr("已选择 %d 个") % selection.size()
	(_hud.get_node("%SelectionDetail") as Label).text = "　".join(parts)


## 选择面板头像：单选时显示大头像，多选时改为逐个图标阵列，空选全部隐藏。
func _更新选择头像(selection: Array) -> void:
	var panel: PanelContainer = _hud.get_node("%SelectionPanel")
	var avatar: 实体图标 = _hud.get_node("%SelectionAvatar")
	var icons: ScrollContainer = _hud.get_node("%SelectionIcons")
	if selection.is_empty():
		avatar.visible = false
		icons.visible = false
		_selection_icons_signature = ""
		panel.offset_top = SELECTION_PANEL_HEIGHT_SINGLE
		return
	if selection.size() == 1:
		avatar.visible = true
		icons.visible = false
		_selection_icons_signature = ""
		panel.offset_top = SELECTION_PANEL_HEIGHT_SINGLE
		_配置实体图标(avatar, selection[0])
		return
	avatar.visible = false
	icons.visible = true
	panel.offset_top = SELECTION_PANEL_HEIGHT_MULTI
	var signature = _选择图标签名(selection)
	if signature != _selection_icons_signature:
		_selection_icons_signature = signature
		_重建选择图标(selection)


## 把单项选择映射为图标的种类与编号，供单选头像与多选阵列共用同一套映射。
func _配置实体图标(icon: 实体图标, entry: Dictionary) -> void:
	var kind = int(entry.get("kind", _hud._kind_unit))
	if kind == _hud._kind_building:
		icon.种类 = 实体图标.图标种类.建筑
		icon.编号 = int(entry.get("building_type", -1))
	elif kind == _hud._kind_transport_ship:
		icon.种类 = 实体图标.图标种类.运输船
		icon.编号 = 0
	elif kind == _hud._kind_villager:
		icon.种类 = 实体图标.图标种类.村民
		icon.编号 = 0
	else:
		icon.种类 = 实体图标.图标种类.单位
		icon.编号 = int(entry.get("unit_type", 0))


## 多选图标签名只由实体 id 组成：选中不变时跳过重建，避免逐 tick 重排节点。
func _选择图标签名(selection: Array) -> String:
	var parts: PackedStringArray = []
	for entry: Dictionary in selection:
		parts.append(str(int(entry.get("id", -1))))
	return ",".join(parts)


## 多选图标阵列：逐个实例化小图标，超过容量时折叠为「+N」提示，由外层 ScrollContainer 滚动。
func _重建选择图标(selection: Array) -> void:
	var flow: HFlowContainer = _hud.get_node("%SelectionIconFlow")
	for child in flow.get_children():
		flow.remove_child(child)
		child.queue_free()
	var shown = mini(selection.size(), SELECTION_ICON_LIMIT)
	for index in shown:
		var icon = 实体图标.new()
		icon.custom_minimum_size = Vector2(SELECTION_ICON_SIZE, SELECTION_ICON_SIZE)
		_配置实体图标(icon, selection[index])
		flow.add_child(icon)
	var hidden = selection.size() - shown
	if hidden > 0:
		var more = Label.new()
		more.text = "+%d" % hidden
		more.custom_minimum_size = Vector2(SELECTION_ICON_SIZE, SELECTION_ICON_SIZE)
		more.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		more.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
		more.add_theme_color_override("font_color", Color("f2c14e"))
		flow.add_child(more)


func _建筑状态文本(entry: Dictionary) -> String:
	var state: int = entry["building_state"]
	if state == _hud._state_foundation:
		return tr("建造进度 %d / %d") % [entry["building_progress"], maxi(1, int(entry["building_max_progress"]))]
	var text = tr("已完工")
	if _hud._bridge != null and _hud._bridge.BuildingTypeIsGate(int(entry.get("building_type", -1))):
		text += "\n" + tr("城门状态：%s") % _城门状态名(int(entry.get("gate_state", _hud._gate_state_closed)))
	var capacity = int(entry.get("garrison_capacity", 0))
	if capacity > 0:
		text += "\n" + tr("驻军 %d / %d") % [entry.get("garrison_count", 0), capacity]
	return text


func _城门状态名(state: int) -> String:
	if state == _hud._gate_state_open:
		return tr("开启")
	if state == _hud._gate_state_locked:
		return tr("上锁")
	return tr("已关闭")


func _建筑训练文本(entry: Dictionary) -> String:
	var unit_type = int(entry.get("prod_unit", -1))
	if unit_type < 0:
		return ""
	var unit_name: String = _hud._bridge.UnitName(unit_type) if _hud._bridge != null else str(unit_type)
	var seconds = float(entry.get("prod_ticks_left", 0)) / TICKS_PER_SECOND
	var text = tr("训练 %s 剩余 %.1f 秒") % [unit_name, seconds]
	var queue = int(entry.get("prod_queue", 0))
	if queue > 0:
		text += tr("（排队 %d）") % queue
	return text


func _属性文本(entry: Dictionary) -> PackedStringArray:
	var lines: PackedStringArray = []
	var attack = int(entry.get("damage", 0))
	if attack > 0:
		lines.append(tr("攻击 %d　近防 %d") % [attack, int(entry.get("armor_melee", 0))])
		lines.append(tr("远防 %d　攻城防 %d") % [int(entry.get("armor_pierce", 0)), int(entry.get("armor_siege", 0))])
		var range_max = int(entry.get("range_max", 0))
		if range_max > 0:
			lines.append(tr("射程 %s 格") % _射程文本(int(entry.get("range_min", 0)), range_max))
		var cooldown = float(entry.get("cooldown", 0)) / TICKS_PER_SECOND
		if cooldown > 0.0:
			lines.append(tr("攻击间隔 %.1f 秒") % cooldown)
		lines.append(tr("高地：居高增伤，远程额外增程"))
		lines.append_array(_克制加成文本(entry))
	var speed = float(entry.get("speed", 0.0)) * TICKS_PER_SECOND
	if speed > 0.0:
		lines.append(tr("移速 %.2f 格/秒") % speed)
	var sight = float(entry.get("sight", 0.0))
	if sight > 0.0:
		lines.append(tr("视野 %.0f 格") % sight)
	return lines


## 兵种克制附加伤害：只读查询该单位对各护甲类的非零加成，按「对骑兵 +N」逐条展示。
func _克制加成文本(entry: Dictionary) -> PackedStringArray:
	var lines: PackedStringArray = []
	var unit_type := int(entry.get("unit_type", -1))
	if _hud._bridge == null or unit_type < 0:
		return lines
	for 加成: Dictionary in _hud._bridge.单位克制附加伤害(unit_type):
		var target := int(加成.get("target", -1))
		var bonus := int(加成.get("bonus", 0))
		if bonus <= 0:
			continue
		lines.append(tr("对%s +%d") % [_护甲类名(target), bonus])
	return lines


func _护甲类名(护甲类: int) -> String:
	if 护甲类 >= 0 and 护甲类 < 护甲类名称.size():
		return tr(护甲类名称[护甲类])
	return tr("未知")


## 仅作战单位展示战斗姿态；村民、僧侣与非战斗实体不显示。
func _姿态文本(entry: Dictionary) -> String:
	if int(entry.get("kind", -1)) != _hud._kind_unit:
		return ""
	var 姿态 := clampi(int(entry.get("stance", 0)), 0, STANCE_NAMES.size() - 1)
	return tr("战斗姿态：%s") % tr(STANCE_NAMES[姿态])


func _射程文本(range_min: int, range_max: int) -> String:
	if range_min > 1 and range_min < range_max:
		return "%d-%d" % [range_min, range_max]
	return str(range_max)


func _运输船乘员文本(entry: Dictionary) -> String:
	return tr("乘员 %d / %d") % [entry["transport_count"], entry["transport_capacity"]]


## 冲车驻军文本：显示车上步兵人数与容量。
func _驻军文本(entry: Dictionary) -> String:
	return tr("驻军 %d / %d") % [entry.get("garrison_count", 0), entry.get("garrison_capacity", 0)]


## 村民任务与携带摘要：任务按施工/采集状态/移动派生，携带显示资源名与「数量 / 上限」。
func _村民状态文本(entry: Dictionary) -> PackedStringArray:
	var lines: PackedStringArray = [tr("任务：%s") % _村民任务名(entry)]
	var 携带 := _携带文本(entry)
	if not 携带.is_empty():
		lines.append(携带)
	return lines


func _村民任务名(entry: Dictionary) -> String:
	if int(entry.get("constructing", 0)) != 0:
		return tr("建造中")
	match int(entry.get("gather_state", 0)):
		1:
			return tr("采集中")
		2:
			return tr("搬运中")
	if int(entry.get("moving", 0)) != 0:
		return tr("移动中")
	return tr("闲置")


func _携带文本(entry: Dictionary) -> String:
	var 上限 := int(entry.get("carry_capacity", 0))
	if 上限 <= 0:
		return ""
	var 数量 := int(entry.get("carry_amount", 0))
	if 数量 <= 0:
		return tr("携带：未携带")
	return tr("携带：%s %d / %d") % [_资源名(int(entry.get("carry_type", -1))), 数量, 上限]


func _资源名(资源种类: int) -> String:
	match 资源种类:
		0:
			return tr("木材")
		1:
			return tr("食物")
		2:
			return tr("金币")
		3:
			return tr("石料")
	return tr("资源")


func _投石机状态文本(entry: Dictionary) -> String:
	match int(entry.get("trebuchet_state", 0)):
		TREBUCHET_STATE_UNPACKING:
			return tr("架设中")
		TREBUCHET_STATE_UNPACKED:
			return tr("已架设")
		TREBUCHET_STATE_PACKING:
			return tr("收起中")
		_:
			return tr("已收起")


## 悬停提示正文：生命、建筑/运输/投石机状态与通用属性，供通知面板复用。
func 构建提示(entry: Dictionary) -> String:
	var lines: PackedStringArray = [tr("生命 %d / %d") % [entry["hp"], entry["max_hp"]]]
	if int(entry.get("is_king", 0)) != 0:
		lines.append(tr("国王：阵亡后本方立即淘汰"))
	if int(entry["kind"]) == _hud._kind_building:
		lines.append(_建筑状态文本(entry))
		var training = _建筑训练文本(entry)
		if not training.is_empty():
			lines.append(training)
	elif int(entry["kind"]) == _hud._kind_transport_ship:
		lines.append(_运输船乘员文本(entry))
	elif int(entry["kind"]) == _hud._kind_villager:
		lines.append_array(_村民状态文本(entry))
	elif int(entry["kind"]) == _hud._kind_unit and int(entry.get("garrison_capacity", 0)) > 0:
		lines.append(_驻军文本(entry))
	elif int(entry.get("unit_type", -1)) == _hud._unit_trebuchet:
		lines.append(_投石机状态文本(entry))
	lines.append_array(_属性文本(entry))
	var 姿态文本 := _姿态文本(entry)
	if not 姿态文本.is_empty():
		lines.append(姿态文本)
	return "\n".join(lines)
