extends SceneTree
# Prints how long some animations last, and the size of a few props, to time the yard.
# Usage: godot --headless --path game --script tools/anim_lengths.gd

const CHECK := {
	"res://assets/kaykit-adventurers/Mage.fbx": ["Spellcast_Shoot", "Spellcast_Long", "Spellcast_Raise", "Idle"],
	"res://assets/kaykit-adventurers/RogueHooded.fbx": ["1H_Ranged_Shoot", "1H_Ranged_Reload", "1H_Ranged_Aiming"],
	"res://assets/kaykit-adventurers/Knight.fbx": ["1H_Melee_Attack_Slice_Diagonal", "1H_Melee_Attack_Chop", "1H_Melee_Attack_Stab", "Hit_A", "Block_Hit"],
	"res://assets/kaykit-skeletons/Skeleton_Minion.fbx": ["Hit_A", "Hit_B", "Death_C_Skeletons", "Death_C_Skeletons_Resurrect"],
	"res://assets/kaykit-skeletons/Skeleton_Warrior.fbx": ["Block_Hit", "Blocking", "Hit_A"],
}

func _init() -> void:
	for path in CHECK:
		var root: Node = (load(path) as PackedScene).instantiate()
		var ap: AnimationPlayer = root.find_child("AnimationPlayer", true, false)
		for n in CHECK[path]:
			print(path.get_file(), " ", n, " ", "%.2f" % ap.get_animation(n).length if ap.has_animation(n) else "missing")
		for mi in root.find_children("*", "MeshInstance3D", true, false):
			if String(mi.name) in ["1H_Sword", "1H_Crossbow", "2H_Staff"]:
				print(path.get_file(), " ", mi.name, " aabb ", mi.mesh.get_aabb())
		root.free()
	var arrow: Node = (load("res://assets/kaykit-adventurers/arrow.fbx") as PackedScene).instantiate()
	for mi in arrow.find_children("*", "MeshInstance3D", true, false):
		print("arrow ", mi.name, " aabb ", mi.mesh.get_aabb(), " transform ", mi.transform)
	arrow.free()
	quit()
