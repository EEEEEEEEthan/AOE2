extends RefCounted
## 主界面常驻胜利进度面板：奇观/圣物守住倒计时与分数胜利剩余时间。
## 数据统一取自 GameBridge.MatchRules() 与 GameBridge.PlayerStates()，本地、联机与回放共用。
## 仅在存在进行中的条目且对局未结束时可见，条件中断或对局结束立即隐藏。

const 面板宽度 := 360.0
const 每次刷新秒数换算 := 30
const 奇观规则位 := 4
const 圣物规则位 := 8
const 分数规则位 := 16

var _面板: PanelContainer
var _列表: VBoxContainer
var _行缓存: Array = []
var _当前签名 := ""


func _init(宿主: Node, 顶部偏移: float = 140.0) -> void:
	_面板 = PanelContainer.new()
	_面板.name = "胜利进度面板"
	_面板.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_面板.anchor_left = 0.5
	_面板.anchor_right = 0.5
	_面板.anchor_top = 0.0
	_面板.anchor_bottom = 0.0
	_面板.offset_left = -面板宽度 * 0.5
	_面板.offset_right = 面板宽度 * 0.5
	_面板.offset_top = 顶部偏移
	_面板.offset_bottom = 顶部偏移
	_面板.grow_horizontal = Control.GROW_DIRECTION_BOTH
	_面板.grow_vertical = Control.GROW_DIRECTION_END
	_面板.visible = false
	var 外边距 := MarginContainer.new()
	外边距.add_theme_constant_override("margin_left", 10)
	外边距.add_theme_constant_override("margin_top", 6)
	外边距.add_theme_constant_override("margin_right", 10)
	外边距.add_theme_constant_override("margin_bottom", 6)
	外边距.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_面板.add_child(外边距)
	_列表 = VBoxContainer.new()
	_列表.add_theme_constant_override("separation", 4)
	_列表.mouse_filter = Control.MOUSE_FILTER_IGNORE
	外边距.add_child(_列表)
	宿主.add_child(_面板)


## 面板节点，供自测与预览工具检查可见性与内容。
func 面板节点() -> PanelContainer:
	return _面板


func 可见() -> bool:
	return _面板.visible


## 每 tick 刷新：收集进行中的奇观/圣物守住条目与分数胜利剩余时间，无条目时整体隐藏。
func 更新(桥接: Variant) -> void:
	var 条目 := _收集条目(桥接)
	var 签名 := _条目签名(条目)
	if 签名 != _当前签名:
		_当前签名 = 签名
		_重建行(条目)
	for 索引 in 条目.size():
		_更新行(_行缓存[索引], 条目[索引])
	_面板.visible = not 条目.is_empty()


func _收集条目(桥接: Variant) -> Array:
	var 条目: Array = []
	if 桥接 == null:
		return 条目
	if bool(桥接.HasTutorial) or bool(桥接.MatchEnded()):
		return 条目
	var 规则: Dictionary = 桥接.MatchRules()
	var 玩家列表: Array = 桥接.PlayerStates()
	if 规则.is_empty() or 玩家列表.is_empty():
		return 条目
	if int(规则.get("winner_team", -1)) >= 0:
		return 条目
	var 掩码 := int(规则.get("rule_mask", 0))
	if (掩码 & 奇观规则位) != 0:
		_追加守住条目(条目, 玩家列表, tr("奇观"), int(规则.get("wonder_hold_ticks", 0)), "wonder_hold", "奇观")
	if (掩码 & 圣物规则位) != 0:
		_追加守住条目(条目, 玩家列表, tr("圣物"), int(规则.get("relic_hold_ticks", 0)), "relic_hold", "圣物")
	var tick := int(规则.get("tick", 0))
	if (掩码 & 分数规则位) != 0:
		var 时限 := int(规则.get("score_tick_limit", 0))
		var 剩余: int = max(时限 - tick, 0)
		var 进度: float = 0.0
		if 时限 > 0:
			进度 = clampf(100.0 * float(tick) / float(时限), 0.0, 100.0)
		条目.append({
			"键": "分数",
			"文本": "[b][color=#%s]%s[/color][/b]　%s" % [
				Color("f2c14e").to_html(false), tr("分数"),
				tr("剩余 %s（总时长 %s）") % [_格式化时间(剩余), _格式化时间(时限)],
			],
			"进度": 进度,
			"颜色": Color("f2c14e"),
		})
	return 条目


func _追加守住条目(条目: Array, 玩家列表: Array, 标题: String, 阈值: int, 字段键: String, 键前缀: String) -> void:
	for 玩家: Dictionary in 玩家列表:
		var 守住 := int(玩家.get(字段键, 0))
		if 守住 <= 0:
			continue
		var 队伍 := int(玩家.get("team", 0))
		var 颜色 := PlayerColors.color_of(队伍)
		var 阈值基准: int = max(阈值, 1)
		var 精确百分比 := clampf(100.0 * float(守住) / float(阈值基准), 0.0, 100.0)
		var 百分比 := int(精确百分比)
		var 剩余: int = max(阈值 - 守住, 0)
		var 队名: String = PlayerColors.name_of(队伍)
		var 队伍标签 := "[color=#%s][b]%s[/b][/color]" % [颜色.to_html(false), 队名]
		条目.append({
			"键": "%s|%d" % [键前缀, 队伍],
			"文本": "[b]%s[/b]　%s\n%s" % [
				标题,
				tr("%s：已坚持 %s（%d%%）") % [队伍标签, _格式化时间(守住), 百分比],
				tr("剩余 %s（总时长 %s）") % [_格式化时间(剩余), _格式化时间(阈值)],
			],
			"进度": 精确百分比,
			"颜色": 颜色,
		})


func _条目签名(条目: Array) -> String:
	var 键列表: Array = []
	for 条目项: Dictionary in 条目:
		键列表.append(str(条目项["键"]))
	return "|".join(键列表)


func _重建行(条目: Array) -> void:
	for 行 in _行缓存:
		行["节点"].free()
	_行缓存.clear()
	for 条目项: Dictionary in 条目:
		var 行节点 := VBoxContainer.new()
		行节点.add_theme_constant_override("separation", 2)
		行节点.mouse_filter = Control.MOUSE_FILTER_IGNORE
		var 文本 := RichTextLabel.new()
		文本.bbcode_enabled = true
		文本.fit_content = true
		文本.scroll_active = false
		文本.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		文本.custom_minimum_size = Vector2(面板宽度 - 20.0, 0)
		文本.mouse_filter = Control.MOUSE_FILTER_IGNORE
		行节点.add_child(文本)
		var 进度条 := ProgressBar.new()
		进度条.min_value = 0.0
		进度条.max_value = 100.0
		进度条.step = 0.001
		进度条.show_percentage = false
		进度条.custom_minimum_size = Vector2(0, 8)
		进度条.mouse_filter = Control.MOUSE_FILTER_IGNORE
		var 填充样式 := StyleBoxFlat.new()
		填充样式.bg_color = 条目项["颜色"]
		进度条.add_theme_stylebox_override("fill", 填充样式)
		行节点.add_child(进度条)
		_列表.add_child(行节点)
		_行缓存.append({"节点": 行节点, "文本": 文本, "进度条": 进度条})


func _更新行(行: Dictionary, 条目项: Dictionary) -> void:
	(行["文本"] as RichTextLabel).text = str(条目项["文本"])
	(行["进度条"] as ProgressBar).value = float(条目项["进度"])


func _格式化时间(tick: int) -> String:
	var seconds := int(tick / 每次刷新秒数换算)
	return "%d:%02d" % [seconds / 60, seconds % 60]
