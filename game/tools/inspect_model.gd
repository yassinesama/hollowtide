extends SceneTree
# Prints the node tree, bone names and animation names of one imported model.
# Usage: godot --headless --path game --script tools/inspect_model.gd -- res://assets/kaykit-adventurers/Knight.fbx

func _init() -> void:
	var args := OS.get_cmdline_user_args()
	var path: String = args[0] if args.size() > 0 else "res://assets/kaykit-adventurers/Knight.fbx"
	var scene: PackedScene = load(path)
	var root := scene.instantiate()
	_walk(root, 0)
	quit()

func _walk(n: Node, depth: int) -> void:
	var line := "  ".repeat(depth) + n.name + " (" + n.get_class() + ")"
	if n is MeshInstance3D:
		var m: MeshInstance3D = n
		line += " surfaces=" + str(m.mesh.get_surface_count() if m.mesh else 0)
		if m.mesh and m.mesh.get_surface_count() > 0:
			var mat := m.mesh.surface_get_material(0)
			line += " mat=" + (mat.get_class() if mat else "none")
	print(line)
	if n is Skeleton3D:
		var s: Skeleton3D = n
		var names := []
		for i in s.get_bone_count():
			names.append(s.get_bone_name(i))
		print("  ".repeat(depth + 1) + "bones: " + ", ".join(names))
	if n is AnimationPlayer:
		var ap: AnimationPlayer = n
		print("  ".repeat(depth + 1) + "anims: " + ", ".join(ap.get_animation_list()))
	for c in n.get_children():
		_walk(c, depth + 1)
