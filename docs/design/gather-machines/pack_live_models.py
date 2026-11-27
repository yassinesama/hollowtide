#!/usr/bin/env python3
"""Packs the game's model files the live page needs (live.html: the sawmill, the fletcher, the barracks, the fishing machine, the lumber camp and the mine working) into live-models.js,
one base64 string per file, so the page opens from the board's /doc/ link (which serves .js but not .glb) and from disk.

Usage: python3 docs/design/gather-machines/pack_live_models.py   (run again after the models change)
"""
import base64
import json
import pathlib

ROOT = pathlib.Path(__file__).resolve().parents[3]
ART = ROOT / "unity/Assets/Hollowtide/Art"
FEEL, OAK, TREES = ART / "Feel/wood-set", ART / "Models/oak", ART / "Feel/trees"
FILES = [FEEL / "saw_table.glb", FEEL / "saw_table_plank.glb", FEEL / "saw_table_stone.glb", FEEL / "saw_table_iron.glb",
         OAK / "combiner.glb", FEEL / "combiner_plank.glb", OAK / "combiner_stone.glb", FEEL / "combiner_iron.glb",
         FEEL / "combiner_stick.glb", FEEL / "combiner_head.glb", FEEL / "combiner_stick_head.glb",
         FEEL / "barracks.glb", FEEL / "barracks_plank.glb", FEEL / "barracks_stone.glb", FEEL / "barracks_iron.glb",
         FEEL / "fishery.glb", FEEL / "fishery_plank.glb", FEEL / "fishery_stone.glb", FEEL / "fishery_iron.glb",
         FEEL / "item_fish.glb", FEEL / "pond.glb",
         FEEL / "lumber_camp.glb", FEEL / "lumber_camp_plank.glb", FEEL / "lumber_camp_stone.glb", FEEL / "lumber_camp_iron.glb",
         OAK / "mine.glb", FEEL / "mine_plank.glb", OAK / "mine_stone.glb", FEEL / "mine_iron.glb",
         TREES / "tree_conifer.glb", TREES / "tree_leafy.glb", TREES / "tree_stump.glb",
         OAK / "item_wood.glb", OAK / "item_plank.glb", OAK / "item_stone.glb", OAK / "item_stone_arrow.glb", OAK / "belt_straight.glb"]

out = pathlib.Path(__file__).with_name("live-models.js")
data = {f.stem: base64.b64encode(f.read_bytes()).decode() for f in FILES}
out.write_text("// Written by pack_live_models.py: the game's model files, base64, for live.html.\nwindow.GLB = " + json.dumps(data) + ";\n")
print("wrote", out, round(out.stat().st_size / 1e6, 1), "MB,", len(data), "models")
