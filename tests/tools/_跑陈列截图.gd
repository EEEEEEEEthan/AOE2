extends SceneTree
## 临时入口：加载 main.tscn 后挂上单位/建筑陈列捕获脚本。


func _initialize() -> void:
	call_deferred("_启动")


func _启动() -> void:
	var packed: PackedScene = load("res://presentation/main.tscn") as PackedScene
	var scene: Node = packed.instantiate()
	root.add_child(scene)
	current_scene = scene
	var mode := "units"
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--showcase="):
			mode = arg.trim_prefix("--showcase=")
	var script_path := "res://tests/tools/_unit_showcase.gd"
	if mode == "buildings":
		script_path = "res://tests/tools/_building_showcase.gd"
	var script: GDScript = load(script_path) as GDScript
	var cap: Node = script.new() as Node
	root.add_child(cap)
