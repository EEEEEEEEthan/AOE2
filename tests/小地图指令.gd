extends TestBase

## 小地图交互自测：右键派发世界格坐标、左键仍跳转镜头、越界被夹到地图范围。


func run() -> void:
	_右键派发格坐标()
	_左键仍跳转镜头()
	_左键拖动连续跳转()
	_左键释放后停止跟随()
	_边缘越界被夹住()
	_地形纹理缓存按需重建()
	_地图模式切换使缓存失效()
	_军事视图突出军队淡化村民()
	_迷雾变化使缓存失效()


func _构造批次() -> Dictionary:
	return {
		"ids": PackedInt64Array([1]),
		"x": PackedFloat32Array([2.0]),
		"y": PackedFloat32Array([2.0]),
		"team": PackedInt32Array([0]),
		"kind": PackedInt32Array([0]),
		"count": 1,
	}


func _地形纹理缓存按需重建() -> void:
	var 小地图 := _新建地图()
	var 地形 := PackedInt32Array()
	地形.resize(200)
	地形[3] = 2
	小地图.set_terrain(地形)
	check_true(小地图._地形纹理脏, "设置地形后地形缓存失效")
	小地图._重建地形纹理()
	check_true(小地图._地形纹理 != null, "地形纹理已生成")
	check_eq(小地图._地形纹理.get_width(), 20, "地形纹理宽度等于地图宽")
	check_true(not 小地图._地形纹理脏, "重建后地形缓存脏标记清除")
	小地图.queue_free()


func _地图模式切换使缓存失效() -> void:
	var 小地图 := _新建地图()
	小地图._重建地形纹理()
	小地图._重建实体纹理()
	check_true(not 小地图._地形纹理脏 and not 小地图._实体纹理脏, "重建后两类缓存都干净")
	小地图.设置地图模式(Minimap.地图模式.经济)
	check_true(小地图._地形纹理脏 and 小地图._实体纹理脏, "切换地图模式使两类缓存失效")
	小地图.queue_free()


func _军事视图突出军队淡化村民() -> void:
	var 小地图 := _新建地图()
	小地图._kind_unit = 1
	小地图._kind_villager = 2
	小地图._my_team = 0
	小地图.设置地图模式(Minimap.地图模式.军事)
	check_true(小地图._实体颜色(0, 小地图._kind_unit, 0) == Minimap.己方军事色,
		"军事视图己方军队用绿色高亮")
	check_true(小地图._实体颜色(0, 小地图._kind_unit, 1) == Minimap.敌方军事色,
		"军事视图敌方军队用红色高亮")
	check_true(小地图._实体颜色(0, 小地图._kind_villager, 0) == Minimap.军事淡化色,
		"军事视图村民淡化")
	小地图.queue_free()


func _迷雾变化使缓存失效() -> void:
	var 小地图 := _新建地图()
	var 批次 := _构造批次()
	var 视野 := PackedByteArray()
	视野.resize(200)
	小地图.update_snapshot(批次, 视野, 0)
	check_true(小地图._地形纹理脏, "首个非空迷雾使地形缓存失效")
	小地图._重建地形纹理()
	check_true(not 小地图._地形纹理脏, "重建后地形缓存脏标记清除")
	小地图.update_snapshot(批次, 视野, 0)
	check_true(not 小地图._地形纹理脏, "迷雾未变不重建地形缓存")
	var 新视野 := 视野.duplicate()
	新视野[5] = 1
	小地图.update_snapshot(批次, 新视野, 0)
	check_true(小地图._地形纹理脏, "迷雾变化使地形缓存失效")
	小地图.queue_free()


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


func _拖动(控件: Minimap, 位置: Vector2) -> void:
	var 事件 := InputEventMouseMotion.new()
	事件.position = 位置
	控件._gui_input(事件)


func _松开(控件: Minimap, 按键: int, 位置: Vector2) -> void:
	var 事件 := InputEventMouseButton.new()
	事件.button_index = 按键
	事件.pressed = false
	事件.position = 位置
	控件._gui_input(事件)


func _左键拖动连续跳转() -> void:
	var 小地图 := _新建地图()
	var 收到: Array = []
	小地图.jump_requested.connect(func(位置: Vector2): 收到.append(位置))
	_点击(小地图, MOUSE_BUTTON_LEFT, Vector2(55, 25))
	_拖动(小地图, Vector2(65, 35))
	_拖动(小地图, Vector2(75, 45))
	check_eq(收到.size(), 3, "按住左键拖动每段位移都派发跳转")
	if 收到.size() == 3:
		check_true(absf(收到[2].x - 7.5) < 0.001 and absf(收到[2].y - 4.5) < 0.001,
			"拖动结束位置换算为世界格坐标")
	小地图.queue_free()


func _左键释放后停止跟随() -> void:
	var 小地图 := _新建地图()
	var 收到: Array = []
	小地图.jump_requested.connect(func(位置: Vector2): 收到.append(位置))
	_点击(小地图, MOUSE_BUTTON_LEFT, Vector2(55, 25))
	_松开(小地图, MOUSE_BUTTON_LEFT, Vector2(55, 25))
	_拖动(小地图, Vector2(85, 55))
	var 点击次数 := 收到.size()
	check_eq(点击次数, 1, "左键释放后拖动不再持续跳转")
	小地图.queue_free()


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
