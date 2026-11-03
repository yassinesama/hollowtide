class_name CastMember
extends Node3D
# One character on the field. It loads a KayKit model, hides the props it should not carry,
# adds the props it should carry, recolours it, puts a name over its head, and then either
# wanders around on its own (wander = true) or is moved by someone else (the sparring ring).

const LOOPED := [
	"Idle", "Idle_B", "Idle_Combat", "Unarmed_Idle", "2H_Melee_Idle", "Blocking",
	"Walking_A", "Walking_B", "Walking_C", "Walking_D_Skeletons", "Walking_Backwards",
	"Running_A", "Running_B", "Running_C", "Running_Strafe_Left", "Running_Strafe_Right",
]

var def: Dictionary
var model: Node3D
var anim: AnimationPlayer
var skeleton: Skeleton3D
var label: Label3D
var current_anim := ""

var wander := true
var bounds := 12.5
var avoid_radius := 4.5
var speed := 1.5
var walk_anim := "Walking_A"
var idle_anim := "Idle"
var float_height := 0.0

# Places nobody wanders into: the ring in the middle and the two yard lanes. Centre and radius.
static var AVOID := [[Vector3.ZERO, 4.5]]

var _target := Vector3.ZERO
var _idle_left := 0.0
var _rng := RandomNumberGenerator.new()
var _time := 0.0


func setup(d: Dictionary, outline: Material, seed_value: int) -> void:
	def = d
	_rng.seed = seed_value
	_time = _rng.randf() * 10.0
	model = (load(d.model) as PackedScene).instantiate()
	add_child(model)
	model.scale = Vector3.ONE * d.get("scale", 1.0)
	anim = model.find_child("AnimationPlayer", true, false)
	skeleton = model.find_child("Skeleton3D", true, false)
	for n in LOOPED:
		if anim.has_animation(n):
			anim.get_animation(n).loop_mode = Animation.LOOP_LINEAR

	var hide_list: Array = d.get("hide", [])
	for c in skeleton.get_children():
		if c is BoneAttachment3D and String(c.name) in hide_list:
			c.visible = false
	for extra in d.get("attach", []):
		var ba := BoneAttachment3D.new()
		skeleton.add_child(ba)
		ba.bone_name = extra.bone
		var prop: Node3D = (load(extra.model) as PackedScene).instantiate()
		ba.add_child(prop)
		prop.position = extra.get("offset", Vector3.ZERO)
		prop.rotation_degrees = extra.get("rot", Vector3.ZERO)

	_restyle(d, outline)

	speed = d.get("speed", 1.5)
	walk_anim = d.get("walk", "Walking_A")
	idle_anim = d.get("idle", "Idle")
	float_height = d.get("float", 0.0)

	label = Label3D.new()
	label.text = d.name
	label.billboard = BaseMaterial3D.BILLBOARD_ENABLED
	label.no_depth_test = true
	label.fixed_size = true
	label.pixel_size = 0.0008
	label.font_size = 30
	label.outline_size = 10
	label.modulate = d.get("label_color", Color.WHITE)
	label.outline_modulate = Color(0.05, 0.04, 0.06)
	label.position = Vector3(0, d.get("label_h", 2.9) + float_height, 0)
	add_child(label)

	play(idle_anim)
	_idle_left = _rng.randf_range(0.2, 2.0)


func _restyle(d: Dictionary, outline: Material) -> void:
	# Toon shading on every mesh, a tint on the listed parts, transparency for the ghost,
	# a glow for the elementals, and a dark outline drawn as a second pass.
	var tint: Color = d.get("tint", Color.WHITE)
	var tint_parts: Array = d.get("tint_parts", [])
	var alpha: float = d.get("alpha", 1.0)
	var glow: Color = d.get("glow", Color.BLACK)
	for node in model.find_children("*", "MeshInstance3D", true, false):
		var mi: MeshInstance3D = node
		if mi.mesh == null:
			continue
		var tinted := tint_parts.is_empty()
		for part in tint_parts:
			if String(mi.name).contains(part):
				tinted = true
		for s in mi.mesh.get_surface_count():
			var src := mi.get_active_material(s)
			var mat: StandardMaterial3D = src.duplicate() if src is StandardMaterial3D else StandardMaterial3D.new()
			if tinted:
				mat.albedo_color = mat.albedo_color * tint
			mat.diffuse_mode = BaseMaterial3D.DIFFUSE_TOON
			mat.specular_mode = BaseMaterial3D.SPECULAR_DISABLED
			mat.metallic = 0.0
			mat.roughness = 1.0
			if glow != Color.BLACK and tinted:
				mat.emission_enabled = true
				mat.emission = glow
				mat.emission_energy_multiplier = d.get("glow_energy", 0.6)
			if alpha < 1.0:
				mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
				mat.albedo_color.a = alpha
			elif outline:
				mat.next_pass = outline
			mi.set_surface_override_material(s, mat)
			_mats.append({mat = mat, glow = mat.emission if mat.emission_enabled else Color.BLACK,
				energy = mat.emission_energy_multiplier})


# A quick white flash over the whole body, for the moment a hit lands.
var _mats := []
var _flash := 0.0


func flash() -> void:
	_flash = 1.0


func _update_flash(delta: float) -> void:
	if _flash <= 0.0:
		return
	_flash = maxf(0.0, _flash - delta * 6.0)
	for m in _mats:
		m.mat.emission_enabled = true
		m.mat.emission = m.glow.lerp(Color(1, 1, 1), _flash)
		m.mat.emission_energy_multiplier = lerpf(m.energy, 0.7, _flash)
		if _flash <= 0.0 and m.glow == Color.BLACK:
			m.mat.emission_enabled = false


# Freeze the animation for a split second (the "hit stop" that makes a blow feel heavy).
func hit_stop(seconds: float) -> void:
	anim.speed_scale = 0.0
	await get_tree().create_timer(seconds).timeout
	anim.speed_scale = 1.0


func play(anim_name: String, blend := 0.2, speed_scale := 1.0, restart := false) -> void:
	if anim_name == current_anim and not restart:
		return
	if anim_name == current_anim and restart:
		anim.seek(0.0, true)
		return
	if not anim.has_animation(anim_name):
		push_warning("%s has no animation %s" % [def.name, anim_name])
		return
	current_anim = anim_name
	anim.play(anim_name, blend, speed_scale)


func face(dir: Vector3, delta: float, sharpness := 10.0) -> void:
	dir.y = 0
	if dir.length_squared() < 0.0001:
		return
	var want := atan2(dir.x, dir.z)
	rotation.y = lerp_angle(rotation.y, want, 1.0 - exp(-sharpness * delta))


func _process(delta: float) -> void:
	_time += delta
	_update_flash(delta)
	if float_height > 0.0:
		model.position.y = float_height + sin(_time * 2.0) * 0.12
	if not wander:
		return
	if _idle_left > 0.0:
		_idle_left -= delta
		if _idle_left <= 0.0:
			_pick_target()
			play(walk_anim)
		return
	var to := _target - position
	to.y = 0
	var dist := to.length()
	if dist < 0.05:
		_idle_left = _rng.randf_range(1.0, 2.5)
		play(idle_anim)
		return
	position += to / dist * minf(speed * delta, dist)
	face(to, delta)


func _pick_target() -> void:
	# A random point on the field that is outside the ring and whose straight path does not
	# cut through the ring.
	for i in 40:
		var p := Vector3(_rng.randf_range(-bounds, bounds), 0, _rng.randf_range(-bounds, bounds))
		var blocked := false
		for zone in AVOID:
			var starts_inside: bool = (position - zone[0]).length() < zone[1]
			if (p - zone[0]).length() < zone[1]:
				blocked = true
			elif not starts_inside and _segment_distance_to_origin(position - zone[0], p - zone[0]) < zone[1] - 0.5:
				blocked = true
		if blocked:
			continue
		_target = p
		return
	_target = position.normalized() * (avoid_radius + 1.0) if position.length() > 0.1 else Vector3(avoid_radius + 1, 0, 0)


static func _segment_distance_to_origin(a: Vector3, b: Vector3) -> float:
	var ab := b - a
	var len2 := ab.length_squared()
	if len2 < 0.0001:
		return a.length()
	var t := clampf(-a.dot(ab) / len2, 0.0, 1.0)
	return (a + ab * t).length()
