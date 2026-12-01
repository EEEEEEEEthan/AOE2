class_name PauseMenu
extends Control

signal surrender_requested
signal return_to_menu_requested
signal restart_requested

const OPTIONS_SCENE := "res://presentation/options.tscn"

var _bridge = null


func _ready() -> void:
	hide()
	%PauseUnavailableDialog.hide()
	%SaveDialog.hide()
	%PauseSurrenderConfirm.hide()


## 由对局场景注入当前对局桥接，保存按钮据此写入完整模拟快照。
func setup(bridge) -> void:
	_bridge = bridge
	_update_restart_available()


## 联机或录像对局不允许重开，避免破坏同步或回放基线：按钮置灰并给出提示。
func _update_restart_available() -> void:
	var button := %RestartButton as Button
	if _bridge == null or _bridge.IsRemote or _bridge.IsReplay:
		button.disabled = true
		button.tooltip_text = tr("当前对局不支持重新开始")
	else:
		button.disabled = false
		button.tooltip_text = ""


func _unhandled_input(event: InputEvent) -> void:
	if not get_tree().paused or not visible:
		return
	if %PauseSurrenderConfirm.visible:
		return
	if not event is InputEventKey:
		return
	var key_event := event as InputEventKey
	if key_event.pressed and not key_event.echo and key_event.keycode == KEY_ESCAPE:
		get_viewport().set_input_as_handled()
		close()


func open() -> void:
	show()
	get_tree().paused = true


func close() -> void:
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
