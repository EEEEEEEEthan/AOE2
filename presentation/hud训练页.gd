extends RefCounted
## 训练页：按所选建筑向桥接层取可训单位动态重建训练按钮，并按解锁/造价刷新状态。

const TRAIN_SLOT_COUNT := 8

var _hud
var _辅助
var _网格
var _热键
var 训练按钮: Array[Button] = []
var _train_signature = ""


func _init(hud, 辅助, 网格, 热键) -> void:
	_hud = hud
	_辅助 = 辅助
	_网格 = 网格
	_热键 = 热键


func 生成页() -> Array:
	if 训练按钮.is_empty():
		return []
	return [{"名称": "生产", "按钮": 训练按钮.duplicate()}]


## 训练栏按所选建筑动态重建：建筑类型变化时向桥接层要可训单位，避免把目录写死在界面里。
func 更新(player: Dictionary, selection: Array, my_team: int) -> void:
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
		var 详情 = _辅助.造价文本(option) if unlocked else tr("需研发化学")
		button.tooltip_text = _辅助.带名称提示(str(option.get("name", "")), 详情 + _辅助.分隔符() + _辅助.批量训练提示())
		button.disabled = not building_ready or not unlocked or not _辅助.可负担(option, player)


func _rebuild_train_buttons(building_type: int) -> void:
	for index in TRAIN_SLOT_COUNT:
		_热键.解除热键("train_%d" % (index + 1))
	for button in 训练按钮:
		if not is_instance_valid(button):
			continue
		_网格.解挂按钮(button)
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
		button.custom_minimum_size = _辅助.命令按钮最小尺寸
		button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		button.set_meta("unit_type", unit_type)
		button.tooltip_text = _辅助.带名称提示(str(option["name"]), "%s　%s" % [_辅助.造价文本(option), _辅助.批量训练提示()])
		button.pressed.connect(_on_train按钮.bind(unit_type))
		_热键.装饰训练按钮(button, unit_type)
		_网格.停放按钮(button)
		训练按钮.append(button)
		slot += 1
		if slot <= TRAIN_SLOT_COUNT:
			_热键.绑定热键(button, "train_%d" % slot)
	_热键.刷新标签()


func _on_train按钮(unit_type: int) -> void:
	_hud.train_requested.emit(unit_type, _hud.训练数量(Input.is_key_pressed(KEY_SHIFT)))


func 应用提示() -> void:
	for button in 训练按钮:
		var unit_type: int = button.get_meta("unit_type", -999)
		var option: Dictionary = _hud._unit_costs.get(unit_type, {})
		button.tooltip_text = _辅助.带名称提示(str(option.get("name", "")), _辅助.造价文本(option) + _辅助.分隔符() + _辅助.批量训练提示())
