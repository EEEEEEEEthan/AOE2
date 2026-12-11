extends RefCounted
## 命令卡编排：组合命令网格、热键、建造/训练/科技/行动各页对象，
## 只做组装、转发与命令页生成，不再承载具体按钮逻辑。

const 命令辅助脚本 = preload("res://presentation/hud命令辅助.gd")
const 命令网格脚本 = preload("res://presentation/hud命令网格.gd")
const 热键脚本 = preload("res://presentation/hud热键.gd")
const 建造页脚本 = preload("res://presentation/hud建造页.gd")
const 训练页脚本 = preload("res://presentation/hud训练页.gd")
const 科技页脚本 = preload("res://presentation/hud科技页.gd")
const 行动命令脚本 = preload("res://presentation/hud行动命令.gd")

var _hud
var _辅助
var _网格
var _热键
var _建造页
var _训练页
var _科技页
var _行动页

var 建造按钮: Array[Button]:
	get:
		return _建造页.建造按钮 if _建造页 != null else []
var 训练按钮: Array[Button]:
	get:
		return _训练页.训练按钮 if _训练页 != null else []
var 科技按钮: Array[Button]:
	get:
		return _科技页.科技按钮 if _科技页 != null else []
var 命令网格: GridContainer:
	get:
		return _网格.命令网格 if _网格 != null else null
var 当前页名称: String:
	get:
		return _网格.当前页名称 if _网格 != null else ""


func _init(hud) -> void:
	_hud = hud
	_辅助 = 命令辅助脚本.new(hud)
	_网格 = 命令网格脚本.new(hud, _辅助)
	_热键 = 热键脚本.new(hud)
	_建造页 = 建造页脚本.new(hud, _辅助)
	_训练页 = 训练页脚本.new(hud, _辅助, _网格, _热键)
	_科技页 = 科技页脚本.new(hud, _辅助, _网格, _热键)
	_行动页 = 行动命令脚本.new(hud, _辅助, _网格, _热键)


func 初始化() -> void:
	_网格.命令页提供者 = _生成命令页
	_网格.初始化()
	_热键.初始化()
	_建造页.收集按钮()
	_科技页.收集按钮()
	_行动页.收集按钮()
	_热键.刷新标签()
	_网格.更新命令页()


func _生成命令页() -> Array:
	var 页面: Array = []
	页面.append_array(_建造页.生成页())
	页面.append_array(_训练页.生成页())
	页面.append_array(_科技页.生成页())
	页面.append_array(_行动页.生成页())
	return 页面


func 更新命令页() -> void:
	_网格.更新命令页()


func 命令页可用(名称: String) -> bool:
	return _网格.命令页可用(名称)


func 翻到上一页() -> void:
	_网格.翻到上一页()


func 翻到下一页() -> void:
	_网格.翻到下一页()


func 更新建造按钮(player: Dictionary, selection: Array, my_team: int) -> void:
	_建造页.更新(player, selection, my_team)


func 更新训练按钮(player: Dictionary, selection: Array, my_team: int) -> void:
	_训练页.更新(player, selection, my_team)


func 更新研究按钮(player: Dictionary, selection: Array, my_team: int) -> void:
	_科技页.更新(player, selection, my_team)


func 更新运输卸载(selection: Array, my_team: int) -> void:
	_行动页.更新运输卸载(selection, my_team)


func 更新驻军放出(selection: Array, my_team: int) -> void:
	_行动页.更新驻军放出(selection, my_team)


func 更新城门按钮(selection: Array, my_team: int) -> void:
	_行动页.更新城门按钮(selection, my_team)


func 更新农田按钮(player: Dictionary, selection: Array, my_team: int) -> void:
	_行动页.更新农田按钮(player, selection, my_team)


func 更新行动按钮(selection: Array, my_team: int) -> void:
	_行动页.更新行动(selection, my_team)


func 应用建造提示() -> void:
	_建造页.应用提示()


func 应用单位提示() -> void:
	_训练页.应用提示()


func 刷新热键标签() -> void:
	_热键.刷新标签()


func 激活热键(action: String) -> bool:
	return _热键.激活(action)


func 设置放置提示(building_name: String) -> void:
	_行动页.设置放置提示(building_name)


func 设置命令提示(text: String) -> void:
	_行动页.设置命令提示(text)


func 清除放置提示() -> void:
	_行动页.清除放置提示()


func 请求卸载() -> void:
	_行动页.请求卸载()


func 请求放出驻军() -> void:
	_行动页.请求放出驻军()


func 请求城门(state: int) -> void:
	_行动页.请求城门(state)


func 请求重播() -> void:
	_行动页.请求重播()
