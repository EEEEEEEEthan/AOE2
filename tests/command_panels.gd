extends TestBase

const KIND_VILLAGER := 1
const GATHER_STATE_IDLE := 0
const MAIN_SCENE := preload("res://presentation/main.tscn")


func run() -> void:
	_idle_villagers_are_idle_own_villagers()
	_town_bell_command_is_accepted()
	_flank_formation_reports_itself()


func _start_bridge() -> GameBridge:
	var bridge := GameBridge.new()
	add_child(bridge)
	bridge.StartLocalDemo()
	bridge.FastForward(3)
	return bridge


func _idle_villagers_are_idle_own_villagers() -> void:
	var bridge := _start_bridge()
	var my_team: int = bridge.MyTeam
	var idle_lookup := {}
	for id in bridge.IdleVillagerIds():
		idle_lookup[int(id)] = true
	for entry: Dictionary in bridge.Snapshot():
		var id := int(entry["id"])
		if not idle_lookup.has(id):
			continue
		check_eq(int(entry["kind"]), KIND_VILLAGER, "idle entry %d is a villager" % id)
		check_eq(int(entry["team"]), my_team, "idle entry %d belongs to my team" % id)
		check_eq(int(entry["gather_state"]), GATHER_STATE_IDLE, "idle entry %d is not gathering" % id)
		check_eq(int(entry["carry_amount"]), 0, "idle entry %d carries nothing" % id)
		idle_lookup.erase(id)
	check_eq(idle_lookup.size(), 0, "idle villagers resolve to live entities")
	bridge.queue_free()


func _town_bell_command_is_accepted() -> void:
	var bridge := _start_bridge()
	var accepted_before: int = bridge.AcceptedCommands
	bridge.TownBell(false)
	bridge.FastForward(3)
	check_true(bridge.AcceptedCommands > accepted_before, "town bell command reaches the simulation")
	bridge.TownBell(true)
	bridge.FastForward(3)
	check_eq(bridge.RejectedCommands, 0, "town bell dismiss is not rejected")
	bridge.queue_free()


func _flank_formation_reports_itself() -> void:
	var scene := MAIN_SCENE.instantiate()
	add_child(scene)
	var label: Label = scene.get_node("%NoticeLabel")
	var flank: Button = scene.get_node(
		"Hud/CommandPanel/Margin/Scroll/Content/FormationRow/FlankFormationButton")
	flank.pressed.emit()
	check_true(label.text.contains("侧翼"), "flank formation reports its name")
	scene.queue_free()
