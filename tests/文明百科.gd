extends TestBase


func run() -> void:
	var 桥接 := GameBridge.new()
	add_child(桥接)
	var 条目表 := 桥接.Civilizations()
	check_eq(条目表.size(), 桥接.CivilizationCount, "civilopedia covers every civilization")
	check_true(条目表.size() >= 2, "civilopedia lists civilizations")

	var 有独特单位 := false
	var 有加成 := false
	var 有独特科技 := false
	var 有禁用科技 := false
	for 条目: Dictionary in 条目表:
		check_true(not str(条目["name"]).is_empty(), "civilization name present")
		if 条目["has_unique_unit"]:
			有独特单位 = true
			check_true(not str(条目["unique_unit_name"]).is_empty(), "unique unit named")
		for 加成: Dictionary in 条目["bonuses"]:
			有加成 = true
			check_true(not str(加成["name"]).is_empty(), "bonus stat named")
			check_true(int(加成["amount"]) != 0, "bonus amount non-zero")
		for 名称 in 条目["unique_techs"]:
			有独特科技 = true
			check_true(not str(名称).is_empty(), "unique tech named")
		for 名称 in 条目["disabled_techs"]:
			有禁用科技 = true
			check_true(not str(名称).is_empty(), "disabled tech named")

	check_true(有独特单位, "some civilization has a unique unit")
	check_true(有加成, "some civilization has a stat bonus")
	check_true(有独特科技, "some civilization has a unique tech")
	check_true(有禁用科技, "some civilization disables a tech")
	桥接.queue_free()
