extends TestBase

const CSV_PATH := "res://presentation/localization.csv"
const ZH_PATH := "res://presentation/localization.zh.translation"
const EN_PATH := "res://presentation/localization.en.translation"


func run() -> void:
	var zh := load(ZH_PATH)
	var en := load(EN_PATH)
	check_true(zh is Translation, "zh translation resource loads")
	check_true(en is Translation, "en translation resource loads")
	check_csv_in_sync(zh, en)


func check_csv_in_sync(zh: Translation, en: Translation) -> void:
	var file := FileAccess.open(CSV_PATH, FileAccess.READ)
	check_true(file != null, "localization.csv opens")
	if file == null:
		return
	var headers := file.get_csv_line()
	check_true(headers.size() >= 3, "localization.csv has keys/zh/en columns")
	var seen := {}
	var rows := 0
	while not file.eof_reached():
		var columns := file.get_csv_line()
		if columns.size() < 3:
			continue
		var key := columns[0]
		if key.strip_edges().is_empty():
			continue
		rows += 1
		check_true(not seen.has(key), "localization.csv key is unique: %s" % key)
		seen[key] = true
		var zh_value := columns[1]
		var en_value := columns[2]
		check_eq_string(zh.get_message(key), zh_value, "zh translation matches csv: %s" % key)
		check_eq_string(en.get_message(key), en_value, "en translation matches csv: %s" % key)
		if not zh_value.strip_edges().is_empty():
			check_true(not en_value.strip_edges().is_empty(), "en translation is not empty for: %s" % key)
			check_true(not _contains_cjk(en_value), "en translation has no Chinese text for: %s" % key)
	file.close()
	check_true(rows > 0, "localization.csv has data rows")


func _contains_cjk(value: String) -> bool:
	for index in value.length():
		var code := value.unicode_at(index)
		if (code >= 0x4E00 and code <= 0x9FFF) \
				or (code >= 0x3400 and code <= 0x4DBF) \
				or (code >= 0x3000 and code <= 0x303F) \
				or (code >= 0xFF00 and code <= 0xFFEF):
			return true
	return false


func check_eq_string(actual: String, expected: String, message: String) -> void:
	checks += 1
	if actual != expected:
		failures += 1
		print("FAIL: %s (expected [%s], got [%s])" % [message, expected, actual])
