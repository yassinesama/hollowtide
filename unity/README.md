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
