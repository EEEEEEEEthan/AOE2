extends TestBase

## 场外学习资料自测合并入口：科技树目录与文明百科在同一个 Godot 进程内顺序运行，
## 复用已加载的引擎、autoload 与 C# 程序集，减少逐项重启。合并自原 tech_tree / 文明百科。


func run() -> void:
	_科技树目录()
	_科技树桥接()
	_文明百科()


func _科技树目录() -> void:
	var sim := SimulationBridge.new()
	var failures := sim.TechTreeSelfTest()
	for failure in failures:
		print("FAIL: %s" % failure)
	check_eq(failures.size(), 0, "c# tech tree self test")
	sim.free()


func _科技树桥接() -> void:
	var bridge := GameBridge.new()
	add_child(bridge)
	check_true(bridge.CivilizationCount >= 2, "catalog lists civilizations")
	check_eq(bridge.SelectableCivilizationCount, 6, "player roster holds six original civilizations")
	check_true(bridge.TechCount > 0, "catalog lists techs")
	var 可选文明表 := bridge.SelectableCivilizations()
	check_eq(可选文明表.size(), bridge.SelectableCivilizationCount, "selectable civ list matches count")
	for 条目: Dictionary in 可选文明表:
		check_true(int(条目["id"]) != 0 and not str(条目["name"]).is_empty(),
				"selectable civ list excludes internal generic")
	var expected_techs := 0
	for tech in range(bridge.TechCount):
		if not bridge.TechGloballyDisabled(tech):
			expected_techs += 1
	check_true(bridge.TechGloballyDisabled(58) and bridge.TechGloballyDisabled(59),
			"generic fictional unique techs are globally disabled")
	var disabled_seen := false
	for civ in range(bridge.CivilizationCount):
		var tree := bridge.TechTree(civ)
		check_eq(tree.size(), expected_techs, "civ tree hides globally disabled techs")
		var available := 0
		for entry: Dictionary in tree:
			check_true(int(entry["id"]) != 58 and int(entry["id"]) != 59,
					"generic fictional unique techs never show in tech tree")
			check_true(not str(entry["name"]).is_empty(), "tech name present")
			check_true(not str(entry["description"]).is_empty(), "tech description present")
			check_true(not str(entry["required_age_name"]).is_empty(), "tech age name present")
			check_true(not str(entry["required_building_name"]).is_empty(), "tech building name present")
			check_true(int(entry["research_ticks"]) > 0, "tech research ticks positive")
			check_true(int(entry["food"]) >= 0 and int(entry["gold"]) >= 0, "tech cost non-negative")
			check_true(int(entry["prerequisite_tech"]) >= -1, "tech prerequisite id present")
			if int(entry["prerequisite_tech"]) >= 0:
				check_true(not str(entry["prerequisite_tech_name"]).is_empty(), "prerequisite tech named")
			if entry["available"]:
				available += 1
		if available < tree.size():
			disabled_seen = true
	check_true(disabled_seen, "some civilization disables a tech")
	bridge.queue_free()


func _文明百科() -> void:
	var 桥接 := GameBridge.new()
	add_child(桥接)
	var 条目表 := 桥接.Civilizations()
	check_eq(条目表.size(), 桥接.SelectableCivilizationCount, "civilopedia covers every selectable civilization")
	check_true(条目表.size() >= 2, "civilopedia lists civilizations")

	var 有独特单位 := false
	var 有加成 := false
	var 有队伍加成 := false
	var 有独特科技 := false
	var 有禁用科技 := false
	var 有历史 := false
	for 条目: Dictionary in 条目表:
		check_true(not str(条目["name"]).is_empty(), "civilization name present")
		check_true(str(条目["name"]) != "通用" and int(条目["id"]) != 0,
				"civilopedia hides internal generic civilization")
		check_true(not str(条目["unique_techs"]).contains("民兵操练")
				and not str(条目["unique_techs"]).contains("城防工事"),
				"civilopedia hides generic fictional unique techs")
		check_true(not str(条目["team_bonus"]).is_empty(), "team bonus present or explicitly none")
		if str(条目["team_bonus"]) != "无":
			有队伍加成 = true
		if 条目["has_history"]:
			有历史 = true
			check_true(not str(条目["history"]).is_empty(), "history text present with flag")
		else:
			check_true(str(条目["history"]).is_empty(), "missing history keeps empty text")
		if 条目["has_unique_unit"]:
			有独特单位 = true
			check_true(not str(条目["unique_unit_name"]).is_empty(), "unique unit named")
		for 加成: Dictionary in 条目["bonuses"]:
			有加成 = true
			check_true(not str(加成["name"]).is_empty(), "bonus stat named")
			check_true(not str(加成["target_name"]).is_empty(), "bonus target named")
			check_true(int(加成["amount"]) != 0, "bonus amount non-zero")
		for 名称 in 条目["unique_techs"]:
			有独特科技 = true
			check_true(not str(名称).is_empty(), "unique tech named")
		for 名称 in 条目["disabled_techs"]:
			有禁用科技 = true
			check_true(not str(名称).is_empty(), "disabled tech named")

	check_true(有独特单位, "some civilization has a unique unit")
	check_true(有加成, "some civilization has a stat bonus")
	check_true(有队伍加成, "some civilization has a team bonus")
	check_true(有独特科技, "some civilization has a unique tech")
	check_true(有禁用科技, "some civilization disables a tech")
	check_true(有历史, "some civilization has history text")
	桥接.queue_free()
