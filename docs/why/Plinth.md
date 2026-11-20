# Plinth

1. Name: unity/Assets/Hollowtide/World/Core/BuildingRenderer.cs, the plinth made under a building (read back through PlinthOf).
2. Job: draws the base under a building that stands on a slope, from its flat floor down to the ground, so no corner floats and no gap shows.
3. Why not an existing one: the floor height already had one home (MapView.HeightUnder, through Ground.Footprint); nothing drew what lies between that floor and a sloping ground.
4. Who plugs in: nothing plugs in; the renderer makes it when a building is placed or made again, from the same level its model is made at (timber or stone). PlinthOf exists only for the rampcheck proof scene.
5. Check: rampcheck: every building on a ramp has a plinth, its top at the floor (1 cm), its bottom edge at or under the ground.

Approved: shift-audit, 20 Nov 2026 (feed-the-towers-world's 07338db5)
