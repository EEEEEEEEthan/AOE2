extends TestBase

const OPTIONS_SCENE := "res://presentation/options.tscn"
const CAMERA_ACTIONS := [
	"camera_pan_forward", "camera_pan_back", "camera_pan_left",
	"camera_pan_right", "camera_zoom_in", "camera_zoom_out", "camera_drag_pan",
]


func run() -> void:
	var store := get_node("/root/Settings") as SettingsStore
	check_true(store != null, "settings autoload exists")
	if store == null:
		return
	_check_input_map(store)
	_check_command_hotkeys(store)
	_check_conflict(store)
	_check_persistence(store)
	_check_default_difficulty(store)
	_检查默认游戏速度(store)
	_检查血条(store)
	_check_options_scene(store)
	_check_locale(store)
	_check_instantiated_refresh(store)
	store.reset_defaults()
	store.apply()
	store.save()
	MatchSetup.reset_config()


func _check_input_map(store: SettingsStore) -> void:
	store.apply()
	for action: String in CAMERA_ACTIONS:
		check_true(InputMap.has_action(action), "InputMap registers %s" % action)
		check_true(InputMap.action_get_events(action).size() > 0, "%s has a default binding" % action)


## 命令热键必须进入 InputMap 且避开镜头与编队数字，按钮与设置页共用同一绑定表。
func _check_command_hotkeys(store: SettingsStore) -> void:
	var command_actions: Array = store.command_action_definitions()
	check_true(command_actions.size() >= 42, "build/train/research/command hotkeys are defined")
	var commands := {}
	for definition: Dictionary in command_actions:
		commands[str(definition["action"])] = definition
	for action: String in ["build_2", "train_1", "age_up_1", "research_0", "formation_4", "command_stop", "command_attack_ground"]:
		check_true(commands.has(action), "hotkey action %s is defined" % action)
		check_true(InputMap.has_action(action), "InputMap registers %s" % action)
		check_true(InputMap.action_get_events(action).size() > 0, "%s has a default binding" % action)
	check_true(store.primary_binding_label("build_2") == "E", "house build hotkey defaults to E")
	check_true(store.primary_binding_label("build_4") == "T", "stone wall hotkey defaults to T")
	check_true(store.primary_binding_label("command_attack_ground") == "M", "attack ground hotkey defaults to M")


func _check_conflict(store: SettingsStore) -> void:
	var forward: Dictionary = {"type": "key", "keycode": KEY_W}
	check_true(store.binding_conflict("camera_pan_back", forward) != "",
			"W is reported as a conflict for camera_pan_back")
	var free_binding: Dictionary = {"type": "key", "keycode": KEY_KP_9}
	check(store.binding_conflict("camera_pan_back", free_binding) == "",
			"an unused key is not a conflict")
	check_true(store.binding_conflict("build_2", {"type": "key", "keycode": KEY_Q}) != "",
			"build hotkeys participate in conflict detection")
	check_true(store.binding_conflict("camera_pan_back", {"type": "mouse", "button": MOUSE_BUTTON_WHEEL_UP}) != "",
			"wheel-up conflicts with the zoom-in action")


func _check_persistence(store: SettingsStore) -> void:
	store.set_value(SettingsStore.SECTION_DISPLAY, "vsync", 0)
	store.set_value(SettingsStore.SECTION_AUDIO, "master", 35)
	store.set_bindings("camera_pan_forward", [{"type": "key", "keycode": KEY_Q}])
	store.save()
	store.reload()
	check_eq(int(store.value(SettingsStore.SECTION_DISPLAY, "vsync")), 0,
			"display setting survives a save/reload")
	check_eq(int(store.value(SettingsStore.SECTION_AUDIO, "master")), 35,
			"audio setting survives a save/reload")
	var bindings := store.bindings_for("camera_pan_forward")
	check_eq(bindings.size(), 1, "rebinding keeps a single key")
	check_eq(int(bindings[0]["keycode"]), KEY_Q, "rebound key survives a save/reload")
	store.apply()
	var events := InputMap.action_get_events("camera_pan_forward")
	check_eq(events.size(), 1, "apply pushes the rebound key into InputMap")
	if events.size() == 1:
		check_eq(int((events[0] as InputEventKey).physical_keycode), KEY_Q,
				"InputMap event matches the rebound key")
	store.set_value(SettingsStore.SECTION_GAME, "edge_scroll", false)
	store.save()
	store.reload()
	check(not bool(store.value(SettingsStore.SECTION_GAME, "edge_scroll")),
			"edge scroll toggle survives a save/reload")
	store.set_value(SettingsStore.SECTION_GAME, "edge_scroll", true)
	store.set_value(SettingsStore.SECTION_GAME, "scroll_speed", 150)
	store.save()
	store.reload()
	check_eq(int(store.value(SettingsStore.SECTION_GAME, "scroll_speed")), 150,
			"scroll speed survives a save/reload")
	store.set_value(SettingsStore.SECTION_GAME, "scroll_speed", 100)


func _check_default_difficulty(store: SettingsStore) -> void:
	store.set_value(SettingsStore.SECTION_GAME, "difficulty", 2)
	MatchSetup.reset_config()
	check_eq(int(MatchSetup.config["ai_difficulty"]), 2,
			"new match uses the configured default difficulty")
	store.set_value(SettingsStore.SECTION_GAME, "difficulty", 0)
	MatchSetup.reset_config()
	check_eq(int(MatchSetup.config["ai_difficulty"]), 0,
			"default difficulty follows the settings index")
	store.set_value(SettingsStore.SECTION_GAME, "difficulty", 4)
	MatchSetup.reset_config()
	check_eq(int(MatchSetup.config["ai_difficulty"]), 4,
			"hardest difficulty index passes through the five-tier range")
	check_eq(SettingsStore.DIFFICULTY_LABELS.size(), 5,
			"difficulty selector offers five tiers")


func _检查默认游戏速度(store: SettingsStore) -> void:
	store.set_value(SettingsStore.SECTION_GAME, "game_speed", 3)
	MatchSetup.reset_config()
	check_eq(int(MatchSetup.config["game_speed"]), 3,
			"new match uses the configured default game speed")
	check_eq(MatchSetup.游戏速度下标(), 3,
			"match setup exposes the default speed index")
	store.set_value(SettingsStore.SECTION_GAME, "game_speed", 0)
	MatchSetup.reset_config()
	check_eq(int(MatchSetup.config["game_speed"]), 0,
			"default game speed follows the settings index")
	MatchSetup.config["game_speed"] = 99
	check_eq(MatchSetup.游戏速度下标(), SettingsStore.GAME_SPEED_LABELS.size() - 1,
			"out-of-range match speed clamps to the last tier")
	check_eq(MatchSetup.全局默认游戏速度下标(), 0,
			"global default speed ignores the per-match override")
	store.set_value(SettingsStore.SECTION_GAME, "game_speed", 1)
	MatchSetup.reset_config()


func _检查血条(store: SettingsStore) -> void:
	store.reset_defaults()
	check_eq(int(store.value(SettingsStore.SECTION_GAME, "血条")), 1,
			"health bars default to damaged-or-selected")
	store.set_value(SettingsStore.SECTION_GAME, "血条", 0)
	store.save()
	store.reload()
	check_eq(int(store.value(SettingsStore.SECTION_GAME, "血条")), 0,
			"always-show health bars survives a save/reload")
	store.set_value(SettingsStore.SECTION_GAME, "血条", 2)
	store.save()
	store.reload()
	check_eq(int(store.value(SettingsStore.SECTION_GAME, "血条")), 2,
			"health bars off survives a save/reload")
	var overlay := UnitOverlay.new()
	overlay._设置 = store
	check_eq(overlay._读取血条档位(), 2, "unit overlay reads the configured health bar mode")
	store.set_value(SettingsStore.SECTION_GAME, "血条", 0)
	check_eq(overlay._读取血条档位(), 0, "unit overlay follows a health bar mode change")
	overlay.free()
	store.set_value(SettingsStore.SECTION_GAME, "血条", 1)


func _check_options_scene(store: SettingsStore) -> void:
	var scene := load(OPTIONS_SCENE) as PackedScene
	check_true(scene != null, "options scene loads")
	if scene == null:
		return
	var options: Control = scene.instantiate()
	add_child(options)
	var tabs := options.get_node("Center/Panel/Margin/Content/TabContainer") as TabContainer
	check_true(tabs != null, "options exposes a tab container")
	if tabs != null:
		check_eq(tabs.get_tab_count(), 4, "options has four tabs")
		check(tabs.get_tab_title(0) == "画面", "first tab is display")
		check(tabs.get_tab_title(1) == "音频", "second tab is audio")
		check(tabs.get_tab_title(2) == "游戏", "third tab is game")
		check(tabs.get_tab_title(3) == "快捷键", "fourth tab is keyboard")
	check_true(options.get_node("Center/Panel/Margin/Content/ButtonRow/ApplyButton") is Button,
			"options has an apply button")
	check_true(options.get_node("Center/Panel/Margin/Content/ButtonRow/CancelButton") is Button,
			"options has a cancel button")
	check_true(options.get_node("Center/Panel/Margin/Content/ButtonRow/ResetButton") is Button,
			"options has a reset button")
	var 血条选项控件 := options.find_child("血条选项", true, false) as OptionButton
	check_true(血条选项控件 != null, "options exposes a health bar selector")
	if 血条选项控件 != null:
		check_eq(血条选项控件.item_count, 3, "health bar selector offers three modes")
	var locale_option := options.find_child("LocaleOption", true, false) as OptionButton
	check_true(locale_option != null, "options exposes a language selector")
	if locale_option != null:
		check_eq(locale_option.item_count, 2, "language selector lists Chinese and English")
		locale_option.item_selected.emit(1)
		check(store.locale() == "en", "selecting English in options switches the locale")
		locale_option.item_selected.emit(0)
		check(store.locale() == "zh", "selecting Chinese in options restores the locale")
	options.queue_free()


func _check_locale(store: SettingsStore) -> void:
	store.reset_defaults()
	store.apply()
	check(store.locale() == "zh", "default locale is Chinese")
	check(TranslationServer.get_locale() == "zh", "translation server starts in Chinese")
	store.set_locale("en")
	check(store.locale() == "en", "switching locale updates the store")
	check(TranslationServer.get_locale() == "en", "switching locale updates the translation server")
	check(tr("选项") == "Options", "English translation is registered")
	store.save()
	store.reload()
	store.apply()
	check(store.locale() == "en", "selected locale survives a save/reload")
	check(TranslationServer.get_locale() == "en", "reloaded locale is applied to the translation server")
	store.set_locale("zh")
	check(tr("选项") == "选项", "Chinese falls back to the source text")
	check(TranslationServer.get_locale() == "zh", "switching back restores Chinese")


func _check_instantiated_refresh(store: SettingsStore) -> void:
	store.set_locale("en")
	var scene := load(OPTIONS_SCENE) as PackedScene
	check_true(scene != null, "options scene loads for refresh test")
	if scene == null:
		return
	var options: Control = scene.instantiate()
	add_child(options)
	var title := options.get_node("Center/Panel/Margin/Content/Title") as Label
	check_true(title != null, "options title exists")
	if title != null:
		check(title.text == "Options", "instantiated title is built in English")
	var tabs := options.get_node("Center/Panel/Margin/Content/TabContainer") as TabContainer
	check(tabs.get_tab_title(0) == "Display", "instantiated tab title is built in English")
	store.set_locale("zh")
	if title != null:
		check(title.text == "选项", "instantiated title refreshes when switching to Chinese")
	check(tabs.get_tab_title(0) == "画面", "instantiated tab title refreshes when switching to Chinese")
	options.queue_free()
