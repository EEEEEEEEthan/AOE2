extends TestBase

const VOX_MODEL := preload("res://presentation/vox_model.gd")
const VOXELS_PER_CELL := 16.0


func run() -> void:
	var bridge := SimulationBridge.new()
	var failures := bridge.BuildingSelfTest()
	for failure in failures:
		print("FAIL: %s" % failure)
	check_eq(failures.size(), 0, "c# building self test")
	_check_model_footprints(bridge)
	bridge.free()


## 完工模型按 16 体素/格建模，模型横向尺寸必须与 footprint 格数一致。
func _check_model_footprints(bridge: SimulationBridge) -> void:
	for type in WorldView.BUILDING_MODEL_PATHS:
		var path: String = WorldView.BUILDING_MODEL_PATHS[type]
		var model: Dictionary = VOX_MODEL.load_model(
			path, Color(0.82, 0.22, 0.2), 1.0 / VOXELS_PER_CELL)
		var mesh: Variant = model.get("mesh")
		check(mesh != null, "building %d model loads" % type)
		if mesh == null:
			continue
		var size: Vector3 = (mesh as ArrayMesh).get_aabb().size
		check_eq(ceili(size.x - 0.0001), bridge.BuildingWidth(type),
			"building %d model matches footprint width" % type)
		check_eq(ceili(size.z - 0.0001), bridge.BuildingHeight(type),
			"building %d model matches footprint height" % type)
