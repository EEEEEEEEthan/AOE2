extends TestBase

const STORE_SCRIPT := "res://presentation/玩家档案.gd"
const MENU_SCENE := "res://presentation/main_menu.tscn"
const PROFILE_SCENE := "res://presentation/个人资料.tscn"
const 测试存档 := "user://profile_selftest.cfg"


func run() -> void:
	_删除测试存档()

	var 档案: Variant = load(STORE_SCRIPT).new(测试存档)
	档案.加载()
	check_eq(档案.总场次(), 0, "新档案总场次为 0")
	check_eq(档案.总胜场(), 0, "新档案总胜场为 0")
	check(档案.玩家名() == "玩家", "新档案默认玩家名")

	档案.记录对局("不列颠", true, 90, "普通")
	档案.记录对局("不列颠", false, 120, "普通")
	档案.记录对局("法兰克", true, 60, "困难")
	check_eq(档案.总场次(), 3, "累计三场")
	check_eq(档案.总胜场(), 2, "累计两胜")
	check(int(round(档案.胜率() * 100.0)) == 67, "总胜率四舍五入 67%")

	var 文明统计: Array = 档案.文明统计()
	check_eq(文明统计.size(), 2, "分两个文明统计")
	var 不列颠: Dictionary = _找文明(文明统计, "不列颠")
	check_eq(int(不列颠.get("场次", -1)), 2, "不列颠两场")
	check_eq(int(不列颠.get("胜场", -1)), 1, "不列颠一胜")
	check(int(round(float(不列颠.get("胜率", 0.0)) * 100.0)) == 50, "不列颠胜率 50%")
	档案.free()

	var 重新加载: Variant = load(STORE_SCRIPT).new(测试存档)
	重新加载.加载()
	check_eq(重新加载.总场次(), 3, "跨启动保留总场次")
	check_eq(重新加载.总胜场(), 2, "跨启动保留总胜场")
	check_eq(重新加载.最近对局().size(), 3, "跨启动保留最近对局")

	重新加载.设置玩家名("测试玩家")
	重新加载.free()
	var 再次加载: Variant = load(STORE_SCRIPT).new(测试存档)
	再次加载.加载()
	check(再次加载.玩家名() == "测试玩家", "玩家名持久化")
	再次加载.free()

	var 菜单场景 := load(MENU_SCENE) as PackedScene
	check(菜单场景 != null, "主菜单场景可加载")
	var 菜单 := 菜单场景.instantiate()
	add_child(菜单)
	check(菜单.get_node("%ProfileButton") is Button, "主菜单提供个人资料入口")
	菜单.call("_on_profile_pressed")
	var 资料页: Variant = 菜单.get_node_or_null("个人资料")
	check_true(资料页 is 个人资料, "个人资料场景可打开")
	var 资料场景: Variant = load(PROFILE_SCENE)
	check(资料场景 != null, "个人资料场景文件可加载")
	菜单.free()

	_删除测试存档()


func _找文明(统计: Array, 名称: String) -> Dictionary:
	for 条目: Dictionary in 统计:
		if str(条目.get("文明", "")) == 名称:
			return 条目
	return {}


func _删除测试存档() -> void:
	var 绝对路径 := ProjectSettings.globalize_path(测试存档)
	if FileAccess.file_exists(测试存档):
		DirAccess.remove_absolute(绝对路径)
