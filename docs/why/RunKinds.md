# RunKinds

1. Name: unity/Assets/Hollowtide/World/Game/WorldGame.RunKinds.cs.
2. Job: Finds the number of a kind (it changes with the map) once a game, by what the kind is in the look table.
3. Why not an existing one: Each drawer kept its own copy of a kind number, and one copy outlived a map change: the giant drawn over an archer (19 Nov).
4. Who plugs in: A drawer asks BuildingKindWith(word), EnemyKindWith(block) or ProjectileNumber(name).
5. Check: Check B2a counts drawers keeping their own kind number.

Approved: shift-audit, 20 Nov 2026 (written after the fact)
