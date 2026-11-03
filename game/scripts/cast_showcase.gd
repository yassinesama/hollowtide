extends Node3D
# The cast showcase: a small green field, every character wandering, the Hero and the Armoured
# husk sparring in the ring in the middle, a high far camera, and a day and night switch.
#
# Keys: D day or night, O slow orbit on or off, Q and E turn the camera, mouse wheel or + and -
# zoom, F close look at the ring.
# Run with "-- --shots" to take the three screenshots into docs/screenshots and quit.

const ADV := "res://assets/kaykit-adventurers/"
const SKL := "res://assets/kaykit-skeletons/"
const HEX := "res://assets/kaykit-hexagon/"
const OUR_SIDE := Color(1.0, 0.86, 0.45)
const HOLLOW := Color(0.85, 0.6, 1.0)

const KNIGHT_PROPS := ["Rectangle_Shield", "Spike_Shield", "Badge_Shield", "1H_Sword_Offhand", "2H_Sword"]
const BARB_PROPS := ["Barbarian_Round_Shield", "1H_Axe_Offhand", "2H_Axe", "Mug"]

var CAST := [
	{name = "Hero", model = ADV + "Knight.fbx", hide = KNIGHT_PROPS, label_color = OUR_SIDE},
	{name = "Archer", model = ADV + "RogueHooded.fbx", label_color = OUR_SIDE,
		hide = ["Knife_Offhand", "Throwable", "Knife", "2H_Crossbow"],
		attach = [{bone = "chest", model = ADV + "quiver.fbx", offset = Vector3(0.0, 0.25, -0.45), rot = Vector3(0, 0, 25)}]},
	{name = "Mage", model = ADV + "Mage.fbx", label_color = OUR_SIDE,
		hide = ["Spellbook", "Spellbook_open", "1H_Wand"]},
	{name = "Builder", model = ADV + "Barbarian.fbx", label_color = OUR_SIDE, hide = BARB_PROPS,
		tint = Color(1.0, 0.62, 0.3), tint_parts = ["Body", "Cape", "Leg", "Hat"]},
	{name = "Farmer", model = ADV + "Barbarian.fbx", label_color = OUR_SIDE,
		hide = BARB_PROPS + ["1H_Axe", "Barbarian_Hat"],
		tint = Color(0.55, 1.0, 0.45), tint_parts = ["Body", "Cape", "Leg"]},
	{name = "Runner", model = SKL + "Skeleton_Minion.fbx", label_color = HOLLOW,
		walk = "Running_C", speed = 3.2},
	{name = "Armoured husk", model = SKL + "Skeleton_Warrior.fbx", label_color = HOLLOW, idle = "Idle_Combat",
		walk = "Walking_D_Skeletons", speed = 1.1,
		attach = [{bone = "handslot.r", model = SKL + "Skeleton_Blade.fbx"},
			{bone = "handslot.l", model = SKL + "Skeleton_Shield_Large_A.fbx"}]},
	{name = "Ice elemental", model = SKL + "Skeleton_Mage.fbx", label_color = HOLLOW,
		tint = Color(0.45, 0.75, 1.0), glow = Color(0.2, 0.5, 1.0), glow_energy = 0.5,
		attach = [{bone = "handslot.r", model = SKL + "Skeleton_Staff.fbx"}]},
	{name = "Fire elemental", model = SKL + "Skeleton_Mage.fbx", label_color = HOLLOW,
		tint = Color(1.0, 0.4, 0.25), glow = Color(1.0, 0.3, 0.05), glow_energy = 0.7,
		attach = [{bone = "handslot.r", model = SKL + "Skeleton_Staff.fbx"}]},
	{name = "Ghost", model = SKL + "Skeleton_Rogue.fbx", label_color = HOLLOW, alpha = 0.5,
		tint = Color(0.8, 0.95, 1.0), float = 0.45, walk = "Idle_B", idle = "Idle_B", speed = 1.0},
]

const HERO_MOVES := {
	attacks = ["1H_Melee_Attack_Slice_Diagonal", "1H_Melee_Attack_Chop", "1H_Melee_Attack_Stab"],
	hits = ["Hit_A", "Block_Hit", "Hit_B"], guard = "Blocking"}
const HUSK_MOVES := {
	attacks = ["1H_Melee_Attack_Chop", "1H_Melee_Attack_Slice_Horizontal"],
	hits = ["Block_Hit", "Hit_A", "Hit_B"], guard = "Idle_Combat"}

# Day and night colours.
const DAY := {sun = Color(1.0, 0.95, 0.85), sun_energy = 1.0, ambient = Color(0.62, 0.68, 0.8),
	ambient_energy = 0.35, sky = Color(0.45, 0.65, 0.9), ground = Color(0.3, 0.5, 0.2), sun_pitch = -55.0}
const NIGHT := {sun = Color(0.45, 0.55, 1.0), sun_energy = 0.7, ambient = Color(0.22, 0.27, 0.5),
	ambient_energy = 0.55, sky = Color(0.04, 0.05, 0.13), ground = Color(0.2, 0.32, 0.2), sun_pitch = -35.0}

var sun: DirectionalLight3D
var env: Environment
var ground_mat: StandardMaterial3D
var pivot: Node3D
var camera: Camera3D
var ring: Node3D
var night := 0.0
var _night_tween: Tween
var orbit := false
var close_look := false
var distance := 34.0
var pitch := 55.0
var yaw := 0.0
var _cam_target := Vector3.ZERO


func _ready() -> void:
	_build_world()
	_build_camera()
	_build_help()
	var outline := ShaderMaterial.new()
	outline.shader = load("res://scripts/outline.gdshader")
	var by_name := {}
	var i := 0
	for d in CAST:
		var c := CastMember.new()
		add_child(c)
		c.setup(d, outline, 100 + i)
		# Start everyone on the right half of the field, away from the yard lanes on the left.
		var ang := deg_to_rad(lerpf(-75.0, 75.0, float(i) / (CAST.size() - 1)))
		c.position = Vector3(cos(ang), 0, sin(ang)) * 9.0
		c.rotation.y = randf() * TAU
		by_name[d.name] = d
		i += 1
	# The sparring pair are two extra copies of the Hero and the Armoured husk.
	var hero := CastMember.new()
	add_child(hero)
	hero.setup(by_name["Hero"], outline, 900)
	var husk := CastMember.new()
	add_child(husk)
	husk.setup(by_name["Armoured husk"], outline, 901)
	ring.start(hero, HERO_MOVES, husk, HUSK_MOVES)
	ring.shake.connect(func(strength): _shake = maxf(_shake, strength))
	# The yard: one more Mage, Runner, Archer and Armoured husk, each standing in its lane.
	var yard_cast := []
	for spec in [["Mage", 910], ["Runner", 911], ["Archer", 912], ["Armoured husk", 913]]:
		var c := CastMember.new()
		add_child(c)
		c.setup(by_name[spec[0]], outline, spec[1])
		yard_cast.append(c)
	yard = Node3D.new()
	yard.set_script(load("res://scripts/combat_yard.gd"))
	add_child(yard)
	yard.start(yard_cast[0], yard_cast[1], yard_cast[2], yard_cast[3])
	_apply_light()
	_read_web_address()
	if "--shots" in OS.get_cmdline_user_args():
		_take_shots()


func _build_world() -> void:
	env = Environment.new()
	env.background_mode = Environment.BG_COLOR
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.tonemap_mode = Environment.TONE_MAPPER_FILMIC
	var we := WorldEnvironment.new()
	we.environment = env
	add_child(we)

	sun = DirectionalLight3D.new()
	sun.shadow_enabled = true
	sun.directional_shadow_max_distance = 80.0
	add_child(sun)

	var ground := MeshInstance3D.new()
	var plane := PlaneMesh.new()
	plane.size = Vector2(34, 34)
	ground.mesh = plane
	ground_mat = StandardMaterial3D.new()
	ground_mat.diffuse_mode = BaseMaterial3D.DIFFUSE_TOON
	ground_mat.specular_mode = BaseMaterial3D.SPECULAR_DISABLED
	ground_mat.roughness = 1.0
	ground.material_override = ground_mat
	add_child(ground)

	# The ring: a dirt disc with a stone rim.
	var dirt := MeshInstance3D.new()
	var disc := CylinderMesh.new()
	disc.top_radius = 3.2
	disc.bottom_radius = 3.2
	disc.height = 0.04
	dirt.mesh = disc
	var dirt_mat := StandardMaterial3D.new()
	dirt_mat.albedo_color = Color(0.45, 0.33, 0.2)
	dirt_mat.diffuse_mode = BaseMaterial3D.DIFFUSE_TOON
	dirt.material_override = dirt_mat
	dirt.position.y = 0.02
	add_child(dirt)
	var rim := MeshInstance3D.new()
	var torus := TorusMesh.new()
	torus.inner_radius = 3.1
	torus.outer_radius = 3.45
	rim.mesh = torus
	rim.scale = Vector3(1, 0.4, 1)
	var rim_mat := StandardMaterial3D.new()
	rim_mat.albedo_color = Color(0.45, 0.43, 0.42)
	rim_mat.diffuse_mode = BaseMaterial3D.DIFFUSE_TOON
	rim.material_override = rim_mat
	add_child(rim)

	ring = Node3D.new()
	ring.set_script(load("res://scripts/sparring_ring.gd"))
	add_child(ring)

	# Trees and rocks around the edge of the field, always in the same places.
	var rng := RandomNumberGenerator.new()
	rng.seed = 7
	var props := [HEX + "tree_single_A.gltf", HEX + "tree_single_B.gltf", HEX + "trees_A_medium.gltf",
		HEX + "rock_single_A.gltf", HEX + "rock_single_B.gltf"]
	for n in 46:
		var side := rng.randi_range(0, 3)
		var along := rng.randf_range(-16.0, 16.0)
		var depth := rng.randf_range(13.8, 16.5)
		var p := Vector3(along, 0, depth)
		match side:
			1: p = Vector3(along, 0, -depth)
			2: p = Vector3(depth, 0, along)
			3: p = Vector3(-depth, 0, along)
		var path: String = props[rng.randi_range(0, 2)] if rng.randf() < 0.8 else props[rng.randi_range(3, 4)]
		var prop: Node3D = (load(path) as PackedScene).instantiate()
		prop.position = p
		prop.rotation.y = rng.randf() * TAU
		prop.scale = Vector3.ONE * rng.randf_range(1.6, 2.4)
		add_child(prop)
	# A few trees inside the field so the wanderers walk between things.
	for p in [Vector3(10, 0, -2), Vector3(9, 0, 7), Vector3(7, 0, -9), Vector3(3, 0, 11)]:
		var tree: Node3D = (load(props[0]) as PackedScene).instantiate()
		tree.position = p
		tree.scale = Vector3.ONE * 2.0
		add_child(tree)


func _build_camera() -> void:
	pivot = Node3D.new()
	add_child(pivot)
	camera = Camera3D.new()
	camera.fov = 45.0
	pivot.add_child(camera)
	camera.current = true
	_place_camera()


func _build_help() -> void:
	var layer := CanvasLayer.new()
	add_child(layer)
	var help := Label.new()
	help.text = "D: day or night     O: slow orbit     Q E: turn     zoom: wheel, pinch, + -, or the buttons     look at: 1 field  2 ring  3 mage  4 archer  (F: next)"
	help.position = Vector2(16, 12)
	help.add_theme_color_override("font_color", Color.WHITE)
	help.add_theme_color_override("font_outline_color", Color(0.05, 0.04, 0.06))
	help.add_theme_constant_override("outline_size", 6)
	help.add_theme_font_size_override("font_size", 18)
	layer.add_child(help)
	# Two big round buttons in the bottom right corner: zoom in and zoom out.
	var box := VBoxContainer.new()
	box.anchor_left = 1.0
	box.anchor_right = 1.0
	box.anchor_top = 1.0
	box.anchor_bottom = 1.0
	box.offset_left = -84
	box.offset_top = -164
	box.offset_right = -20
	box.offset_bottom = -20
	box.add_theme_constant_override("separation", 12)
	layer.add_child(box)
	for spec in [["+", -1.0], ["-", 1.0]]:
		var b := Button.new()
		b.text = spec[0]
		b.custom_minimum_size = Vector2(64, 64)
		b.add_theme_font_size_override("font_size", 34)
		b.focus_mode = Control.FOCUS_NONE
		var step: float = spec[1]
		b.pressed.connect(func(): zoom_by(step * ZOOM_STEP))
		box.add_child(b)


# Zoom: the camera glides toward target_distance. Close up it also tilts down less, so you see
# the characters from the side instead of only their hats.
const ZOOM_MIN := 5.0
const ZOOM_MAX := 60.0
const ZOOM_STEP := 4.0
var target_distance := 34.0


func zoom_by(amount: float) -> void:
	# Bigger steps when far away, smaller steps when close, so zooming feels even.
	target_distance = clampf(target_distance + amount * target_distance / 20.0, ZOOM_MIN, ZOOM_MAX)


# Where the camera looks: the whole field, the ring, the mage lane, the archer lane.
const FOCUS := [[Vector3(0, 0, 0), 34.0], [Vector3(0, 0, 0), 11.0], [Vector3(-6.75, 0, 8), 11.0], [Vector3(-6.5, 0, -8), 11.0]]
var focus := 0
var yard: Node3D
var _shake := 0.0


# In the browser, the page address can set the start view, for hidden screenshots:
# index.html?view=3&night=1 starts close on the mage lane at night.
func _read_web_address() -> void:
	if not OS.has_feature("web"):
		return
	var query: String = str(JavaScriptBridge.eval("window.location.search"))
	for pair in query.trim_prefix("?").split("&"):
		var kv := pair.split("=")
		if kv.size() != 2:
			continue
		if kv[0] == "view":
			look_at_spot(clampi(int(kv[1]) - 1, 0, FOCUS.size() - 1))
			distance = target_distance
			pivot.position = FOCUS[focus][0]
		elif kv[0] == "night" and kv[1] == "1":
			night = 1.0
			_apply_light()
		elif kv[0] == "zoom":
			target_distance = clampf(float(kv[1]), ZOOM_MIN, ZOOM_MAX)
			distance = target_distance


func look_at_spot(i: int) -> void:
	focus = i
	target_distance = FOCUS[i][1]


func _place_camera() -> void:
	var closeness := inverse_lerp(ZOOM_MAX, ZOOM_MIN, distance)
	var p := deg_to_rad(lerpf(pitch, 28.0, closeness * closeness))
	pivot.position = pivot.position.lerp(FOCUS[focus][0], 0.08)
	pivot.rotation.y = yaw
	var jolt := Vector3(randf_range(-1, 1), randf_range(-1, 1), 0) * _shake * closeness
	camera.position = Vector3(0, sin(p) * distance, cos(p) * distance) + jolt
	camera.look_at(pivot.global_position + Vector3(0, lerpf(0.0, 1.0, closeness), 0))


func _process(delta: float) -> void:
	if orbit:
		yaw += 0.12 * delta
	if Input.is_key_pressed(KEY_Q):
		yaw -= 1.0 * delta
	if Input.is_key_pressed(KEY_E):
		yaw += 1.0 * delta
	if close_look != _was_close:
		_was_close = close_look
		look_at_spot(1 if close_look else 0)
	_shake = maxf(0.0, _shake - delta * 1.5)
	distance = lerpf(distance, target_distance, 1.0 - exp(-8.0 * delta))
	_place_camera()


var _was_close := false


func _unhandled_input(event: InputEvent) -> void:
	if event is InputEventKey and event.pressed:
		match event.keycode:
			KEY_D: if not event.echo: toggle_night()
			KEY_O: if not event.echo: orbit = not orbit
			KEY_F: if not event.echo: look_at_spot((focus + 1) % FOCUS.size())
			KEY_1: look_at_spot(0)
			KEY_2: look_at_spot(1)
			KEY_3: look_at_spot(2)
			KEY_4: look_at_spot(3)
			KEY_EQUAL, KEY_PLUS, KEY_KP_ADD: zoom_by(-ZOOM_STEP)
			KEY_MINUS, KEY_KP_SUBTRACT: zoom_by(ZOOM_STEP)
	if event is InputEventMouseButton and event.pressed:
		if event.button_index == MOUSE_BUTTON_WHEEL_UP:
			zoom_by(-ZOOM_STEP * 0.5 * maxf(event.factor, 1.0))
		elif event.button_index == MOUSE_BUTTON_WHEEL_DOWN:
			zoom_by(ZOOM_STEP * 0.5 * maxf(event.factor, 1.0))
	if event is InputEventMagnifyGesture:
		# Trackpad pinch: fingers apart (factor above 1) zooms in.
		target_distance = clampf(target_distance / event.factor, ZOOM_MIN, ZOOM_MAX)
	if event is InputEventPanGesture:
		# Two finger scroll on a trackpad.
		zoom_by(event.delta.y * 0.6)


func toggle_night() -> void:
	if _night_tween:
		_night_tween.kill()
	_night_tween = create_tween()
	_night_tween.tween_method(_set_night, night, 0.0 if night > 0.5 else 1.0, 2.0)


func _set_night(v: float) -> void:
	night = v
	_apply_light()


func _apply_light() -> void:
	sun.light_color = DAY.sun.lerp(NIGHT.sun, night)
	sun.light_energy = lerpf(DAY.sun_energy, NIGHT.sun_energy, night)
	sun.rotation_degrees = Vector3(lerpf(DAY.sun_pitch, NIGHT.sun_pitch, night), 35.0 + 60.0 * night, 0)
	env.ambient_light_color = DAY.ambient.lerp(NIGHT.ambient, night)
	env.ambient_light_energy = lerpf(DAY.ambient_energy, NIGHT.ambient_energy, night)
	env.background_color = DAY.sky.lerp(NIGHT.sky, night)
	ground_mat.albedo_color = DAY.ground.lerp(NIGHT.ground, night)


func _take_shots() -> void:
	var dir := ProjectSettings.globalize_path("res://docs/screenshots/")
	DirAccess.make_dir_recursive_absolute(dir)
	await get_tree().create_timer(4.0).timeout
	_shot(dir + "01-day.png")
	look_at_spot(1)
	await get_tree().create_timer(2.5).timeout
	await ring.shake
	await get_tree().create_timer(0.03).timeout
	_shot(dir + "02-fight.png")
	look_at_spot(0)
	target_distance = ZOOM_MIN
	await get_tree().create_timer(2.5).timeout
	_shot(dir + "04-zoomed-in.png")
	look_at_spot(2)
	await get_tree().create_timer(2.5).timeout
	await yard.fireball_hit
	await get_tree().create_timer(0.06).timeout
	_shot(dir + "05-fireball.png")
	look_at_spot(3)
	await get_tree().create_timer(2.5).timeout
	await yard.bolt_hit
	await get_tree().create_timer(0.03).timeout
	_shot(dir + "06-crossbow.png")
	look_at_spot(0)
	toggle_night()
	await get_tree().create_timer(3.5).timeout
	_shot(dir + "03-night.png")
	look_at_spot(2)
	await get_tree().create_timer(2.0).timeout
	await yard.fireball_hit
	await get_tree().create_timer(0.06).timeout
	_shot(dir + "07-fireball-night.png")
	get_tree().quit()


func _shot(path: String) -> void:
	await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png(path)
	print("screenshot saved: ", path)
