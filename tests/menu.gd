extends TestBase

const MENU_SCENE := "res://presentation/main_menu.tscn"
const MATCH_SCENE := "res://presentation/main.tscn"
const MAP_EDITOR_SCENE := "res://tools/map_editor.tscn"
const MATCH_SETUP_DIALOG_SCENE := "res://presentation/match_setup_dialog.tscn"
const CAMPAIGN_SCENE := "res://presentation/战役.tscn"


func run() -> void:
	check(str(ProjectSettings.get_setting("application/run/main_scene")) == MENU_SCENE,
			"main scene is the menu")
	var menu_scene := load(MENU_SCENE) as PackedScene
	check(menu_scene != null, "menu scene loads")
	var menu := menu_scene.instantiate()
	add_child(menu)
	check(menu is Control, "menu root is a control")

	var main_page: Control = menu.get_node("%MainPage")
	var single_player_page: Control = menu.get_node("%SinglePlayerPage")
	var learn_page: Control = menu.get_node("%LearnPage")
	check_true(main_page.visible, "main page is shown first")
	check_true(not single_player_page.visible, "single player page is hidden first")
	check_true(not learn_page.visible, "learn page is hidden first")

	check(menu.get_node("%SinglePlayerButton") is Button, "main menu offers single player")
	check(menu.get_node("%MultiplayerButton") is Button, "main menu offers multiplayer")
	check(menu.get_node("%LearnButton") is Button, "main menu offers learn")
	check(menu.get_node("%MapEditorButton") is Button, "main menu offers map editor")
	check(menu.get_node("%OptionsButton") is Button, "main menu offers options")
	check(menu.get_node("%QuitButton") is Button, "main menu offers quit")
	check_true(menu.get_node_or_null("MainPage/Content/StandardGameButton") == null,
			"standard game is no longer a first level button")
	check_true(menu.get_node_or_null("MainPage/Content/CampaignButton") == null,
			"campaign is no longer a first level button")

	check(menu.get_node("%StandardGameButton") is Button, "single player page offers standard game")
	check(menu.get_node("%CampaignButton") is Button, "single player page offers campaign")
	check(menu.get_node("%LoadGameButton") is Button, "single player page offers load game")
	check(menu.get_node("%ReplayButton") is Button, "single player page offers replay")
	check(menu.get_node("%CustomMapButton") is Button, "single player page offers custom map")
	check(menu.get_node("%CustomMapDialog") is FileDialog, "single player page offers a map file picker")
	check(menu.get_node("SinglePlayerPage/Content/SinglePlayerBackButton") is Button,
			"single player page returns to main")

	check(menu.get_node("%TutorialButton") is Button, "learn page offers the tutorial")
	check(menu.get_node("%TechTreeButton") is Button, "learn page offers the tech tree")
	check(menu.get_node("%CivilopediaButton") is Button, "learn page offers the civilopedia")
	check(menu.get_node("LearnPage/Content/LearnBackButton") is Button, "learn page returns to main")

	menu.get_node("%SinglePlayerButton").pressed.emit()
	check_true(single_player_page.visible, "single player button opens the single player page")
	check_true(not main_page.visible, "main page hides while single player page is open")
	menu.get_node("SinglePlayerPage/Content/SinglePlayerBackButton").pressed.emit()
	check_true(main_page.visible, "single player back button returns to main")
	check_true(not single_player_page.visible, "single player page hides after back")

	menu.get_node("%LearnButton").pressed.emit()
	check_true(learn_page.visible, "learn button opens the learn page")
	menu.get_node("LearnPage/Content/LearnBackButton").pressed.emit()
	check_true(main_page.visible, "learn back button returns to main")

	for child in menu.get_children():
		check(not child.has_method("StartLocalMatch"), "menu does not auto-create a match bridge")
	menu.call("_on_tech_tree_pressed")
	var tech_tree: Variant = menu.get_node_or_null("科技树")
	check_true(tech_tree is 科技树, "menu opens the tech tree scene")
	if tech_tree is 科技树:
		check_true(tech_tree.visible, "tech tree is shown after opening")
		var civ_select := tech_tree.get_node("外框/边距/内容/顶栏/CivSelect") as OptionButton
		check_true(civ_select != null and civ_select.item_count >= 2,
				"tech tree lists civilizations from the catalog")
		if civ_select != null:
			check_eq(civ_select.item_count, 6, "tech tree lists only the six selectable civilizations")
			for item in civ_select.item_count:
				check_true(civ_select.get_item_text(item) != "通用" and civ_select.get_item_id(item) != 0,
						"tech tree hides the internal generic civilization")
		tech_tree.call("_当关闭按下")
		check_true(not tech_tree.visible, "tech tree hides after close")
	menu.call("_on_civilopedia_pressed")
	var civilopedia: Variant = menu.get_node_or_null("Civilopedia")
	check_true(civilopedia is 文明百科, "menu opens the civilopedia scene")
	if civilopedia is 文明百科:
		check_true(civilopedia.visible, "civilopedia is shown after opening")
		var civ_select := civilopedia.get_node("Frame/Margin/Content/TopBar/CivSelect") as OptionButton
		check_true(civ_select != null and civ_select.item_count >= 2,
				"civilopedia lists civilizations from the catalog")
		if civ_select != null:
			check_eq(civ_select.item_count, 6, "civilopedia lists only the six selectable civilizations")
			for item in civ_select.item_count:
				check_true(civ_select.get_item_text(item) != "通用" and civ_select.get_item_id(item) != 0,
						"civilopedia hides the internal generic civilization")
		civilopedia.call("_关闭")
		check_true(not civilopedia.visible, "civilopedia hides after close")
	menu.queue_free()

	var campaign_scene := load(CAMPAIGN_SCENE) as PackedScene
	check(campaign_scene != null, "campaign scene loads")
	if campaign_scene != null:
		var campaign := campaign_scene.instantiate()
		add_child(campaign)
		check_true(campaign.get_node_or_null("%TutorialButton") == null,
				"campaign scene no longer hides the tutorial")
		var 任务列表 := campaign.get_node_or_null("Margin/Content/Scroll/任务列表") as VBoxContainer
		check_true(任务列表 != null and 任务列表.get_child_count() > 0,
				"campaign scene lists at least one mission")
		check_true(campaign.get_node("Margin/Content/BackButton") is Button,
				"campaign returns to the menu")
		campaign.queue_free()

	MatchSetup.config["玩家颜色"] = PackedInt32Array([4, 6])
	PlayerColors.set_color(7, Color(1, 0, 1))
	var match_scene := load(MATCH_SCENE) as PackedScene
	var match_root := match_scene.instantiate()
	add_child(match_root)
	var bridge: Variant = match_root.get("bridge")
	check_true(bridge != null, "match scene creates a bridge")
	if bridge != null:
		check_true(bridge.HasSession, "direct match scene still starts a session")
		var restart: Dictionary = bridge.RestartConfig
		check_true(not restart.is_empty(), "local match exposes restart config")
		check_true(int(restart.get("player_count", 0)) >= 1, "restart config carries player count")
		check_true(int(restart.get("seed", 0)) != 0, "restart config carries seed")
		check(PlayerColors.color_of(0) == PlayerColors.DEFAULT_TEAMS[4]["color"],
				"match applies player 1 selected color")
		check(PlayerColors.color_of(1) == PlayerColors.DEFAULT_TEAMS[6]["color"],
				"match applies player 2 selected color")
		check(PlayerColors.color_of(7) == PlayerColors.DEFAULT_TEAMS[7]["color"],
				"old custom color is cleared at match start regardless of mode")
		var restart_colors: Variant = restart.get("玩家颜色", PackedInt32Array())
		check_true(restart_colors.size() == 2 and int(restart_colors[0]) == 4
				and int(restart_colors[1]) == 6,
				"restart config carries player colors")
		match_root.call("_写入重开配置")
		var stored: PackedInt32Array = MatchSetup.config.get("玩家颜色", PackedInt32Array())
		check_true(stored == PackedInt32Array([4, 6]),
				"restart keeps player colors in match setup config")
	var pause_menu: Node = match_root.get_node("Hud/PauseMenu")
	check_true(pause_menu.get_node("%RestartButton") is Button, "pause menu offers restart")
	match_root.queue_free()
	MatchSetup.config["玩家颜色"] = PackedInt32Array([0, 1, 2, 3, 4, 5, 6, 7])
	PlayerColors.set_color(3, Color(1, 0, 1))
	PlayerColors.重置自定义()
	check(PlayerColors.color_of(3) == PlayerColors.DEFAULT_TEAMS[3]["color"],
			"reset clears custom colors before the next match of either mode")

	var dialog_scene := load(MATCH_SETUP_DIALOG_SCENE) as PackedScene
	check(dialog_scene != null, "match setup dialog loads")
	if dialog_scene != null:
		var dialog := dialog_scene.instantiate()
		add_child(dialog)
		check(dialog is Control, "match setup dialog root is a control")
		check(dialog.get_node_or_null("Center") != null, "match setup dialog builds its panel")
		var content := dialog.get_node_or_null("Center/Panel/Margin/Content")
		check(content != null, "match setup dialog exposes its content")
		if content != null:
			for option_name in ["MapTypeRow/MapTypeOption", "MapSizeRow/MapSizeOption",
					"DifficultyRow/DifficultyOption", "VictoryRow/VictoryOption",
					"ResourcesRow/ResourcesOption", "AgeRow/AgeOption",
					"VisibilityRow/VisibilityOption", "游戏速度行/游戏速度选项"]:
				check(content.get_node_or_null(option_name) is OptionButton,
						"match setup dialog exposes %s" % option_name)
			var 游戏速度 := content.get_node_or_null("游戏速度行/游戏速度选项") as OptionButton
			check_true(游戏速度 != null and 游戏速度.item_count == SettingsStore.GAME_SPEED_LABELS.size(),
					"match setup dialog offers every game speed tier")
			check(content.get_node_or_null("SeedRow/SeedEdit") is LineEdit,
					"match setup dialog exposes a seed field")
			var victory := content.get_node_or_null("VictoryRow/VictoryOption") as OptionButton
			check_true(victory != null and victory.item_count == 5,
					"victory options only keep reachable conditions")
			var victory_names := []
			if victory != null:
				for index in victory.item_count:
					victory_names.append(victory.get_item_text(index))
			check_true(victory_names.has("圣物") and not victory_names.has("弑君"),
					"victory options expose relic and still hide regicide")
			var civ_rows := content.get_node_or_null("CivRows")
			check(civ_rows != null and civ_rows.get_child_count() >= 2,
					"match setup dialog lists every player slot")
			if civ_rows != null and civ_rows.get_child_count() >= 2:
				var first_row := civ_rows.get_child(0) as HBoxContainer
				var color_option := first_row.get_node_or_null("颜色选项") as OptionButton
				check_true(color_option != null and color_option.item_count == PlayerColors.DEFAULT_TEAMS.size(),
						"match setup dialog offers every player color")
				var second_row := civ_rows.get_child(1) as HBoxContainer
				var second_color := second_row.get_node_or_null("颜色选项") as OptionButton
				check_true(second_color != null, "second player slot also offers a color")
				if second_color != null:
					second_color.select(6)
					second_color.item_selected.emit(6)
				if 游戏速度 != null:
					游戏速度.select(3)
				var start := content.get_node_or_null("ButtonRow/StartButton") as Button
				check_true(start != null, "match setup dialog exposes the start button")
				if start != null:
					start.pressed.emit()
				check_eq(int(MatchSetup.config.get("game_speed", -1)), 3,
						"confirming the dialog writes the chosen game speed")
				var colors: PackedInt32Array = MatchSetup.config.get("玩家颜色", PackedInt32Array())
				check_true(colors.size() >= 2, "confirming the dialog writes player colors")
				check_eq(int(colors[1]) if colors.size() > 1 else -1, 6,
						"chosen color is stored per player slot")
				check_eq(int(colors[0]) if colors.size() > 0 else -1, 0,
						"unchanged player keeps its default color")
		dialog.queue_free()

	var editor_scene := load(MAP_EDITOR_SCENE) as PackedScene
	var editor := editor_scene.instantiate()
	add_child(editor)
	check(editor.get_node("%MainMenuButton") is Button, "map editor returns to the menu")
	editor.queue_free()
