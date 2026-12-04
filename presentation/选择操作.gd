class_name 选择操作
extends RefCounted

## 选择职责：点选、框选、Shift/Ctrl 增删选、双击同类全选与编队调取。
## 只维护与选择手势相关的瞬时状态，选择集本身由 SelectionModel 持有。

var 控制器
var _dragging := false
var _drag_origin := Vector2.ZERO
var _last_click_id := -1
var _last_click_msec := 0
var _group_last_press: Dictionary = {}


func 初始化(控制节点) -> void:
	控制器 = 控制节点


func 正在拖动() -> bool:
	return _dragging


func 处理鼠标移动(event: InputEventMouseMotion) -> void:
	if not _dragging:
		return
	var rect := _drag_rect(event.position)
	if rect.size.length() >= 控制器.DRAG_THRESHOLD:
		控制器.hud.set_selection_box(rect)


func 处理左键按下(位置: Vector2) -> void:
	_dragging = true
	_drag_origin = 位置


func 处理左键松开(位置: Vector2, shift: bool, ctrl: bool) -> void:
	_dragging = false
	控制器.hud.hide_selection_box()
	var rect := _drag_rect(位置)
	if rect.size.length() < 控制器.DRAG_THRESHOLD:
		_click_select(位置, shift, ctrl)
	else:
		_box_select(rect, shift, ctrl)


## 数字键：Ctrl+数字设置编队，单独数字调取编队（双击镜头跳转）。
func 处理数字键(number: int, ctrl: bool) -> void:
	if ctrl:
		控制器.selection.assign_group(number, 控制器.selection.ids)
		控制器.hud.set_notice("编队 %d 已设置（%d 个单位）" % [number, 控制器.selection.ids.size()])
	else:
		_recall_group(number)


func _recall_group(number: int) -> void:
	var group = 控制器.selection.group_ids(number)
	if group.is_empty():
		return
	控制器.selection.set_ids(group)
	控制器.world_view.set_selection(控制器.selection.ids)
	控制器._push_hud()
	var now := Time.get_ticks_msec()
	var center = 控制器._selection_center()
	if int(_group_last_press.get(number, 0)) + 控制器.DOUBLE_CLICK_MS > now:
		控制器._jump_to(Vector2(center.x, center.y))
	_group_last_press[number] = now


func _drag_rect(end_position: Vector2) -> Rect2:
	return Rect2(_drag_origin, end_position - _drag_origin).abs()


func _click_select(position: Vector2, shift: bool, ctrl: bool) -> void:
	var 修饰 = 控制器.修饰_剔除 if ctrl else (控制器.修饰_追加 if shift else 控制器.修饰_无)
	# 敌方/中立实体也允许进入「只读」选择集；框选与双击同类仍只对本方生效。
	var hit = 控制器.光标.拾取(position, false)
	if hit.is_empty() or not 控制器.光标.可选中(hit):
		if 修饰 != 控制器.修饰_无:
			return
		控制器.selection.clear()
		控制器.world_view.set_selection(控制器.selection.ids)
		控制器._push_hud()
		return
	var id: int = hit["id"]
	var now := Time.get_ticks_msec()
	# 双击同类只在本方实体间生效，避免双击敌方时错选我方同类型单位。
	var 双击: bool = int(hit["team"]) == 控制器._my_team and id == _last_click_id \
			and now - _last_click_msec <= 控制器.DOUBLE_CLICK_MS
	_last_click_id = id
	_last_click_msec = now
	if 双击 and 修饰 == 控制器.修饰_追加:
		_select_same_type(hit, true)
	elif 双击 and 修饰 == 控制器.修饰_无:
		_select_same_type(hit, false)
	else:
		控制器.selection.set_ids(战斗判定.点击后选择(控制器.selection.ids, id, 修饰))
	控制器.world_view.set_selection(控制器.selection.ids)
	控制器._push_hud()


func _box_select(rect: Rect2, shift: bool, ctrl: bool) -> void:
	var ids: Array = []
	for 下标 in 控制器._实体.数量():
		if not (控制器._实体.类别(下标) in 控制器._selectable_kinds) or 控制器._实体.阵营(下标) != 控制器._my_team:
			continue
		if rect.has_point(控制器.光标.实体屏幕位置(下标)):
			ids.append(控制器._实体.编号(下标))
	var 修饰 = 控制器.修饰_剔除 if ctrl else (控制器.修饰_追加 if shift else 控制器.修饰_无)
	控制器.selection.set_ids(战斗判定.框选后选择(控制器.selection.ids, ids, 修饰))
	控制器.world_view.set_selection(控制器.selection.ids)
	控制器._push_hud()


func _select_same_type(entry: Dictionary, 追加: bool) -> void:
	var ids: Array = []
	var viewport_rect = 控制器.get_viewport().get_visible_rect()
	var 点击类别 := int(entry["kind"])
	for 下标 in 控制器._实体.数量():
		if not (控制器._实体.类别(下标) in 控制器._selectable_kinds) or 控制器._实体.阵营(下标) != 控制器._my_team:
			continue
		if 控制器._实体.类别(下标) != 点击类别:
			continue
		if 点击类别 != 控制器._kind_building and 控制器._实体.兵种(下标) != int(entry["unit_type"]):
			continue
		if 点击类别 == 控制器._kind_building and 控制器._实体.建筑类型(下标) != int(entry["building_type"]):
			continue
		if viewport_rect.has_point(控制器.光标.实体屏幕位置(下标)):
			ids.append(控制器._实体.编号(下标))
	if 追加:
		控制器.selection.set_ids(战斗判定.框选后选择(控制器.selection.ids, ids, 控制器.修饰_追加))
	else:
		控制器.selection.set_ids(ids)
	控制器.world_view.set_selection(控制器.selection.ids)
	控制器._push_hud()
