#!/usr/bin/env python3
"""Build docs/ideas.html: the ideas for the wood and stone ages as pictures Yassine picks from (asked 17 Nov 2026).

Usage: ideas.py [<output html>]
Sources: the outside answer on 32 things from wood and stone, three production trees and the stake trap and brazier
variants (codex-wood-stone-answer.md, 17 Nov), and shift-game-design's proposals (level 1 set, wood towers, counter
table, Anno style chains, weaker ideas). Each card has a yes / no / maybe toggle; serve.py stores the picks in
live/ideas-picks.json for game design to read. Tooltips and pinned sheets reuse the wave designer's common.js.
"""
import json
import pathlib
import sys

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import build  # noqa: E402

ROOT = build.ROOT

# Small drawings for things with no game icon. viewBox 0 0 40 40, drawn on a dark card.
SVG = {
    "stakes": '<path d="M6 34 L11 12 L16 34 M15 34 L20 8 L25 34 M24 34 L29 12 L34 34" stroke="#d6a35c" stroke-width="3" fill="#8a5a2b" stroke-linejoin="round"/><rect x="3" y="33" width="34" height="4" rx="2" fill="#5b4630"/>',
    "brazier": '<path d="M20 4 C25 11 28 14 25 20 C24 16 22 15 20 13 C19 17 15 18 15 22 C11 17 14 10 20 4Z" fill="#f59e0b"/><path d="M20 12 C22 16 23 18 21 21 C19 19 18 18 18 16Z" fill="#fde68a"/><path d="M8 22 H32 L28 30 H12Z" fill="#6b7280"/><path d="M14 30 L11 37 M26 30 L29 37 M20 30 V37" stroke="#9ca3af" stroke-width="2.5"/><circle cx="20" cy="22" r="17" fill="none" stroke="#fde68a" stroke-width="1" stroke-dasharray="2 3" opacity=".6"/>',
    "net": '<path d="M6 8 L34 8 L30 34 L10 34Z" fill="none" stroke="#cbd5e1" stroke-width="2"/><path d="M13 8 L15 34 M20 8 V34 M27 8 L25 34 M7 16 H33 M8 24 H32" stroke="#cbd5e1" stroke-width="1.4"/><circle cx="6" cy="8" r="2.5" fill="#94a3b8"/><circle cx="34" cy="8" r="2.5" fill="#94a3b8"/>',
    "lookout": '<rect x="15" y="12" width="10" height="25" fill="#8a5a2b"/><path d="M15 37 L11 37 M25 37 L29 37 M15 20 L25 28 M25 20 L15 28" stroke="#d6a35c" stroke-width="1.6"/><rect x="11" y="7" width="18" height="6" fill="#a16207"/><ellipse cx="20" cy="4" rx="6" ry="3" fill="#e0f2fe"/><circle cx="20" cy="4" r="1.8" fill="#0f172a"/>',
    "volley": '<rect x="14" y="20" width="12" height="17" fill="#8a5a2b"/><rect x="12" y="16" width="16" height="5" fill="#a16207"/><path d="M20 15 Q24 2 34 6 M20 15 Q14 1 6 6 M20 15 Q20 0 26 3 M20 15 Q12 4 10 10" stroke="#e5e7eb" stroke-width="1.4" fill="none"/>',
    "saw": '<circle cx="20" cy="20" r="13" fill="#9ca3af"/><circle cx="20" cy="20" r="4" fill="#374151"/><path d="M20 3 L23 8 L17 8Z M37 20 L32 23 L32 17Z M20 37 L17 32 L23 32Z M3 20 L8 17 L8 23Z M32 8 L30 13 L27 10Z M32 32 L27 30 L30 27Z M8 32 L10 27 L13 30Z M8 8 L13 10 L10 13Z" fill="#d1d5db"/>',
    "planks": '<rect x="5" y="10" width="30" height="6" rx="1" fill="#d6a35c"/><rect x="5" y="18" width="30" height="6" rx="1" fill="#c08a45"/><rect x="5" y="26" width="30" height="6" rx="1" fill="#d6a35c"/>',
    "log": '<rect x="6" y="14" width="26" height="12" rx="6" fill="#8a5a2b"/><ellipse cx="32" cy="20" rx="4" ry="6" fill="#d6a35c"/><ellipse cx="32" cy="20" rx="2" ry="3" fill="#8a5a2b"/><path d="M2 32 H38" stroke="#64748b" stroke-width="2" stroke-dasharray="3 3"/>',
    "splinter": '<rect x="13" y="16" width="14" height="12" fill="#8a5a2b"/><path d="M20 16 L20 4 M27 18 L36 9 M13 18 L4 9 M27 26 L37 30 M13 26 L3 30" stroke="#d6a35c" stroke-width="2.5"/>',
    "decoy": '<path d="M20 4 C24 4 25 9 22 11 L28 13 L26 24 L22 24 L22 36 L18 36 L18 24 L14 24 L12 13 L18 11 C15 9 16 4 20 4Z" fill="#c08a45"/><circle cx="20" cy="18" r="4" fill="none" stroke="#ef4444" stroke-width="2"/>',
    "gravel": '<circle cx="9" cy="28" r="3" fill="#9ca3af"/><circle cx="16" cy="31" r="2.5" fill="#6b7280"/><circle cx="22" cy="27" r="3.5" fill="#9ca3af"/><circle cx="30" cy="31" r="3" fill="#6b7280"/><circle cx="13" cy="23" r="2" fill="#d1d5db"/><circle cx="28" cy="24" r="2" fill="#d1d5db"/><circle cx="34" cy="26" r="2" fill="#9ca3af"/><circle cx="6" cy="33" r="2" fill="#d1d5db"/>',
    "rock": '<path d="M10 22 L16 12 L28 11 L33 20 L29 30 L14 31Z" fill="#9ca3af"/><path d="M16 12 L20 20 L33 20 M20 20 L14 31" stroke="#6b7280" stroke-width="1.4" fill="none"/><path d="M20 2 V8" stroke="#e5e7eb" stroke-width="2"/><path d="M17 5 L20 9 L23 5" stroke="#e5e7eb" stroke-width="2" fill="none"/>',
    "anchor": '<rect x="9" y="22" width="22" height="14" rx="2" fill="#9ca3af"/><path d="M20 22 V6" stroke="#d1d5db" stroke-width="3"/><circle cx="20" cy="6" r="3" fill="none" stroke="#d1d5db" stroke-width="2.5"/>',
    "screen": '<rect x="4" y="20" width="32" height="15" rx="2" fill="#9ca3af"/><path d="M4 27 H36 M14 20 V27 M26 20 V27 M9 27 V35 M20 27 V35 M31 27 V35" stroke="#6b7280" stroke-width="1.4"/><path d="M34 6 L22 16" stroke="#e5e7eb" stroke-width="2"/><path d="M22 16 L25 12 M22 16 L26 15" stroke="#e5e7eb" stroke-width="2"/>',
    "deadfall": '<path d="M8 36 L12 6 M32 36 L28 6 M10 8 H30" stroke="#8a5a2b" stroke-width="3"/><path d="M14 12 L26 12 L28 22 L12 22Z" fill="#9ca3af"/><path d="M20 22 V30" stroke="#ef4444" stroke-width="2" stroke-dasharray="2 2"/>',
    "ramstop": '<rect x="6" y="28" width="28" height="9" rx="2" fill="#9ca3af"/><path d="M10 30 L22 8 M18 30 L30 10 M26 30 L34 16" stroke="#8a5a2b" stroke-width="3.5"/>',
    "tar": '<ellipse cx="20" cy="26" rx="16" ry="8" fill="#1f2937" stroke="#4b5563" stroke-width="2"/><circle cx="15" cy="24" r="2" fill="#374151"/><circle cx="25" cy="27" r="1.5" fill="#374151"/><path d="M20 4 C23 9 24 12 20 16 C16 12 17 9 20 4Z" fill="#f59e0b" opacity=".8"/>',
    "dust": '<circle cx="14" cy="18" r="8" fill="#e5e7eb" opacity=".8"/><circle cx="24" cy="15" r="9" fill="#f3f4f6" opacity=".8"/><circle cx="26" cy="25" r="7" fill="#d1d5db" opacity=".8"/><rect x="14" y="27" width="10" height="9" rx="2" fill="#a16207"/>',
    "gear": '<circle cx="20" cy="20" r="9" fill="none" stroke="#d6a35c" stroke-width="5"/><path d="M20 4 V9 M20 31 V36 M4 20 H9 M31 20 H36 M9 9 L12 12 M28 28 L31 31 M31 9 L28 12 M9 31 L12 28" stroke="#d6a35c" stroke-width="4"/>',
    "scaffold": '<path d="M8 36 V6 M32 36 V6 M8 14 H32 M8 25 H32 M8 14 L32 25 M8 25 L32 36" stroke="#d6a35c" stroke-width="2.5"/>',
    "slab": '<path d="M2 26 L14 20 L38 20 L26 26Z" fill="#9ca3af"/><path d="M2 26 L26 26 L26 30 L2 30Z" fill="#6b7280"/><path d="M26 26 L38 20 L38 24 L26 30Z" fill="#4b5563"/><path d="M8 14 H30" stroke="#38bdf8" stroke-width="2"/><path d="M26 10 L31 14 L26 18" stroke="#38bdf8" stroke-width="2" fill="none"/>',
    "wheel": '<circle cx="20" cy="22" r="12" fill="#9ca3af"/><circle cx="20" cy="22" r="3" fill="#4b5563"/><path d="M28 6 L36 14" stroke="#e5e7eb" stroke-width="3"/><path d="M29 12 L32 9" stroke="#fde68a" stroke-width="2"/>',
    "weight": '<rect x="18" y="4" width="4" height="22" fill="#8a5a2b"/><path d="M8 8 H32" stroke="#d6a35c" stroke-width="3"/><path d="M30 8 V22" stroke="#cbd5e1" stroke-width="1.5"/><rect x="25" y="22" width="10" height="12" rx="2" fill="#9ca3af"/>',
    "shingle": '<path d="M6 20 L20 6 L34 20" fill="none" stroke="#d6a35c" stroke-width="3"/><path d="M8 22 H32 M10 27 H30 M12 32 H28" stroke="#c08a45" stroke-width="4"/>',
    "footing": '<rect x="13" y="6" width="14" height="20" fill="#8a5a2b"/><rect x="6" y="26" width="28" height="10" rx="2" fill="#9ca3af"/><path d="M6 31 H34" stroke="#6b7280" stroke-width="1.4"/>',
    "rack": '<path d="M8 36 V8 M32 36 V8 M8 16 H32 M8 28 H32" stroke="#8a5a2b" stroke-width="3"/><path d="M12 10 V24 M17 10 V24 M22 10 V24 M27 10 V24" stroke="#e5e7eb" stroke-width="1.6"/>',
    "bundle": '<path d="M8 26 L30 12 M10 30 L32 16 M12 34 L34 20" stroke="#d6a35c" stroke-width="4"/><path d="M18 18 L24 30" stroke="#ef4444" stroke-width="2.5"/>',
    "crate": '<rect x="7" y="11" width="26" height="22" rx="2" fill="#a16207"/><path d="M7 11 L33 33 M33 11 L7 33" stroke="#d6a35c" stroke-width="2.5"/><rect x="7" y="11" width="26" height="22" rx="2" fill="none" stroke="#713f12" stroke-width="2"/>',
    "repair": '<rect x="7" y="15" width="26" height="18" rx="2" fill="#a16207"/><path d="M20 6 V14 M16 10 H24" stroke="#86efac" stroke-width="3"/>',
    "aura": '<rect x="15" y="14" width="10" height="23" fill="#8a5a2b"/><circle cx="20" cy="10" r="4" fill="#a78bfa"/><circle cx="20" cy="20" r="17" fill="none" stroke="#a78bfa" stroke-width="1.5" stroke-dasharray="3 3"/>',
    "ramp": '<rect x="15" y="14" width="10" height="23" fill="#8a5a2b"/><path d="M8 34 L14 30 M8 28 L14 24 M8 22 L14 18" stroke="#86efac" stroke-width="2.5"/><path d="M27 10 L33 4 L33 10" stroke="#86efac" stroke-width="2.5" fill="none"/>',
    "bolt": '<path d="M4 20 H32" stroke="#d6a35c" stroke-width="4"/><path d="M32 13 L38 20 L32 27Z" fill="#9ca3af"/><path d="M4 14 L9 20 L4 26" stroke="#e5e7eb" stroke-width="2" fill="none"/>',
    "hotstone": '<path d="M10 24 L15 16 L26 15 L31 23 L27 32 L14 32Z" fill="#9ca3af"/><path d="M16 14 C18 9 22 9 20 4 M24 13 C27 9 24 6 27 3" stroke="#f97316" stroke-width="2" fill="none"/><path d="M14 30 L27 30" stroke="#f97316" stroke-width="2"/>',
    "rubble": '<rect x="6" y="20" width="28" height="15" rx="2" fill="#a16207"/><circle cx="12" cy="18" r="4" fill="#9ca3af"/><circle cx="20" cy="15" r="5" fill="#6b7280"/><circle cx="28" cy="18" r="4" fill="#9ca3af"/>',
    "barricade": '<path d="M4 34 L12 14 M14 34 L22 14 M24 34 L32 14" stroke="#8a5a2b" stroke-width="4"/><path d="M4 22 H36 M4 29 H36" stroke="#d6a35c" stroke-width="3"/>',
    "reinforced": '<path d="M4 30 L12 10 M14 30 L22 10 M24 30 L32 10" stroke="#8a5a2b" stroke-width="4"/><path d="M4 18 H36" stroke="#d6a35c" stroke-width="3"/><rect x="2" y="28" width="36" height="8" rx="2" fill="#9ca3af"/>',
    "dropgate": '<path d="M6 36 V6 M34 36 V6 M6 6 H34" stroke="#8a5a2b" stroke-width="3.5"/><path d="M10 10 V30 M16 10 V30 M22 10 V30 M28 10 V30" stroke="#d6a35c" stroke-width="2.5"/><path d="M20 32 L17 28 M20 32 L23 28" stroke="#ef4444" stroke-width="2"/>',
    "bridge": '<path d="M2 32 H38" stroke="#64748b" stroke-width="3"/><path d="M4 32 Q20 6 36 32" stroke="#d6a35c" stroke-width="3.5" fill="none"/><path d="M8 24 H32" stroke="#9ca3af" stroke-width="3"/>',
    "charcoal": '<path d="M8 30 L12 22 L20 24 L18 32Z" fill="#111827" stroke="#4b5563"/><path d="M18 31 L22 21 L31 23 L30 32Z" fill="#1f2937" stroke="#4b5563"/><path d="M13 20 L18 13 L25 16 L22 22Z" fill="#111827" stroke="#4b5563"/><path d="M22 10 C24 7 22 5 24 2" stroke="#f97316" stroke-width="1.6" fill="none"/>',
    "kindling": '<path d="M6 30 L30 22 M8 34 L33 26 M10 26 L32 18" stroke="#c08a45" stroke-width="3"/><path d="M18 22 L20 32" stroke="#ef4444" stroke-width="2.5"/><path d="M30 14 C32 10 30 8 32 4" stroke="#f97316" stroke-width="2" fill="none"/>',
    "bench": '<rect x="5" y="16" width="30" height="5" fill="#d6a35c"/><path d="M8 21 V34 M32 21 V34" stroke="#8a5a2b" stroke-width="3"/><path d="M12 10 L22 14 M24 8 L30 14" stroke="#9ca3af" stroke-width="2.5"/>',
    "crossfire": '<rect x="2" y="22" width="8" height="14" fill="#8a5a2b"/><rect x="30" y="22" width="8" height="14" fill="#8a5a2b"/><path d="M10 24 L20 16 M30 24 L20 16" stroke="#e5e7eb" stroke-width="2"/><circle cx="20" cy="14" r="3" fill="#ef4444"/>',
    "lever": '<rect x="18" y="14" width="4" height="23" fill="#8a5a2b"/><path d="M20 22 L31 9" stroke="#cbd5e1" stroke-width="3" stroke-linecap="round"/><circle cx="31" cy="9" r="3.5" fill="#ef4444"/><path d="M22 4 V14 M22 4 L31 1 L31 7 L22 9" fill="#22c55e" stroke="#22c55e" stroke-width="1"/><rect x="12" y="35" width="16" height="3" rx="1" fill="#5b4630"/>',
    "switch": '<path d="M2 26 H38" stroke="#475569" stroke-width="7"/><path d="M18 26 L30 8" stroke="#475569" stroke-width="7" stroke-linecap="round" opacity=".6"/><circle cx="18" cy="26" r="5" fill="#eab308"/><path d="M18 26 L32 26" stroke="#fde68a" stroke-width="3" stroke-linecap="round"/>',
    "sorter": '<path d="M2 24 H38" stroke="#475569" stroke-width="7"/><path d="M20 24 V4" stroke="#475569" stroke-width="7"/><rect x="13" y="17" width="14" height="14" rx="3" fill="#1e293b" stroke="#eab308" stroke-width="2"/><path d="M17 24 h6" stroke="#e5e7eb" stroke-width="2"/><path d="M21 21 l2 3 -2 3" stroke="#e5e7eb" stroke-width="1.6" fill="none"/><circle cx="20" cy="8" r="3" fill="#d6a35c"/>',
    "merge": '<path d="M2 14 H22 M2 32 H14 Q22 32 22 22 M22 22 V14 H38" stroke="#475569" stroke-width="7" fill="none"/><path d="M4 14 H14" stroke="#eab308" stroke-width="3"/><path d="M12 10 l4 4 -4 4" stroke="#eab308" stroke-width="2.5" fill="none"/>',
    "eye": '<rect x="4" y="22" width="16" height="14" rx="2" fill="#a16207"/><rect x="6" y="29" width="12" height="5" fill="#e5e7eb"/><path d="M22 14 Q30 4 38 14 Q30 24 22 14Z" fill="#e0f2fe"/><circle cx="30" cy="14" r="3.2" fill="#0f172a"/><path d="M28 22 Q24 30 20 28" stroke="#cbd5e1" stroke-width="1.5" stroke-dasharray="2 2" fill="none"/>',
    "fire": '<path d="M20 4 C27 13 31 18 27 27 C26 22 23 20 21 17 C20 23 14 24 14 30 C8 24 12 13 20 4Z" fill="#f97316"/><path d="M20 18 C23 23 24 27 21 31 C18 28 17 26 18 22Z" fill="#fde68a"/>',
}

ENEMY_WORD = {"runner": "Runners (swarms)", "bat": "Bats (flyers)", "bone_archer": "Enemy archers",
              "shield_husk": "Shield husk", "rift_ox": "Rift ox (charges)"}

# The counter table (game design): which answer beats which monster. Each column is a card (or a way to use cards).
ANSWERS = [("volley_tower", "Volley tower", None, "volley"), ("ballista", "Ballista", "Buildings/ballista_mast", None),
           ("net_thrower", "Net thrower", None, "net"), ("lookout", "Lookout", None, "lookout"),
           ("crossfire", "Crossfire", None, "crossfire"), ("stake_trap", "Stake trap", None, "stakes"),
           ("fire", "Fire", None, "fire")]
COUNTERS = {  # monster: main answers (game design), then other cards that also help (outside answer)
    "runner": (["volley_tower"], ["rolling_log", "splinter_box", "gravel_patch", "barricade_crate", "rubble_crate"]),
    "bat": (["ballista", "net_thrower"], ["sling_stones", "tower_counterweight"]),
    "bone_archer": (["lookout"], ["stone_screen", "wooden_decoy", "lime_dust", "tower_footing"]),
    "shield_husk": (["crossfire", "stake_trap", "fire"], ["stone_arrows", "heavy_bolt", "anchor_block", "deadfall", "falling_stone", "reinforced_barricade", "heated_stone"]),
    "rift_ox": (["stake_trap", "ballista"], ["ram_stop", "heavy_bolt", "falling_stone", "deadfall"]),
}
ANSWER_WHY = {
    ("runner", "volley_tower"): "A rain of weak arrows on a circle kills a pack of runners at once; one big arrow per runner wastes shots.",
    ("bat", "ballista"): "The ballista is the one tower that aims up: it is the anti air at level 1.",
    ("bat", "net_thrower"): "The net does no damage but pulls bats to the ground, where every other tower can hit them.",
    ("bone_archer", "lookout"): "Very long range and it picks enemies that shoot first, so archers die before they reach our towers.",
    ("shield_husk", "crossfire"): "The shield only covers the front: two arrow towers on two sides hit its back.",
    ("shield_husk", "stake_trap"): "Stakes stop and hurt it; but it can push a stake field into our wall, so place them with room behind.",
    ("shield_husk", "fire"): "Fire burns past the shield. A fire arrow is also how enemies burn our stakes.",
    ("rift_ox", "stake_trap"): "A heavy stake cancels one charge, which stops the ox breaking a wall in one hit.",
    ("rift_ox", "ballista"): "Big single shots: the ballista does its best damage on one large target.",
}

# Every idea. group, id, name, era (wood / stone / both), tag (liked / pick / idea / game), picture (icon name or
# drawing), one line, tooltip lines.
LIKED, PICK, IDEA, GAME = "liked", "pick", "idea", "game"
IDEAS = [
    # Towers
    ("Towers", "arrow_tower", "Arrow tower", "wood", GAME, "Buildings/arrow_tower", "Shoots arrows at one enemy at a time.",
     ["Already in the game.", "Fed arrows by belt from the fletcher.", "With raw wood instead of arrows it only throws weak stakes (game design's idea), so making arrows pays."]),
    ("Towers", "ballista", "Ballista", "wood", GAME, "Buildings/ballista_mast", "Big bolts, the only tower that aims at flyers.",
     ["Already in the game, from level 1.", "Answer to bats, and good against the ox (big single shots)."]),
    ("Towers", "volley_tower", "Volley tower", "wood", GAME, "volley", "Rains weak arrows on a circle: the answer to runner swarms.",
     ["In the game since 17 Nov (game design's pick): 12 arrows of 6 a volley, a volley every 2.5 s, eats wood.", "Many weak arrows on an area instead of one strong arrow on one enemy.", "Grows into the catapult when stone arrives (level 2).", "Weak against the shield husk and the ox."]),
    ("Towers", "net_thrower", "Net thrower", "wood", PICK, "net", "No damage: slows a group and pulls bats to the ground.",
     ["Game design's pick.", "Works with other towers: it holds enemies where they get hit.", "Answer to bats together with the ballista."]),
    ("Towers", "lookout", "Lookout", "wood", PICK, "lookout", "Slow, very long range, shoots enemy archers first.",
     ["Game design's pick.", "The answer to enemy archers, who otherwise shoot our towers from outside their range."]),
    ("Towers", "catapult", "Catapult (moved to stone)", "stone", PICK, "Buildings/catapult", "Throws stones over walls into groups; moves to level 2 and gets weaker.",
     ["Game design's pick: it leaves level 1 and becomes what the volley tower grows into.", "Outside answer's small catapult: 1 stone per shot, 1 plank per 12 shots.", "Cannot hit enemies close to it, or bats."]),
    # Traps
    ("Traps", "stake_trap", "Stake trap", "wood", LIKED, "stakes", "Sharp stakes on the road: used up, impales a few enemies.",
     ["Liked by him, and in the game since 17 Nov: 3 planks, up to 4 tiles, 8 uses, 20 damage, holds each enemy 0.6 s, a big one uses 3.", "A fire arrow burns it. A shield husk pushes it and smashes it on our wall or units.",
      "Three sizes (outside answer):",
      "Light screen: 5 planks, 2 tiles wide, hits 5 enemies for 45, stops each for half a second.",
      "Wide field: 8 planks, 4 tiles wide, 8 uses, 70 damage; a big enemy uses 3.",
      "Heavy ram stake: 12 planks, 300 life, 180 damage, cancels one ox charge.",
      "Fire burns a light screen in 2 s, a field in 4 s, a heavy stake in 6 s. A husk pushes it 1 tile a second; the first thing of ours it hits takes 120 and the field breaks.",
      "Stop the tricks: 2 s of clear ground to build, one field every 4 tiles, bosses cannot be stopped twice in a row, no refund once it has hurt anything."]),
    ("Traps", "brazier", "Brazier", "wood", LIKED, "brazier", "A small fire circle: night monsters inside drop to their day form.",
     ["Liked by him.", "Fuel: wood lasts 15 s, charcoal 30 s. Bosses lose only half of their night strength.",
      "Three kinds (outside answer):",
      "Watchfire: 4 planks, 3 tiles across; removes the whole night bonus.",
      "Flash brazier: 5 planks, 2 tiles, bursts to 5 tiles for 5 s (wood) or 8 s (charcoal), then waits 20 s.",
      "Fortress brazier: 8 planks, 180 life; wood removes 75% of the night bonus, charcoal all of it and slows by 15%.",
      "Stop the tricks: roads wider than the circle, circles do not add up, fuel burns in fixed chunks, life stays the same share when the bonus goes."]),
    ("Traps", "barricade_crate", "Barricade crate", "wood", IDEA, "barricade", "Unfolds into a short roadblock at the front.",
     ["3 planks each.", "Holds runners. A husk pushes it and the ox crushes it."]),
    ("Traps", "rolling_log", "Rolling log", "wood", IDEA, "log", "Rolls down one road and flattens a line of small enemies.",
     ["4 wood each.", "Great against runners; stops on a husk or a big enemy.", "Also on game design's list of weaker ideas."]),
    ("Traps", "drop_gate", "Drop gate", "wood", IDEA, "dropgate", "A gate that closes by itself when enemies reach it.",
     ["1 plank to fix after each attack.", "Slows crowds. Archers shoot over it and the ox breaks it fast."]),
    ("Traps", "splinter_box", "Splinter box", "wood", IDEA, "splinter", "Springs open once and throws wooden spikes all round.",
     ["3 planks each.", "Clears runners around a building. Shields block it; bats fly over it."]),
    ("Traps", "wooden_decoy", "Wooden decoy", "wood", IDEA, "decoy", "A dummy that draws enemy archers and the next ox charge.",
     ["2 planks each.", "Protects towers. Bats ignore it.", "Game design's weaker list has it as the decoy post."]),
    ("Traps", "tar_pit", "Tar pit", "wood", IDEA, "tar", "A sticky pool that slows enemies; fire sets it alight.",
     ["Game design's list of weaker ideas.", "Numbers not set."]),
    ("Traps", "gravel_patch", "Gravel patch", "stone", IDEA, "gravel", "Slows ground enemies crossing it.",
     ["3 stone a patch.", "Counters runners. Bats ignore it and the ox scatters it."]),
    ("Traps", "falling_stone", "Falling stone", "stone", IDEA, "rock", "Drops one heavy rock from above.",
     ["5 stone a load.", "Crushes husks and the ox; runners may be gone before it lands."]),
    ("Traps", "anchor_block", "Anchor block", "stone", IDEA, "anchor", "Stops a building or a barricade being pushed.",
     ["5 stone each.", "Counters husks; the ox can still break the thing."]),
    ("Traps", "stone_screen", "Stone screen", "stone", IDEA, "screen", "Low cover that blocks enemy arrows.",
     ["4 stone a section.", "Counters archers; bats and close enemies ignore it.", "Also on game design's weaker list."]),
    ("Traps", "reinforced_barricade", "Reinforced barricade", "both", IDEA, "reinforced", "A wooden block weighed down with stone.",
     ["3 planks and 3 stone.", "Husks cannot push it; the ox still smashes it.", "Risk: it may become the safe answer to everything."]),
    ("Traps", "deadfall", "Deadfall trap", "both", IDEA, "deadfall", "A wooden frame drops a big stone.",
     ["2 planks and 4 stone to reset.", "Good against big enemies, poor against scattered runners."]),
    ("Traps", "ram_stop", "Ram stop", "both", IDEA, "ramstop", "Angled logs in a stone base that cancel one ox charge.",
     ["4 planks and 4 stone.", "Ordinary enemies can slowly tear it down first.", "Also on game design's weaker list."]),
    ("Traps", "lime_dust", "Lime dust sack", "both", IDEA, "dust", "Bursts into a cloud that blinds enemies for a moment.",
     ["1 wood fuel and 3 stone each.", "Counters archers and husks; bats leave the cloud fast.", "First to cut if time runs out (outside answer)."]),
    # Workshops and items
    ("Workshops and items", "sawmill", "Sawmill", "wood", LIKED, "saw", "Turns wood into planks; planks are only for some things.",
     ["Liked by him.", "Planks do not replace wood: they feed the fletcher, stakes and the other wooden kits.", "Outside answer: 3 lumber camps feed 2 sawmills."]),
    ("Workshops and items", "fletcher", "Fletcher (from planks)", "wood", LIKED, "Buildings/fletcher", "Turns planks into arrows for the towers.",
     ["Liked by him.", "1 fletcher keeps 1 arrow tower firing (outside answer).", "Raw wood in a tower only throws weak stakes, so this is worth building."]),
    ("Workshops and items", "stake_yard", "Stake yard", "wood", PICK, "planks", "Makes stake crates for the stake traps.",
     ["Game design's pick.", "1 stake yard makes 1 stake crate every 20 s (outside answer)."]),
    ("Workshops and items", "charcoal_burner", "Charcoal burner", "wood", LIKED, "charcoal", "Burns wood into charcoal, the long fuel for braziers.",
     ["Liked by him.", "1 extra lumber camp feeds 1 burner, which keeps 2 braziers lit (outside answer)."]),
    ("Workshops and items", "kindling", "Kindling bundle", "wood", IDEA, "kindling", "Clean brazier fuel that lasts longer than raw wood.",
     ["2 wood a bundle.", "Saves belt space. Risk: it must not beat charcoal."]),
    ("Workshops and items", "heavy_bolt", "Heavy wooden bolt", "wood", IDEA, "bolt", "Slow shot that knocks a big enemy back.",
     ["2 planks a bolt.", "Good against husks and the ox, poor against runners and bats."]),
    ("Workshops and items", "sling_stones", "Sling stones", "stone", IDEA, "Items/stone", "Cheap, accurate tower ammo.",
     ["3 stone a sack.", "Good against bats, weak against husks.", "Also on game design's weaker list."]),
    ("Workshops and items", "rubble_crate", "Rubble crate", "stone", IDEA, "rubble", "Tower throws it for a small area hit.",
     ["4 stone each.", "Good against packed runners, poor against a lone enemy."]),
    ("Workshops and items", "mason", "Mason (cut stone)", "stone", PICK, "Buildings/mason", "Cuts stone from the mines for walls and stone ammo.",
     ["Game design's chain: 2 mines feed 1 mason at level 2.", "Outside answer: 3 quarries feed 2 stonecutters."]),
    ("Workshops and items", "stone_arrows", "Stone headed arrows", "both", IDEA, "Items/stone_arrow", "Extra damage on armour and shields.",
     ["1 plank and 1 stone a bundle.", "Strong against husks; slow and wasteful against runners.", "Made at the arrow head bench (medium tree)."]),
    ("Workshops and items", "heated_stone", "Heated stone crate", "both", IDEA, "hotstone", "Hot stones that burn where they land.",
     ["1 charcoal and 3 stone each.", "Good against shield fronts; fire drakes do not mind it.", "First to cut if time runs out (outside answer)."]),
    # Supplies
    ("Supplies", "repair_bundle", "Repair bundle", "wood", IDEA, "repair", "A belt brings it to fix the nearest wall or tower.",
     ["2 planks a bundle.", "Beats steady small damage, not a sudden ox charge.", "Also on game design's weaker list; third to cut (outside answer)."]),
    ("Supplies", "arrow_rack", "Arrow rack", "wood", IDEA, "rack", "Stores spare arrows beside a tower in quiet times.",
     ["4 planks to build, then arrows.", "Covers a broken belt. Fire arrows can burn the stored ammo."]),
    ("Supplies", "gear_kit", "Wooden gear kit", "wood", IDEA, "gear", "Speeds one belt or workshop for a while.",
     ["3 planks for 30 s.", "Helps in a rush; enemies punish it by breaking one belt link."]),
    ("Supplies", "shingle_armour", "Shingle armour", "wood", IDEA, "shingle", "A wooden shell on a tower, replaced when it breaks.",
     ["3 planks each time the shell breaks.", "Good against arrows, very weak to fire."]),
    ("Supplies", "scaffold_kit", "Scaffold kit", "wood", IDEA, "scaffold", "Lets the hero build or fix much faster.",
     ["2 planks a use.", "Helps rebuild under attack; useless where enemies already stand."]),
    ("Supplies", "wall_block", "Wall block", "stone", IDEA, "Items/block", "Fixes or raises a stone wall section.",
     ["2 cut stone each.", "Stops husks; the ox hits it hard."]),
    ("Supplies", "paving_slab", "Paving slab", "stone", IDEA, "slab", "Heroes and belt items move faster on a short lane.",
     ["4 stone to lay.", "Helps long supply roads; charging enemies crack it."]),
    ("Supplies", "grinding_wheel", "Grinding wheel", "stone", IDEA, "wheel", "Sharper sword for the hero for one night.",
     ["4 stone a sharpening.", "Good against big enemies, nothing for the bow."]),
    ("Supplies", "tower_counterweight", "Tower counterweight", "stone", IDEA, "weight", "A tower turns and reloads faster.",
     ["6 stone to build.", "Helps against bats and runners; enemy archers can cut the rope."]),
    ("Supplies", "masons_repair", "Mason's repair crate", "both", IDEA, "repair", "Fixes wooden and stone buildings.",
     ["1 plank and 2 stone each.", "Good after mixed attacks, costly for tiny fixes."]),
    ("Supplies", "belt_bridge", "Belt bridge kit", "both", IDEA, "Buildings/belt_bridge", "Carries a belt over a trap, a road or another belt.",
     ["2 planks and 2 stone a bridge.", "Risk: it becomes a must if maps are too tight. Second to cut (outside answer)."]),
    ("Supplies", "tower_footing", "Tower footing kit", "both", IDEA, "footing", "A tower becomes harder to push or damage.",
     ["3 planks and 4 stone.", "Counters husks and archers; no extra damage."]),
    ("Supplies", "ramp_tower", "Ramp up tower", "wood", IDEA, "ramp", "A tower that gets stronger the longer it fires.",
     ["Game design's list of weaker ideas.", "Numbers not set."]),
    ("Supplies", "aura_tower", "Aura tower", "wood", IDEA, "aura", "Makes the towers around it better.",
     ["Game design's list of weaker ideas.", "Numbers not set."]),
]
GROUPS = ["Towers", "Traps", "Workshops and items", "Supplies"]

# Belts (17 Nov, his lever idea): shown in their own section with the lever drawing, not in the groups above. The tower
# reserve rule and the Reserve Perch stay out: he said no.
IDEAS += [
    ("Belts", "lever_switch", "Lever switch", "wood", LIKED, "switch", "A switch on the wood belt, pulled by a lever: wood joins the arrow belt.",
     ["Liked by him: his own idea.", "Lever up: wood goes straight on to the storehouse. Lever down: the switch swings and wood joins the arrow belt, so the towers get both.",
      "Click the lever, or press a key while it is selected. R on the switch picks which exit it rests on.",
      "One lever can pull several switches; a rope is drawn to each. The flag on the lever shows up or down from far away."]),
    ("Belts", "sorter", "Sorter", "wood", "maybe", "sorter", "One marked item goes out the side; everything else keeps going.",
     ["He said maybe.", "Click an item on the belt to mark it; R swaps the exits.", "Useful far beyond ammo: wood out of an arrow belt, stone to the walls."]),
    ("Belts", "priority_merge", "Priority merge", "wood", IDEA, "merge", "The yellow entry always goes first; the other fills the gaps.",
     ["R turns the yellow entry arrow.", "Same yellow arrow as the overflow junction we already have.", "Limit: if the first tower eats every arrow, no gap ever comes, so later towers can still run dry."]),
    ("Belts", "stock_eye", "Stock eye", "wood", IDEA, "eye", "Watches a box (\"arrows below half\") and pulls the same rope by itself.",
     ["Click the box to watch. R flips below half or above half.", "It pulls the lever's rope, so the lever switch becomes automatic later without a new piece.", "The watched box must be easy to see."]),
]

# Production trees: rows of (count, name, picture) joined by arrows. "note" lines go in the tooltip.
TREES = [
    {"id": "simple", "name": "Simple", "levels": [
        ("Level 1", [[(2, "lumber camp", "Buildings/lumber_camp"), (1, "sawmill", "saw"), (2, "fletcher", "Buildings/fletcher"), (2, "arrow tower", "Buildings/arrow_tower")]],
         "Raw wood can go to stake traps or braziers instead."),
        ("Level 2", [[(3, "quarry", "Buildings/mine"), (2, "stonecutter", "Buildings/mason"), (2, "stone thrower", "Buildings/catapult")],
                     [(1, "sawmill + 1 stonecutter", "saw"), (1, "joiner", "bench"), (1, "heavy tower", "Buildings/ballista_mast")]],
         "Pick cheap stone shots or the combined heavy ammo.")],
     "risks": ["Raw wood stakes may beat every made item.", "Stone shots may replace arrows completely.", "Little building left after the first setup."]},
    {"id": "medium", "name": "Medium", "best": True, "levels": [
        ("Level 1", [[(3, "lumber camp", "Buildings/lumber_camp"), (2, "sawmill", "saw"), (2, "fletcher or stake yard", "Buildings/fletcher")],
                     [(1, "extra lumber camp", "Buildings/lumber_camp"), (1, "charcoal burner", "charcoal"), (2, "brazier", "brazier")]],
         "1 fletcher feeds 1 arrow tower; 1 stake yard makes a stake crate every 20 s."),
        ("Level 2", [[(3, "quarry", "Buildings/mine"), (2, "stonecutter", "Buildings/mason"), (2, "arrow head bench or mason's yard", "bench")]],
         "The 2 stonecutters plus 1 sawmill feed them. 1 bench feeds 1 heavy tower; 1 mason's yard makes a reinforced barricade every 20 s.")],
     "risks": ["Four different items on belts can be hard to read.", "Switching recipes may mean too much clicking.", "Reinforced barricades may become the safe answer to everything."]},
    {"id": "deep", "name": "Deep", "levels": [
        ("Level 1", [[(3, "lumber camp", "Buildings/lumber_camp"), (2, "sawmill", "saw"), (3, "parts bench", "bench")],
                     [(2, "shaft bench", "bench"), (1, "fletcher", "Buildings/fletcher"), (2, "tower", "Buildings/arrow_tower")],
                     [(1, "extra lumber camp", "Buildings/lumber_camp"), (1, "charcoal burner", "charcoal"), (3, "brazier", "brazier")]],
         "Parts benches can make trap frames or gear kits instead."),
        ("Level 2", [[(3, "quarry", "Buildings/mine"), (2, "stonecutter", "Buildings/mason"), (1, "grinder + 1 block yard", "wheel")],
                     [(1, "war shop", "Buildings/forge"), (2, "heavy tower", "Buildings/ballista_mast")]],
         "2 shaft benches + 1 grinder + 1 burner feed the war shop (heated stone bolts); 1 parts bench + 1 block yard feed a works yard (repairs, barricades).")],
     "risks": ["Too many items fill the belts.", "One missing part stops the whole last workshop.", "Fixing ratios in a two minute day may feel like work.", "The best layout may be copied every run."]},
    {"id": "anno", "name": "Game design's chains (Anno style)", "levels": [
        ("Level 2", [[(2, "mine", "Buildings/mine"), (1, "mason", "Buildings/mason")]], "Stone for walls and stone ammo."),
        ("Level 3", [[(3, "ore mine + 1 coal mine", "Buildings/mine"), (2, "forge", "Buildings/forge"), (1, "arrow maker", "Buildings/fletcher")]], "Iron arrows.")],
     "risks": []},
]


def picture(p):
    if p in SVG:
        return '<svg viewBox="0 0 40 40" aria-hidden="true">%s</svg>' % SVG[p]
    return None


def build_page():
    enemies = json.loads((build.CONTENT / "enemies.json").read_text())
    cards = [build.enemy_card(k, e, bool(e.get("boss"))) for k, e in enemies.items()]
    try:
        measured = json.loads(build.COUNTERS.read_text())
    except (OSError, ValueError):
        measured = {}
    icon_names = set(["Enemies/" + k for k in enemies] + [d[2] for d in build.DEFS] + [d[3] for d in build.DEFS if d[3]])
    for i in IDEAS:
        if "/" in i[5]:
            icon_names.add(i[5])
    icon_names |= {"Buildings/fletcher", "Buildings/lumber_camp", "Buildings/storehouse", "Buildings/arrow_tower", "Buildings/gate",
                   "Buildings/palisade", "Buildings/mason", "Items/arrow", "Items/wood", "Items/stone"}   # the belt drawings
    for a in ANSWERS:
        if a[2]:
            icon_names.add(a[2])
    for t in TREES:
        for _, rows, _ in t["levels"]:
            for row in rows:
                for _, _, p in row:
                    if "/" in p:
                        icon_names.add(p)
    data = {
        "cards": cards, "measured": measured, "maxRing": 3,
        "defs": [{"id": d[0], "name": d[1], "icon": d[2], "ammo": d[3], "kind": build.KIND_WORD[d[4]], "dps": round(d[5] * d[6], 1),
                  "air": "a" in d[7], "ground": "g" in d[7], "level": d[8], "ring": d[9], "words": d[10]} for d in build.DEFS],
        "icons": build.icon_cache(sorted(icon_names)),
        "svg": {k: picture(k) for k in SVG},
        "ideas": [{"group": g, "id": i, "name": n, "era": e, "tag": t, "pic": p, "line": l, "tip": tip} for g, i, n, e, t, p, l, tip in IDEAS],
        "groups": GROUPS, "answers": [{"id": a[0], "name": a[1], "icon": a[2], "svg": a[3]} for a in ANSWERS],
        "counters": [{"enemy": k, "word": ENEMY_WORD[k], "main": v[0], "also": v[1]} for k, v in COUNTERS.items()],
        "why": {"%s|%s" % k: v for k, v in ANSWER_WHY.items()}, "trees": TREES,
    }
    ids = {i[1] for i in IDEAS}
    for c in COUNTERS.values():
        for x in c[1]:
            assert x in ids, x
    page = build.with_common((HERE / "ideas_page.html").read_text())
    page = page.replace("/*DATA*/", json.dumps(data, separators=(",", ":")))
    for bad in ("—", "–"):
        assert bad not in page, bad
    return page


def main():
    out = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / "docs/ideas.html"
    s = build_page()
    out.write_text(s)
    print("wrote", out, len(s) // 1024, "KB")


if __name__ == "__main__":
    main()
