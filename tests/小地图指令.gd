extends TestBase

## 小地图交互自测：右键派发世界格坐标、左键仍跳转镜头、越界被夹到地图范围。


func run() -> void:
	_右键派发格坐标()
	_左键仍跳转镜头()
	_边缘越界被夹住()


func _新建地图() -> Minimap:
	var 小地图 := Minimap.new()
	小地图.size = Vector2(200, 100)
	小地图.set_map_size(20, 10)
	add_child(小地图)
	return 小地图


func _点击(控件: Minimap, 按键: int, 位置: Vector2) -> void:
	var 事件 := InputEventMouseButton.new()
	事件.button_index = 按键
	事件.pressed = true
	事件.position = 位置
	控件._gui_input(事件)


func _右键派发格坐标() -> void:
	var 小地图 := _新建地图()
	var 收到: Array = []
	小地图.order_requested.connect(func(位置: Vector2): 收到.append(位置))
	_点击(小地图, MOUSE_BUTTON_RIGHT, Vector2(55, 25))
	check_eq(收到.size(), 1, "小地图右键派发一次指令")
	if 收到.size() == 1:
		check_true(absf(收到[0].x - 5.5) < 0.001 and absf(收到[0].y - 2.5) < 0.001,
			"右键换算为世界格坐标")
	小地图.queue_free()


func _左键仍跳转镜头() -> void:
	var 小地图 := _新建地图()
	var 收到: Array = []
	小地图.jump_requested.connect(func(位置: Vector2): 收到.append(位置))
	_点击(小地图, MOUSE_BUTTON_LEFT, Vector2(105, 65))
	check_eq(收到.size(), 1, "小地图左键派发一次镜头跳转")
	if 收到.size() == 1:
		check_true(absf(收到[0].x - 10.5) < 0.001 and absf(收到[0].y - 6.5) < 0.001,
			"左键换算为世界格坐标")
	小地图.queue_free()


func _边缘越界被夹住() -> void:
	var 小地图 := _新建地图()
	var 左上 := 小地图._局部转格子(Vector2(-5, -5))
	check_true(左上 == Vector2.ZERO, "左上越界夹到原点")
	var 右下 := 小地图._局部转格子(Vector2(999, 999))
	check_true(absf(右下.x - 20.0) < 0.001 and absf(右下.y - 10.0) < 0.001,
		"右下越界夹到地图边界")
	小地图.queue_free()
