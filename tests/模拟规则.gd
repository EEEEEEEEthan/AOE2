extends TestBase

## 纯 C# 自测合并入口：同一进程内顺序跑多项，复用已加载的引擎、autoload 与 C# 程序集，
## 只去掉逐项重启 Godot 的重复加载。合并自 civilization / building / market / map / water。

const VOX_MODEL := preload("res://presentation/vox_model.gd")
const VOXELS_PER_CELL := 16.0


func run() -> void:
	_文明()
	_建筑()
	_市场()
	_地图()
	_水域()


func _文明() -> void:
	var bridge := SimulationBridge.new()
	_断言无失败(bridge.CivilizationSelfTest(), "c# civilization self test")
	bridge.free()


func _建筑() -> void:
	var bridge := SimulationBridge.new()
	_断言无失败(bridge.BuildingSelfTest(), "c# building self test")
	_check_model_footprints(bridge)
	_check_catalog_covers_known_buildings(bridge)
	_check_unit_names(bridge)
	_check_unit_models(bridge)
	_check_animal_models(bridge)
	bridge.free()


## 完工模型按 16 体素/格建模，模型横向尺寸必须与 footprint 格数一致。
## 未建模建筑不再画灰块，而是回退到带建筑名的占位，由 _check_catalog_covers_known_buildings 覆盖。
func _check_model_footprints(bridge: SimulationBridge) -> void:
	var modeled := 0
	for type in range(1, int(bridge.BuildingTypeMaxKnown) + 1):
		var path: String = bridge.BuildingModelPath(type)
		if path.is_empty():
			continue
		modeled += 1
		var model: Dictionary = VOX_MODEL.load_model(
			path, Color(0.82, 0.22, 0.2), 1.0 / VOXELS_PER_CELL)
		var mesh: Variant = model.get("mesh")
		check(mesh != null, "building %d model loads: %s" % [type, path])
		if mesh == null:
			continue
		var size: Vector3 = (mesh as ArrayMesh).get_aabb().size
		check_eq(ceili(size.x - 0.0001), bridge.BuildingWidth(type),
			"building %d model matches footprint width" % type)
		check_eq(ceili(size.z - 0.0001), bridge.BuildingHeight(type),
			"building %d model matches footprint height" % type)
	check_true(modeled > 0, "at least one building has a real model")


## 每个已知建筑都必须有非空模型或可读的中文占位名；21 不得再错误指向兵营模型。
func _check_catalog_covers_known_buildings(bridge: SimulationBridge) -> void:
	for type in range(1, int(bridge.BuildingTypeMaxKnown) + 1):
		var has_model: bool = bridge.HasBuildingModel(type)
		var name: String = bridge.BuildingName(type)
		check_true(has_model or not name.is_empty(),
			"building %d has a model or a readable placeholder name" % type)
	check_true(bridge.HasBuildingModel(21),
		"siege workshop has its own model")
	check_true(bridge.BuildingModelPath(21) != bridge.BuildingModelPath(3),
		"siege workshop no longer borrows the barracks model")
	check_true(bridge.BuildingName(21) == "攻城武器工厂",
		"siege workshop keeps its own name")


## 所有已知单位（含负编号特殊兵种）都必须有专属中文名，不再落到“单位”占位。
func _check_unit_names(bridge: SimulationBridge) -> void:
	for type in range(int(bridge.UnitTypeCount)):
		check(bridge.UnitName(type) != "单位", "unit %d has a dedicated name" % type)
	for type in [-1, -2, -3, -4, -5, -6, -7, -8, -9]:
		check(bridge.UnitName(type) != "单位", "special unit %d has a dedicated name" % type)


## 每个已知兵种（含负编号特殊单位）都必须有专属且可加载的 .vox 模型。
func _check_unit_models(bridge: SimulationBridge) -> void:
	var types: Array = range(int(bridge.UnitTypeCount))
	types.append_array([-1, -2, -3, -4, -5, -6, -7, -8, -9])
	for type: int in types:
		check_true(bridge.HasUnitModel(type), "unit %d has a dedicated model" % type)
		var path: String = bridge.UnitModelPath(type)
		var model: Dictionary = VOX_MODEL.load_model(
			path, Color(0.82, 0.22, 0.2), 1.0 / VOXELS_PER_CELL)
		check(model.get("mesh") != null, "unit %d model loads: %s" % [type, path])


## 每个野生物种都必须有专属且可加载的 .vox 模型，羊/鹿/野猪不能再回落到士兵。
func _check_animal_models(bridge: SimulationBridge) -> void:
	for species in range(1, int(bridge.AnimalSpeciesMaxKnown) + 1):
		check_true(bridge.HasAnimalModel(species),
			"animal species %d has a dedicated model" % species)
		var path: String = bridge.AnimalModelPath(species)
		var model: Dictionary = VOX_MODEL.load_model(
			path, Color(0.7, 0.7, 0.7), 1.0 / VOXELS_PER_CELL)
		check(model.get("mesh") != null, "animal species %d model loads: %s" % [species, path])


func _市场() -> void:
	var bridge := SimulationBridge.new()
	_断言无失败(bridge.MarketSelfTest(), "c# market self test")
	bridge.free()


func _地图() -> void:
	var bridge := SimulationBridge.new()
	_断言无失败(bridge.MapSelfTest(), "c# map generator self test")
	bridge.free()


func _水域() -> void:
	var bridge := SimulationBridge.new()
	_断言无失败(bridge.WaterSelfTest(), "c# water gameplay self test")
	bridge.free()


func _断言无失败(failures, 描述: String) -> void:
	for failure in failures:
		print("FAIL: %s" % failure)
	check_eq(failures.size(), 0, 描述)
