extends RefCounted
## 命令按钮外观与热键：建造/训练/科技/行动按钮的图标与右上角角标装饰，
## 按钮与 SettingsStore 动作的绑定表、角标刷新，以及热键激活入口。

const 文字按钮前缀 := "     "

var _hud
var _hotkey_buttons: Dictionary = {}


func _init(hud) -> void:
	_hud = hud


func 初始化() -> void:
	装饰命令卡()
	映射热键按钮()


## 命令卡装饰：建造/训练用纯图标方格，其余命令按钮保留文字并在左侧加图标；
## 每个按钮统一挂一个右上角热键角标，键位文字在重绑定时刷新。
func 装饰命令卡() -> void:
	for child in _hud.get_node("%BuildGrid").get_children():
		var button = child as Button
		if button == null:
			continue
		button.set_meta("hotkey_base", button.text)
		button.set_meta("icon_only", true)
		添加图标(button, 实体图标.图标种类.建筑, int(button.get_meta("building_type", -1)), true)
		附加热键角标(button)
	for child in _hud.get_node("%AgeRow").get_children():
		var button = child as Button
		if button == null:
			continue
		var 编号: int = 实体图标.指令.升封建 + maxi(0, int(button.get_meta("target_age", 1)) - 1)
		装饰带文字按钮(button, 实体图标.图标种类.指令, 编号)
	var 阵型图标 = [实体图标.指令.线列, 实体图标.指令.楔形, 实体图标.指令.方阵,
		实体图标.指令.散开, 实体图标.指令.侧翼]
	var 阵型序 = 0
	for child in _hud.get_node("%FormationRow").get_children():
		var button = child as Button
		if button == null:
			continue
		装饰带文字按钮(button, 实体图标.图标种类.指令, 阵型图标[阵型序 % 阵型图标.size()])
		阵型序 += 1
	装饰带文字按钮(_hud.get_node("%AttackMoveButton"), 实体图标.图标种类.指令, 实体图标.指令.攻击移动)
	装饰带文字按钮(_hud.get_node("%PatrolButton"), 实体图标.图标种类.指令, 实体图标.指令.巡逻)
	装饰带文字按钮(_hud.get_node("%GuardButton"), 实体图标.图标种类.指令, 实体图标.指令.守卫)
	装饰带文字按钮(_hud.get_node("%StanceButton"), 实体图标.图标种类.指令, 实体图标.指令.战斗姿态)
	装饰带文字按钮(_hud.get_node("%RepairButton"), 实体图标.图标种类.指令, 实体图标.指令.修理)
	装饰带文字按钮(_hud.get_node("%AttackGroundButton"), 实体图标.图标种类.指令, 实体图标.指令.攻击地面)
	装饰带文字按钮(_hud.get_node("%StopButton"), 实体图标.图标种类.指令, 实体图标.指令.停止)
	装饰带文字按钮(_hud.get_node("%ReturnWorkButton"), 实体图标.图标种类.指令, 实体图标.指令.返回工作)
	装饰带文字按钮(_hud.get_node("%DeleteButton"), 实体图标.图标种类.指令, 实体图标.指令.删除)
	装饰带文字按钮(_hud.get_node("%GateOpenButton"), 实体图标.图标种类.指令, 实体图标.指令.开启城门)
	装饰带文字按钮(_hud.get_node("%GateCloseButton"), 实体图标.图标种类.指令, 实体图标.指令.关闭城门)
	装饰带文字按钮(_hud.get_node("%GateLockButton"), 实体图标.图标种类.指令, 实体图标.指令.上锁)
	装饰带文字按钮(_hud.get_node("%CancelPlacementButton"), 实体图标.图标种类.指令, 实体图标.指令.取消放置)


## 命令按钮与 SettingsStore 的动作一一对应；按钮角标与设置页重绑定共用同一绑定表。
func 映射热键按钮() -> void:
	for child in _hud.get_node("%BuildGrid").get_children():
		var button = child as Button
		if button != null:
			绑定热键(button, "build_%d" % int(button.get_meta("building_type", -1)))
	for child in _hud.get_node("%AgeRow").get_children():
		var button = child as Button
		if button != null:
			绑定热键(button, "age_up_%d" % int(button.get_meta("target_age", -1)))
	var formation_index = 0
	for child in _hud.get_node("%FormationRow").get_children():
		var button = child as Button
		if button == null:
			continue
		绑定热键(button, "formation_%d" % formation_index)
		formation_index += 1
	绑定热键(_hud.get_node("%AttackMoveButton"), "command_attack_move")
	绑定热键(_hud.get_node("%PatrolButton"), "command_patrol")
	绑定热键(_hud.get_node("%GuardButton"), "command_guard")
	绑定热键(_hud.get_node("%StanceButton"), "command_stance")
	绑定热键(_hud.get_node("%RepairButton"), "command_repair")
	绑定热键(_hud.get_node("%AttackGroundButton"), "command_attack_ground")
	绑定热键(_hud.get_node("%StopButton"), "command_stop")
	绑定热键(_hud.get_node("%ReturnWorkButton"), "command_return_work")
	绑定热键(_hud.get_node("%DeleteButton"), "command_delete")
	绑定热键(_hud.get_node("%UnloadButton"), "command_unload")
	绑定热键(_hud.get_node("%GarrisonReleaseButton"), "command_garrison_release")
	绑定热键(_hud.get_node("%GateOpenButton"), "command_gate_open")
	绑定热键(_hud.get_node("%GateCloseButton"), "command_gate_close")
	绑定热键(_hud.get_node("%GateLockButton"), "command_gate_lock")
	绑定热键(_hud.get_node("%CancelPlacementButton"), "command_cancel_placement")
	绑定热键(_hud.get_node("%TownBellButton"), "command_town_bell")
	var 定位闲置村民 = _hud.get_node_or_null("%LocateIdleVillagerButton") as Button
	if 定位闲置村民 != null:
		绑定热键(定位闲置村民, "command_idle_villager")
	var 定位闲置军事 = _hud.get_node_or_null("%定位闲置军事") as Button
	if 定位闲置军事 != null:
		绑定热键(定位闲置军事, "command_idle_military")


func 绑定热键(button: Button, action: String) -> void:
	button.set_meta("hotkey_action", action)
	if not button.has_meta("hotkey_base"):
		button.set_meta("hotkey_base", button.text.strip_edges())
	_hotkey_buttons[action] = button


func 解除热键(action: String) -> void:
	_hotkey_buttons.erase(action)


func 装饰带文字按钮(button: Button, 种类: int, 编号: int) -> void:
	var 键 := button.text.strip_edges()
	button.set_meta("hotkey_base", 键)
	button.set_meta("hotkey_prefix", 文字按钮前缀)
	button.text = 文字按钮前缀 + TranslationServer.translate(键)
	添加图标(button, 种类, 编号, false)
	附加热键角标(button)


func 装饰训练按钮(button: Button, unit_type: int) -> void:
	button.set_meta("hotkey_base", button.text)
	button.set_meta("icon_only", true)
	button.text = ""
	添加图标(button, 实体图标.图标种类.单位, unit_type, true)
	附加热键角标(button)


## 基础三项沿用专属图标，其余科技回退到承载建筑图标，避免为每项科技手绘图标。
func 装饰科技按钮(button: Button, tech_id: int, building_type: int) -> void:
	match tech_id:
		0:
			装饰带文字按钮(button, 实体图标.图标种类.指令, 实体图标.指令.锻造)
		1:
			装饰带文字按钮(button, 实体图标.图标种类.指令, 实体图标.指令.鳞甲)
		2:
			装饰带文字按钮(button, 实体图标.图标种类.指令, 实体图标.指令.锥形箭)
		_:
			装饰带文字按钮(button, 实体图标.图标种类.建筑, building_type)


func 添加图标(button: Button, 种类: int, 编号: int, 居中: bool) -> void:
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


func 附加热键角标(button: Button) -> void:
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
func 刷新标签() -> void:
	for action: String in _hotkey_buttons.keys():
		var button: Button = _hotkey_buttons[action]
		if not is_instance_valid(button):
			_hotkey_buttons.erase(action)
			continue
		var base_key = str(button.get_meta("hotkey_base", button.text.strip_edges()))
		var base = str(button.get_meta("hotkey_prefix", "")) + TranslationServer.translate(base_key)
		var key_label = _hud._settings.primary_binding_label(action) if _hud._settings != null else ""
		var badge = button.get_node_or_null("热键角标") as Label
		if badge != null:
			badge.text = key_label
			badge.visible = not key_label.is_empty()
			button.text = "" if bool(button.get_meta("icon_only", false)) else base
		else:
			button.text = base if key_label.is_empty() else "%s  [%s]" % [base, key_label]


## 键盘热键入口：与鼠标点击走同一按钮信号，因此自动遵守 disabled / 可见性校验。
func 激活(action: String) -> bool:
	var button: Button = _hotkey_buttons.get(action)
	if button == null or not is_instance_valid(button):
		return false
	if not button.visible or button.disabled:
		return false
	button.pressed.emit()
	return true
