# Undead bosses

Each boss keeps a Quaternius rig and all its animations (CC0, from Poly Pizza, see /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/Art/Models/LICENSES.md). The animal's body mesh is dropped and replaced by bone pieces of our own: skull, vertebrae, ribs, leg bones, claws, dark bands, glowing blue eyes. Each piece is skinned wholly to one bone, so it moves with the rig exactly as the old body did. Look from sheet /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/belt-themes/B1.png and the 7 Nov decisions in /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/DESIGN.md.

## Rebuild

    /Applications/Blender.app/Contents/MacOS/Blender -b --python-exit-code 1 -P /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/Art/Models/bosses/build_bosses.py -- /Users/yassineboujida/workspace/game-jams/game-off-2026/vendor/polypizza <out folder> <pictures folder> [boss ...]

The rigs come from /Users/yassineboujida/workspace/game-jams/game-off-2026/vendor/polypizza (fetched with /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/fetch_polypizza.py, outside the repo). Build into a scratch folder and copy the glb here only when no Unity run is going.

## For world

Two materials per boss: boss_bone (a small palette texture, point filter) and boss_glow (the eyes and flames, emissive blue). Swap them for the toon material the same way as the oak set, and keep the glow bright.

Split meshes (round two): each rigged boss (bone_hound, rift_ox, bone_dragon) is two skinned meshes on the same rig, one material each: <boss> carries boss_bone and <boss>_glow carries boss_glow, so world gets two SkinnedMeshRenderers per boss. The reason: glTFast 6.14.1 fails to import a skinned mesh with two materials in the editor ("SortAndNormalizeBoneWeightsJob writes to ... bones"). Its bone weight job runs over the whole mesh once per material, see Runtime/Scripts/VertexBufferBones.cs line 112 in the package. The first round files in this folder still have one mesh with two materials and fail to import; the round two files replace them on Yassine's word. Every vertex has exactly one weight of 1.0 on one joint (each piece is whole to one bone); check_skin.py, kept next to the build script, reads that back from a glb. The model is Y up, facing +z, feet on y 0, and already at its game size: its length nose to tail is the content "size" in one metre tiles (hound 2.4 tiles since the grid was halved on 8 Nov, so 2.4 long; the models did not change size). Animation names are the pack's, with the rig's name in front.

- bone_hound: Quaternius Wolf. Animations: Attack, Death, Eating, Gallop, Gallop_Jump (the leap over a wall), Idle, Idle_2, Idle_2_HeadLow, Idle_HitReact_Left, Idle_HitReact_Right, Jump_ToIdle, Walk, each named AnimalArmature|<name>.
- rift_ox: Quaternius Bull, 3.6 long, big horns, a blue flame over each eye. Animations: Attack_Headbutt (its hit on walls), Attack_Kick, Death, Eating, Gallop, Gallop_Jump, Idle, Idle_2, Idle_Headlow, Idle_HitReact_Left, Jump_toIdle, Walk as AnimalArmature|<name>, and Idle_HitReact_Right without the prefix, as the pack has it.
- rift_ox_cart: no rig. rift_ox_cart (bed, skulls, lantern with a blue glow) and rift_ox_cart_wheel_l and _r, each sitting on its axle at y 0.42, x 0.74 and -0.74: spin them about local x. Its shafts point forward, +z after import, toward the ox; origin on the ground under the axle. World tows it behind the ox about 2.4 units back.
- bone_dragon: Quaternius Stegosaurus, 4 long, spiked spine, ribs round a glowing blue core (part of the mesh, on the Torso bone), a horned skull with open jaws. Animations: Armature|Stegosaurus_Attack (the breath), _Death, _Idle, _Jump, _Run, _Walk.
- skull_colossus: no rig, our own build, two tiles a side and about 4.4 high, moved by world in code like the golem. skull_colossus is the body (a cage of ribs under a heap of skulls with glowing eyes, a dark studded band). skull_colossus_crystal sits in the cage at y 2.7: spin it about local y. skull_colossus_leg_fl, _fr, _bl, _br (front or back, the creature's own left or right) each sit at their hip, x and z plus or minus 0.62, y 2: swing them about local x to walk, opposite corners together; the claws stand on y 0.

Not seen in Unity yet.
