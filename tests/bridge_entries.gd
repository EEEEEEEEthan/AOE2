extends TestBase

const KIND_UNIT := 0
const KIND_VILLAGER := 1
const KIND_BUILDING := 8
const BUILDING_TYPE_TOWN_CENTER := 1
const BUILDING_TYPE_HOUSE := 2
const BUILDING_STATE_FOUNDATION := 0
const BUILDING_STATE_COMPLETE := 1


func run() -> void:
	_match_entry_starts_session()
	_demo_entry_spawns_units()
	_move_command_is_accepted()
	_idle_villager_tracks_snapshot_busy_flags()
	_train_command_spawns_unit()
	_place_and_construct_via_bridge()
	_market_endpoints_reach_lockstep()
	_market_buy_spends_gold_and_moves_rate()
	_tribute_endpoint_transfers_resource()


func _match_entry_starts_session() -> void:
	var bridge := GameBridge.new()
	add_child(bridge)
	bridge.StartLocalMatch()
	check_true(bridge.HasSession, "formal entry starts a match session")
	check_true(bridge.Snapshot().size() > 0, "formal entry spawns the starting base")
	check_true(bridge.GridWidth > 0 and bridge.GridHeight > 0, "formal entry keeps the map grid")
	bridge.queue_free()


func _demo_entry_spawns_units() -> void:
	var bridge := GameBridge.new()
	add_child(bridge)
	bridge.StartLocalDemo()
	check_true(bridge.Snapshot().size() > 0, "demo entry spawns units")
	bridge.queue_free()


func _move_command_is_accepted() -> void:
	var bridge := GameBridge.new()
	add_child(bridge)
	bridge.StartLocalMatch()
	var villager := _find_entity(bridge, KIND_VILLAGER)
	check_true(not villager.is_empty(), "starting villagers exist for command tests")
	if villager.is_empty():
		bridge.queue_free()
		return
	var before: int = bridge.AcceptedCommands
	bridge.移动单位(PackedInt64Array([int(villager["id"])]), int(villager["x"]) + 2, int(villager["y"]), false)
	bridge.FastForward(6)
	check_true(bridge.AcceptedCommands > before, "move command reaches the lockstep queue")
	bridge.queue_free()


func _idle_villager_tracks_snapshot_busy_flags() -> void:
	var bridge := GameBridge.new()
	add_child(bridge)
	bridge.StartLocalMatch()
	var id := _train_idle_villager(bridge)
	check_true(id >= 0, "a freshly trained villager is idle for busy flag checks")
	if id < 0:
		bridge.queue_free()
		return
	var villager := _entity_by_id(bridge, id)
	check_true(int(villager.get("moving", -1)) == 0, "idle villager reports not moving in snapshot")
	check_true(int(villager.get("constructing", -1)) == 0, "idle villager reports not constructing in snapshot")
	check_true(bridge.IdleVillagerIds().has(id), "idle villager is listed before any order")
	bridge.移动单位(PackedInt64Array([id]), int(villager["x"]) + 4, int(villager["y"]), false)
	bridge.FastForward(8)
	var moving := _entity_by_id(bridge, id)
	check_true(int(moving["moving"]) == 1, "moving villager is flagged in snapshot")
	check_true(not bridge.IdleVillagerIds().has(id), "moving villager is excluded from idle list")
	bridge.queue_free()


func _train_command_spawns_unit() -> void:
	var bridge := GameBridge.new()
	add_child(bridge)
	bridge.StartLocalMatch()
	var town_center := _find_entity(bridge, KIND_BUILDING, BUILDING_TYPE_TOWN_CENTER)
	check_true(not town_center.is_empty(), "starting town center exists for training")
	if town_center.is_empty():
		bridge.queue_free()
		return
	var before: int = bridge.Snapshot().size()
	bridge.Train(int(town_center["id"]), -1)
	# 训练走生产队列：入队后需等计时结束才出生。
	bridge.FastForward(60)
	check_true(bridge.Snapshot().size() > before, "queued villager is produced after training time")
	bridge.queue_free()


func _place_and_construct_via_bridge() -> void:
	var bridge := GameBridge.new()
	add_child(bridge)
	bridge.StartLocalMatch()
	var town_center := _find_entity(bridge, KIND_BUILDING, BUILDING_TYPE_TOWN_CENTER)
	check_true(not town_center.is_empty(), "starting town center exists for build tests")
	if town_center.is_empty():
		bridge.queue_free()
		return
	var center_x := int(town_center["x"])
	var center_y := int(town_center["y"])
	var idle_builder := _train_idle_villager(bridge)
	check_true(idle_builder >= 0, "a freshly trained villager is available for construction")
	var site := Vector2i(-1, -1)
	for radius in range(2, 13):
		for offset_y in range(-radius, radius + 1):
			for offset_x in range(-radius, radius + 1):
				if maxi(absi(offset_x), absi(offset_y)) != radius:
					continue
				var cell := Vector2i(center_x + offset_x, center_y + offset_y)
				if not bridge.CanPlaceBuilding(BUILDING_TYPE_HOUSE, cell.x, cell.y):
					continue
				if not _site_has_no_units(bridge, cell, 2, 2):
					continue
				site = cell
				break
			if site.x >= 0:
				break
		if site.x >= 0:
			break
	check_true(site.x >= 0, "a house site is available near the town center")
	if site.x < 0:
		bridge.queue_free()
		return
	var builder := bridge.NearestAvailableVillager(site.x, site.y)
	check_true(builder >= 0, "an available villager exists for construction")
	check_true(builder == idle_builder, "nearest available villager is the idle one, not a busy gatherer")
	bridge.PlaceBuilding(BUILDING_TYPE_HOUSE, site.x, site.y)
	bridge.FastForward(8)
	var foundation := {}
	for entity: Dictionary in bridge.Snapshot():
		if int(entity["team"]) != bridge.MyTeam or int(entity["kind"]) != KIND_BUILDING:
			continue
		if int(entity["building_type"]) != BUILDING_TYPE_HOUSE:
			continue
		if int(entity["building_state"]) != BUILDING_STATE_FOUNDATION:
			continue
		foundation = entity
		break
	check_true(not foundation.is_empty(), "placing a house spawns a foundation")
	if foundation.is_empty() or builder < 0:
		bridge.queue_free()
		return
	bridge.建造单位(PackedInt64Array([builder]), int(foundation["id"]), false)
	bridge.FastForward(8)
	var busy_builder := _entity_by_id(bridge, builder)
	check_true(
		int(busy_builder.get("moving", 0)) + int(busy_builder.get("constructing", 0)) >= 1,
		"builder is busy in snapshot after construction order")
	check_true(not bridge.IdleVillagerIds().has(builder), "busy builder is excluded from idle list")
	bridge.FastForward(1198)
	var completed := false
	for entity: Dictionary in bridge.Snapshot():
		if int(entity["id"]) != int(foundation["id"]):
			continue
		completed = int(entity["building_state"]) == BUILDING_STATE_COMPLETE
		break
	check_true(completed, "villager construction completes the placed house")
	bridge.queue_free()


func _market_endpoints_reach_lockstep() -> void:
	var bridge := GameBridge.new()
	add_child(bridge)
	bridge.StartBuildingShowcase()
	check_true(bridge.HasCompletedMarket, "showcase completes a market for the view team")
	var player := _my_player(bridge)
	check_true(player.has("market_wood"), "player state exposes market rates")
	check_true(not bridge.CanMarketBuy(0, 100), "buying without gold is blocked")
	var wood_before: int = player["wood"]
	var gold_before: int = player["gold"]
	var before: int = bridge.AcceptedCommands
	bridge.MarketSell(0, 100)
	bridge.FastForward(6)
	check_true(bridge.AcceptedCommands > before, "market sell reaches the lockstep queue")
	player = _my_player(bridge)
	check_true(int(player["wood"]) < wood_before, "market sell removes wood")
	check_true(int(player["gold"]) > gold_before, "market sell pays gold")
	bridge.queue_free()


func _market_buy_spends_gold_and_moves_rate() -> void:
	var bridge := GameBridge.new()
	add_child(bridge)
	bridge.StartBuildingShowcase()
	check_true(bridge.HasCompletedMarket, "showcase completes a market for buy tests")
	bridge.MarketSell(0, 200)
	bridge.FastForward(6)
	var gold_funded: int = _my_player(bridge)["gold"]
	check_true(gold_funded > 0, "selling wood funds gold for buying")
	var food_rate_before: int = bridge.MarketBaseRate(1)
	var food_before: int = _my_player(bridge)["food"]
	check_true(bridge.CanMarketBuy(1, 100), "buying is allowed with sufficient gold")
	var before: int = bridge.AcceptedCommands
	bridge.MarketBuy(1, 100)
	bridge.FastForward(6)
	check_true(bridge.AcceptedCommands > before, "market buy reaches the lockstep queue")
	var player := _my_player(bridge)
	check_true(int(player["gold"]) < gold_funded, "market buy spends gold")
	check_true(int(player["food"]) == food_before + 100, "market buy adds the bought resource")
	check_true(bridge.MarketBaseRate(1) > food_rate_before, "market buy raises the resource rate")
	bridge.queue_free()


func _tribute_endpoint_transfers_resource() -> void:
	var bridge := GameBridge.new()
	add_child(bridge)
	bridge.StartBuildingShowcase()
	var mine := _my_player(bridge)
	var other := _other_player(bridge)
	var mine_wood: int = mine["wood"]
	var other_wood: int = other["wood"]
	var target := int(other["team"])
	check_true(bridge.CanTribute(target, 0, 100), "tribute is allowed to another player")
	bridge.Tribute(target, 0, 100)
	bridge.FastForward(6)
	mine = _my_player(bridge)
	other = _other_player(bridge)
	check_true(int(other["wood"]) == other_wood + 70, "tribute adds wood to target after 30% fee")
	check_true(int(mine["wood"]) == mine_wood - 100, "tribute removes wood from sender")
	bridge.queue_free()


func _site_has_no_units(bridge: GameBridge, origin: Vector2i, width: int, height: int) -> bool:
	for entity: Dictionary in bridge.Snapshot():
		var kind := int(entity["kind"])
		if kind != KIND_UNIT and kind != KIND_VILLAGER:
			continue
		if int(entity["team"]) != bridge.MyTeam:
			continue
		var entity_x := int(entity["x"])
		var entity_y := int(entity["y"])
		if entity_x < origin.x or entity_x >= origin.x + width:
			continue
		if entity_y < origin.y or entity_y >= origin.y + height:
			continue
		return false
	return true


func _my_player(bridge: GameBridge) -> Dictionary:
	for player: Dictionary in bridge.PlayerStates():
		if int(player["team"]) == bridge.MyTeam:
			return player
	return {}


func _other_player(bridge: GameBridge) -> Dictionary:
	for player: Dictionary in bridge.PlayerStates():
		if int(player["team"]) != bridge.MyTeam:
			return player
	return {}


func _find_entity(bridge: GameBridge, kind: int, building_type: int = -1) -> Dictionary:
	for entity: Dictionary in bridge.Snapshot():
		if int(entity["team"]) != bridge.MyTeam:
			continue
		if int(entity["kind"]) != kind:
			continue
		if building_type >= 0 and int(entity["building_type"]) != building_type:
			continue
		return entity
	return {}


func _entity_by_id(bridge: GameBridge, id: int) -> Dictionary:
	for entity: Dictionary in bridge.Snapshot():
		if int(entity["id"]) == id:
			return entity
	return {}


func _train_idle_villager(bridge: GameBridge) -> int:
	var before := {}
	for entity: Dictionary in bridge.Snapshot():
		if int(entity["team"]) == bridge.MyTeam and int(entity["kind"]) == KIND_VILLAGER:
			before[int(entity["id"])] = true
	var town_center := _find_entity(bridge, KIND_BUILDING, BUILDING_TYPE_TOWN_CENTER)
	if town_center.is_empty():
		return -1
	bridge.Train(int(town_center["id"]), -1)
	bridge.FastForward(90)
	for entity: Dictionary in bridge.Snapshot():
		if int(entity["team"]) != bridge.MyTeam or int(entity["kind"]) != KIND_VILLAGER:
			continue
		var entity_id := int(entity["id"])
		if not before.has(entity_id):
			return entity_id
	return -1
