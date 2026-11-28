# LiftLook

1. Name: LiftLook, the small class in unity/Assets/Hollowtide/World/Game/WorldGame.Elevators.cs (part of WorldGame, nested, not a new file of shared code).
2. Job: it holds what the drawing keeps for one belt elevator: its model root, its tier and rise, its wheels, the plates' phase and the riding things seen this frame.
3. Why not an existing one: the belt pieces are drawn by BeltRenderer from flat tiles in the picture; an elevator is a standing tower with a vertical loop of plates and riders, which BeltRenderer has no place for (it only skips an elevator's two tiles and the things riding it), and the maker pass is for machines that work a thing, not a belt piece.
4. Who plugs in: WorldGame calls ShowElevators once a frame after the belts; the model parts come from the look table's beltElevator and beltSteps words, so no kind is named in code.
5. Check: the scene elevator counts elevators drawn, riders in the picture against riders drawn, rides entered against left, and the seam gap between path and belt; none may be missing or off.

Approved: shift-audit, 28 Nov 2026 (FTT-384: a state holder nested in WorldGame, not a second belt drawer; the looks come from the table. Condition: the sinking scene, which hung with an earlier version of this drawing on 28 Nov, passes in the same proof run as the elevator scene)
