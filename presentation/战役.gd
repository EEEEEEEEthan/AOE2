extends Control

const MAIN_MENU_SCENE := "res://presentation/main_menu.tscn"
const LOADING_SCENE := "res://presentation/loading.tscn"
const TUTORIAL_ID := "tutorial_valley"


func _on_tutorial_pressed() -> void:
	MatchSetup.reset_config()
	MatchSetup.config["tutorial_id"] = TUTORIAL_ID
	MatchSetup.config["map_name"] = "新手教程"
	MatchSetup.config["ai_difficulty"] = -1
	get_tree().change_scene_to_file(LOADING_SCENE)


func _on_back_pressed() -> void:
	get_tree().change_scene_to_file(MAIN_MENU_SCENE)
