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
	check(menu.get_node("%StandardGameButton") is Button, "menu offers standard game")
	check(menu.get_node("%CampaignButton") is Button, "menu offers campaign")
	check(menu.get_node("%MapEditorButton") is Button, "menu offers map editor")
	check(menu.get_node("%CustomMapButton") is Button, "menu offers custom map")
	check(menu.get_node("%CustomMapDialog") is FileDialog, "menu offers a map file picker")
	check(menu.get_node("%QuitButton") is Button, "menu offers quit")
	check(menu.get_node("%TechTreeButton") is Button, "menu offers tech tree")
	for child in menu.get_children():
		check(not child.has_method("StartLocalMatch"), "menu does not auto-create a match bridge")
	menu.call("_on_tech_tree_pressed")
	var tech_tree: Variant = menu.get_node_or_null("TechTree")
	check_true(tech_tree is TechTree, "menu opens the tech tree scene")
	if tech_tree is TechTree:
		check_true(tech_tree.visible, "tech tree is shown after opening")
		var civ_select := tech_tree.get_node("Frame/Margin/Content/TopBar/CivSelect") as OptionButton
		check_true(civ_select != null and civ_select.item_count >= 2,
				"tech tree lists civilizations from the catalog")
		tech_tree.call("_on_close_pressed")
		check_true(not tech_tree.visible, "tech tree hides after close")
	menu.queue_free()

	var campaign_scene := load(CAMPAIGN_SCENE) as PackedScene
	check(campaign_scene != null, "campaign scene loads")
	if campaign_scene != null:
		var campaign := campaign_scene.instantiate()
		add_child(campaign)
		check(campaign.get_node("%TutorialButton") is Button, "campaign offers the tutorial")
		check(campaign.get_node("%BackButton") is Button, "campaign returns to the menu")
		campaign.queue_free()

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
	var pause_menu: Node = match_root.get_node("Hud/PauseMenu")
	check_true(pause_menu.get_node("%RestartButton") is Button, "pause menu offers restart")
	match_root.queue_free()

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
					"ResourcesRow/ResourcesOption", "AgeRow/AgeOption"]:
				check(content.get_node_or_null(option_name) is OptionButton,
						"match setup dialog exposes %s" % option_name)
			check(content.get_node_or_null("SeedRow/SeedEdit") is LineEdit,
					"match setup dialog exposes a seed field")
			var victory := content.get_node_or_null("VictoryRow/VictoryOption") as OptionButton
			check_true(victory != null and victory.item_count == 4,
					"victory options only keep reachable conditions")
			var civ_rows := content.get_node_or_null("CivRows")
			check(civ_rows != null and civ_rows.get_child_count() >= 2,
					"match setup dialog lists every player slot")
		dialog.queue_free()

	var editor_scene := load(MAP_EDITOR_SCENE) as PackedScene
	var editor := editor_scene.instantiate()
	add_child(editor)
	check(editor.get_node("%MainMenuButton") is Button, "map editor returns to the menu")
	editor.queue_free()
