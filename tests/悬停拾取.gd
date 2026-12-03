extends TestBase

const 单位类别 := 0
const 建筑类别 := 8


func run() -> void:
	_候选不随实体总数线性增长()
	_建筑按占地登记()
	_悬停缓存命中判定()


## 千单位口径：远端实体再多也不进入查询点附近的候选集，拾取开销与全图实体总数解耦。
func _候选不随实体总数线性增长() -> void:
	var 目标类别 := [单位类别, 建筑类别]
	var 少量 := _构造批次(
		[1, 2, 3], [5.0, 5.2, 4.8], [5.0, 5.0, 5.1],
		[单位类别, 单位类别, 单位类别], [1, 1, 1], [1, 1, 1])
	var 索引少量 := 拾取索引.new()
	索引少量.重建(少量, 目标类别, 建筑类别)
	var 期望 := 索引少量.候选(5.0, 5.0, 6.0).size()
	check_true(期望 >= 1, "查询点附近的单位能被索引到")

	var ids: Array = [1, 2, 3]
	var xs: Array = [5.0, 5.2, 4.8]
	var ys: Array = [5.0, 5.0, 5.1]
	var kinds: Array = [单位类别, 单位类别, 单位类别]
	var widths: Array = [1, 1, 1]
	var heights: Array = [1, 1, 1]
	for 序号 in 4000:
		ids.append(100 + 序号)
		xs.append(1000.0 + float(序号 % 100))
		ys.append(1000.0 + float(序号 / 100))
		kinds.append(单位类别)
		widths.append(1)
		heights.append(1)
	var 大量 := _构造批次(ids, xs, ys, kinds, widths, heights)
	var 索引大量 := 拾取索引.new()
	索引大量.重建(大量, 目标类别, 建筑类别)
	var 起始 := Time.get_ticks_usec()
	var 命中 := 索引大量.候选(5.0, 5.0, 6.0)
	var 耗时微秒 := Time.get_ticks_usec() - 起始
	print("PICK_INDEX_BENCH entities=%d candidates=%d query_us=%d" % [大量.数量(), 命中.size(), 耗时微秒])
	check_eq(命中.size(), 期望, "四千个远端单位不增加查询点的候选数")
	check_true(命中.size() < 20, "候选数只与查询点附近的实体数相关")


## 建筑按占地中心与 footprint 登记：远边仍能命中，远离则不命中。
func _建筑按占地登记() -> void:
	var 批次 := _构造批次([7], [10.0], [10.0], [建筑类别], [4], [4])
	var 索引 := 拾取索引.new()
	索引.重建(批次, [单位类别, 建筑类别], 建筑类别)
	check_eq(索引.登记数量(), 1, "建筑进入拾取索引")
	check_true(索引.候选(11.5, 11.5, 1.0).has(0), "建筑中心附近命中")
	check_true(索引.候选(14.0, 14.0, 3.0).has(0), "建筑远边按 footprint 命中")
	check_eq(索引.候选(11.5, 11.5, 1.0).count(0), 1, "同一建筑在候选里只出现一次")
	check_true(not 索引.候选(30.0, 30.0, 3.0).has(0), "远离建筑不命中")


## 帧级缓存：只有鼠标、相机、选择、待命、快照全部不变才回用结果。
func _悬停缓存命中判定() -> void:
	var 缓存 := 悬停缓存.new()
	var 相机 := Transform3D(Basis(), Vector3(1, 2, 3))
	check_true(not 缓存.命中(Vector2(1, 1), 相机, 14.0, 0, 0, 0), "未记录时缓存不命中")
	缓存.记录(Vector2(1, 1), 相机, 14.0, 0, 0, 0)
	check_true(缓存.命中(Vector2(1, 1), 相机, 14.0, 0, 0, 0), "输入完全相同回用缓存")
	check_true(not 缓存.命中(Vector2(1, 2), 相机, 14.0, 0, 0, 0), "鼠标移动使缓存失效")
	check_true(not 缓存.命中(Vector2(1, 1), 相机, 15.0, 0, 0, 0), "缩放使缓存失效")
	check_true(not 缓存.命中(Vector2(1, 1), 相机, 14.0, 1, 0, 0), "选择变化使缓存失效")
	check_true(not 缓存.命中(Vector2(1, 1), 相机, 14.0, 0, 2, 0), "待命动作变化使缓存失效")
	check_true(not 缓存.命中(Vector2(1, 1), 相机, 14.0, 0, 0, 1), "快照变化使缓存失效")
	缓存.失效()
	check_true(not 缓存.命中(Vector2(1, 1), 相机, 14.0, 0, 0, 0), "显式失效后不再命中")


func _构造批次(
		ids: Array, xs: Array, ys: Array, kinds: Array,
		widths: Array, heights: Array) -> 实体列:
	var teams := PackedInt32Array()
	teams.resize(ids.size())
	var 批次 := {
		"count": ids.size(),
		"ids": PackedInt64Array(ids),
		"x": PackedFloat32Array(xs),
		"y": PackedFloat32Array(ys),
		"team": teams,
		"kind": PackedInt32Array(kinds),
		"width": PackedInt32Array(widths),
		"height": PackedInt32Array(heights),
	}
	var 列 := 实体列.new()
	列.设置批次(批次)
	return 列
