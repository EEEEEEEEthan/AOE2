extends TestBase

const KIND_UNIT := 0
const KIND_VILLAGER := 1
const KIND_RESOURCE := 2
const KIND_RELIC := 4
const KIND_MONK := 5
const KIND_TRADE_CART := 6
const KIND_TRADE_SHIP := 7
const KIND_BUILDING := 8
const KIND_HUNTING := 9
const KIND_TRANSPORT := 10
const BUILDING_GATE := 13
const BUILDING_MARKET := 7
const BUILDING_FARM := 7
const BUILDING_DOCK := 11
const BUILDING_STATE_FOUNDATION := 0
const BUILDING_STATE_COMPLETE := 1
const GATHER_STATE_IDLE := 0
const MAIN_SCENE := preload("res://presentation/main.tscn")
const 战斗控制器 := preload("res://presentation/battle_controller.gd")


func run() -> void:
	_选择操作合并()
	_idle_villagers_are_idle_own_villagers()
	_locate_idle_villager_shows_live_count()
	_town_bell_command_is_accepted()
	_flank_formation_reports_itself()
	_formation_move_reaches_simulation()
	_plain_move_ignores_formation()
	_action_buttons_follow_selection()
	_attack_ground_button_follows_siege_selection()
	_monk_action_buttons_follow_selection()
	_hotkey_labels_match_settings_and_activate()
	_战斗指令抵达模拟()
	_delete_removes_unit_and_releases_population()
	_delete_removes_building()
	_gate_state_command_reaches_simulation()
	_gate_buttons_follow_gate_state()
	_reseed_farm_button_follows_selection()
	_command_panel_follows_selection_context()
	_command_grid_is_fixed_3x5_with_paging()
	_命令页无变化时跳过重建()
	_训练批量裁剪()
	_只读选择不接收己方指令()
	_鼠标指针跟随悬停目标()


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


## 小地图定位按钮常驻显示闲置数量，跟随 IdleVillagerIds 实时归零并在为 0 时置灰。
func _locate_idle_villager_shows_live_count() -> void:
	var bridge := _start_bridge()
	var scene := MAIN_SCENE.instantiate()
	add_child(scene)
	var hud: GameHud = scene.get_node("Hud")
	hud.setup(bridge)
	var button: Button = scene.get_node("%LocateIdleVillagerButton")
	var player := {
		"wood": 0, "food": 0, "gold": 0, "stone": 0,
		"population_used": 0, "population_cap": 0, "age": 0, "research": 0,
	}
	hud.refresh(player, [], 0)
	var count := bridge.IdleVillagerIds().size()
	check_true(button.text == "闲置村民 (%d)" % count, "locate idle button shows the live idle count")
	check_eq(int(button.disabled), int(count == 0), "locate idle button grays out when count is zero")
	scene.queue_free()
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
	var flank: Button = scene.find_child("FlankFormationButton", true, false) as Button
	flank.pressed.emit()
	check_true(label.text.contains("侧翼"), "flank formation reports its name")
	scene.queue_free()


func _formation_move_reaches_simulation() -> void:
	var bridge := _start_bridge()
	var 军事单位: Array = []
	for entry: Dictionary in bridge.Snapshot():
		if int(entry["kind"]) == KIND_UNIT and int(entry["team"]) == bridge.MyTeam:
			军事单位.append(entry)
		if 军事单位.size() >= 3:
			break
	check_true(军事单位.size() >= 3, "demo has at least three combat units")
	if 军事单位.size() < 3:
		bridge.queue_free()
		return
	var 单位编号: Array = []
	for entry: Dictionary in 军事单位:
		单位编号.append(int(entry["id"]))
	var 目标格 := Vector2i(int(军事单位[0]["x"]) + 3, int(军事单位[0]["y"]))
	var 下达前: int = bridge.AcceptedCommands
	阵型.下达移动(bridge, 阵型.方阵, 单位编号, 目标格)
	bridge.FastForward(6)
	check_true(bridge.AcceptedCommands > 下达前, "formation move reaches the lockstep queue")
	var 排队前: int = bridge.AcceptedCommands
	阵型.下达移动(bridge, 阵型.方阵, 单位编号, Vector2i(目标格.x + 3, 目标格.y), 0, 0, true)
	bridge.FastForward(6)
	check_true(bridge.AcceptedCommands > 排队前, "queued formation move reaches the lockstep queue")
	check_eq(bridge.RejectedCommands, 0, "queued formation move is not rejected")
	bridge.queue_free()


## 只有「多个本方军事单位」才套用阵型；单兵、村民、混合与敌军选择保持点击格。
func _plain_move_ignores_formation() -> void:
	var 队伍 := 0
	var 单兵: Array = [{"kind": KIND_UNIT, "team": 队伍}]
	check_true(not BattleController.应套用阵型(单兵, 队伍, 0), "single military unit ignores formation")
	var 双兵: Array = [{"kind": KIND_UNIT, "team": 队伍}, {"kind": KIND_UNIT, "team": 队伍}]
	check_true(BattleController.应套用阵型(双兵, 队伍, 0), "two military units use formation")
	var 混合: Array = [{"kind": KIND_UNIT, "team": 队伍}, {"kind": KIND_VILLAGER, "team": 队伍}]
	check_true(not BattleController.应套用阵型(混合, 队伍, 0), "mixed selection ignores formation")
	var 敌军: Array = [{"kind": KIND_UNIT, "team": 队伍}, {"kind": KIND_UNIT, "team": 队伍 + 1}]
	check_true(not BattleController.应套用阵型(敌军, 队伍, 0), "enemy units do not form up")


func _action_buttons_follow_selection() -> void:
	var scene := MAIN_SCENE.instantiate()
	add_child(scene)
	var hud: GameHud = scene.get_node("Hud")
	var player := {
		"wood": 0, "food": 0, "gold": 0, "stone": 0,
		"population_used": 0, "population_cap": 0, "age": 0, "research": 0,
	}
	hud.refresh(player, [{"name": "剑士", "hp": 10, "max_hp": 10, "kind": KIND_UNIT, "team": 0}], 0)
	check_true((scene.get_node("%AttackMoveButton") as Button).visible, "combat selection shows attack move")
	check_true((scene.get_node("%PatrolButton") as Button).visible, "combat selection shows patrol")
	check_true((scene.get_node("%GuardButton") as Button).visible, "combat selection shows guard")
	check_true((scene.get_node("%StanceButton") as Button).visible, "combat selection shows stance")
	check_true(not (scene.get_node("%RepairButton") as Button).visible, "combat selection hides repair")
	check_true((scene.get_node("%DeleteButton") as Button).visible, "combat selection shows delete")
	check_true(hud.命令页可用("阵型"), "combat selection shows formations")
	hud.refresh(player, [{"name": "村民", "hp": 10, "max_hp": 10, "kind": KIND_VILLAGER, "team": 0}], 0)
	check_true((scene.get_node("%RepairButton") as Button).visible, "villager selection shows repair")
	check_true((scene.get_node("%DeleteButton") as Button).visible, "villager selection shows delete")
	check_true((scene.get_node("%ReturnWorkButton") as Button).visible, "villager selection shows return to work")
	check_true(not (scene.get_node("%AttackMoveButton") as Button).visible, "villager selection hides attack move")
	check_true(not (scene.get_node("%StanceButton") as Button).visible, "villager selection hides stance")
	check_true(not hud.命令页可用("阵型"), "villager selection hides formations")
	hud.refresh(player, [{"id": -1, "name": "房屋", "hp": 10, "max_hp": 10, "kind": KIND_BUILDING, "team": 0,
		"building_type": -1, "building_state": 1, "building_progress": 1, "building_max_progress": 1}], 0)
	check_true((scene.get_node("%DeleteButton") as Button).visible, "building selection shows delete")
	check_true(not (scene.get_node("%ReturnWorkButton") as Button).visible, "building selection hides return to work")
	scene.queue_free()


## 攻城单位「攻击地面」按钮只在选中投石车/投石机时出现，点击发信号接入控制器。
func _attack_ground_button_follows_siege_selection() -> void:
	var bridge := _start_bridge()
	var scene := MAIN_SCENE.instantiate()
	add_child(scene)
	var hud: GameHud = scene.get_node("Hud")
	hud.setup(bridge)
	var player := {
		"wood": 0, "food": 0, "gold": 0, "stone": 0,
		"population_used": 0, "population_cap": 0, "age": 0, "research": 0,
	}
	var button: Button = scene.get_node("%AttackGroundButton")
	var 投石车 := {
		"id": -1, "name": "投石车", "hp": 10, "max_hp": 10, "kind": KIND_UNIT, "team": 0,
		"unit_type": bridge.UnitTypeMangonel,
	}
	hud.refresh(player, [投石车], 0)
	check_true(button.visible, "siege selection shows attack ground")
	var emitted := [false]
	hud.attack_ground_requested.connect(func() -> void: emitted[0] = true)
	button.pressed.emit()
	check_true(emitted[0], "attack ground button emits the request")
	hud.refresh(player, [{"name": "剑士", "hp": 10, "max_hp": 10, "kind": KIND_UNIT, "team": 0}], 0)
	check_true(not button.visible, "non-siege selection hides attack ground")
	hud.refresh(player, [], 0)
	check_true(not button.visible, "empty selection hides attack ground")
	scene.queue_free()
	bridge.queue_free()


## 僧侣命令卡：选中僧侣时出现治疗/招降/拾取/存放四个按钮，未携带圣物时存放置灰。
func _monk_action_buttons_follow_selection() -> void:
	var scene := MAIN_SCENE.instantiate()
	add_child(scene)
	var hud: GameHud = scene.get_node("Hud")
	var player := {
		"wood": 0, "food": 0, "gold": 0, "stone": 0,
		"population_used": 0, "population_cap": 0, "age": 0, "research": 0,
	}
	var monk := {
		"id": -999, "name": "僧侣", "hp": 10, "max_hp": 10,
		"kind": KIND_MONK, "team": 0,
	}
	hud.refresh(player, [monk], 0)
	var heal_button: Button = scene.get_node("%HealButton")
	var convert_button: Button = scene.get_node("%ConvertButton")
	var pickup_button: Button = scene.get_node("%PickupRelicButton")
	var deposit_button: Button = scene.get_node("%DepositRelicButton")
	check_true(heal_button.visible, "monk selection shows heal")
	check_true(convert_button.visible, "monk selection shows convert")
	check_true(pickup_button.visible, "monk selection shows pickup relic")
	check_true(deposit_button.visible, "monk selection shows deposit relic")
	check_true(deposit_button.disabled, "monk without relic cannot deposit")
	check_true(not (scene.get_node("%RepairButton") as Button).visible, "monk selection hides repair")
	check_true(not (scene.get_node("%AttackMoveButton") as Button).visible, "monk selection hides attack move")
	hud.refresh(player, [], 0)
	check_true(not heal_button.visible and not convert_button.visible
			and not pickup_button.visible and not deposit_button.visible,
			"empty selection hides monk buttons")
	scene.queue_free()


## 按钮角标与设置页同源；热键激活走按钮信号并遵守 disabled，不绕过校验。
func _hotkey_labels_match_settings_and_activate() -> void:
	var scene := MAIN_SCENE.instantiate()
	add_child(scene)
	var hud: GameHud = scene.get_node("Hud")
	var store := get_node("/root/Settings") as SettingsStore
	store.reset_defaults()
	store.apply()
	hud._refresh_hotkey_labels()
	var player := {
		"wood": 1000, "food": 1000, "gold": 1000, "stone": 1000,
		"population_used": 0, "population_cap": 0, "age": 3, "research": 0,
	}
	hud.refresh(player, [{"name": "村民", "hp": 10, "max_hp": 10, "kind": KIND_VILLAGER, "team": 0}], 0)
	var house: Button = null
	for child in hud._建造按钮:
		if int(child.get_meta("building_type", -1)) == 2:
			house = child as Button
	check_true(house != null, "build grid exposes the house button")
	if house == null:
		scene.queue_free()
		return
	var 图标 := house.get_node_or_null("图标")
	var 角标 := house.get_node_or_null("热键角标") as Label
	check_true(图标 != null, "icon-only build button carries an entity icon")
	check_true(角标 != null and 角标.text.contains("E"),
			"hotkey corner label follows the settings binding")
	check_true(house.text.is_empty(), "icon-only build button drops the text label")
	var built := [-1]
	hud.build_requested.connect(func(building_type: int) -> void: built[0] = building_type)
	check_true(hud.activate_hotkey("build_2"), "enabled hotkey activates its button")
	check_eq(built[0], 2, "hotkey activation emits the build request")
	house.disabled = true
	built[0] = -1
	check_true(not hud.activate_hotkey("build_2"), "disabled button ignores its hotkey")
	check_eq(built[0], -1, "disabled hotkey does not emit a request")
	scene.queue_free()


func _战斗指令抵达模拟() -> void:
	var bridge := _start_bridge()
	var attacker := _find_entity(bridge, KIND_UNIT, 0)
	check_true(not attacker.is_empty(), "demo has a combat unit for command tests")
	if attacker.is_empty():
		bridge.queue_free()
		return
	var attacker_id := int(attacker["id"])
	var cell_x := int(attacker["x"])
	var cell_y := int(attacker["y"])
	var before: int = bridge.AcceptedCommands
	bridge.攻击移动单位(PackedInt64Array([attacker_id]), cell_x + 1, cell_y, false)
	bridge.FastForward(3)
	check_true(bridge.AcceptedCommands > before, "attack move reaches the simulation")
	before = bridge.AcceptedCommands
	bridge.巡逻单位(PackedInt64Array([attacker_id]), cell_x, cell_y, cell_x + 2, cell_y, false)
	bridge.FastForward(3)
	check_true(bridge.AcceptedCommands > before, "patrol reaches the simulation")
	before = bridge.AcceptedCommands
	bridge.守卫单位(PackedInt64Array([attacker_id]), attacker_id, false)
	bridge.FastForward(3)
	check_true(bridge.AcceptedCommands > before, "guard reaches the simulation")
	bridge.queue_free()


func _delete_removes_unit_and_releases_population() -> void:
	var bridge := GameBridge.new()
	add_child(bridge)
	bridge.StartLocalMatch()
	bridge.FastForward(3)
	var villager := _find_entity(bridge, KIND_VILLAGER, 0)
	check_true(not villager.is_empty(), "demo has a villager for delete tests")
	if villager.is_empty():
		bridge.queue_free()
		return
	var villager_id := int(villager["id"])
	var population_before := _population_used(bridge, 0)
	bridge.DeleteUnits(PackedInt64Array([villager_id]))
	bridge.FastForward(3)
	var still_alive := false
	for entry: Dictionary in bridge.Snapshot():
		if int(entry["id"]) == villager_id:
			still_alive = true
	check_true(not still_alive, "delete removes the selected unit")
	check_true(_population_used(bridge, 0) < population_before, "delete releases population")
	bridge.queue_free()


func _delete_removes_building() -> void:
	var bridge := GameBridge.new()
	add_child(bridge)
	bridge.StartLocalMatch()
	bridge.FastForward(3)
	var building := _find_entity(bridge, KIND_BUILDING, bridge.MyTeam)
	check_true(not building.is_empty(), "demo has a building for delete tests")
	if building.is_empty():
		bridge.queue_free()
		return
	var building_id := int(building["id"])
	var accepted_before: int = bridge.AcceptedCommands
	bridge.DeleteEntities(PackedInt64Array([building_id]))
	bridge.FastForward(3)
	check_true(bridge.AcceptedCommands > accepted_before, "building delete reaches the simulation")
	var still_alive := false
	for entry: Dictionary in bridge.Snapshot():
		if int(entry["id"]) == building_id:
			still_alive = true
	check_true(not still_alive, "delete removes the selected building")
	bridge.queue_free()


## 选中己方已完工城门时，开启/关闭/上锁走 IssueToggleGate，快照 gate_state 随之更新。
func _gate_state_command_reaches_simulation() -> void:
	var bridge := GameBridge.new()
	add_child(bridge)
	bridge.StartBuildingShowcase()
	bridge.FastForward(3)
	var gate := _find_gate(bridge, bridge.MyTeam)
	check_true(not gate.is_empty(), "showcase has an own gate")
	if gate.is_empty():
		bridge.queue_free()
		return
	var gate_id := int(gate["id"])
	var accepted_before: int = bridge.AcceptedCommands
	bridge.SetGateState(PackedInt64Array([gate_id]), 1)
	bridge.FastForward(6)
	check_true(bridge.AcceptedCommands > accepted_before, "gate open reaches the simulation")
	check_eq(_gate_state_after(bridge, gate_id), 1, "open gate is reflected in the snapshot")
	bridge.SetGateState(PackedInt64Array([gate_id]), 2)
	bridge.FastForward(6)
	check_eq(_gate_state_after(bridge, gate_id), 2, "locked gate is reflected in the snapshot")
	bridge.SetGateState(PackedInt64Array([gate_id]), 0)
	bridge.FastForward(6)
	check_eq(_gate_state_after(bridge, gate_id), 0, "closed gate is reflected in the snapshot")
	bridge.queue_free()


## HUD 三个城门按钮仅在选中己方已完工城门时出现，pressed 高亮跟随快照 gate_state。
func _gate_buttons_follow_gate_state() -> void:
	var scene := MAIN_SCENE.instantiate()
	add_child(scene)
	var hud: GameHud = scene.get_node("Hud")
	var player := {
		"wood": 0, "food": 0, "gold": 0, "stone": 0,
		"population_used": 0, "population_cap": 0, "age": 0, "research": 0,
	}
	var gate := {
		"id": 7, "name": "城门", "hp": 10, "max_hp": 10, "kind": KIND_BUILDING, "team": 0,
		"building_type": BUILDING_GATE, "building_state": 1,
		"building_progress": 1, "building_max_progress": 1, "gate_state": 1,
	}
	hud.refresh(player, [gate], 0)
	var open_button: Button = scene.get_node("%GateOpenButton")
	var close_button: Button = scene.get_node("%GateCloseButton")
	var lock_button: Button = scene.get_node("%GateLockButton")
	check_true(open_button.visible and close_button.visible and lock_button.visible,
			"gate selection shows all three gate buttons")
	check_true(open_button.button_pressed, "open gate highlights the open button")
	check_true(not close_button.button_pressed and not lock_button.button_pressed,
			"open gate leaves close and lock unpressed")
	gate["gate_state"] = 2
	hud.refresh(player, [gate], 0)
	check_true(lock_button.button_pressed, "locked gate highlights the lock button")
	var emitted := [-1, -1]
	hud.gate_state_requested.connect(func(gate_id: int, state: int) -> void:
		emitted[0] = gate_id
		emitted[1] = state)
	open_button.pressed.emit()
	check_eq(emitted[0], 7, "gate button emits the selected gate id")
	check_eq(emitted[1], 1, "open gate button emits the open state")
	hud.refresh(player, [], 0)
	check_true(not open_button.visible and not close_button.visible and not lock_button.visible,
			"empty selection hides the gate buttons")
	scene.queue_free()


## 重播按钮仅在选中己方已完工且已耗尽的农田时出现，木材不足置灰，按下发回选中农田 id。
func _reseed_farm_button_follows_selection() -> void:
	var scene := MAIN_SCENE.instantiate()
	add_child(scene)
	var hud: GameHud = scene.get_node("Hud")
	var player := {
		"wood": 100, "food": 0, "gold": 0, "stone": 0,
		"population_used": 0, "population_cap": 0, "age": 0, "research": 0,
	}
	var farm := {
		"id": 9, "name": "农田", "hp": 10, "max_hp": 10, "kind": KIND_BUILDING, "team": 0,
		"building_type": BUILDING_FARM, "building_state": BUILDING_STATE_COMPLETE,
		"building_progress": 1, "building_max_progress": 1, "node_remaining": 0,
	}
	var button: Button = scene.get_node("%ReseedFarmButton")
	hud.refresh(player, [farm], 0)
	check_true(button.visible, "empty farm selection shows the reseed button")
	check_true(not button.disabled, "reseed button is enabled with enough wood")
	for connection in hud.reseed_farm_requested.get_connections():
		hud.reseed_farm_requested.disconnect(connection["callable"])
	var emitted := [-1]
	hud.reseed_farm_requested.connect(func(building_id: int) -> void: emitted[0] = building_id)
	button.pressed.emit()
	check_eq(emitted[0], 9, "reseed button emits the selected farm id")
	farm["node_remaining"] = 50
	hud.refresh(player, [farm], 0)
	check_true(not button.visible, "half-full farm hides the reseed button")
	farm["node_remaining"] = 0
	player["wood"] = 0
	hud.refresh(player, [farm], 0)
	check_true(button.visible and button.disabled, "reseed button grays out when wood is short")
	hud.refresh(player, [], 0)
	check_true(not button.visible, "empty selection hides the reseed button")
	scene.queue_free()


## 命令卡分组随选择上下文切换：村民只见建造与命令，军事单位只见命令与阵型，
## 己方建筑只见生产/科技/升时代，敌方对象与空选择不显示任何命令页。
func _command_panel_follows_selection_context() -> void:
	var scene := MAIN_SCENE.instantiate()
	add_child(scene)
	var hud: GameHud = scene.get_node("Hud")
	var player := {
		"wood": 0, "food": 0, "gold": 0, "stone": 0,
		"population_used": 0, "population_cap": 0, "age": 0, "research": 0,
	}
	var town_bell_button: Button = scene.get_node("%TownBellButton")
	var auto_reseed_button: Button = scene.get_node("%AutoReseedButton")
	var stop_button: Button = scene.get_node("%StopButton")
	var cancel_button: Button = scene.get_node("%CancelPlacementButton")

	var villager := {"name": "村民", "hp": 10, "max_hp": 10, "kind": KIND_VILLAGER, "team": 0}
	hud.refresh(player, [villager], 0)
	check_true(hud.命令页可用("建造"), "villager selection shows build page")
	check_true(not hud.命令页可用("快捷"), "villager selection hides utility page")
	check_true(not town_bell_button.visible, "villager selection hides town bell")
	check_true(not auto_reseed_button.visible, "villager selection hides auto reseed")
	check_true(stop_button.visible, "villager selection shows stop")
	check_true(not cancel_button.visible, "no placement hides cancel placement")
	check_true(not hud.命令页可用("生产"), "villager selection hides training")
	check_true(not hud.命令页可用("科技"), "villager selection hides research")

	var soldier := {"name": "剑士", "hp": 10, "max_hp": 10, "kind": KIND_UNIT, "team": 0}
	hud.refresh(player, [soldier], 0)
	check_true(not hud.命令页可用("建造"), "military selection hides build page")
	check_true(not hud.命令页可用("快捷"), "military selection hides utility page")
	check_true(hud.命令页可用("命令"), "military selection shows command page")
	check_true(hud.命令页可用("阵型"), "military selection shows formation page")
	check_true(not hud.命令页可用("生产"), "military selection hides training")
	check_true(not hud.命令页可用("科技"), "military selection hides research")

	var town_center := {
		"id": 7, "name": "城镇中心", "hp": 10, "max_hp": 10, "kind": KIND_BUILDING, "team": 0,
		"building_type": 1, "building_state": 1,
		"building_progress": 1, "building_max_progress": 1,
	}
	hud.refresh(player, [town_center], 0)
	check_true(not hud.命令页可用("建造"), "building selection hides build page")
	check_true(town_bell_button.visible, "town center selection shows town bell")
	check_true(auto_reseed_button.visible, "town center selection shows auto reseed")
	check_true(hud.命令页可用("生产"), "own building selection shows training")
	check_true(hud.命令页可用("科技"), "own building selection shows research")
	check_true(hud.命令页可用("升时代"), "town center selection shows age up")

	var foundation := town_center.duplicate()
	foundation["building_state"] = 0
	hud.refresh(player, [foundation], 0)
	check_true(not hud.命令页可用("生产"), "foundation selection hides training")
	check_true(not hud.命令页可用("科技"), "foundation selection hides research")
	check_true(not hud.命令页可用("升时代"), "foundation selection hides age up")

	var enemy := {"name": "剑士", "hp": 10, "max_hp": 10, "kind": KIND_UNIT, "team": 1}
	hud.refresh(player, [enemy], 0)
	check_true(not hud.命令页可用("建造"), "enemy selection hides build page")
	check_true(not hud.命令页可用("快捷"), "enemy selection hides utility page")
	check_true(not stop_button.visible, "enemy selection hides stop")
	check_true(not hud.命令页可用("生产"), "enemy selection hides training")
	check_true(not hud.命令页可用("科技"), "enemy selection hides research")

	hud.refresh(player, [], 0)
	check_true(not hud.命令页可用("建造"), "empty selection hides build page")
	check_true(not hud.命令页可用("快捷"), "empty selection hides utility page")
	check_true(not stop_button.visible and not cancel_button.visible, "empty selection hides stop and cancel")
	check_true(not hud.命令页可用("生产"), "empty selection hides training")
	check_true(not hud.命令页可用("科技"), "empty selection hides research")
	check_true(not hud.命令页可用("升时代"), "empty selection hides age up")
	scene.queue_free()


## 命令卡是固定 3 列 × 5 行的 15 槽竖排网格，已移除纵向滚动条；增补与翻页都不改变槽位数量。
func _command_grid_is_fixed_3x5_with_paging() -> void:
	var scene := MAIN_SCENE.instantiate()
	add_child(scene)
	var hud: GameHud = scene.get_node("Hud")
	var player := {
		"wood": 1000, "food": 1000, "gold": 1000, "stone": 1000,
		"population_used": 0, "population_cap": 0, "age": 3, "research": 0,
	}
	var 面板: PanelContainer = scene.get_node("Hud/CommandPanel")
	check_true(面板.find_children("*", "ScrollContainer", true, false).is_empty(),
			"command panel no longer contains a scroll container")
	var 村民 := {"name": "村民", "hp": 10, "max_hp": 10, "kind": KIND_VILLAGER, "team": 0}
	hud.refresh(player, [村民], 0)
	var 网格: GridContainer = hud._命令网格
	check_eq(网格.columns, 3, "command grid has three columns")
	check_eq(网格.get_child_count(), 15, "command grid always shows fifteen slots")
	var 首页名称: String = hud._当前页名称
	check_true(hud.命令页可用("建造"), "villager opens on the build page set")
	hud._翻到下一页()
	check_eq(网格.get_child_count(), 15, "paging keeps fifteen slots")
	check_true(hud._当前页名称 != 首页名称, "next page changes the active page")
	hud._翻到上一页()
	check_true(hud._当前页名称 == 首页名称, "previous page returns to the first page")
	var 槽位: Array = 网格.get_children()
	check_eq(槽位.size(), 15, "first build page fills all fifteen cells")
	check_eq(int((槽位[0] as Button).get_meta("building_type", -1)), 1,
			"town center keeps the first stable slot")
	check_eq(int((槽位[12] as Button).get_meta("building_type", -1)), 5,
			"tower keeps its first-column stable slot")
	scene.queue_free()


## 无变化刷新不重建命令网格：连续两次相同 refresh 后槽位实例不变，翻页仍能重建。
func _命令页无变化时跳过重建() -> void:
	var scene := MAIN_SCENE.instantiate()
	add_child(scene)
	var hud: GameHud = scene.get_node("Hud")
	var player := {
		"wood": 1000, "food": 1000, "gold": 1000, "stone": 1000,
		"population_used": 0, "population_cap": 0, "age": 0, "research": 0,
	}
	var 村民 := {"name": "村民", "hp": 10, "max_hp": 10, "kind": KIND_VILLAGER, "team": 0}
	hud.refresh(player, [村民], 0)
	var 网格: GridContainer = hud._命令网格
	check_eq(网格.get_child_count(), 15, "首次刷新填满十五个槽位")
	var 首次标识: Array = []
	for 子节点 in 网格.get_children():
		首次标识.append(子节点.get_instance_id())
	hud.refresh(player, [村民], 0)
	check_eq(网格.get_child_count(), 15, "重复刷新仍是十五个槽位")
	var 子节点列表 := 网格.get_children()
	var 稳定 := 子节点列表.size() == 首次标识.size()
	if 稳定:
		for 序号 in 首次标识.size():
			if 子节点列表[序号].get_instance_id() != 首次标识[序号]:
				稳定 = false
	check_true(稳定, "无变化刷新复用同一批网格实例")
	hud._翻到下一页()
	check_true(hud._当前页名称 != "建造", "翻页仍然切换并重建命令网格")
	check_eq(网格.get_child_count(), 15, "翻页后仍是十五个槽位")
	scene.queue_free()


## 敌方单位/建筑虽可点选查看，但右键、停止、返回工作等指挥路径只作用于本方非建筑实体。
func _只读选择不接收己方指令() -> void:
	var 选择条目 := [
		{"id": 1, "kind": KIND_UNIT, "team": 0},
		{"id": 2, "kind": KIND_VILLAGER, "team": 0},
		{"id": 3, "kind": KIND_BUILDING, "team": 0},
		{"id": 4, "kind": KIND_UNIT, "team": 1},
		{"id": 5, "kind": KIND_BUILDING, "team": 1},
	]
	var 结果: Array = 战斗控制器.可指挥单位编号(选择条目, 0, KIND_BUILDING)
	check_eq(结果.size(), 2, "只读选择只筛出本方非建筑实体")
	check(结果.has(1) and 结果.has(2), "本方单位与村民可接收指令")
	check(not 结果.has(3), "本方建筑不进入单位指挥列表")
	check(not 结果.has(4) and not 结果.has(5), "敌方单位与建筑不接收己方指令")


## 批量训练按生产队列剩余空位裁剪：空队列满 5、临近上限只剩空位、满队列为 0。
func _训练批量裁剪() -> void:
	check_eq(战斗控制器.训练批量(5, 0, 5), 5, "空队列一次排满 5 个")
	check_eq(战斗控制器.训练批量(5, 3, 5), 2, "队列只剩 2 个空位时只排 2 个")
	check_eq(战斗控制器.训练批量(5, 5, 5), 0, "队列已满不排入")
	check_eq(战斗控制器.训练批量(1, 5, 5), 0, "满队列普通点击也不排入")
	check_eq(战斗控制器.训练批量(1, 0, 5), 1, "普通点击只排 1 个")


## 光标纯判定：攻击/采集/建造/修理/治疗/守卫与右键、待命动作的判定保持一致。
func _鼠标指针跟随悬停目标() -> void:
	var 士兵 := {"id": 1, "kind": KIND_UNIT, "team": 0}
	var 村民 := {"id": 2, "kind": KIND_VILLAGER, "team": 0}
	var 僧侣 := {"id": 3, "kind": KIND_MONK, "team": 0}
	var 敌方士兵 := {"id": 4, "kind": KIND_UNIT, "team": 1}
	var 资源 := {"id": 5, "kind": KIND_RESOURCE, "team": -1}
	var 地基 := {"id": 6, "kind": KIND_BUILDING, "team": 0, "building_state": BUILDING_STATE_FOUNDATION}
	var 受损建筑 := {"id": 7, "kind": KIND_BUILDING, "team": 0,
		"building_state": BUILDING_STATE_COMPLETE, "hp": 5, "max_hp": 10}
	var 己方士兵 := {"id": 8, "kind": KIND_UNIT, "team": 0}
	var 市场 := {"id": 9, "kind": KIND_BUILDING, "team": 0,
		"building_state": BUILDING_STATE_COMPLETE, "building_type": BUILDING_MARKET}

	check_eq(战斗控制器.计算光标([士兵], 敌方士兵, _光标上下文()), 战斗控制器.光标_攻击,
			"悬停敌方单位显示攻击指针")
	check_eq(战斗控制器.计算光标([村民], 敌方士兵, _光标上下文()), 战斗控制器.光标_攻击,
			"村民悬停敌方也预判为攻击")
	check_eq(战斗控制器.计算光标([村民], 资源, _光标上下文()), 战斗控制器.光标_采集,
			"村民悬停资源显示采集指针")
	check_ne(战斗控制器.计算光标([士兵], 资源, _光标上下文()), 战斗控制器.光标_采集,
			"军事单位悬停资源不会显示采集")
	check_eq(战斗控制器.计算光标([村民], 地基, _光标上下文()), 战斗控制器.光标_建造,
			"村民悬停己方地基显示建造指针")
	check_eq(战斗控制器.计算光标([村民], 受损建筑, _光标上下文(0, 0, true)), 战斗控制器.光标_修理,
			"村民悬停受损友方建筑显示修理指针")
	check_eq(战斗控制器.计算光标([僧侣], 受损建筑, _光标上下文(0, 0, false, true)), 战斗控制器.光标_治疗,
			"僧侣悬停受损友军显示治疗指针")
	check_eq(战斗控制器.计算光标([士兵], 己方士兵, _光标上下文()), 战斗控制器.光标_守卫,
			"军事单位悬停友军显示守卫指针")
	check_eq(战斗控制器.计算光标([士兵], {}, _光标上下文()), 战斗控制器.光标_默认,
			"无悬停目标回退默认箭头")
	check_eq(战斗控制器.计算光标([], 己方士兵, _光标上下文()), 战斗控制器.光标_手型,
			"无选择时悬停友军显示手型")

	var 贸易车 := {"id": 10, "kind": KIND_TRADE_CART, "team": 0}
	check_eq(战斗控制器.计算光标([贸易车], 市场, _光标上下文()), 战斗控制器.光标_贸易,
			"商队悬停市场显示贸易指针")

	var 驻军建筑 := {"id": 11, "kind": KIND_BUILDING, "team": 0,
		"building_state": BUILDING_STATE_COMPLETE, "garrison_capacity": 10}
	check_eq(战斗控制器.计算光标([士兵], 驻军建筑, _光标上下文()), 战斗控制器.光标_手型,
			"军事单位悬停可驻军友方建筑显示驻军指针")
	var 运输船 := {"id": 12, "kind": KIND_TRANSPORT, "team": 0}
	check_eq(战斗控制器.计算光标([士兵], 运输船, _光标上下文()), 战斗控制器.光标_手型,
			"军事单位悬停友方运输船显示驻军指针")

	check_eq(战斗控制器.计算光标([士兵], 敌方士兵, _光标上下文(0, 战斗控制器.ACTION_GUARD)),
			战斗控制器.光标_守卫, "守卫待命时悬停目标显示守卫指针")
	check_eq(战斗控制器.计算光标([村民], 受损建筑, _光标上下文(0, 战斗控制器.ACTION_REPAIR, true)),
			战斗控制器.光标_修理, "修理待命时悬停受损目标显示修理指针")
	check_eq(战斗控制器.计算光标([村民], 受损建筑, _光标上下文(0, 战斗控制器.ACTION_REPAIR, false)),
			战斗控制器.光标_十字, "修理待命时无效目标仍为十字")
	check_eq(战斗控制器.计算光标([士兵], 敌方士兵, _放置上下文()), 战斗控制器.光标_十字,
			"放置建筑时固定十字指针")


func _光标上下文(队伍: int = 0, 待命: int = 0, 可修理: bool = false,
		可治疗: bool = false, 可招降: bool = false, 可存放: bool = false) -> Dictionary:
	return {
		"本方队伍": 队伍,
		"村民种类": KIND_VILLAGER,
		"僧侣种类": KIND_MONK,
		"士兵种类": KIND_UNIT,
		"建筑种类": KIND_BUILDING,
		"资源种类": KIND_RESOURCE,
		"猎动物种类": KIND_HUNTING,
		"运输船种类": KIND_TRANSPORT,
		"贸易种类": [KIND_TRADE_CART, KIND_TRADE_SHIP],
		"圣物种类": KIND_RELIC,
		"地基状态": BUILDING_STATE_FOUNDATION,
		"完工状态": BUILDING_STATE_COMPLETE,
		"贸易建筑": [BUILDING_MARKET, BUILDING_DOCK],
		"待命动作": 待命,
		"放置中": false,
		"可修理": 可修理,
		"可治疗": 可治疗,
		"可招降": 可招降,
		"可存放圣物": 可存放,
	}


func _放置上下文() -> Dictionary:
	var 上下文 := _光标上下文()
	上下文["放置中"] = true
	return 上下文


func _find_gate(bridge: GameBridge, team: int) -> Dictionary:
	for entry: Dictionary in bridge.Snapshot():
		if int(entry["kind"]) == KIND_BUILDING and int(entry["team"]) == team \
				and int(entry.get("building_type", -1)) == BUILDING_GATE:
			return entry
	return {}


func _gate_state_after(bridge: GameBridge, gate_id: int) -> int:
	for entry: Dictionary in bridge.Snapshot():
		if int(entry["id"]) == gate_id:
			return int(entry.get("gate_state", -1))
	return -1


func _find_entity(bridge: GameBridge, kind: int, team: int) -> Dictionary:
	for entry: Dictionary in bridge.Snapshot():
		if int(entry["kind"]) == kind and int(entry["team"]) == team:
			return entry
	return {}


func _population_used(bridge: GameBridge, team: int) -> int:
	for player: Dictionary in bridge.PlayerStates():
		if int(player["team"]) == team:
			return int(player["population_used"])
	return -1


## Shift 追加、Ctrl 剔除的纯逻辑自测（合并自原「选择操作」条目，复用同一进程）。
func _选择操作合并() -> void:
	_点击追加()
	_点击剔除()
	_框选追加()
	_框选剔除()


func _点击追加() -> void:
	var 结果: Array = 战斗控制器.点击后选择([1, 2], 3, 战斗控制器.修饰_追加)
	check_eq(结果.size(), 3, "Shift 点击把新单位并入选择")
	check(结果.has(3), "Shift 点击后包含命中的单位")

	var 重复: Array = 战斗控制器.点击后选择([1, 2], 2, 战斗控制器.修饰_追加)
	check_eq(重复.size(), 2, "Shift 点击已选单位不重复追加")


func _点击剔除() -> void:
	var 结果: Array = 战斗控制器.点击后选择([1, 2, 3], 2, 战斗控制器.修饰_剔除)
	check_eq(结果.size(), 2, "Ctrl 点击从选择中移除单位")
	check(not 结果.has(2), "Ctrl 点击后被移除的单位不在选择中")


func _框选追加() -> void:
	var 结果: Array = 战斗控制器.框选后选择([1], [2, 3, 1], 战斗控制器.修饰_追加)
	check_eq(结果.size(), 3, "Shift 框选与当前选择合并去重")
	check(结果.has(1) and 结果.has(2) and 结果.has(3), "Shift 框选结果包含原有与框内单位")


func _框选剔除() -> void:
	var 结果: Array = 战斗控制器.框选后选择([1, 2, 3], [2, 3], 战斗控制器.修饰_剔除)
	check_eq(结果.size(), 1, "Ctrl 框选移除框内的已选单位")
	check(结果.has(1), "Ctrl 框选保留框外已选单位")
