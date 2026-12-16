extends RefCounted
## 市场与外交面板：市场买卖、外交关系表与进贡入口。
## 面板只在打开或选中市场时工作，数据全部由 GameBridge 提供。

const 木材资源 := 0
const 食物资源 := 1
const 金币资源 := 2
const 石料资源 := 3
const 资源名称 := {0: "木材", 1: "食物", 2: "金币", 3: "石料"}
const 进贡资源列表 := [木材资源, 食物资源, 金币资源, 石料资源]
const 最大交易数量 := 10000
const 批量倍数 := 100
const 外交结盟 := 0
const 外交中立 := 1
const 外交敌对 := 2
const 外交关系取值列表 := [外交结盟, 外交中立, 外交敌对]
const 外交关系名称 := {0: "结盟", 1: "中立", 2: "敌对"}

var _界面
var _外交面板已打开 = false
var _外交关系签名 = ""
var _外交目标签名 = ""


func _init(界面) -> void:
	_界面 = 界面


func 初始化() -> void:
	for 资源: int in 进贡资源列表:
		(_界面.get_node("%DiplomacyResourceOption") as OptionButton).add_item(资源名称[资源], 资源)
	(_界面.get_node("%DiplomacyTributeButton") as Button).pressed.connect(_外交进贡按下)
	(_界面.get_node("%DiplomacyTargetOption") as OptionButton).item_selected.connect(
		func(_索引: int) -> void: _刷新外交进贡按钮())
	(_界面.get_node("%DiplomacyResourceOption") as OptionButton).item_selected.connect(
		func(_索引: int) -> void: _刷新外交进贡按钮())
	(_界面.get_node("%DiplomacyTributeAmount") as SpinBox).value_changed.connect(
		func(_数值: float) -> void: _刷新外交进贡按钮())
	for 行 in (_界面.get_node("%TradeRows") as Control).get_children():
		var 资源 = int(行.get_meta("market_resource", -1))
		行.get_child(3).pressed.connect(_市场买入按下.bind(资源))
		行.get_child(5).pressed.connect(_市场卖出按下.bind(资源))


func 更新市场(玩家: Dictionary, 选择: Array, 己方队伍: int) -> void:
	var 市场 = _选中的市场(选择, 己方队伍)
	(_界面.get_node("%MarketPanel") as Control).visible = not _外交面板已打开 and not 市场.is_empty()
	if _外交面板已打开 or 市场.is_empty() or _界面._bridge == null:
		return
	for 行 in (_界面.get_node("%TradeRows") as Control).get_children():
		var 资源 = int(行.get_meta("market_resource", -1))
		var 数量 = int(行.get_child(2).value)
		行.get_child(1).text = tr("买价 %d 金/100") % _界面._bridge.MarketBuyRate(资源)
		行.get_child(4).text = tr("卖价 %d 金/100") % _界面._bridge.MarketSellRate(资源)
		var 买入按钮: Button = 行.get_child(3)
		var 卖出按钮: Button = 行.get_child(5)
		买入按钮.disabled = not _界面._bridge.CanMarketBuy(资源, 数量)
		卖出按钮.disabled = not _界面._bridge.CanMarketSell(资源, 数量)
		买入按钮.tooltip_text = _市场交易提示(资源, 数量, true)
		卖出按钮.tooltip_text = _市场交易提示(资源, 数量, false)


func _选中的市场(选择: Array, 己方队伍: int) -> Dictionary:
	if 选择.size() != 1:
		return {}
	var 条目: Dictionary = 选择[0]
	if int(条目["kind"]) != _界面._kind_building or int(条目["team"]) != 己方队伍:
		return {}
	if int(条目.get("building_type", -1)) != _界面._building_market:
		return {}
	if int(条目.get("building_state", -1)) != _界面._state_complete:
		return {}
	return 条目


## 外交面板每帧仅在打开时刷新；关系行按签名变化重建，避免逐 tick 重排节点。
func 更新外交(_己方队伍: int) -> void:
	if not _外交面板已打开 or _界面._bridge == null:
		return
	_刷新外交()


func 切换外交() -> void:
	_外交面板已打开 = not _外交面板已打开
	(_界面.get_node("%DiplomacyPanel") as Control).visible = _外交面板已打开
	if _外交面板已打开:
		(_界面.get_node("%MarketPanel") as Control).hide()
		_外交关系签名 = ""
		_刷新外交()


func _刷新外交() -> void:
	if _界面._bridge == null:
		return
	var 己方队伍 = int(_界面._bridge.MyTeam)
	var 玩家列表: Array = _界面._bridge.PlayerStates()
	var 玩家队伍表: Array = _界面._bridge.PlayerTeams()
	var 玩家关系表: Array = _界面._bridge.PlayerRelations()
	var 签名 = _外交关系签名值(玩家列表, 玩家队伍表, 玩家关系表)
	if 签名 != _外交关系签名:
		_外交关系签名 = 签名
		_重建外交关系(玩家列表, 玩家队伍表, 己方队伍)
	_同步外交目标(玩家列表, 己方队伍)
	_刷新外交进贡按钮()


func _外交关系签名值(玩家列表: Array, 玩家队伍表: Array, 玩家关系表: Array) -> String:
	var 片段列表: PackedStringArray = []
	for 玩家条目: Dictionary in 玩家列表:
		片段列表.append("%d:%d:%d:%d:%s:%d" % [
			int(玩家条目.get("team", -1)),
			int(玩家条目.get("defeated", 0)),
			int(玩家条目.get("winner", 0)),
			int(玩家条目.get("age", 0)),
			str(玩家条目.get("name", "")),
			int(玩家条目.get("civ", -1)),
		])
	return "%s|%s|%s" % [str(玩家队伍表), str(玩家关系表), ",".join(片段列表)]


func _重建外交关系(玩家列表: Array, 玩家队伍表: Array, 己方队伍: int) -> void:
	var 网格: GridContainer = _界面.get_node("%DiplomacyRelations")
	for 子节点 in 网格.get_children():
		子节点.free()
	for 标题: String in ["玩家", "文明", "队伍", "关系", "状态"]:
		网格.add_child(_创建外交单元格(tr(标题), HORIZONTAL_ALIGNMENT_CENTER, Color(0.85, 0.88, 0.95)))
	for 玩家条目: Dictionary in 玩家列表:
		var 玩家编号 = int(玩家条目.get("team", -1))
		var 同盟 = _同盟编号(玩家队伍表, 玩家编号)
		var 名称 = str(玩家条目.get("name", PlayerColors.name_of(玩家编号))) + (tr("（你）") if 玩家编号 == 己方队伍 else "")
		网格.add_child(_创建外交单元格(名称, HORIZONTAL_ALIGNMENT_LEFT, PlayerColors.color_of(玩家编号)))
		网格.add_child(_创建外交单元格(tr(str(玩家条目.get("civ_name", "通用"))), HORIZONTAL_ALIGNMENT_LEFT, Color(0.8, 0.83, 0.9)))
		var 队伍文本 = tr("中立") if 同盟 < 0 else tr("队伍 %d") % (同盟 + 1)
		网格.add_child(_创建外交单元格(队伍文本, HORIZONTAL_ALIGNMENT_RIGHT, Color(0.8, 0.83, 0.9)))
		if 玩家编号 == 己方队伍:
			var 关系 = 外交关系(玩家编号, 己方队伍)
			网格.add_child(_创建外交单元格(str(关系["text"]), HORIZONTAL_ALIGNMENT_CENTER, 关系["color"]))
		else:
			网格.add_child(_创建外交关系选项(玩家编号, 己方队伍))
		网格.add_child(_创建外交单元格(_玩家状态文本(玩家条目), HORIZONTAL_ALIGNMENT_RIGHT, Color(0.8, 0.83, 0.9)))


## 每名其他玩家一行关系下拉；改动即下发锁步指令，收到新快照后由签名变化重建。
func _创建外交关系选项(玩家编号: int, 己方队伍: int) -> OptionButton:
	var 下拉框 := OptionButton.new()
	下拉框.custom_minimum_size = Vector2(96, 0)
	下拉框.set_meta("player_id", 玩家编号)
	for 取值: int in 外交关系取值列表:
		下拉框.add_item(tr(外交关系名称[取值]), 取值)
	var 当前关系 := int(_界面._bridge.PlayerRelation(己方队伍, 玩家编号))
	for 索引 in 下拉框.item_count:
		if int(下拉框.get_item_id(索引)) == 当前关系:
			下拉框.select(索引)
			break
	下拉框.item_selected.connect(_外交关系已选择.bind(玩家编号, 下拉框))
	return 下拉框


func _外交关系已选择(索引: int, 玩家编号: int, 下拉框: OptionButton) -> void:
	_界面.diplomacy_relation_requested.emit(玩家编号, int(下拉框.get_item_id(索引)))


func _创建外交单元格(文本: String, 对齐: int, 颜色: Color) -> Label:
	var 单元格 = Label.new()
	单元格.text = 文本
	单元格.horizontal_alignment = 对齐
	单元格.custom_minimum_size = Vector2(0, 24)
	单元格.add_theme_color_override("font_color", 颜色)
	return 单元格


func _同盟编号(玩家队伍表: Array, 玩家编号: int) -> int:
	if 玩家编号 < 0 or 玩家编号 >= 玩家队伍表.size():
		return -1
	return int(玩家队伍表[玩家编号])


## 己方固定展示；其余玩家按模拟层下发的真实外交关系取值着色。
func 外交关系(玩家编号: int, 己方队伍: int) -> Dictionary:
	if 玩家编号 == 己方队伍:
		return {"text": tr("己方"), "value": -1, "color": Color(0.35, 0.86, 0.42)}
	var 关系值 := int(_界面._bridge.PlayerRelation(己方队伍, 玩家编号))
	match 关系值:
		外交结盟:
			return {"text": tr("盟友"), "value": 关系值, "color": Color(0.35, 0.72, 0.92)}
		外交中立:
			return {"text": tr("中立"), "value": 关系值, "color": Color(0.86, 0.8, 0.45)}
		外交敌对:
			return {"text": tr("敌人"), "value": 关系值, "color": Color(0.93, 0.32, 0.26)}
	return {"text": tr("未知"), "value": 关系值, "color": Color(0.8, 0.83, 0.9)}


func _同步外交目标(玩家列表: Array, 己方队伍: int) -> void:
	var 队伍列表: Array = []
	var 名称表: Dictionary = {}
	for 玩家条目: Dictionary in 玩家列表:
		var 队伍 = int(玩家条目["team"])
		if 队伍 != 己方队伍:
			队伍列表.append(队伍)
			名称表[队伍] = str(玩家条目.get("name", PlayerColors.name_of(队伍)))
	var 签名 = str(队伍列表)
	if 签名 == _外交目标签名:
		return
	_外交目标签名 = 签名
	var 目标下拉框 = _界面.get_node("%DiplomacyTargetOption") as OptionButton
	目标下拉框.clear()
	for 队伍: int in 队伍列表:
		目标下拉框.add_item(str(名称表.get(队伍, PlayerColors.name_of(队伍))), 队伍)
	if 目标下拉框.item_count > 0:
		目标下拉框.select(0)


func _刷新外交进贡按钮() -> void:
	var 按钮: Button = _界面.get_node("%DiplomacyTributeButton")
	var 提示: Label = _界面.get_node("%DiplomacyTributeHint")
	var 目标下拉框 = _界面.get_node("%DiplomacyTargetOption") as OptionButton
	if _界面._bridge == null or 目标下拉框.item_count == 0:
		按钮.disabled = true
		按钮.tooltip_text = tr("没有可进贡的玩家")
		提示.text = ""
		return
	var 目标索引: int = 目标下拉框.selected
	if 目标索引 < 0:
		按钮.disabled = true
		按钮.tooltip_text = tr("请选择进贡目标")
		提示.text = ""
		return
	var 目标 = int(目标下拉框.get_item_id(目标索引))
	var 资源下拉框 = _界面.get_node("%DiplomacyResourceOption") as OptionButton
	var 资源索引: int = 资源下拉框.selected
	var 资源 = int(资源下拉框.get_item_id(资源索引))
	var 数量 = _交易数量(_界面.get_node("%DiplomacyTributeAmount"))
	var 手续费 = int(_界面._bridge.TributeFeePercent())
	var 实收 = 数量 * (100 - 手续费) / 100
	var 目标名称: String = 目标下拉框.get_item_text(目标索引)
	提示.text = tr("%s：手续费 %d%%，实收 %d") % [tr(资源名称[资源]), 手续费, 实收]
	按钮.disabled = not _界面._bridge.CanTribute(目标, 资源, 数量)
	按钮.tooltip_text = tr("资源不足或目标无效") if 按钮.disabled \
		else tr("向 %s 进贡 %d %s（手续费 %d%%，实收 %d）") % [
			目标名称, 数量, tr(资源名称[资源]), 手续费, 实收,
		]


func _外交进贡按下() -> void:
	var 目标下拉框 = _界面.get_node("%DiplomacyTargetOption") as OptionButton
	var 资源下拉框 = _界面.get_node("%DiplomacyResourceOption") as OptionButton
	var 目标索引: int = 目标下拉框.selected
	var 资源索引: int = 资源下拉框.selected
	if 目标索引 < 0 or 资源索引 < 0:
		return
	_界面.tribute_requested.emit(
		int(目标下拉框.get_item_id(目标索引)),
		int(资源下拉框.get_item_id(资源索引)),
		_交易数量(_界面.get_node("%DiplomacyTributeAmount")))


func _市场交易提示(资源: int, 数量: int, 是否买入: bool) -> String:
	var 名称: String = tr(资源名称[资源])
	if not _界面._bridge.HasCompletedMarket:
		return tr("需要已完工市场")
	if 是否买入:
		if not _界面._bridge.CanMarketBuy(资源, 数量):
			return tr("金币不足")
		return tr("花费 %d 金买入 %d %s") % [
			_界面._bridge.MarketBuyRate(资源) * 数量 / 100, 数量, 名称,
		]
	if not _界面._bridge.CanMarketSell(资源, 数量):
		return tr("%s不足") % 名称
	return tr("卖出 %d %s 获得 %d 金") % [数量, 名称, _界面._bridge.MarketSellRate(资源) * 数量 / 100]


func _交易数量(输入框: SpinBox) -> int:
	var 数量 = int(输入框.value)
	if Input.is_key_pressed(KEY_SHIFT):
		数量 = mini(数量 * 批量倍数, 最大交易数量)
	return maxi(数量, 1)


func _查找市场行(资源: int) -> Control:
	for 行 in (_界面.get_node("%TradeRows") as Control).get_children():
		if int(行.get_meta("market_resource", -1)) == 资源:
			return 行
	return null


func _市场买入按下(资源: int) -> void:
	var 行 = _查找市场行(资源)
	if 行 != null:
		_界面.market_buy_requested.emit(资源, _交易数量(行.get_child(2)))


func _市场卖出按下(资源: int) -> void:
	var 行 = _查找市场行(资源)
	if 行 != null:
		_界面.market_sell_requested.emit(资源, _交易数量(行.get_child(2)))


func _玩家状态文本(玩家: Dictionary) -> String:
	if int(玩家.get("winner", 0)) != 0:
		return tr("获胜")
	if int(玩家.get("defeated", 0)) != 0:
		return tr("已淘汰")
	return tr("存活")
