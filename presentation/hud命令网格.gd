extends RefCounted
## 命令网格：建立固定 3×5 命令卡骨架、信息区与紧凑翻页控件，按页面集合渲染槽位。
## 页面集合由外部提供者生成，网格自身只处理「哪些页可见、当前第几页、签名去重」。

var _hud
var _辅助
var _命令模型: Control
var 命令网格: GridContainer
var _页码栏: HBoxContainer
var _页码标签: Label
var _上一页按钮: Button
var _下一页按钮: Button
var _可见命令页: Array = []
var 当前页名称 = ""
var _命令页签名 = ""
var 命令页提供者: Callable


func _init(hud, 辅助) -> void:
	_hud = hud
	_辅助 = 辅助


func 初始化() -> void:
	_准备命令卡()
	_隐藏模型命令区()


## 建立固定命令卡骨架：信息区在上、3×5 命令网格居中、右下角紧凑翻页控件；
## 旧的分组容器只作为按钮的数据来源保留在场景里，不再参与显示。
func _准备命令卡() -> void:
	_命令模型 = Control.new()
	_命令模型.name = "命令模型"
	_命令模型.visible = false
	_命令模型.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_hud.add_child(_命令模型)
	var 内容 = _hud.get_node("CommandPanel/Margin/Scroll/Content") as VBoxContainer
	var 信息区 = VBoxContainer.new()
	信息区.name = "信息区"
	信息区.add_theme_constant_override("separation", 2)
	内容.add_child(信息区)
	内容.move_child(信息区, 0)
	for 名称 in ["ProductionTitle", "ProductionCurrentRow", "ProductionQueueRow", "ResearchProgressRow"]:
		var 节点 = 内容.get_node_or_null(NodePath(名称))
		if 节点 != null:
			节点.reparent(信息区)
	命令网格 = GridContainer.new()
	命令网格.name = "命令网格"
	命令网格.columns = _辅助.命令网格列数
	var 行数: int = _辅助.命令页每页 / _辅助.命令网格列数
	命令网格.custom_minimum_size = Vector2(0.0, _辅助.命令按钮最小尺寸.y * 行数 + 6.0 * (行数 - 1))
	命令网格.add_theme_constant_override("h_separation", 6)
	命令网格.add_theme_constant_override("v_separation", 6)
	命令网格.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	内容.add_child(命令网格)
	_页码栏 = HBoxContainer.new()
	_页码栏.name = "页码栏"
	_页码栏.alignment = BoxContainer.ALIGNMENT_END
	_页码栏.add_theme_constant_override("separation", 6)
	_页码栏.visible = false
	_上一页按钮 = Button.new()
	_上一页按钮.name = "上一页"
	_上一页按钮.text = "◀"
	_上一页按钮.custom_minimum_size = Vector2(28.0, 24.0)
	_上一页按钮.pressed.connect(翻到上一页)
	_页码标签 = Label.new()
	_页码标签.name = "页码"
	_页码标签.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_页码标签.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	_页码标签.custom_minimum_size = Vector2(64.0, 0.0)
	_下一页按钮 = Button.new()
	_下一页按钮.name = "下一页"
	_下一页按钮.text = "▶"
	_下一页按钮.custom_minimum_size = Vector2(28.0, 24.0)
	_下一页按钮.pressed.connect(翻到下一页)
	_页码栏.add_child(_上一页按钮)
	_页码栏.add_child(_页码标签)
	_页码栏.add_child(_下一页按钮)
	内容.add_child(_页码栏)


## 旧分组容器只保留数据，不允许它们自己重新显示；实显由网格统一接管。
func _隐藏模型命令区() -> void:
	for 节点 in [_hud.get_node("%BuildTitle"), _hud.get_node("%BuildGrid"), _hud.get_node("%FormationRow"), _hud.get_node("%TrainTitle"), _hud.get_node("%TrainRow"),
			_hud.get_node("%TechTitle"), _hud.get_node("%TechRow"), _hud.get_node("%AgeRow"), _hud.get_node("%ActionRow"), _hud.get_node("%UtilityTitle"), _hud.get_node("%UtilityRow")]:
		if 节点 is CanvasItem:
			节点.visible = false


## 每帧末尾重算页集合：只保留存在可见按钮的页，上下文切换时自动回到第一页。
## 生成页集合后先比对本帧签名，页名、页码与槽位按钮序列都不变时直接返回，
## 不触碰网格，避免每 tick 反复 reparent 与新建占位控件。
func 更新命令页() -> void:
	if 命令网格 == null:
		return
	var 页面 = 命令页提供者.call()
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
	_页码标签.text = tr("%s（%d/%d）") % [tr(当前页名称), 序号 + 1, _可见命令页.size()]
	_上一页按钮.disabled = _可见命令页.size() <= 1
	_下一页按钮.disabled = _可见命令页.size() <= 1


## 签名同时覆盖页名、页码与每个槽位的实际内容：可见按钮用实例 id，占位槽记 0，
## 因此切页、上下文变化、按钮显隐变化都会改变签名触发重建。
func _命令页签名值(页: Dictionary, 序号: int) -> String:
	var 槽位标识 = PackedStringArray()
	var 按钮列表: Array = 页["按钮"]
	for 槽位 in _辅助.命令页每页:
		var 标识 = "0"
		if 槽位 < 按钮列表.size():
			var 按钮 = 按钮列表[槽位]
			if 按钮 is Button and is_instance_valid(按钮) and 按钮.visible:
				标识 = str(按钮.get_instance_id())
		槽位标识.append(标识)
	return "%s#%d/%d#%s" % [当前页名称, 序号, _可见命令页.size(), ",".join(槽位标识)]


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


## 清空后按列优先顺序重排 15 个槽位：同一列的按钮自上而下占满 5 行，
## 与 GridContainer 按行填充的顺序相反，这里显式换算每个格位对应的命令槽。
func _刷新命令网格(页: Dictionary) -> void:
	_清空命令网格()
	var 按钮列表: Array = 页["按钮"]
	for 位置 in _辅助.命令页每页:
		var 槽位 = _列优先槽位(位置)
		if 槽位 < 按钮列表.size():
			var 按钮: Button = 按钮列表[槽位]
			if is_instance_valid(按钮) and 按钮.visible:
				按钮.reparent(命令网格)
				continue
		var 占位 = Control.new()
		占位.custom_minimum_size = _辅助.命令按钮最小尺寸
		占位.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		占位.mouse_filter = Control.MOUSE_FILTER_IGNORE
		命令网格.add_child(占位)


## GridContainer 按行优先放置子节点；把行优先位置换算成列优先的命令槽下标。
func _列优先槽位(位置: int) -> int:
	var 行数: int = _辅助.命令页每页 / _辅助.命令网格列数
	return (位置 % _辅助.命令网格列数) * 行数 + 位置 / _辅助.命令网格列数


func _清空命令网格() -> void:
	for 子节点 in 命令网格.get_children():
		if 子节点 is Button:
			子节点.reparent(_命令模型)
		else:
			命令网格.remove_child(子节点)
			子节点.free()


## 动态重建按钮前从网格摘下：仍在网格里的先移除，再交给调用方释放。
func 解挂按钮(按钮: Button) -> void:
	if 按钮.get_parent() == 命令网格:
		命令网格.remove_child(按钮)


func 停放按钮(按钮: Button) -> void:
	_命令模型.add_child(按钮)


func 设置当前页(名称: String) -> void:
	当前页名称 = 名称
