extends Node3D

const MENU_SCENE := "res://presentation/main_menu.tscn"

var bridge: GameBridge
var _view: WorldView
var _replays: Array = []
var _last_tick := -1
var _suppress_progress := false
var _is_playing := false


func _ready() -> void:
	bridge = GameBridge.new()
	add_child(bridge)
	_localize_static_ui()
	%PlayButton.pressed.connect(_on_play_pressed)
	%RefreshButton.pressed.connect(_refresh_list)
	%DeleteButton.pressed.connect(_on_delete_pressed)
	%BackButton.pressed.connect(_on_back_pressed)
	%ItemList.item_selected.connect(_on_item_selected)
	%Progress.drag_started.connect(_on_progress_drag_started)
	%Progress.drag_ended.connect(_on_progress_drag_ended)
	%SpeedOption.item_selected.connect(_on_speed_selected)
	%观察玩家下拉.item_selected.connect(_当选择观察玩家)
	%显示迷雾开关.toggled.connect(_当切换迷雾)
	_refresh_list()


## 把场景里的静态文案绑定到翻译键，便于切换语言后统一刷新。
func _localize_static_ui() -> void:
	var settings = get_node_or_null("/root/Settings")
	if settings == null:
		return
	var bindings := {
		"Hud/ListPanel/Margin/Content/Title": "录像列表",
		"Hud/ListPanel/Margin/Content/Buttons/RefreshButton": "刷新",
		"Hud/ListPanel/Margin/Content/Buttons/DeleteButton": "删除",
		"Hud/ListPanel/Margin/Content/BackButton": "返回主菜单",
		"Hud/BottomBar/Margin/Content/Row/PlayButton": "播放",
		"Hud/BottomBar/Margin/Content/Row/SpeedLabel": "倍速",
		"Hud/BottomBar/Margin/Content/Row/观察标签": "观察",
		"Hud/BottomBar/Margin/Content/Row/显示迷雾开关": "显示战争迷雾",
	}
	for path: String in bindings:
		var control = get_node_or_null(path)
		if control != null:
			settings.bind_text(control, bindings[path])
	%ErrorDialog.title = tr("录像错误")


func _refresh_list() -> void:
	_replays = bridge.ListReplays()
	%ItemList.clear()
	for entry: Dictionary in _replays:
		if bool(entry.get("ok", false)):
			var ticks: int = int(entry.get("ticks", 0))
			%ItemList.add_item(tr("%s  ·  %s  ·  %s  ·  %s") % [
				entry.get("name", tr("录像")),
				entry.get("map", tr("未知地图")),
				entry.get("civs", tr("通用")),
				_format_time(ticks),
			])
		else:
			%ItemList.add_item(tr("%s  ·  损坏") % entry.get("name", tr("录像")))
	if _replays.is_empty():
		%StatusLabel.text = tr("暂无录像。对局结束后会自动保存到 user://replays。")
		%PlayButton.disabled = true
		%DeleteButton.disabled = true
		return
	%DeleteButton.disabled = false
	%ItemList.select(0)
	_on_item_selected(0)


func _on_item_selected(index: int) -> void:
	if index < 0 or index >= _replays.size():
		return
	var entry: Dictionary = _replays[index]
	if not bool(entry.get("ok", false)):
		_show_error(tr("录像无法读取：%s") % entry.get("error", tr("未知错误")))
		%PlayButton.disabled = true
		return
	if not bridge.StartReplay(entry["path"]):
		_show_error(tr("录像加载失败：%s") % bridge.LastReplayError)
		%PlayButton.disabled = true
		return
	_rebuild_view()
	_填充观察玩家()
	bridge.SetReplayPaused(true)
	_last_tick = -1
	_playing(false)
	%PlayButton.disabled = false
	%StatusLabel.text = tr("地图：%s　文明：%s　游戏时间：%s") % [
		entry.get("map", tr("未知")),
		entry.get("civs", tr("通用")),
		_format_time(int(entry.get("ticks", 0))),
	]
	_suppress_progress = true
	%Progress.max_value = max(1, bridge.ReplayTotalTicks)
	%Progress.value = 0
	_suppress_progress = false
	_refresh_view_and_labels()


func _rebuild_view() -> void:
	if _view != null:
		_view.queue_free()
		_view = null
	_view = WorldView.new()
	add_child(_view)
	_view.build_terrain(bridge)
	_view.refresh(bridge)
	var camera: IsoCamera = %Camera as IsoCamera
	camera.grid_width = float(bridge.GridWidth)
	camera.grid_height = float(bridge.GridHeight)
	camera.focus = Vector3(bridge.GridWidth * 0.5, 0.0, bridge.GridHeight * 0.5)
	camera.refresh_view()


## 重建观察玩家下拉：第 0 项「观战全图」对应 -1，其后为「玩家 1..N」；迷雾默认关闭。
func _填充观察玩家() -> void:
	var option := %观察玩家下拉
	option.clear()
	option.add_item(tr("观战全图"))
	for 序号 in range(int(bridge.ReplayPlayerCount)):
		option.add_item(tr("玩家 %d") % (序号 + 1))
	option.select(0)
	%显示迷雾开关.set_pressed_no_signal(false)


## 把当前「观察玩家 + 显示迷雾」应用到回放并刷新画面。
func _应用观察视角() -> void:
	var 选中: int = int(%观察玩家下拉.selected)
	bridge.SetReplayViewer(选中 - 1, %显示迷雾开关.button_pressed)
	_last_tick = -1
	if _view != null:
		_view.refresh(bridge)


func _当选择观察玩家(_index: int) -> void:
	_应用观察视角()


func _当切换迷雾(_开启: bool) -> void:
	_应用观察视角()


func _playing(value: bool) -> void:
	_is_playing = value
	bridge.SetReplayPaused(not value)
	%PlayButton.text = tr("暂停") if value else tr("播放")


func _process(delta: float) -> void:
	if bridge == null or not bridge.IsReplay:
		return
	if not bridge.ReplayFinished and _is_playing:
		bridge.Step(delta)
		_refresh_view_and_labels()
		if bridge.ReplayFinished:
			_playing(false)


func _refresh_view_and_labels() -> void:
	var tick: int = int(bridge.ReplayTick)
	if tick != _last_tick:
		_last_tick = tick
		_view.refresh(bridge)
	_suppress_progress = true
	%Progress.value = tick
	_suppress_progress = false
	%TickLabel.text = tr("%d / %d tick") % [tick, bridge.ReplayTotalTicks]
	%ChecksumLabel.text = tr(bridge.ReplayChecksumStatus())


func _on_play_pressed() -> void:
	if bridge.ReplayFinished and bridge.ReplayTick >= bridge.ReplayTotalTicks:
		bridge.ReplaySeek(0)
		_refresh_view_and_labels()
		_playing(true)
		return
	_playing(not _is_playing)


func _on_speed_selected(index: int) -> void:
	var speeds := [0.5, 1.0, 2.0, 4.0]
	bridge.SetReplaySpeed(speeds[clampi(index, 0, speeds.size() - 1)])


func _on_progress_drag_started() -> void:
	bridge.SetReplayPaused(true)


func _on_progress_drag_ended(value_changed: bool) -> void:
	if not value_changed:
		return
	var target := int(%Progress.value)
	if bridge.ReplaySeek(target):
		_last_tick = -1
		_refresh_view_and_labels()
		_playing(false)
	else:
		_show_error(tr("定位失败：%s") % bridge.LastReplayError)


func _on_delete_pressed() -> void:
	var selected: PackedInt32Array = %ItemList.get_selected_items()
	if selected.is_empty():
		return
	var entry: Dictionary = _replays[selected[0]]
	var path: String = entry.get("path", "")
	if path.is_empty():
		return
	var absolute := ProjectSettings.globalize_path(path)
	if FileAccess.file_exists(path) or FileAccess.file_exists(absolute):
		DirAccess.remove_absolute(absolute)
	_refresh_list()


func _on_back_pressed() -> void:
	get_tree().change_scene_to_file(MENU_SCENE)


func _format_time(tick: int) -> String:
	var seconds := int(tick / 30)
	return "%d:%02d" % [seconds / 60, seconds % 60]


func _show_error(message: String) -> void:
	%ErrorDialog.dialog_text = message
	%ErrorDialog.popup_centered()
