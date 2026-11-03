# Cast showcase, Unity twin

The same scene as the Godot one in game/, rebuilt in Unity 6000.3.24f1 with the Universal Render Pipeline (URP, Unity's standard renderer for games that also run on the web), so the two engines can be compared side by side. Same cast, same wandering, same sparring ring, same camera, keys, zoom and day and night switch. The top left line on screen starts with "Unity" so the two are never mixed up.

## How to run

From the repo root:

- `make unity-mac` builds the Mac app into unity/build/mac, and `make unity-run` opens it.
- `make unity-shots` takes the screenshots into game/docs/screenshots, named unity-01-day.png, unity-02-fight.png, unity-03-night.png and unity-04-zoomed-in.png.
- `make unity-web-build` builds the web version into unity/build/web, and `make unity-web-serve` serves it at http://127.0.0.1:8766/
- `make unity-open` opens the project in the Unity editor.

Unity needs a signed in account with an active Personal licence on this Mac (`unity auth login`, then `unity license activate`), or every command stops at once with exit code 198.

## Files

- Assets/Hollowtide/Scripts/CastShowcase.cs: the field, the light, the camera, the cast table, keys, zoom, labels, day and night, screenshots.
- Assets/Hollowtide/Scripts/CastMember.cs: one character: model, props, colours, wandering.
- Assets/Hollowtide/Scripts/SparringRing.cs: the fight dance.
- Assets/Hollowtide/Resources/HollowtideToon.shader: the toon light, the shadows and the outline in one shader.
- Assets/Hollowtide/Editor/Build.cs: makes the scene, builds the Mac and web versions, and sets the model import so animations play by name.
- The models are the same KayKit FBX files as the Godot version, under Assets/Hollowtide/Resources. The trees and rocks load through glTFast, Unity's official glTF reader.

## Differences found while building it

- Godot shows a model's animations straight away. In Unity they had to be switched to the old "Legacy" import to be played by name without building an animation state machine (a diagram of states and transitions).
- Godot gives toon shading as a material setting. In Unity it meant writing a shader by hand, about 110 lines.
- Godot's labels are 3D text nodes. Unity's 3D text needs the TextMeshPro add on, so the labels are drawn as screen text instead.
- Unity strips unused engine parts from the web build. The ring and the ground lose their collision shapes, which is harmless here, but the browser console logs a warning for each.

## Factory proof (camera key 5, or 6 to follow the hero)

East of the field, hand placed, its own scripts in Assets/Hollowtide/Scripts/Factory so none of it has to survive into the real game. Web address: http://127.0.0.1:8766/index.html?view=5 for the whole factory, ?view=6 to follow the hero, add &night=1 for night, &zoom=10 for the camera distance, &at=71_2 to look at one spot.

- A 42 metre belt with two corners: drill on an iron seam, 11 metres of belt, the forge (ore in, a bar out after 1.2 seconds), 31 metres more with the two corners, then a splitter sending bars alternately to the arrow tower and to the storehouse.
- The tower has a hopper of 10 shown above it; it goes up as bars arrive and down as the tower shoots the target. The storehouse shows its pile.
- A sample belt at the back carries one of every item in turn, each named when the camera is close, so the looks can be judged.
- The hero: click the ground to walk. At the storehouse, Space loads iron bars and L loads wood, up to 10, flying onto his back one by one with a bounce. At the tower Space unloads into the hopper, at the Hearthfire Space feeds wood and the flame grows. He leans under the load and the column sways with his steps. Left alone for 6 seconds he runs a demo loop by himself.
- Every number (belt speed, spacing, drill, forge, tower, hero) is in Assets/Hollowtide/Scripts/Factory/FactoryConfig.cs.

Models used, all KayKit and CC0. The Medieval Hexagon pieces were fetched by unity/tools/fetch-hex-pieces.sh into Assets/Hollowtide/Resources/HexFull.

| Thing | Model | Kind |
|---|---|---|
| Drill | building_mine_blue | KayKit |
| Forge | building_blacksmith_blue | KayKit |
| Arrow tower | building_tower_A_blue | KayKit |
| Storehouse | building_market_blue plus three crate_A_big | KayKit |
| Target the tower shoots | target | KayKit |
| Sample belt start and end | crate_A_small, barrel | KayKit |
| Hearthfire | eight rock_single_C round resource_lumber, flame made of three glowing balls | KayKit plus placeholder flame |
| Iron seam | a brown disc with five tinted rock_single_E | placeholder disc |
| Belt, corners, splitter | boxes and a striped scrolling surface | placeholder |
| Wood | resource_lumber, scaled down | KayKit |
| Stone | rock_single_C | KayKit |
| Iron ore | rock_single_E tinted rust | KayKit, recoloured |
| Coal | rock_single_C tinted black | KayKit, recoloured |
| Copper | rock_single_E tinted orange | KayKit, recoloured |
| Iron bar | grey box | placeholder |
| Silver | pale box | placeholder |
| Lapis | blue tilted box with a faint glow | placeholder |
| Arrows | arrow_bundle from the adventurers pack | KayKit |
| Iron arrows | arrow_bundle tinted steel grey | KayKit, recoloured |

Also in that pack and fetchable with the same script: barracks, lumbermill, windmill, watermill, well, castle, church, tower_B, a catapult tower, walls, fences, gates, sacks, a wheelbarrow and resource_stone.
