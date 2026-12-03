class_name 科技树
extends CanvasLayer

signal closed

const 缩放步长 := 0.1
const 最小缩放 := 0.5
const 最大缩放 := 1.8
const 默认卡片场景: PackedScene = preload("res://presentation/科技卡.tscn")

@export var 卡片场景: PackedScene

var _桥接: GameBridge
var _文明 := 0
var _缩放 := 1.0


func _ready() -> void:
	hide()


func open(bridge: GameBridge) -> void:
	_桥接 = bridge
	_填充文明()
	_重建()
	show()


func _填充文明() -> void:
	%CivSelect.clear()
	for 文明 in range(_桥接.CivilizationCount):
		%CivSelect.add_item(_桥接.CivilizationName(文明), 文明)
	if %CivSelect.item_count > 0:
		%CivSelect.select(0)
		_文明 = %CivSelect.get_item_id(0)


func _on_civ_selected(index: int) -> void:
	_文明 = %CivSelect.get_item_id(index)
	_重建()


func _on_close_pressed() -> void:
	hide()
	closed.emit()


func _on_zoom_in_pressed() -> void:
	_缩放 = clampf(_缩放 + 缩放步长, 最小缩放, 最大缩放)
	%画布.设置缩放(_缩放)
	_更新缩放显示()


func _on_zoom_out_pressed() -> void:
	_缩放 = clampf(_缩放 - 缩放步长, 最小缩放, 最大缩放)
	%画布.设置缩放(_缩放)
	_更新缩放显示()


func _on_zoom_reset_pressed() -> void:
	_缩放 = 1.0
	%画布.设置缩放(_缩放)
	_更新缩放显示()


func _更新缩放显示() -> void:
	%缩放值.text = "%d%%" % roundi(_缩放 * 100.0)


func _重建() -> void:
	if _桥接 == null:
		return
	%画布.构建(_桥接.TechTree(_文明), 卡片场景 if 卡片场景 != null else 默认卡片场景)
	%画布.设置缩放(_缩放)
	_更新缩放显示()
	%滚动.scroll_vertical = 0
	%滚动.scroll_horizontal = 0
