class_name Effects
extends RefCounted
# Small hand made effects shared by the yard and the ring: glowing puffs, a fireball with its own
# light, a crossbow bolt flying in an arc, and a glowing trail behind a sword. Built from plain
# spheres and one ribbon mesh, no particle system, so the Unity version can copy it one for one.


# Flat, unlit colour. "additive" adds light on top of what is behind (a bright glow that goes
# white on a bright background); without it the colour simply covers what is behind, so fire stays
# orange even on sunny grass.
static func glow_material(color: Color, additive := false) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.blend_mode = BaseMaterial3D.BLEND_MODE_ADD if additive else BaseMaterial3D.BLEND_MODE_MIX
	m.albedo_color = color
	m.no_depth_test = false
	return m


# A burst of glowing balls that fly out, slow down, shrink and fade. Used for explosions and sparks.
class Puff:
	extends Node3D
	var balls := []
	var life := 0.6
	var age := 0.0

	func setup(count: int, color: Color, speed: float, size: float, lifetime: float, rise := 0.0) -> void:
		life = lifetime
		var mesh := SphereMesh.new()
		mesh.radius = 0.5
		mesh.height = 1.0
		mesh.radial_segments = 8
		mesh.rings = 4
		for i in count:
			var mi := MeshInstance3D.new()
			mi.mesh = mesh
			mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			var mat := Effects.glow_material(color.lerp(Color(1, 0.9, 0.3), randf() * 0.5))
			mi.material_override = mat
			var dir := Vector3(randf_range(-1, 1), randf_range(-0.3, 1), randf_range(-1, 1)).normalized()
			balls.append({node = mi, mat = mat, vel = dir * speed * randf_range(0.5, 1.0) + Vector3.UP * rise,
				size = size * randf_range(0.6, 1.2)})
			add_child(mi)

	func _process(delta: float) -> void:
		age += delta
		var k := clampf(age / life, 0.0, 1.0)
		for b in balls:
			b.vel *= exp(-4.0 * delta)
			b.node.position += b.vel * delta
			b.node.scale = Vector3.ONE * b.size * (1.0 - k * 0.8)
			b.mat.albedo_color.a = 1.0 - k
		if age >= life:
			queue_free()


static func burst(parent: Node, at: Vector3, count: int, color: Color, speed: float, size: float, lifetime: float, rise := 0.0) -> void:
	var p := Puff.new()
	parent.add_child(p)
	p.global_position = at
	p.setup(count, color, speed, size, lifetime, rise)


# A short lived light, for the flash of an explosion or a sword hit.
class Flash:
	extends OmniLight3D
	var age := 0.0
	var life := 0.35
	var peak := 4.0

	func _process(delta: float) -> void:
		age += delta
		light_energy = peak * maxf(0.0, 1.0 - age / life)
		if age >= life:
			queue_free()


static func flash(parent: Node, at: Vector3, color: Color, energy: float, radius: float) -> void:
	var f := Flash.new()
	f.light_color = color
	f.omni_range = radius
	f.peak = energy
	f.shadow_enabled = false
	parent.add_child(f)
	f.global_position = at


# The fireball: a hot core, a soft halo, its own orange light, and a smoke and ember trail.
class Fireball:
	extends Node3D
	var target: Vector3
	var speed := 9.0
	var on_hit: Callable
	var _trail_t := 0.0

	func setup(to: Vector3, hit: Callable) -> void:
		target = to
		on_hit = hit
		var core := MeshInstance3D.new()
		var s := SphereMesh.new()
		s.radius = 0.16
		s.height = 0.32
		core.mesh = s
		core.material_override = Effects.glow_material(Color(1.0, 0.95, 0.6))
		add_child(core)
		var halo := MeshInstance3D.new()
		var h := SphereMesh.new()
		h.radius = 0.34
		h.height = 0.68
		halo.mesh = h
		halo.material_override = Effects.glow_material(Color(1.0, 0.4, 0.05, 0.6))
		add_child(halo)
		var light := OmniLight3D.new()
		light.light_color = Color(1.0, 0.55, 0.2)
		light.light_energy = 1.2
		light.omni_range = 4.0
		add_child(light)

	func _process(delta: float) -> void:
		var to := target - global_position
		var step := speed * delta
		_trail_t -= delta
		if _trail_t <= 0.0:
			_trail_t = 0.03
			Effects.burst(get_parent(), global_position, 1, Color(0.95, 0.3, 0.05), 0.3, 0.3, 0.4, 0.6)
		if to.length() <= step:
			global_position = target
			on_hit.call(target)
			queue_free()
			return
		global_position += to.normalized() * step


# A crossbow bolt: flies in a shallow arc, points along its flight, sticks where it lands.
class Bolt:
	extends Node3D
	var start: Vector3
	var target: Vector3
	var time := 0.35
	var arc := 0.6
	var age := 0.0
	var stuck := false
	var on_hit: Callable

	func setup(from: Vector3, to: Vector3, model: PackedScene, hit: Callable) -> void:
		start = from
		target = to
		on_hit = hit
		var arrow: Node3D = model.instantiate()
		# The arrow model points along its own up axis; turn it to point along this node's forward.
		arrow.rotation_degrees = Vector3(-90, 0, 0)
		arrow.scale = Vector3.ONE * 1.3
		add_child(arrow)
		global_position = from

	func _process(delta: float) -> void:
		age += delta
		if stuck:
			if age > 0.9:
				queue_free()
			return
		var k := minf(age / time, 1.0)
		var pos := _at(k)
		# Point along the flight: the direction from a moment ago to now.
		var dir := pos - _at(maxf(k - 0.05, 0.0))
		global_position = pos
		if dir.length() > 0.001 and absf(dir.normalized().y) < 0.99:
			look_at(pos + dir, Vector3.UP)
		if k >= 1.0:
			stuck = true
			age = 0.0
			on_hit.call(target)


	func _at(k: float) -> Vector3:
		return start.lerp(target, k) + Vector3.UP * arc * 4.0 * k * (1.0 - k)


# A glowing ribbon between two points on a weapon (near the hand and at the tip), kept for a short
# time so a swing leaves a bright arc. Only drawn while "active".
class Ribbon:
	extends MeshInstance3D
	var base_node: Node3D
	var tip_node: Node3D
	var active := false
	var keep := 0.16
	var color := Color(1.0, 0.95, 0.75)
	var _points := []
	var _mesh := ImmediateMesh.new()

	func setup(base: Node3D, tip: Node3D) -> void:
		base_node = base
		tip_node = tip
		mesh = _mesh
		top_level = true
		cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		var m := Effects.glow_material(Color.WHITE, true)
		m.vertex_color_use_as_albedo = true
		m.cull_mode = BaseMaterial3D.CULL_DISABLED
		material_override = m

	func _process(delta: float) -> void:
		global_transform = Transform3D.IDENTITY
		var now := Time.get_ticks_msec() / 1000.0
		if active:
			_points.push_front({t = now, a = base_node.global_position, b = tip_node.global_position})
		while _points.size() > 0 and now - _points.back().t > keep:
			_points.pop_back()
		_mesh.clear_surfaces()
		if _points.size() < 2:
			return
		_mesh.surface_begin(Mesh.PRIMITIVE_TRIANGLE_STRIP)
		for p in _points:
			var fade: float = 1.0 - (now - p.t) / keep
			_mesh.surface_set_color(Color(color.r, color.g, color.b, 0.0))
			_mesh.surface_add_vertex(p.a)
			_mesh.surface_set_color(Color(color.r, color.g, color.b, 0.8 * fade))
			_mesh.surface_add_vertex(p.b)
		_mesh.surface_end()


# Finds the far end of a weapon mesh along its long axis, and adds two marker nodes on it: one a
# quarter of the way up from the hand, one at the tip.
static func weapon_markers(weapon: MeshInstance3D) -> Array:
	var box := weapon.mesh.get_aabb()
	var top := box.position.y + box.size.y
	var base := Node3D.new()
	base.position = Vector3(0, top * 0.35, 0)
	var tip := Node3D.new()
	tip.position = Vector3(0, top, 0)
	weapon.add_child(base)
	weapon.add_child(tip)
	return [base, tip]
