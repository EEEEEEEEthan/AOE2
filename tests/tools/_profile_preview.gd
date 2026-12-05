extends Node
## 个人资料页截图：预置若干对局统计后打开资料页，抓主菜单与资料页两张图。
## 用法：--test=res://tests/tools/_profile_preview.gd，配合 .engine_test.py 的 run-directory。

const WARMUP_FRAMES := 40


func _ready() -> void:
	_capture()


func _capture() -> void:
	var waited := 0
	while get_tree().current_scene == null and waited < 240:
		await get_tree().process_frame
		waited += 1
	_预置统计()
	for frame in WARMUP_FRAMES:
		await get_tree().process_frame
	await _保存("profile_menu.png")
	var 菜单 := get_tree().current_scene
	菜单.call("_on_profile_pressed")
	for frame in 20:
		await get_tree().process_frame
	await _保存("profile_page.png")
	get_tree().quit(0)


func _预置统计() -> void:
	var 档案 := get_node_or_null("/root/Profile") as 玩家档案
	if 档案 == null:
		return
	档案.清空()
	档案.设置玩家名("帝国指挥官")
	档案.记录对局("不列颠", true, 905, "普通")
	档案.记录对局("不列颠", true, 1320, "困难")
	档案.记录对局("不列颠", false, 640, "困难")
	档案.记录对局("法兰克", true, 780, "普通")
	档案.记录对局("法兰克", false, 410, "简单")
	档案.记录对局("中国", true, 1500, "普通")


func _保存(文件名: String) -> void:
	await RenderingServer.frame_post_draw
	var 图像 := get_viewport().get_texture().get_image()
	var 路径 := _运行目录().path_join(文件名)
	图像.save_png(路径)
	print("SCREENSHOT %s %dx%d" % [路径, 图像.get_width(), 图像.get_height()])


func _运行目录() -> String:
	for argument in OS.get_cmdline_user_args():
		if argument.begins_with("--run-directory="):
			return argument.trim_prefix("--run-directory=")
	return OS.get_user_data_dir()
