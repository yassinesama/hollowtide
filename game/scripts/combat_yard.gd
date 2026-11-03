extends Node3D
# The training yard: two lanes on the left of the field.
# Mage lane: the Mage casts a fireball from the tip of the staff at a Runner skeleton. The fireball
# explodes with a flash, the Runner flinches and slides back; every fourth hit it collapses into a
# pile of bones and pulls itself back together.
# Archer lane: the Archer shoots a crossbow bolt in an arc at an Armoured husk, who catches it on the
# shield. Sparks fly and the bolt stays stuck for a moment, then the Archer reloads.

const MAGE_AT := Vector3(-10, 0, 8)
const MAGE_AIM := Vector3(-3.5, 0, 8)
const ARCHER_AT := Vector3(-10, 0, -8)
const ARCHER_AIM := Vector3(-3, 0, -8)
const MAGE_CYCLE := 2.4
const ARCHER_CYCLE := 2.2

var mage: CastMember
var dummy: CastMember
var archer: CastMember
var husk: CastMember
var staff_tip: Node3D
var bolt_model: PackedScene = load("res://assets/kaykit-adventurers/arrow.fbx")

signal fireball_hit
signal bolt_hit

var _mt := MAGE_CYCLE - 0.3
var _m_fired := false
var _mage_wait := 0.0
var _hits := 0
var _dummy_t := 9.0
var _dummy_push := 0.0
var _at := ARCHER_CYCLE - 0.6
var _a_fired := false
var _husk_t := 9.0
var _husk_push := 0.0


func start(m: CastMember, d: CastMember, a: CastMember, h: CastMember) -> void:
	mage = m
	dummy = d
	archer = a
	husk = h
	for c in [m, d, a, h]:
		c.wander = false
	m.position = MAGE_AT
	d.position = MAGE_AIM
	a.position = ARCHER_AT
	h.position = ARCHER_AIM
	m.face(MAGE_AIM - MAGE_AT, 1.0, 100.0)
	d.face(MAGE_AT - MAGE_AIM, 1.0, 100.0)
	a.face(ARCHER_AIM - ARCHER_AT, 1.0, 100.0)
	h.face(ARCHER_AT - ARCHER_AIM, 1.0, 100.0)
	h.play("Blocking")
	var staff: MeshInstance3D = m.model.find_child("2H_Staff", true, false).find_child("2H_Staff", true, false)
	staff_tip = Effects.weapon_markers(staff)[1]
	CastMember.AVOID.append([(MAGE_AT + MAGE_AIM) / 2.0, 4.6])
	CastMember.AVOID.append([(ARCHER_AT + ARCHER_AIM) / 2.0, 4.8])


func _process(delta: float) -> void:
	if mage == null:
		return
	_mage_lane(delta)
	_archer_lane(delta)


func _mage_lane(delta: float) -> void:
	_dummy_t += delta
	_dummy_push = move_toward(_dummy_push, 0.0, delta * 0.9)
	dummy.position = MAGE_AIM + (MAGE_AIM - MAGE_AT).normalized() * _dummy_push
	if _dummy_t > 0.8 and _dummy_t < 1.0 and dummy.current_anim.begins_with("Hit"):
		dummy.play("Idle", 0.25)
	if _mage_wait > 0.0:
		_mage_wait -= delta
		if _mage_wait <= 2.7 and dummy.current_anim == "Death_C_Skeletons":
			dummy.play("Death_C_Skeletons_Resurrect", 0.1)
		if _mage_wait <= 0.0:
			dummy.play("Idle", 0.3)
		return
	_mt += delta
	if _mt >= MAGE_CYCLE:
		_mt = 0.0
		_m_fired = false
		mage.play("Spellcast_Shoot", 0.15, 1.0, true)
	if not _m_fired and _mt >= 0.42:
		_m_fired = true
		var fb := Effects.Fireball.new()
		add_child(fb)
		fb.global_position = staff_tip.global_position
		fb.setup(dummy.global_position + Vector3(0, 1.0, 0), _on_fireball_hit)
	if _mt >= 0.95 and mage.current_anim == "Spellcast_Shoot":
		mage.play("Idle", 0.25)


func _on_fireball_hit(at: Vector3) -> void:
	Effects.burst(self, at, 26, Color(0.95, 0.25, 0.04), 4.0, 0.6, 0.65, 0.9)
	Effects.burst(self, at, 10, Color(1.0, 0.75, 0.15), 6.0, 0.16, 0.4)
	Effects.burst(self, at + Vector3(0, 0.3, 0), 6, Color(0.25, 0.22, 0.2, 0.8), 1.2, 0.6, 1.1, 1.2)
	Effects.flash(self, at, Color(1.0, 0.55, 0.2), 2.5, 5.0)
	dummy.flash()
	fireball_hit.emit()
	_hits += 1
	_dummy_t = 0.0
	if _hits % 4 == 0:
		dummy.play("Death_C_Skeletons", 0.08)
		_mage_wait = 4.9
		_dummy_push = 0.7
	else:
		dummy.play("Hit_A" if _hits % 2 == 1 else "Hit_B", 0.08, 1.0, true)
		_dummy_push = 0.45


func _archer_lane(delta: float) -> void:
	_at += delta
	_husk_t += delta
	_husk_push = move_toward(_husk_push, 0.0, delta * 0.6)
	husk.position = ARCHER_AIM + (ARCHER_AIM - ARCHER_AT).normalized() * _husk_push
	if _husk_t > 0.9 and husk.current_anim == "Block_Hit":
		husk.play("Blocking", 0.25)
	if _at >= ARCHER_CYCLE:
		_at = 0.0
		_a_fired = false
		archer.play("1H_Ranged_Shoot", 0.1, 1.0, true)
	if not _a_fired and _at >= 0.28:
		_a_fired = true
		var fwd := (ARCHER_AIM - ARCHER_AT).normalized()
		var from := ARCHER_AT + fwd * 0.7 + Vector3(0, 1.25, 0)
		var to := husk.global_position - fwd * 0.45 + Vector3(0, 1.0, 0)
		var bolt := Effects.Bolt.new()
		add_child(bolt)
		bolt.setup(from, to, bolt_model, _on_bolt_hit)
	if _at >= 1.07 and archer.current_anim == "1H_Ranged_Shoot":
		archer.play("1H_Ranged_Reload", 0.15)


func _on_bolt_hit(at: Vector3) -> void:
	Effects.burst(self, at, 12, Color(1.0, 0.75, 0.2), 3.5, 0.13, 0.35)
	Effects.flash(self, at, Color(1.0, 0.9, 0.7), 2.0, 3.0)
	husk.play("Block_Hit", 0.08, 1.0, true)
	bolt_hit.emit()
	_husk_t = 0.0
	_husk_push = 0.15
