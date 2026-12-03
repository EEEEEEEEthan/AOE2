extends SceneTree
## 临时入口：加载 demo 场景后挂上哨站/破坏者截图脚本。

const 截图脚本 := "res://tests/tools/_outpost_petard_preview.gd"


func _initialize() -> void:
	call_deferred("_启动")


func _启动() -> void:
	var packed: PackedScene = load("res://presentation/demo.tscn") as PackedScene
	var scene: Node = packed.instantiate()
	root.add_child(scene)
	current_scene = scene
	var script: GDScript = load(截图脚本) as GDScript
	var capture: Node = script.new() as Node
	root.add_child(capture)
