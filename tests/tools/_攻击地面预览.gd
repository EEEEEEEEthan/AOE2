extends Node
## 抓「攻击地面」命令按钮截图：选中攻城单位时命令卡出现按钮并带热键角标，点击后进入选点状态。

const SETTLE_FRAMES := 12


func _ready() -> void:
	call_deferred("_capture")


func _capture() -> void:
	var boot := get_tree().current_scene
	if boot != null and boot != self:
		boot.queue_free()
		await get_tree().process_frame
	get_window().size = Vector2i(1440, 900)

	var bridge := GameBridge.new()
	add_child(bridge)
	bridge.StartSiegeShowcase()

	var view_script := load("res://presentation/world_view.gd") as GDScript
	var world := view_script.new() as Node3D
	add_child(world)
	world.call("build_terrain", bridge)
	world.call("refresh", bridge)

	MatchSetup.set_prepared(bridge, world)
	var packed: PackedScene = load("res://presentation/main.tscn") as PackedScene
	var scene: Node = packed.instantiate()
	get_tree().root.add_child(scene)
	get_tree().current_scene = scene

	for frame in 30:
		await get_tree().process_frame

	var controller: Variant = scene.get_node("BattleController")
	var hud: Variant = scene.get_node("Hud")
	var 选中: Array = []
	for entity: Dictionary in bridge.Snapshot():
		if int(entity["team"]) == int(bridge.MyTeam) \
				and int(entity.get("unit_type", -1)) == int(bridge.UnitTypeMangonel):
			选中.append(int(entity["id"]))
	controller.get("selection").set_ids(选中)
	scene.get_node("WorldView").call("set_selection", 选中)
	controller.call("refresh")
	for frame in SETTLE_FRAMES:
		await get_tree().process_frame
	await _save("attack_ground_button.png")

	hud.emit_signal("attack_ground_requested")
	for frame in SETTLE_FRAMES:
		await get_tree().process_frame
	await _save("attack_ground_pending.png")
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
