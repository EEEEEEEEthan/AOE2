extends RefCounted
## 命令卡面板：固定 5×3 命令网格与翻页、建造/训练/科技/升时代按钮、行动/阵型/快捷分组、
## 热键角标与激活，以及城门/运输船/驻军等上下文命令。GameHud 只负责编排与信号转发。

const 命令页每页 := 15
const 命令按钮最小尺寸 := Vector2(0.0, 38.0)
const TRAIN_SLOT_COUNT := 8
const TECH_HOTKEY_SLOTS := 3
const 批量训练数量 := 5
const RESEARCH_KIND_NONE := 0
const RESEARCH_KIND_AGE := 1
const RESEARCH_KIND_TECH := 2
const AGE_NAMES := ["黑暗时代", "封建时代", "城堡时代", "帝王时代"]

var _hud
var _命令模型: Control
var _信息区: VBoxContainer
var 命令网格: GridContainer
var _页码栏: HBoxContainer
var _页码标签: Label
var _上一页按钮: Button
var _下一页按钮: Button
var 建造按钮: Array[Button] = []
var 阵型按钮: Array[Button] = []
var 升时代按钮: Array[Button] = []
var 行动按钮: Array[Button] = []
var 快捷按钮: Array[Button] = []
var 训练按钮: Array[Button] = []
var 科技按钮: Array[Button] = []
var _可见命令页: Array = []
var 当前页名称 = ""
var _命令页签名 = ""
var _hotkey_buttons: Dictionary = {}
var _train_signature = ""
var _tech_signature = ""
var _tech_costs: Dictionary = {}
var _selected_transport_id = -1
var _selected_garrison_building_id = -1
var _selected_gate_id = -1


func _init(hud) -> void:
	_hud = hud


func 初始化() -> void:
	_准备命令卡()
	_装饰命令卡()
	_map_hotkey_buttons()
	_收集命令按钮()
	刷新热键标签()
	更新命令页()


## 建立固定命令卡骨架：信息区在上、5×3 命令网格居中、底部翻页条；
## 旧的分组容器只作为按钮的数据来源保留在场景里，不再参与显示。
func _准备命令卡() -> void:
	_命令模型 = Control.new()
	_命令模型.name = "命令模型"
	_命令模型.visible = false
	_命令模型.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_hud.add_child(_命令模型)
	var 内容 = _hud.get_node("CommandPanel/Margin/Scroll/Content") as VBoxContainer
	_信息区 = VBoxContainer.new()
	_信息区.name = "信息区"
	_信息区.add_theme_constant_override("separation", 2)
	内容.add_child(_信息区)
	内容.move_child(_信息区, 0)
	for 名称 in ["ProductionTitle", "ProductionCurrentRow", "ProductionQueueRow", "ResearchProgressRow"]:
		var 节点 = 内容.get_node_or_null(NodePath(名称))
		if 节点 != null:
			节点.reparent(_信息区)
	命令网格 = GridContainer.new()
	命令网格.name = "命令网格"
	命令网格.columns = 5
	命令网格.custom_minimum_size = Vector2(0.0, 命令按钮最小尺寸.y * 3.0 + 12.0)
	命令网格.add_theme_constant_override("h_separation", 6)
	命令网格.add_theme_constant_override("v_separation", 6)
	命令网格.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	内容.add_child(命令网格)
	_页码栏 = HBoxContainer.new()
	_页码栏.name = "页码栏"
	_页码栏.alignment = BoxContainer.ALIGNMENT_CENTER
	_页码栏.add_theme_constant_override("separation", 12)
	_页码栏.visible = false
	_上一页按钮 = Button.new()
	_上一页按钮.name = "上一页"
	_上一页按钮.text = tr("上一页")
	_上一页按钮.pressed.connect(翻到上一页)
	_页码标签 = Label.new()
	_页码标签.name = "页码"
	_页码标签.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_页码标签.custom_minimum_size = Vector2(180.0, 0.0)
	_下一页按钮 = Button.new()
	_下一页按钮.name = "下一页"
	_下一页按钮.text = tr("下一页")
	_下一页按钮.pressed.connect(翻到下一页)
	_页码栏.add_child(_上一页按钮)
	_页码栏.add_child(_页码标签)
	_页码栏.add_child(_下一页按钮)
	内容.add_child(_页码栏)


## 场景里的命令按钮一次性登记为固定数组：之后显示/翻页只移动节点，不再依赖容器顺序。
func _收集命令按钮() -> void:
	建造按钮.clear()
	for 子节点 in _hud.get_node("%BuildGrid").get_children():
		var 按钮 = 子节点 as Button
		if 按钮 != null:
			建造按钮.append(按钮)
	阵型按钮.clear()
	for 子节点 in _hud.get_node("%FormationRow").get_children():
		var 按钮 = 子节点 as Button
		if 按钮 != null:
			阵型按钮.append(按钮)
	升时代按钮.clear()
	for 子节点 in _hud.get_node("%AgeRow").get_children():
		var 按钮 = 子节点 as Button
		if 按钮 != null:
			升时代按钮.append(按钮)
	行动按钮 = [
		_hud.get_node("%AttackMoveButton"), _hud.get_node("%PatrolButton"), _hud.get_node("%GuardButton"), _hud.get_node("%RepairButton"),
		_hud.get_node("%AttackGroundButton"), _hud.get_node("%HealButton"), _hud.get_node("%ConvertButton"), _hud.get_node("%PickupRelicButton"),
		_hud.get_node("%DepositRelicButton"), _hud.get_node("%StopButton"), _hud.get_node("%ReturnWorkButton"), _hud.get_node("%DeleteButton"),
		_hud.get_node("%GateOpenButton"), _hud.get_node("%GateCloseButton"), _hud.get_node("%GateLockButton"),
		_hud.get_node("%UnloadButton"), _hud.get_node("%GarrisonReleaseButton"), _hud.get_node("%CancelPlacementButton"),
	]
	快捷按钮 = [_hud.get_node("%IdleVillagerButton"), _hud.get_node("%TownBellButton"), _hud.get_node("%AutoReseedButton")]
	for 按钮 in _全部命令按钮():
		按钮.custom_minimum_size = 命令按钮最小尺寸
		按钮.size_flags_horizontal = Control.SIZE_EXPAND_FILL


func _全部命令按钮() -> Array[Button]:
	var 列表: Array[Button] = []
	列表.append_array(建造按钮)
	列表.append_array(阵型按钮)
	列表.append_array(升时代按钮)
	列表.append_array(行动按钮)
	列表.append_array(快捷按钮)
	列表.append_array(训练按钮)
	列表.append_array(科技按钮)
	return 列表


## 每帧末尾重算页集合：只保留存在可见按钮的页，上下文切换时自动回到第一页。
## 生成页集合后先比对本帧签名，页名、页码与槽位按钮序列都不变时直接返回，
## 不触碰网格，避免每 tick 反复 reparent 与新建占位控件。
func 更新命令页() -> void:
	if 命令网格 == null:
		return
	var 页面 = _生成命令页()
	_可见命令页 = []
	for 页 in 页面:
		if _页有可见按钮(页):
			_可见命令页.append(页)
	_隐藏模型命令区()
	if _可见命令页.is_empty():
		if not _命令页签名.is_empty():
			_清空命令网格()
			_命令页签名 = ""
		_页码栏.visible = false
		当前页名称 = ""
		return
	var 序号 = _页序号(_可见命令页, 当前页名称)
	if 序号 < 0:
		序号 = 0
		当前页名称 = str(_可见命令页[0]["名称"])
	var 签名 = _命令页签名值(_可见命令页[序号], 序号)
	if 签名 == _命令页签名:
		return
	_命令页签名 = 签名
	_刷新命令网格(_可见命令页[序号])
	_页码栏.visible = true
	_页码标签.text = "%s（%d/%d）" % [当前页名称, 序号 + 1, _可见命令页.size()]
	_上一页按钮.disabled = _可见命令页.size() <= 1
	_下一页按钮.disabled = _可见命令页.size() <= 1


## 签名同时覆盖页名、页码与每个槽位的实际内容：可见按钮用实例 id，占位槽记 0，
## 因此切页、上下文变化、按钮显隐变化都会改变签名触发重建。
func _命令页签名值(页: Dictionary, 序号: int) -> String:
	var 槽位标识 = PackedStringArray()
	var 按钮列表: Array = 页["按钮"]
	for 槽位 in 命令页每页:
		var 标识 = "0"
		if 槽位 < 按钮列表.size():
			var 按钮 = 按钮列表[槽位]
			if 按钮 is Button and is_instance_valid(按钮) and 按钮.visible:
				标识 = str(按钮.get_instance_id())
		槽位标识.append(标识)
	return "%s#%d/%d#%s" % [当前页名称, 序号, _可见命令页.size(), ",".join(槽位标识)]


func _生成命令页() -> Array:
	var 页面: Array = []
	页面.append(_建命令页("建造", 建造按钮.slice(0, 命令页每页)))
	页面.append(_建命令页("建造 II", 建造按钮.slice(命令页每页)))
	if not 训练按钮.is_empty():
		页面.append(_建命令页("生产", 训练按钮.duplicate()))
	var 科技序号 = 0
	while 科技序号 < 科技按钮.size():
		var 页码 = 科技序号 / 命令页每页 + 1
		var 名称 = "科技" if 页码 == 1 else "科技 %d" % 页码
		页面.append(_建命令页(名称, 科技按钮.slice(科技序号, 科技序号 + 命令页每页)))
		科技序号 += 命令页每页
	页面.append(_建命令页("升时代", 升时代按钮))
	页面.append(_建命令页("命令", 行动按钮.slice(0, 命令页每页)))
	页面.append(_建命令页("命令 II", 行动按钮.slice(命令页每页)))
	页面.append(_建命令页("阵型", 阵型按钮))
	页面.append(_建命令页("快捷", 快捷按钮))
	return 页面


func _建命令页(名称: String, 按钮: Array) -> Dictionary:
	return {"名称": 名称, "按钮": 按钮}


func _页有可见按钮(页: Dictionary) -> bool:
	for 按钮: Button in 页["按钮"]:
		if is_instance_valid(按钮) and 按钮.visible:
			return true
	return false


func _页序号(页面: Array, 名称: String) -> int:
	for 序号 in 页面.size():
		if str(页面[序号]["名称"]) == 名称:
			return 序号
	return -1


## 供界面自测使用：当前选择上下文是否让某一页出现在翻页序列里。
func 命令页可用(名称: String) -> bool:
	return _页序号(_可见命令页, 名称) >= 0


func 翻到上一页() -> void:
	翻页(-1)


func 翻到下一页() -> void:
	翻页(1)


func 翻页(方向: int) -> void:
	if _可见命令页.size() <= 1:
		return
	var 序号 = _页序号(_可见命令页, 当前页名称)
	if 序号 < 0:
		序号 = 0
	序号 = posmod(序号 + 方向, _可见命令页.size())
	当前页名称 = str(_可见命令页[序号]["名称"])
	更新命令页()


## 清空后按固定顺序重排 15 个槽位：可见命令放按钮，空槽与不可用命令放占位控件，
## 因此翻页或命令增减都不会让其他按钮在网格中回流。
func _刷新命令网格(页: Dictionary) -> void:
	_清空命令网格()
	var 按钮列表: Array = 页["按钮"]
	for 槽位 in 命令页每页:
		if 槽位 < 按钮列表.size():
			var 按钮: Button = 按钮列表[槽位]
			if is_instance_valid(按钮) and 按钮.visible:
				按钮.reparent(命令网格)
				continue
		var 占位 = Control.new()
		占位.custom_minimum_size = 命令按钮最小尺寸
		占位.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		占位.mouse_filter = Control.MOUSE_FILTER_IGNORE
		命令网格.add_child(占位)


func _清空命令网格() -> void:
	for 子节点 in 命令网格.get_children():
		if 子节点 is Button:
			子节点.reparent(_命令模型)
		else:
			命令网格.remove_child(子节点)
			子节点.free()


## 旧分组容器只保留数据，不允许它们自己重新显示；实显由网格统一接管。
func _隐藏模型命令区() -> void:
	for 节点 in [_hud.get_node("%BuildTitle"), _hud.get_node("%BuildGrid"), _hud.get_node("%FormationRow"), _hud.get_node("%TrainTitle"), _hud.get_node("%TrainRow"),
			_hud.get_node("%TechTitle"), _hud.get_node("%TechRow"), _hud.get_node("%AgeRow"), _hud.get_node("%ActionRow"), _hud.get_node("%UtilityTitle"), _hud.get_node("%UtilityRow")]:
		if 节点 is CanvasItem:
			节点.visible = false


## 命令按钮与 SettingsStore 的动作一一对应；按钮角标与设置页重绑定共用同一绑定表。
func _map_hotkey_buttons() -> void:
	for child in _hud.get_node("%BuildGrid").get_children():
		var button = child as Button
		if button != null:
			_bind_hotkey(button, "build_%d" % int(button.get_meta("building_type", -1)))
	for child in _hud.get_node("%AgeRow").get_children():
		var button = child as Button
		if button != null:
			_bind_hotkey(button, "age_up_%d" % int(button.get_meta("target_age", -1)))
	var formation_index = 0
	for child in _hud.get_node("%FormationRow").get_children():
		var button = child as Button
		if button == null:
			continue
		_bind_hotkey(button, "formation_%d" % formation_index)
		formation_index += 1
	_bind_hotkey(_hud.get_node("%AttackMoveButton"), "command_attack_move")
	_bind_hotkey(_hud.get_node("%PatrolButton"), "command_patrol")
	_bind_hotkey(_hud.get_node("%GuardButton"), "command_guard")
	_bind_hotkey(_hud.get_node("%RepairButton"), "command_repair")
	_bind_hotkey(_hud.get_node("%AttackGroundButton"), "command_attack_ground")
	_bind_hotkey(_hud.get_node("%StopButton"), "command_stop")
	_bind_hotkey(_hud.get_node("%ReturnWorkButton"), "command_return_work")
	_bind_hotkey(_hud.get_node("%DeleteButton"), "command_delete")
	_bind_hotkey(_hud.get_node("%UnloadButton"), "command_unload")
	_bind_hotkey(_hud.get_node("%GarrisonReleaseButton"), "command_garrison_release")
	_bind_hotkey(_hud.get_node("%GateOpenButton"), "command_gate_open")
	_bind_hotkey(_hud.get_node("%GateCloseButton"), "command_gate_close")
	_bind_hotkey(_hud.get_node("%GateLockButton"), "command_gate_lock")
	_bind_hotkey(_hud.get_node("%CancelPlacementButton"), "command_cancel_placement")
	_bind_hotkey(_hud.get_node("%TownBellButton"), "command_town_bell")
	var idle_button = _hud.find_child("IdleVillagerButton", true, false) as Button
	if idle_button != null:
		_bind_hotkey(idle_button, "command_idle_villager")
	var 定位闲置军事 = _hud.get_node_or_null("%定位闲置军事") as Button
	if 定位闲置军事 != null:
		_bind_hotkey(定位闲置军事, "command_idle_military")


func _bind_hotkey(button: Button, action: String) -> void:
	button.set_meta("hotkey_action", action)
	if not button.has_meta("hotkey_base"):
		button.set_meta("hotkey_base", button.text)
	_hotkey_buttons[action] = button


## 命令卡装饰：建造/训练用纯图标方格，其余命令按钮保留文字并在左侧加图标；
## 每个按钮统一挂一个右上角热键角标，键位文字在重绑定时刷新。
func _装饰命令卡() -> void:
	for child in _hud.get_node("%BuildGrid").get_children():
		var button = child as Button
		if button == null:
			continue
		button.set_meta("hotkey_base", button.text)
		button.set_meta("icon_only", true)
		_添加图标(button, 实体图标.图标种类.建筑, int(button.get_meta("building_type", -1)), true)
		_附加热键角标(button)
	for child in _hud.get_node("%AgeRow").get_children():
		var button = child as Button
		if button == null:
			continue
		var 编号: int = 实体图标.指令.升封建 + maxi(0, int(button.get_meta("target_age", 1)) - 1)
		_装饰带文字按钮(button, 实体图标.图标种类.指令, 编号)
	var 阵型图标 = [实体图标.指令.线列, 实体图标.指令.楔形, 实体图标.指令.方阵,
		实体图标.指令.散开, 实体图标.指令.侧翼]
	var 阵型序 = 0
	for child in _hud.get_node("%FormationRow").get_children():
		var button = child as Button
		if button == null:
			continue
		_装饰带文字按钮(button, 实体图标.图标种类.指令, 阵型图标[阵型序 % 阵型图标.size()])
		阵型序 += 1
	_装饰带文字按钮(_hud.get_node("%AttackMoveButton"), 实体图标.图标种类.指令, 实体图标.指令.攻击移动)
	_装饰带文字按钮(_hud.get_node("%PatrolButton"), 实体图标.图标种类.指令, 实体图标.指令.巡逻)
	_装饰带文字按钮(_hud.get_node("%GuardButton"), 实体图标.图标种类.指令, 实体图标.指令.守卫)
	_装饰带文字按钮(_hud.get_node("%RepairButton"), 实体图标.图标种类.指令, 实体图标.指令.修理)
	_装饰带文字按钮(_hud.get_node("%AttackGroundButton"), 实体图标.图标种类.指令, 实体图标.指令.攻击地面)
	_装饰带文字按钮(_hud.get_node("%StopButton"), 实体图标.图标种类.指令, 实体图标.指令.停止)
	_装饰带文字按钮(_hud.get_node("%ReturnWorkButton"), 实体图标.图标种类.指令, 实体图标.指令.返回工作)
	_装饰带文字按钮(_hud.get_node("%DeleteButton"), 实体图标.图标种类.指令, 实体图标.指令.删除)
	_装饰带文字按钮(_hud.get_node("%GateOpenButton"), 实体图标.图标种类.指令, 实体图标.指令.开启城门)
	_装饰带文字按钮(_hud.get_node("%GateCloseButton"), 实体图标.图标种类.指令, 实体图标.指令.关闭城门)
	_装饰带文字按钮(_hud.get_node("%GateLockButton"), 实体图标.图标种类.指令, 实体图标.指令.上锁)
	_装饰带文字按钮(_hud.get_node("%CancelPlacementButton"), 实体图标.图标种类.指令, 实体图标.指令.取消放置)
	var idle = _hud.find_child("IdleVillagerButton", true, false) as Button
	if idle != null:
		_装饰带文字按钮(idle, 实体图标.图标种类.指令, 实体图标.指令.闲置村民)


func _装饰带文字按钮(button: Button, 种类: int, 编号: int) -> void:
	button.set_meta("hotkey_base", "     " + button.text)
	button.text = str(button.get_meta("hotkey_base"))
	_添加图标(button, 种类, 编号, false)
	_附加热键角标(button)


func _装饰训练按钮(button: Button, unit_type: int) -> void:
	button.set_meta("hotkey_base", button.text)
	button.set_meta("icon_only", true)
	button.text = ""
	_添加图标(button, 实体图标.图标种类.单位, unit_type, true)
	_附加热键角标(button)


func _添加图标(button: Button, 种类: int, 编号: int, 居中: bool) -> void:
	var 图标 = 实体图标.new()
	图标.name = "图标"
	图标.种类 = 种类
	图标.编号 = 编号
	button.add_child(图标)
	if 居中:
		图标.set_anchors_preset(Control.PRESET_FULL_RECT)
		图标.offset_left = 3.0
		图标.offset_top = 3.0
		图标.offset_right = -3.0
		图标.offset_bottom = -3.0
	else:
		图标.anchor_left = 0.0
		图标.anchor_right = 0.0
		图标.anchor_top = 0.5
		图标.anchor_bottom = 0.5
		图标.offset_left = 4.0
		图标.offset_right = 22.0
		图标.offset_top = -9.0
		图标.offset_bottom = 9.0


func _附加热键角标(button: Button) -> void:
	if button.has_node("热键角标"):
		return
	var 角标 = Label.new()
	角标.name = "热键角标"
	角标.mouse_filter = Control.MOUSE_FILTER_IGNORE
	角标.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	角标.vertical_alignment = VERTICAL_ALIGNMENT_TOP
	角标.add_theme_font_size_override("font_size", 11)
	角标.add_theme_color_override("font_color", Color("f2c14e"))
	角标.add_theme_color_override("font_outline_color", Color(0.0, 0.0, 0.0, 0.8))
	角标.add_theme_constant_override("outline_size", 3)
	button.add_child(角标)
	角标.anchor_left = 1.0
	角标.anchor_right = 1.0
	角标.anchor_top = 0.0
	角标.anchor_bottom = 0.0
	角标.offset_left = -24.0
	角标.offset_right = -4.0
	角标.offset_top = 1.0
	角标.offset_bottom = 15.0


## 热键角标显示当前绑定键位；无角标的旧按钮继续用文字后缀，保持既有行为。
func 刷新热键标签() -> void:
	for action: String in _hotkey_buttons.keys():
		var button: Button = _hotkey_buttons[action]
		if not is_instance_valid(button):
			_hotkey_buttons.erase(action)
			continue
		var base = str(button.get_meta("hotkey_base", button.text))
		var key_label = _hud._settings.primary_binding_label(action) if _hud._settings != null else ""
		var badge = button.get_node_or_null("热键角标") as Label
		if badge != null:
			badge.text = key_label
			badge.visible = not key_label.is_empty()
			button.text = "" if bool(button.get_meta("icon_only", false)) else base
		else:
			button.text = base if key_label.is_empty() else "%s  [%s]" % [base, key_label]


## 键盘热键入口：与鼠标点击走同一按钮信号，因此自动遵守 disabled / 可见性校验。
func 激活热键(action: String) -> bool:
	var button: Button = _hotkey_buttons.get(action)
	if button == null or not is_instance_valid(button):
		return false
	if not button.visible or button.disabled:
		return false
	button.pressed.emit()
	return true


## 汇总当前选择上下文：己方村民与单座己方完工城镇中心。
## 命令卡各分组的显隐都只依赖这一处判定，避免每个更新函数各推断一套。
func _selection_context(selection: Array, my_team: int) -> Dictionary:
	var context = {
		"has_own_villager": false,
		"own_town_center": {},
	}
	for entry: Dictionary in selection:
		if int(entry.get("team", -1)) == my_team and int(entry.get("kind", -1)) == _hud._kind_villager:
			context["has_own_villager"] = true
	if selection.size() == 1:
		var entry: Dictionary = selection[0]
		if int(entry.get("team", -1)) == my_team and int(entry.get("kind", -1)) == _hud._kind_building \
			and int(entry.get("building_state", -1)) == _hud._state_complete \
			and int(entry.get("building_type", -1)) == _hud._building_town_center:
			context["own_town_center"] = entry
	return context


## 快捷区随归属出现：闲置村民按钮归村民，城镇警钟与自动重播归己方城镇中心。
func _update_utility_row(context: Dictionary) -> void:
	var show_idle = bool(context["has_own_villager"])
	var town_center: Dictionary = context["own_town_center"]
	var show_bell = not town_center.is_empty()
	(_hud.get_node("%IdleVillagerButton") as Button).visible = show_idle
	(_hud.get_node("%TownBellButton") as Button).visible = show_bell
	(_hud.get_node("%AutoReseedButton") as Button).visible = show_bell
	if show_bell:
		var auto_enabled = _hud._bridge != null and _hud._bridge.AutoReseedEnabled()
		var reseed = _hud.get_node("%AutoReseedButton") as Button
		reseed.set_pressed_no_signal(auto_enabled)
		reseed.text = tr("自动重播：开") if auto_enabled else tr("自动重播：关")
	var row_visible = show_idle or show_bell
	(_hud.get_node("%UtilityTitle") as Control).visible = row_visible
	(_hud.get_node("%UtilityRow") as Control).visible = row_visible


func 更新建造按钮(player: Dictionary, selection: Array, my_team: int) -> void:
	var context = _selection_context(selection, my_team)
	var has_own_villager = bool(context["has_own_villager"])
	var age: int = int(player["age"])
	var has_fishing_ship = false
	for entry: Dictionary in selection:
		if int(entry.get("kind", -1)) == _hud._kind_villager \
			and int(entry.get("team", -1)) == my_team \
			and int(entry.get("unit_type", 0)) == _hud._unit_fishing_ship:
			has_fishing_ship = true
			break
	_update_utility_row(context)
	for button in 建造按钮:
		var building_type: int = button.get_meta("building_type", -1)
		# 捕鱼陷阱只能由渔船建造，只在选中渔船时露出按钮。
		button.visible = has_own_villager and (building_type != _hud._building_fish_trap or has_fishing_ship)
		var age_ready = age >= int(_hud._building_ages.get(building_type, 0))
		button.disabled = not age_ready or not _can_afford(_hud._building_costs.get(building_type, {}), player)
		button.tooltip_text = _build_tooltip(building_type)


## 训练栏按所选建筑动态重建：建筑类型变化时向桥接层要可训单位，避免把目录写死在界面里。
func 更新训练按钮(player: Dictionary, selection: Array, my_team: int) -> void:
	var building_type = -1
	var building_ready = false
	if selection.size() == 1:
		var entry: Dictionary = selection[0]
		if int(entry["kind"]) == _hud._kind_building and int(entry["team"]) == my_team:
			building_type = int(entry["building_type"])
			building_ready = int(entry["building_state"]) != _hud._state_foundation
	var signature = str(building_type)
	if signature != _train_signature:
		_train_signature = signature
		_rebuild_train_buttons(building_type)
	for button in 训练按钮:
		var unit_type: int = button.get_meta("unit_type", -999)
		var option: Dictionary = _hud._unit_costs.get(unit_type, {})
		var unlocked: bool = _hud._bridge == null or _hud._bridge.UnitUnlocked(unit_type)
		button.visible = building_ready
		var 详情 = _cost_text(option) if unlocked else tr("需研发化学")
		button.tooltip_text = _带名称提示(str(option.get("name", "")), "%s　%s" % [详情, _批量训练提示()])
		button.disabled = not building_ready or not unlocked or not _can_afford(option, player)


func _rebuild_train_buttons(building_type: int) -> void:
	for index in TRAIN_SLOT_COUNT:
		_hotkey_buttons.erase("train_%d" % (index + 1))
	for button in 训练按钮:
		if not is_instance_valid(button):
			continue
		if button.get_parent() == 命令网格:
			命令网格.remove_child(button)
		button.queue_free()
	训练按钮.clear()
	if building_type < 0 or _hud._bridge == null:
		return
	var slot = 0
	for option: Dictionary in _hud._bridge.TrainableUnits(building_type):
		var unit_type = int(option["id"])
		_hud._unit_costs[unit_type] = option
		var button = Button.new()
		button.text = str(option["name"])
		button.custom_minimum_size = 命令按钮最小尺寸
		button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		button.set_meta("unit_type", unit_type)
		button.tooltip_text = _带名称提示(str(option["name"]), "%s　%s" % [_cost_text(option), _批量训练提示()])
		button.pressed.connect(_on_train按钮.bind(unit_type))
		_装饰训练按钮(button, unit_type)
		_命令模型.add_child(button)
		训练按钮.append(button)
		slot += 1
		if slot <= TRAIN_SLOT_COUNT:
			_bind_hotkey(button, "train_%d" % slot)
	刷新热键标签()


func _on_train按钮(unit_type: int) -> void:
	_hud.train_requested.emit(unit_type, _hud.训练数量(Input.is_key_pressed(KEY_SHIFT)))


func 更新运输卸载(selection: Array, my_team: int) -> void:
	var button: Button = _hud.get_node("%UnloadButton")
	_selected_transport_id = -1
	button.visible = false
	if selection.size() != 1:
		return
	var entry: Dictionary = selection[0]
	if int(entry["kind"]) != _hud._kind_transport_ship or int(entry["team"]) != my_team:
		return
	_selected_transport_id = int(entry["id"])
	button.visible = true
	button.text = tr("卸载 %d/%d") % [entry["transport_count"], entry["transport_capacity"]]
	button.disabled = not _hud._bridge.CanTransportUnload(_selected_transport_id)


func 更新驻军放出(selection: Array, my_team: int) -> void:
	var button: Button = _hud.get_node("%GarrisonReleaseButton")
	_selected_garrison_building_id = -1
	button.visible = false
	if selection.size() != 1:
		return
	var entry: Dictionary = selection[0]
	if int(entry["kind"]) != _hud._kind_building or int(entry["team"]) != my_team:
		return
	if int(entry.get("garrison_capacity", 0)) <= 0:
		return
	_selected_garrison_building_id = int(entry["id"])
	button.visible = true
	button.text = tr("放出全部 %d/%d") % [entry.get("garrison_count", 0), entry["garrison_capacity"]]
	button.disabled = int(entry.get("garrison_count", 0)) <= 0


## 城门三态按钮：仅选中单个己方已完工城门时出现，pressed 高亮按快照 gate_state 刷新。
func 更新城门按钮(selection: Array, my_team: int) -> void:
	var gate = _selected_gate(selection, my_team)
	_selected_gate_id = int(gate.get("id", -1))
	var visible = not gate.is_empty()
	(_hud.get_node("%GateOpenButton") as Button).visible = visible
	(_hud.get_node("%GateCloseButton") as Button).visible = visible
	(_hud.get_node("%GateLockButton") as Button).visible = visible
	if not visible:
		return
	var state = int(gate.get("gate_state", _hud._gate_state_closed))
	(_hud.get_node("%GateOpenButton") as Button).set_pressed_no_signal(state == _hud._gate_state_open)
	(_hud.get_node("%GateCloseButton") as Button).set_pressed_no_signal(state == _hud._gate_state_closed)
	(_hud.get_node("%GateLockButton") as Button).set_pressed_no_signal(state == _hud._gate_state_locked)


func _selected_gate(selection: Array, my_team: int) -> Dictionary:
	if selection.size() != 1:
		return {}
	var entry: Dictionary = selection[0]
	if int(entry["kind"]) != _hud._kind_building or int(entry["team"]) != my_team:
		return {}
	if int(entry.get("building_type", -1)) != _hud._building_gate:
		return {}
	if int(entry.get("building_state", -1)) != _hud._state_complete:
		return {}
	return entry


func 更新行动按钮(selection: Array, my_team: int) -> void:
	var has_combat = false
	var has_villager = false
	var has_unit = false
	var has_deletable = false
	var has_monk = false
	var monk_carrying = false
	var has_siege = false
	for entry: Dictionary in selection:
		if int(entry["team"]) != my_team:
			continue
		if int(entry["kind"]) == _hud._kind_building:
			has_deletable = true
			continue
		has_unit = true
		has_deletable = true
		if int(entry["kind"]) == _hud._kind_villager:
			has_villager = true
		elif int(entry["kind"]) == _hud._kind_monk:
			has_monk = true
			if _hud._bridge != null and _hud._bridge.MonkCarriesRelic(int(entry.get("id", -1))):
				monk_carrying = true
		elif int(entry["kind"]) == _hud._kind_unit:
			has_combat = true
			var unit_type = int(entry.get("unit_type", -1))
			if unit_type == _hud._unit_mangonel or unit_type == _hud._unit_trebuchet:
				has_siege = true
	(_hud.get_node("%AttackMoveButton") as Button).visible = has_combat
	(_hud.get_node("%PatrolButton") as Button).visible = has_combat
	(_hud.get_node("%GuardButton") as Button).visible = has_combat
	(_hud.get_node("%RepairButton") as Button).visible = has_villager
	(_hud.get_node("%AttackGroundButton") as Button).visible = has_siege
	(_hud.get_node("%HealButton") as Button).visible = has_monk
	(_hud.get_node("%ConvertButton") as Button).visible = has_monk
	(_hud.get_node("%PickupRelicButton") as Button).visible = has_monk
	(_hud.get_node("%DepositRelicButton") as Button).visible = has_monk
	(_hud.get_node("%DepositRelicButton") as Button).disabled = not monk_carrying
	(_hud.get_node("%HealButton") as Button).tooltip_text = tr("治疗：左键选择受损友军或建筑")
	(_hud.get_node("%ConvertButton") as Button).tooltip_text = tr("招降：左键选择敌方单位；研究救赎后可招降已完工建筑")
	(_hud.get_node("%PickupRelicButton") as Button).tooltip_text = tr("拾取圣物：左键选择地面圣物")
	(_hud.get_node("%DepositRelicButton") as Button).tooltip_text = tr("存放圣物：需携带圣物，左键选择己方修道院")
	(_hud.get_node("%DeleteButton") as Button).visible = has_deletable
	(_hud.get_node("%ReturnWorkButton") as Button).visible = has_unit
	(_hud.get_node("%StopButton") as Button).visible = has_unit
	for button in 阵型按钮:
		button.visible = has_combat


## 研究栏按所选建筑动态重建：选中己方完工建筑时向桥接层要该建筑可研究的科技，
## 升时代按钮只在选中城镇中心时出现；按钮按已研发/时代/造价三条件置灰，并给出造价与前置提示。
func 更新研究按钮(player: Dictionary, selection: Array, my_team: int) -> void:
	var age: int = int(player["age"])
	var research: int = int(player["research"])
	var research_high: int = int(player.get("research_high", 0))
	var building_type = -1
	var building_ready = false
	var 研究类别 = 0
	var 研究目标 = -1
	var 研究进度 = 0
	var 研究总进度 = 0
	if selection.size() == 1:
		var entry: Dictionary = selection[0]
		if int(entry["kind"]) == _hud._kind_building and int(entry["team"]) == my_team:
			building_type = int(entry["building_type"])
			building_ready = int(entry["building_state"]) == _hud._state_complete
			if building_ready:
				研究类别 = int(entry.get("research_kind", 0))
				研究目标 = int(entry.get("research_target", -1))
				研究进度 = int(entry.get("research_progress", 0))
				研究总进度 = int(entry.get("research_max_progress", 0))
	var is_town_center = building_ready and building_type == _hud._building_town_center
	# 升时代承载建筑被占用时会回落到玩家进度实体；此时用玩家级字段在城镇中心命令区兜底显示。
	if 研究类别 == RESEARCH_KIND_NONE and is_town_center and int(player.get("research_kind", 0)) == RESEARCH_KIND_AGE:
		研究类别 = RESEARCH_KIND_AGE
		研究目标 = int(player.get("research_target", -1))
		研究进度 = int(player.get("research_progress", 0))
		研究总进度 = int(player.get("research_max_progress", 0))
	_更新研究进度(研究类别, 研究目标, 研究进度, 研究总进度)
	for button in 升时代按钮:
		button.visible = is_town_center
		if is_town_center:
			button.disabled = int(button.get_meta("target_age", -1)) != age + 1
	var signature = str(building_type) if building_ready else "-1"
	if signature != _tech_signature:
		_tech_signature = signature
		_rebuild_tech_buttons(building_type if building_ready else -1)
	# 市场有自己的交易面板会盖住命令区，科技按钮改挂到市场面板内，保证两项贸易科技可见可点。
	var market_tech = building_ready and building_type == _hud._building_market
	for button in 科技按钮:
		button.visible = building_ready and not market_tech
		_更新科技按钮状态(button, player, age, research, research_high)
	var market_row = _hud.get_node("%MarketTechRow") as Control
	var has_market_techs = market_tech and market_row.get_child_count() > 0
	(_hud.get_node("%MarketTechTitle") as Control).visible = has_market_techs
	market_row.visible = has_market_techs
	for child in market_row.get_children():
		_更新科技按钮状态(child as Button, player, age, research, research_high)


func _更新科技按钮状态(button: Button, player: Dictionary, age: int, research: int, research_high: int) -> void:
	if button == null:
		return
	var tech_id: int = int(button.get_meta("tech_id", -1))
	var option: Dictionary = _tech_costs.get(tech_id, {})
	var researched = _科技已研发(research, research_high, tech_id)
	var age_ready = age >= int(option.get("required_age", 0))
	var affordable = _can_afford(option, player)
	var prerequisite = int(option.get("prerequisite_tech", -1))
	var prereq_ready = prerequisite < 0 or _科技已研发(research, research_high, prerequisite)
	button.disabled = researched or not age_ready or not affordable or not prereq_ready
	button.tooltip_text = _tech_tooltip(option, researched, age_ready, affordable, prereq_ready)


## 按低段/高段两段研究位图判断科技是否已研发；编号 ≥64 落在高段。
func _科技已研发(低段: int, 高段: int, 科技编号: int) -> bool:
	if 科技编号 < 64:
		return ((低段 >> 科技编号) & 1) == 1
	return ((高段 >> (科技编号 - 64)) & 1) == 1


## 进行中研究/升时代：名称 + 进度条 + 剩余秒数；空闲或已完成时隐藏，按钮改回已研发/置灰状态。
func _更新研究进度(研究类别: int, 研究目标: int, 研究进度: int, 研究总进度: int) -> void:
	var 进行中 = 研究类别 != RESEARCH_KIND_NONE and 研究总进度 > 0
	(_hud.get_node("%ResearchProgressRow") as Control).visible = 进行中
	if not 进行中:
		return
	var 名称 = tr("研究中")
	if 研究类别 == RESEARCH_KIND_AGE:
		var 时代名: String = AGE_NAMES[研究目标] if 研究目标 > 0 and 研究目标 < AGE_NAMES.size() else tr("时代")
		名称 = tr("升级%s") % 时代名
	elif 研究类别 == RESEARCH_KIND_TECH:
		var 科技名 = _hud._bridge.TechName(研究目标)
		名称 = tr("研究%s") % (科技名 if not 科技名.is_empty() else tr("科技"))
	var 剩余 = ceili(maxi(0, 研究总进度 - 研究进度) / 30.0)
	var bar = _hud.get_node("%ResearchProgressBar") as ProgressBar
	bar.max_value = maxi(1, 研究总进度)
	bar.value = clampi(研究进度, 0, 研究总进度)
	(_hud.get_node("%ResearchProgressLabel") as Label).text = tr("%s · 剩余 %d 秒") % [名称, 剩余]


func _rebuild_tech_buttons(building_type: int) -> void:
	for slot in TECH_HOTKEY_SLOTS:
		_hotkey_buttons.erase("research_%d" % slot)
	var market_row = _hud.get_node("%MarketTechRow") as Control
	for child in market_row.get_children():
		market_row.remove_child(child)
		child.queue_free()
	for button in 科技按钮:
		if not is_instance_valid(button):
			continue
		if button.get_parent() == 命令网格:
			命令网格.remove_child(button)
		button.queue_free()
	科技按钮.clear()
	if building_type < 0 or _hud._bridge == null:
		刷新热键标签()
		return
	var 市场 = building_type == _hud._building_market
	var slot = 0
	for option: Dictionary in _hud._bridge.ResearchableTechs(building_type):
		var tech_id = int(option["id"])
		_tech_costs[tech_id] = option
		var button = Button.new()
		button.text = str(option["name"])
		button.custom_minimum_size = 命令按钮最小尺寸
		button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		button.set_meta("tech_id", tech_id)
		button.pressed.connect(_on_tech按钮.bind(tech_id))
		_装饰科技按钮(button, tech_id, building_type)
		if 市场:
			market_row.add_child(button)
		else:
			_命令模型.add_child(button)
			科技按钮.append(button)
		if slot < TECH_HOTKEY_SLOTS:
			_bind_hotkey(button, "research_%d" % slot)
		slot += 1
	刷新热键标签()


func _on_tech按钮(tech_id: int) -> void:
	_hud.research_requested.emit(tech_id)


## 基础三项沿用专属图标，其余科技回退到承载建筑图标，避免为每项科技手绘图标。
func _装饰科技按钮(button: Button, tech_id: int, building_type: int) -> void:
	match tech_id:
		0:
			_装饰带文字按钮(button, 实体图标.图标种类.指令, 实体图标.指令.锻造)
		1:
			_装饰带文字按钮(button, 实体图标.图标种类.指令, 实体图标.指令.鳞甲)
		2:
			_装饰带文字按钮(button, 实体图标.图标种类.指令, 实体图标.指令.锥形箭)
		_:
			_装饰带文字按钮(button, 实体图标.图标种类.建筑, building_type)


func _tech_tooltip(option: Dictionary, researched: bool, age_ready: bool, affordable: bool, prereq_ready: bool = true) -> String:
	var parts: PackedStringArray = []
	if not str(option.get("name", "")).is_empty():
		parts.append(str(option["name"]))
	if not str(option.get("description", "")).is_empty():
		parts.append(str(option["description"]))
	var cost_text = _cost_text(option)
	if not cost_text.is_empty():
		parts.append(cost_text)
	if not prereq_ready:
		parts.append(tr("需要前置科技%s") % str(option.get("prerequisite_tech_name", "")))
	if not age_ready:
		parts.append(tr("需要%s") % str(option.get("required_age_name", "")))
	if researched:
		parts.append(tr("已研发"))
	elif not prereq_ready:
		parts.append(tr("前置科技不足"))
	elif not age_ready:
		parts.append(tr("时代不足"))
	elif not affordable:
		parts.append(tr("资源不足"))
	return "　".join(parts)


func _can_afford(cost: Dictionary, player: Dictionary) -> bool:
	if cost.is_empty():
		return false
	return player["wood"] >= int(cost["wood"]) \
		and player["food"] >= int(cost["food"]) \
		and player["gold"] >= int(cost["gold"]) \
		and player["stone"] >= int(cost["stone"])


func 应用建造提示() -> void:
	for button in 建造按钮:
		var building_type: int = button.get_meta("building_type", -1)
		button.tooltip_text = _build_tooltip(building_type)


## 建造按钮提示：造价 + 该建筑所需时代（黑暗时代不标注）。
func _build_tooltip(building_type: int) -> String:
	var parts: PackedStringArray = []
	var 名称 = str(_hud._building_costs.get(building_type, {}).get("name", ""))
	if not 名称.is_empty():
		parts.append(名称)
	var cost_text = _cost_text(_hud._building_costs.get(building_type, {}))
	if not cost_text.is_empty():
		parts.append(cost_text)
	var required = int(_hud._building_ages.get(building_type, 0))
	if required > 0 and required < AGE_NAMES.size():
		parts.append("需要%s" % AGE_NAMES[required])
	return "　".join(parts)


func 应用单位提示() -> void:
	for button in 训练按钮:
		var unit_type: int = button.get_meta("unit_type", -999)
		var option: Dictionary = _hud._unit_costs.get(unit_type, {})
		button.tooltip_text = _带名称提示(str(option.get("name", "")), "%s　%s" % [_cost_text(option), _批量训练提示()])


## 训练按钮提示的统一批量快捷说明，避免三处 tooltip 刷新时口径不一。
func _批量训练提示() -> String:
	return tr("按住 Shift 一次排入 %d 个") % 批量训练数量


func _带名称提示(名称: String, 详情: String) -> String:
	if 名称.is_empty():
		return 详情
	if 详情.is_empty():
		return 名称
	return "%s　%s" % [名称, 详情]


func _cost_text(cost: Dictionary) -> String:
	if cost.is_empty():
		return ""
	var parts: PackedStringArray = []
	for key: String in ["wood", "food", "gold", "stone"]:
		if int(cost[key]) > 0:
			parts.append("%s %d" % [tr({"wood": "木", "food": "食", "gold": "金", "stone": "石"}[key]), cost[key]])
	return tr("造价：%s") % "　".join(parts)


func 设置放置提示(building_name: String) -> void:
	(_hud.get_node("%PlacementHint") as Label).text = tr("放置 %s：左键确认，右键或 Esc 取消") % building_name
	(_hud.get_node("%PlacementHint") as Control).show()
	(_hud.get_node("%CancelPlacementButton") as Control).show()
	当前页名称 = "命令 II"
	更新命令页()


func 设置命令提示(text: String) -> void:
	(_hud.get_node("%PlacementHint") as Label).text = text
	(_hud.get_node("%PlacementHint") as Control).show()


func 清除放置提示() -> void:
	(_hud.get_node("%PlacementHint") as Control).hide()
	(_hud.get_node("%CancelPlacementButton") as Control).hide()
	更新命令页()


func 请求卸载() -> void:
	if _selected_transport_id >= 0:
		_hud.transport_unload_requested.emit(_selected_transport_id)


func 请求放出驻军() -> void:
	if _selected_garrison_building_id >= 0:
		_hud.garrison_release_requested.emit(_selected_garrison_building_id)


func 请求城门(state: int) -> void:
	if _selected_gate_id >= 0:
		_hud.gate_state_requested.emit(_selected_gate_id, state)
