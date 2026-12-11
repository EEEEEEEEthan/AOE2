extends TestBase

const 数据脚本 := "res://presentation/战役数据.gd"
const 档案脚本 := "res://presentation/玩家档案.gd"
const 战役场景 := "res://presentation/战役.tscn"
const 测试存档 := "user://campaign_selftest.cfg"


func run() -> void:
	_删除测试存档()

	var 数据: Variant = load(数据脚本).new()
	var 任务: Array = 数据.任务定义()
	check_eq(任务.size(), 3, "新手战役含三关")
	check(str(任务[0]["id"]) == "campaign_novice_1", "首关 id 正确")
	check(str(任务[2]["配置"].get("map_name", "")) == "黑森林", "末关使用黑森林地图")
	check_eq(int(任务[2]["配置"].get("victory_rules", 0)), 4, "末关胜利条件为奇观")

	var 档案: Variant = load(档案脚本).new(测试存档)
	档案.加载()
	check(not 档案.战役已完成("campaign_novice_1"), "新档案首关未完成")
	check_true(_已解锁(任务, 档案, 0), "首关默认解锁")
	check(not _已解锁(任务, 档案, 1), "次关初始锁定")
	档案.记录战役完成("campaign_novice_1")
	check_true(档案.战役已完成("campaign_novice_1"), "首关记录完成")
	check_true(_已解锁(任务, 档案, 1), "完成首关后次关解锁")
	check(not _已解锁(任务, 档案, 2), "末关仍锁定")
	档案.free()

	var 重新加载: Variant = load(档案脚本).new(测试存档)
	重新加载.加载()
	check(重新加载.战役已完成("campaign_novice_1"), "战役进度跨启动保留")
	重新加载.free()

	var 场景资源 := load(战役场景) as PackedScene
	check_true(场景资源 != null, "战役场景可加载")
	var 界面 := 场景资源.instantiate()
	add_child(界面)
	var 列表 := 界面.get_node_or_null("Margin/Content/Scroll/任务列表") as VBoxContainer
	check_true(列表 != null, "战役界面含任务列表")
	if 列表 != null:
		check_eq(列表.get_child_count(), 3, "任务列表渲染三关")
	界面.free()

	_删除测试存档()


func _已解锁(任务: Array, 档案: Variant, 索引: int) -> bool:
	if 索引 == 0:
		return true
	return 档案.战役已完成(str(任务[索引 - 1]["id"]))


func _删除测试存档() -> void:
	var 绝对路径 := ProjectSettings.globalize_path(测试存档)
	if FileAccess.file_exists(测试存档):
		DirAccess.remove_absolute(绝对路径)
