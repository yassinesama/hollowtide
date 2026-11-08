"""Copy the picked models into the Unity project, with the files each one needs, and write LICENSES.md.

Usage: python3 -I import_models.py <vendor folder> <unity Art/Models folder>

A .gltf file points at a .bin (the shape data) and a .png (the colours) by name; this copies those too.
A .glb carries everything inside itself. Files land in <Art/Models>/<pack>/ under their own names.
The PICKS table is the list agreed in docs/art/PICKS.md; run again after changing it.
"""

import json
import os
import shutil
import sys

HEX = "kaykit-medieval-hexagon/addons/kaykit_medieval_hexagon_pack/Assets/gltf"
HAL = "kaykit-halloween/addons/kaykit_halloween_bits/Assets/gltf"
DUN = "kaykit-dungeon/addons/kaykit_dungeon_remastered/Assets/gltf"

PACKS = {
    "kaykit-hexagon": ("KayKit Medieval Hexagon Pack 1.0, Kay Lousberg", "https://github.com/KayKit-Game-Assets/KayKit-Medieval-Hexagon-Pack-1.0"),
    "kaykit-halloween": ("KayKit Halloween Bits 1.0, Kay Lousberg", "https://github.com/KayKit-Game-Assets/KayKit-Halloween-Bits-1.0"),
    "kaykit-dungeon": ("KayKit Dungeon Remastered 1.0, Kay Lousberg", "https://github.com/KayKit-Game-Assets/KayKit-Dungeon-Remastered-1.0"),
    "quaternius": ("Quaternius Ultimate Monsters, via Poly Pizza", "https://poly.pizza/u/Quaternius"),
}

# pack | source path under the vendor folder | what it is in the game
PICKS = [
    ("kaykit-hexagon", f"{HEX}/buildings/blue/building_tower_base_blue.gltf", "arrow tower (T8), also the floor piece for tower levels"),
    ("kaykit-hexagon", f"{HEX}/buildings/red/building_tower_B_red.gltf", "flame tower (T6)"),
    ("kaykit-hexagon", f"{HEX}/buildings/blue/building_tower_B_blue.gltf", "frost tower (T5)"),
    ("kaykit-hexagon", f"{HEX}/buildings/yellow/building_tower_B_yellow.gltf", "holy tower (T7)"),
    ("kaykit-hexagon", f"{HEX}/buildings/yellow/building_tower_A_yellow.gltf", "tesla tower body, look still open (E1 to E4)"),
    ("kaykit-hexagon", f"{HEX}/buildings/blue/building_tower_catapult_blue.gltf", "catapult (T9)"),
    ("kaykit-hexagon", f"{HEX}/buildings/blue/building_blacksmith_blue.gltf", "forge (F1)"),
    ("kaykit-hexagon", f"{HEX}/buildings/blue/building_archeryrange_blue.gltf", "fletcher (F2)"),
    ("kaykit-hexagon", f"{HEX}/buildings/blue/building_mine_blue.gltf", "drill on ore and stone (F3)"),
    ("kaykit-hexagon", f"{HEX}/buildings/blue/building_lumbermill_blue.gltf", "drill on woods, the lumber camp (F4)"),
    ("kaykit-hexagon", f"{HEX}/buildings/blue/building_home_A_blue.gltf", "kiln (F11), ring 2"),
    ("kaykit-hexagon", f"{HEX}/buildings/blue/building_tavern_blue.gltf", "pot maker (F9), ring 2"),
    ("kaykit-hexagon", f"{HEX}/buildings/blue/building_market_blue.gltf", "storehouse (F7)"),
    ("kaykit-hexagon", f"{HEX}/buildings/blue/building_barracks_blue.gltf", "barracks (F8), ring 2"),
    ("kaykit-hexagon", f"{HEX}/decoration/props/tent.gltf", "outpost (F12), ring 2"),
    ("kaykit-hexagon", f"{HEX}/buildings/neutral/building_scaffolding.gltf", "building being placed (F13)"),
    ("kaykit-hexagon", f"{HEX}/buildings/neutral/building_destroyed.gltf", "destroyed building (F14)"),
    ("kaykit-hexagon", f"{HEX}/buildings/neutral/fence_wood_straight.gltf", "palisade (W1)"),
    ("kaykit-hexagon", f"{HEX}/buildings/neutral/fence_wood_straight_gate.gltf", "palisade gate (W2)"),
    ("kaykit-hexagon", f"{HEX}/buildings/neutral/wall_straight.gltf", "stone wall (W5)"),
    ("kaykit-hexagon", f"{HEX}/buildings/neutral/wall_straight_gate.gltf", "stone wall gate (W6)"),
    ("kaykit-hexagon", f"{HEX}/buildings/neutral/projectile_catapult.gltf", "catapult stone (P7)"),
    ("kaykit-hexagon", f"{HEX}/decoration/nature/trees_A_medium.gltf", "woods node and summer trees (N1)"),
    ("kaykit-hexagon", f"{HEX}/decoration/nature/trees_B_large.gltf", "woods node and summer trees (N2)"),
    ("kaykit-hexagon", f"{HEX}/decoration/nature/trees_A_cut.gltf", "woods run dry, stumps (N4)"),
    ("kaykit-hexagon", f"{HEX}/decoration/nature/rock_single_A.gltf", "loose rock, Hearthfire ring, golem part (N5)"),
    ("kaykit-hexagon", f"{HEX}/decoration/nature/rock_single_D.gltf", "loose rock, Hearthfire ring, golem part (N6)"),
    ("kaykit-hexagon", f"{HEX}/decoration/nature/rock_single_E.gltf", "loose rock, Hearthfire ring, golem part (N7)"),
    ("kaykit-hexagon", f"{HEX}/decoration/nature/mountain_A.gltf", "quarry node (N8)"),
    ("kaykit-hexagon", f"{HEX}/decoration/nature/mountain_C.gltf", "mineral seams, vein colour swapped per mineral (N9)"),
    ("kaykit-hexagon", f"{HEX}/decoration/nature/waterplant_A.gltf", "lake edge (N13)"),
    ("kaykit-hexagon", f"{HEX}/decoration/nature/waterlily_A.gltf", "lake in summer (N14)"),
    ("kaykit-hexagon", f"{HEX}/decoration/props/flag_red.gltf", "one flag per building level (P9)"),
    ("kaykit-hexagon", f"{HEX}/decoration/props/crate_A_small.gltf", "splitter (P4)"),
    ("kaykit-hexagon", f"{HEX}/decoration/props/crate_A_big.gltf", "storehouse level dressing"),
    ("kaykit-hexagon", f"{HEX}/decoration/props/crate_long_A.gltf", "storehouse level dressing"),
    ("kaykit-hexagon", f"{HEX}/decoration/props/barrel.gltf", "storehouse level dressing, coal token (P5)"),
    ("kaykit-hexagon", f"{HEX}/decoration/props/sack.gltf", "ore token (P3)"),
    ("kaykit-hexagon", f"{HEX}/decoration/props/resource_lumber.gltf", "wood token (P1)"),
    ("kaykit-hexagon", f"{HEX}/decoration/props/resource_stone.gltf", "stone token (P2)"),
    ("kaykit-hexagon", f"{HEX}/decoration/props/bucket_arrows.gltf", "arrow token (P6)"),
    ("kaykit-halloween", f"{HAL}/tree_dead_large.gltf", "winter tree (N11)"),
    ("kaykit-halloween", f"{HAL}/tree_pine_yellow_large.gltf", "winter tree, tinted white (N12)"),
    ("kaykit-halloween", f"{HAL}/crypt.gltf", "ruin (R2)"),
    ("kaykit-halloween", f"{HAL}/arch.gltf", "ruin, and the rift frame tinted purple (R3)"),
    ("kaykit-halloween", f"{HAL}/grave_A_destroyed.gltf", "ruin dressing (R9)"),
    ("kaykit-halloween", f"{HAL}/post_skull.gltf", "rift dressing (R10)"),
    ("kaykit-halloween", f"{HAL}/ribcage.gltf", "rift dressing (R11)"),
    ("kaykit-halloween", f"{HAL}/bone_A.gltf", "rift dressing (R12)"),
    ("kaykit-dungeon", f"{DUN}/rubble_large.gltf.glb", "ruin dressing (R6)"),
    ("kaykit-dungeon", f"{DUN}/chest.glb", "ruin reward (R8)"),
    ("quaternius", "polypizza/Goleling_71gomWolax.glb", "bat, green (scaled down)"),
    ("quaternius", "polypizza/Demon_Mo2ky6vkf8.glb", "bat, red horned (scaled down)"),
]

# Models made here, not copied: listed in the table with their sources, never copied by this script.
# folder | file | what it is, and what it is made from
OURS = [
    ("oak", "every .glb", "belts, machines, towers, walls and items, built by oak/build_oak.py, all our own"),
    ("bosses", "bone_hound.glb", "boss: Quaternius Wolf rig and animations (CC0, https://poly.pizza/m/P1gU3Qkr9r), body replaced by our bone pieces, built by bosses/build_bosses.py"),
    ("bosses", "rift_ox.glb", "boss: Quaternius Bull rig and animations (CC0, https://poly.pizza/m/a8PIIYwF7r), body replaced by our bone pieces, built by bosses/build_bosses.py"),
    ("bosses", "rift_ox_cart.glb", "the rift ox's cart of skulls, all our own, built by bosses/build_bosses.py"),
    ("bosses", "bone_dragon.glb", "boss: Quaternius Apatosaurus rig and animations (CC0, https://poly.pizza/m/fvo0x8Zk3z), body replaced by our bone pieces, built by bosses/build_bosses.py"),
    ("bosses", "skull_colossus.glb", "boss: all our own, built by bosses/build_bosses.py"),
]


def main():
    vendor, dst_root = sys.argv[1:3]
    rows = []
    for pack, rel, use in PICKS:
        src = os.path.join(vendor, rel)
        dst = os.path.join(dst_root, pack)
        os.makedirs(dst, exist_ok=True)
        name = os.path.basename(src).replace(".gltf.glb", ".glb")
        shutil.copyfile(src, os.path.join(dst, name))
        extra = []
        if src.endswith(".gltf"):
            with open(src) as f:
                g = json.load(f)
            for item in g.get("buffers", []) + g.get("images", []):
                uri = item.get("uri", "")
                if uri and not uri.startswith("data:"):
                    shutil.copyfile(os.path.join(os.path.dirname(src), uri), os.path.join(dst, os.path.basename(uri)))
                    extra.append(os.path.basename(uri))
        rows.append((pack, name, use))
        print(f"copied {pack}/{name}" + (f" with {', '.join(extra)}" if extra else ""))
    lines = [
        "# Model licences",
        "",
        "Every model in this folder is CC0 1.0 (public domain, https://creativecommons.org/publicdomain/zero/1.0/) or our own work: free for any use, credit not required. Credited anyway on the itch page. Written by /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/art/import_models.py, do not edit by hand.",
        "",
        "Sources:",
        "",
    ]
    for key, (who, url) in PACKS.items():
        lines.append(f"- {key}/: {who}, {url}")
    lines += ["", "| Folder | File | Used for |", "|---|---|---|"]
    lines += [f"| {p} | {n} | {u} |" for p, n, u in rows]
    lines += [f"| {p} | {n} | {u} |" for p, n, u in OURS]
    with open(os.path.join(dst_root, "LICENSES.md"), "w") as f:
        f.write("\n".join(lines) + "\n")
    print(f"wrote {os.path.join(dst_root, 'LICENSES.md')} ({len(rows)} models)")


if __name__ == "__main__":
    main()
