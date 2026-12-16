extends Node
## 抓取主 HUD 常驻胜利进度面板截图：奇观/圣物守住倒计时与分数胜利剩余时间。


class 预览数据:
	extends RefCounted
	var HasTutorial := false
	var 规则: Dictionary = {}
	var 玩家: Array = []
	var 已结束 := false

	func MatchRules() -> Dictionary:
		return 规则

	func PlayerStates() -> Array:
		return 玩家

	func MatchEnded() -> bool:
		return 已结束


func _ready() -> void:
	_capture()


func _capture() -> void:
	var waited := 0
	while get_tree().current_scene == null and waited < 240:
		await get_tree().process_frame
		waited += 1
	if get_tree().current_scene.get("bridge") == null:
		await get_tree().process_frame
		get_tree().change_scene_to_file("res://presentation/main.tscn")
		await get_tree().process_frame
		await get_tree().process_frame
	var scene := get_tree().current_scene
	get_window().size = Vector2i(1440, 900)
	var hud: Variant = scene.get_node("Hud")
	for frame in 60:
		await get_tree().process_frame
	scene.set_process(false)
	var controller: Variant = scene.get_node("BattleController")
	controller.set_process(false)
	var 面板 = hud.get("_胜利进度")
	var 数据 := 预览数据.new()
	数据.规则 = {
		"rule_mask": 12, "wonder_hold_ticks": 900, "relic_hold_ticks": 600,
		"score_tick_limit": 0, "tick": 420, "winner_team": -1,
	}
	数据.玩家 = [
		{"team": 0, "wonder_hold": 420, "relic_hold": 0},
		{"team": 1, "wonder_hold": 0, "relic_hold": 300},
	]
	面板.更新(数据)
	for frame in 12:
		await get_tree().process_frame
	await _save("victory_hold.png")
	数据.规则 = {
		"rule_mask": 16, "wonder_hold_ticks": 0, "relic_hold_ticks": 0,
		"score_tick_limit": 900, "tick": 300, "winner_team": -1,
	}
	数据.玩家 = [
		{"team": 0, "wonder_hold": 0, "relic_hold": 0},
		{"team": 1, "wonder_hold": 0, "relic_hold": 0},
	]
	面板.更新(数据)
	for frame in 12:
		await get_tree().process_frame
	await _save("victory_score.png")
	get_tree().quit(0)


func _save(file_name: String) -> void:
	await RenderingServer.frame_post_draw
	var image := get_viewport().get_texture().get_image()
	var path := _run_directory().path_join(file_name)
	image.save_png(path)
	print("SCREENSHOT %s %dx%d" % [path, image.get_width(), image.get_height()])


func _run_directory() -> String:
	for argument in OS.get_cmdline_user_args():
		if argument.begins_with("--run-directory="):
			return argument.trim_prefix("--run-directory=")
	return OS.get_user_data_dir()
