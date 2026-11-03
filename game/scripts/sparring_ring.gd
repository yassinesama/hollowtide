extends Node3D
# Two fighters in the middle ring, a dance that never ends: they circle each other, one steps in
# and swings, the other flinches and slides back a little, both step back out, and the roles swap.
# Nobody loses health and nobody dies.

const RADIUS := 1.6       # how far each fighter stands from the ring centre while circling
const LUNGE := 0.45       # how close the attacker gets to the centre when it swings
const KNOCK := 0.55       # how far the defender slides back when hit
const TURN_SPEED := 0.6   # how fast they circle, in radians per second

var a: CastMember
var b: CastMember
var a_moves := {}
var b_moves := {}

var _angle := 0.0
var _r_a := RADIUS
var _r_b := RADIUS
var _phase := "circle"
var _phase_t := 0.0
var _circle_len := 2.0
var _a_attacks := true
var _hit_done := false
var _swing := 0


func start(fighter_a: CastMember, moves_a: Dictionary, fighter_b: CastMember, moves_b: Dictionary) -> void:
	a = fighter_a
	b = fighter_b
	a_moves = moves_a
	b_moves = moves_b
	a.wander = false
	b.wander = false
	_trail_a = _make_trail(a, "1H_Sword")
	_trail_b = _make_trail(b, "Blade")


# A glowing ribbon behind each fighter's weapon, lit only while that fighter swings.
var _trail_a: Effects.Ribbon
var _trail_b: Effects.Ribbon
var _freeze := 0.0
signal shake(strength: float)


func _make_trail(c: CastMember, weapon_name: String) -> Effects.Ribbon:
	for mi in c.model.find_children("*", "MeshInstance3D", true, false):
		if String(mi.name).contains(weapon_name) and mi.is_visible_in_tree():
			var marks := Effects.weapon_markers(mi)
			var r := Effects.Ribbon.new()
			add_child(r)
			r.setup(marks[0], marks[1])
			return r
	push_warning("no weapon %s on %s" % [weapon_name, c.def.name])
	return null


func _set_trail(r: Effects.Ribbon, on: bool) -> void:
	if r:
		r.active = on


func _process(delta: float) -> void:
	if a == null:
		return
	if _freeze > 0.0:
		_freeze -= delta
		return
	_phase_t += delta
	var att := a if _a_attacks else b
	var dfd := b if _a_attacks else a
	var att_moves := a_moves if _a_attacks else b_moves
	var dfd_moves := b_moves if _a_attacks else a_moves
	var r_att := _r_a if _a_attacks else _r_b
	var r_dfd := _r_b if _a_attacks else _r_a

	match _phase:
		"circle":
			_angle += TURN_SPEED * delta
			a.play("Running_Strafe_Left", 0.3, 0.5)
			b.play("Running_Strafe_Left", 0.3, 0.5)
			r_att = move_toward(r_att, RADIUS, delta)
			r_dfd = move_toward(r_dfd, RADIUS, delta)
			if _phase_t >= _circle_len:
				_phase = "swing"
				_phase_t = 0.0
				_hit_done = false
				var swings: Array = att_moves.attacks
				att.play(swings[_swing % swings.size()], 0.15)
				_set_trail(_trail_a if _a_attacks else _trail_b, true)
				dfd.play(dfd_moves.guard, 0.2)
		"swing":
			r_att = lerpf(RADIUS, LUNGE, smoothstep(0.0, 0.35, _phase_t))
			if not _hit_done and _phase_t >= 0.45:
				_hit_done = true
				var hits: Array = dfd_moves.hits
				dfd.play(hits[_swing % hits.size()], 0.1)
				# The blow lands: freeze both for a split second, sparks between them, a white
				# flash on the one hit, a light flash, and a small camera shake.
				var contact := (att.global_position + dfd.global_position) / 2.0 + Vector3(0, 1.1, 0)
				Effects.burst(self, contact, 14, Color(1.0, 0.7, 0.2), 4.5, 0.12, 0.3)
				Effects.flash(self, contact, Color(1.0, 0.9, 0.7), 3.0, 4.0)
				dfd.flash()
				att.hit_stop(0.08)
				dfd.hit_stop(0.08)
				_freeze = 0.08
				shake.emit(0.18)
			if _hit_done:
				r_dfd = lerpf(RADIUS, RADIUS + KNOCK, smoothstep(0.45, 0.7, _phase_t))
			if _phase_t >= 1.1:
				_phase = "recover"
				_phase_t = 0.0
				att.play("Walking_Backwards", 0.2)
				_set_trail(_trail_a if _a_attacks else _trail_b, false)
				dfd.play(dfd_moves.guard, 0.3)
		"recover":
			r_att = move_toward(r_att, RADIUS, 1.8 * delta)
			r_dfd = move_toward(r_dfd, RADIUS, 1.2 * delta)
			if _phase_t >= 0.7:
				_phase = "circle"
				_phase_t = 0.0
				_circle_len = randf_range(1.6, 2.8)
				_a_attacks = not _a_attacks
				if _a_attacks:
					_swing += 1

	if _a_attacks:
		_r_a = r_att
		_r_b = r_dfd
	else:
		_r_b = r_att
		_r_a = r_dfd
	var dir := Vector3(cos(_angle), 0, sin(_angle))
	a.position = position + dir * _r_a
	b.position = position - dir * _r_b
	a.face(b.position - a.position, delta, 20.0)
	b.face(a.position - b.position, delta, 20.0)
