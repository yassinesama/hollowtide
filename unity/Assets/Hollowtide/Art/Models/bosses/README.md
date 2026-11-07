# Undead bosses

Each boss keeps a Quaternius rig and all its animations (CC0, from Poly Pizza, see /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/Art/Models/LICENSES.md). The animal's body mesh is dropped and replaced by bone pieces of our own: skull, vertebrae, ribs, leg bones, claws, dark bands, glowing blue eyes. Each piece is skinned wholly to one bone, so it moves with the rig exactly as the old body did. Look from sheet /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/belt-themes/B1.png and the 7 Nov decisions in /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/DESIGN.md.

## Rebuild

    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/Art/Models/bosses/build_bosses.py -- /Users/yassineboujida/workspace/game-jams/game-off-2026/vendor/polypizza <out folder> <pictures folder> [boss ...]

The rigs come from /Users/yassineboujida/workspace/game-jams/game-off-2026/vendor/polypizza (fetched with /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/fetch_polypizza.py, outside the repo). Build into a scratch folder and copy the glb here only when no Unity run is going.

## For world

Two materials per boss: boss_bone (a small palette texture, point filter) and boss_glow (the eyes and flames, emissive blue). Swap them for the toon material the same way as the oak set, and keep the glow bright. The model is Y up, facing +z, feet on y 0, and already at its game size: its length nose to tail is 2 units per tile of the content "size" (hound 1.2 tiles, so 2.4 long). Animation names are the pack's, with the rig's name in front.

- bone_hound: Quaternius Wolf. Animations: Attack, Death, Eating, Gallop, Gallop_Jump (the leap over a wall), Idle, Idle_2, Idle_2_HeadLow, Idle_HitReact_Left, Idle_HitReact_Right, Jump_ToIdle, Walk, each named AnimalArmature|<name>.

Not seen in Unity yet.
