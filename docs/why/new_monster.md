# new_monster

1. Name: docs/art/enemies/new_monster.py.
2. Job: The shared end of every part built monster's Blender script: the picture stage, the pose table with its key points, the export, and the size, four sides and move pictures.
3. Why not an existing one: build_enemies.py holds the creature parts and the first look sheet (picture()), but it runs its own pictures when loaded and has no pose table or export; the bone clogger copied its tail by hand, so this loads build_enemies.py without its run and adds only that tail (it extends it, it does not replace it).
4. Who plugs in: A monster script in docs/art/enemies (build_bone_clogger.py, build_hoard_rat.py, build_war_drummer.py, build_wraith.py) execs it, builds its parts and poses, then calls table(), export_if_asked() and the picture functions.
5. Check: Check B6b refuses a pose table written here whose game copy differs or is missing; export_enemy.py refuses to write while the build lock is held and maps every colour onto content's creature palette.

Approved: shift-audit, 26 Nov 2026, with the bone clogger script moved onto it
