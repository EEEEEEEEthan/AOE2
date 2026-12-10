class_name PauseMenu
extends Control

signal surrender_requested
signal return_to_menu_requested
signal restart_requested

const OPTIONS_SCENE := "res://presentation/options.tscn"
const 读取存档场景 := "res://presentation/load_game.tscn"

var _bridge = null
var _读取存档浮层: LoadGame = null


func _ready() -> void:
	hide()
	%PauseUnavailableDialog.hide()
	%SaveDialog.hide()
	%PauseSurrenderConfirm.hide()


## 由对局场景注入当前对局桥接，保存按钮据此写入完整模拟快照。
func setup(bridge) -> void:
	_bridge = bridge
	_更新对局菜单可用性()


## 联机或录像对局不允许重开或读档，避免破坏同步或回放基线：按钮置灰并给出提示。
func _更新对局菜单可用性() -> void:
	var 不可用: bool = _bridge == null or _bridge.IsRemote or _bridge.IsReplay
	var 重开按钮 := %RestartButton as Button
	重开按钮.disabled = 不可用
	重开按钮.tooltip_text = tr("当前对局不支持重新开始") if 不可用 else ""
	var 读档按钮 := %读取存档按钮 as Button
	读档按钮.disabled = 不可用
	读档按钮.tooltip_text = tr("联机或录像对局不支持读取存档") if 不可用 else ""


func _unhandled_input(event: InputEvent) -> void:
	if not get_tree().paused or not visible:
		return
	if %PauseSurrenderConfirm.visible:
		return
	if not event is InputEventKey:
		return
	var key_event := event as InputEventKey
	if not key_event.pressed or key_event.echo or key_event.keycode != KEY_ESCAPE:
		return
	get_viewport().set_input_as_handled()
	if _读取存档浮层 != null:
		_关闭读取存档()
	else:
		close()


func open() -> void:
	show()
	get_tree().paused = true


func close() -> void:
	_关闭读取存档()
	hide()
	get_tree().paused = false


func _on_resume_pressed() -> void:
	close()


func _on_options_pressed() -> void:
	var options: Node = load(OPTIONS_SCENE).instantiate()
	add_child(options)


func _on_save_pressed() -> void:
	if _bridge == null:
		_show_unavailable(tr("当前对局无法保存。"))
		return
	%SaveNameEdit.text = str(_bridge.SuggestedSaveName())
	%SaveDialog.popup_centered()
	%SaveNameEdit.grab_focus()


func _on_save_confirmed() -> void:
	if _bridge == null:
		return
	var path: String = str(_bridge.SaveMatch(%SaveNameEdit.text))
	if path.is_empty():
		_show_unavailable(tr("保存失败：%s") % str(_bridge.LastMatchError))
		return
	%PauseUnavailableDialog.title = tr("保存成功")
	%PauseUnavailableDialog.dialog_text = tr("对局已保存，可在主菜单「读取存档」中继续。")
	%PauseUnavailableDialog.popup_centered()


## 对局内直接读档：把现有读档界面作为浮层挂到暂停菜单，选档后走原 main 场景载入流程。
func _打开读取存档() -> void:
	if _bridge == null or _bridge.IsRemote or _bridge.IsReplay:
		_show_unavailable(tr("联机或录像对局不支持读取存档。"))
		return
	if _读取存档浮层 != null:
		return
	var 浮层: LoadGame = load(读取存档场景).instantiate() as LoadGame
	浮层.configure_embedded()
	浮层.close_requested.connect(_关闭读取存档)
	_读取存档浮层 = 浮层
	add_child(浮层)


func _关闭读取存档() -> void:
	if _读取存档浮层 == null:
		return
	_读取存档浮层.queue_free()
	_读取存档浮层 = null


func _on_restart_pressed() -> void:
	if _bridge == null or _bridge.IsRemote or _bridge.IsReplay:
		_show_unavailable(tr("当前对局不支持重新开始。"))
		return
	close()
	restart_requested.emit()


func _on_surrender_pressed() -> void:
	%PauseSurrenderConfirm.popup_centered()


func _on_surrender_confirmed() -> void:
	close()
	surrender_requested.emit()


func _on_exit_pressed() -> void:
	close()
	return_to_menu_requested.emit()


func _show_unavailable(message: String) -> void:
	%PauseUnavailableDialog.dialog_text = message
	%PauseUnavailableDialog.popup_centered()
