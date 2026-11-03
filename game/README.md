# Cast showcase

A small Godot 4.6 scene that shows every character of the game walking around a green field, plus the Hero and the Armoured husk sparring in a ring in the middle. No gameplay, no economy: it is only there to see what the cast looks like and how it moves.

## How to run

From the repo root (the folder that holds this game folder and the Makefile):

- `make run` opens the scene in a Godot window.
- `make web` exports the web build into game/build/web and serves it at http://127.0.0.1:8765/
- `make shots` takes the three screenshots into game/docs/screenshots and quits.
- `make web-templates` installs the Godot web export templates if a new Mac does not have them. It pulls only the web pieces (about 40 MB) out of the 1.2 GB template pack.

Keys in the scene:

- D: day or night, the sky and light change over two seconds.
- O: slow camera orbit on or off.
- Q and E: turn the camera by hand.
- Mouse wheel, or + and -: zoom.
- F: close look at the ring, press again to go back.

## What is in the scene

- A 34 by 34 metre green field, trees and rocks around the edge, four trees inside.
- Ten characters, each with its name floating over its head (gold names for our side, purple for the Hollow). Each one picks a random spot, walks there facing where it goes, waits one to two and a half seconds, and repeats. Nobody walks through the ring.
- In the ring, a second Hero and a second Armoured husk circle each other, one steps in and swings, the other flinches or blocks and slides back a little, both step back out, and the roles swap. Forever, nobody loses health.
- Look: toon shading (light is either on or off, no soft gradient), one sun, and a dark outline around every character.

## Who uses which model

All models are KayKit, CC0, FBX, copied from the tandem-unity assets folder. Godot 4.6 imports the FBX files directly, so the glTF versions were not needed.

| Cast member | Model | Props and colour |
|---|---|---|
| Hero | Knight.fbx | its own one handed sword and round shield, other weapons hidden |
| Archer | RogueHooded.fbx | its own one handed crossbow, quiver.fbx added on the chest bone |
| Mage | Mage.fbx | its own staff, spellbooks and wand hidden |
| Builder | Barbarian.fbx | its own one handed axe as the hammer stand in, clothes tinted orange |
| Farmer | Barbarian.fbx | no weapon, no helmet, clothes tinted green |
| Runner | Skeleton_Minion.fbx | runs at twice the walking speed |
| Armoured husk | Skeleton_Warrior.fbx | Skeleton_Blade.fbx in the right hand, Skeleton_Shield_Large_A.fbx in the left |
| Ice elemental | Skeleton_Mage.fbx | tinted blue with a blue glow, Skeleton_Staff.fbx |
| Fire elemental | Skeleton_Mage.fbx | tinted red with an orange glow, Skeleton_Staff.fbx |
| Ghost | Skeleton_Rogue.fbx | 50 percent see through, floats and bobs, glides in its idle pose |

The trees and rocks are glTF files from the KayKit medieval hexagon pack, in game/assets/kaykit-hexagon.

## Files

- game/scenes/cast_showcase.tscn: the scene, one node with the script below.
- game/scripts/cast_showcase.gd: builds the field, the light, the camera, the cast table, the keys and day or night.
- game/scripts/cast_member.gd: one character: loads the model, hides and adds props, recolours it, the label, the wandering.
- game/scripts/sparring_ring.gd: the fight dance in the ring.
- game/scripts/outline.gdshader: the dark outline.
- game/tools/inspect_model.gd: prints the parts, bones and animations inside a model.
- game/tools/fetch_web_templates.py: installs only the web export templates.

## What did not work, or is rough

- The first outline pushed each mesh outward in the model's own units, and the skeleton models came out with big black spikes. The outline now pushes outward a fixed number of pixels on screen instead, which works on every model. On sharp low poly corners the line is a little broken, which reads as hand inked.
- The quiver's place on the Archer's back is a first guess, not checked close up.
- The Ghost glides in its idle pose instead of walking, on purpose. A proper float animation would be nicer.
- Labels can overlap when two characters stand close together.
- The web build is the single thread version, so it runs from a plain local server with no special headers. It was checked once in headless Chrome: the field, the cast and the labels all render.
