# Changelog

## 2026-11-03

### Shipped

- The Godot 4.6.3 project in game/, set up for the web (the Compatibility renderer).
- The cast showcase scene: ten characters wandering a green field with names over their heads, and the Hero and the Armoured husk sparring forever in a ring in the middle. Toon shading, a dark outline, and D toggles day and night over two seconds. Camera keys: O orbit, Q and E turn, wheel zoom, F close look at the ring.
- A Makefile at the repo root: make run, make web (export plus a local server at http://127.0.0.1:8765/), make shots, make import, make web-templates.
- Screenshots of day, the fight and night in game/docs/screenshots.
- Design settled in chat and written to docs/DESIGN.md: three shifts (day/night, season, ammo), three towers named by what they shoot, hero rides by day and fights on foot by night, shared stockpile per storehouse chain, RTS economy with one refining step, outposts as the source of wave intel, Hearthfire as the lose condition, KayKit cast first, Godot 4 GDScript with a pure sim.
- Research ingested by the shift-game-collect-info session: research/advancenine/LEARNINGS.md (solo production method, 16 videos) and research/real-civil-engineer/FEEL.md (Tower Factory, the loop Yassine liked). Mindustry video transcript in docs/mindustry-video-transcript.vtt. KayKit preview sheets in research/kaykit-previews/.
- Project moved from workspace/personal/shift to workspace/game-jams/game-off-2026/hollowtide. The name is a placeholder.
- Godot zoom reworked: from the whole field down to sword length, a smooth glide, the camera tilts to a side view when close, round + and - buttons bottom right, trackpad pinch and two finger scroll. New screenshot game/docs/screenshots/04-zoomed-in.png.
- The Unity twin of the scene written in unity/ (Unity 6000.3.24f1, URP): same cast table, same wandering, same sparring steps, same camera, keys and day and night, a hand written toon and outline shader. Makefile targets unity-mac, unity-run, unity-shots, unity-web-build, unity-web-serve. Built and checked: the Mac app runs, the web build renders in Chrome at http://127.0.0.1:8766/, screenshots in game/docs/screenshots/unity-*.png. game/tools/web_shot.py screenshots a running web build after a real wait.

- A training yard in both engines, same steps and numbers: the Mage casts fireballs from the staff tip at a Runner (trail, own light, explosion, every fourth hit the Runner collapses into bones and gets back up), the Archer shoots crossbow bolts in an arc at an Armoured husk who blocks with the shield. The sword fight got hit stop (a 0.08 s freeze), sparks, a white flash on the one hit, a light flash, a small camera shake and a glowing sword trail. Camera keys 1 to 4 jump to the field, the ring, the mage lane and the archer lane.
- Godot: game/scripts/effects.gd and game/scripts/combat_yard.gd. Unity: unity/Assets/Hollowtide/Scripts/Effects.cs and CombatYard.cs, plus a glow shader.
- Both web builds read the page address (view, night, zoom), and make web-shot takes screenshots in a hidden browser. game/tools/contact_sheet.py tiles a burst of frames into one picture.

- Design pass three, the full factory version, in docs/DESIGN.md: belts feed towers directly (Mindustry), six cliche towers fed by minerals (arrow, flame, frost, tesla, holy, catapult), storehouses into one pile, bottom bar and free placement, barracks fed by belt with the Hearthfire as unit cap, target rules, hero kept small with the visible stack on his back, no coins, no workers, no horse, frozen lakes in winter. docs/DESIGN.md now says Unity.
- Visual review page docs/review/index.html, served by make docs-serve on http://127.0.0.1:8790/review/ with every box tagged decided, assumed or researched.

### Next

- Yassine reviews the page; then the ring 1 brief goes to the builder session.
- Engine decided on 2026-11-03 after the side by side: Unity (6000.3.24f1, URP, C#, web build). The unity/ folder becomes the game; game/ (Godot) stays as the reference until he says to remove it.
- Before shipping on itch: switch the Unity web build to compressed files (it is uncompressed now so the plain local server works), and soften the two hard light rings in the Unity toon shader if they bother him.

- Pick the real name and rename the folder.

### Notes

- Tower Factory, the game in the video Yassine liked, does NOT feed towers per shot: belts fill one central pile and towers are bought from it. That is why only the mage tower drinks per shot here.
- advancenine generates art and engine plumbing, never enemies or balance. Those he hand designs, few of them, one rule plus one look each.

- Godot 4.6 imports the KayKit FBX files directly, with all their animations, so the glTF versions were not needed.
- The adventurer models come with every weapon already attached and visible at once (the Knight holds five shields). The cast table hides the extras by part name.
- The skeleton models carry no weapons; the blade, shield and staff are added on the hand bones.
- An outline that grows each mesh in its own units made black spikes on the skeleton models. Growing it by a fixed number of pixels on screen fixed it.
- The full Godot template pack is 1.2 GB. GitHub allows partial downloads, so game/tools/fetch_web_templates.py reads the pack's table of contents and pulls only the four web files, about 40 MB in under a minute.
- Unity will not start on this Mac right now: its licence check fails (exit 198, "Access token is unavailable", no Personal licence active). Signing in to Unity Hub fixes it; the agent cannot type passwords. The Unity project was created from the template before the check failed, then the render settings were copied from tandem-unity, which builds with the same Unity version.
- The Unity project uses the old style "Legacy" animation import so clips can be cross faded by name, the way Godot plays them, without an animation state machine.
- Signing in to Unity (unity auth login, then unity license activate for the free Personal licence) fixed the exit 198. The first sign in failed on a short network drop.
- Unity numbers on this Mac: Mac build 56 s the first time and 10 s after, 158 MB app; web build 149 s, 61 MB on disk, about 21 MB zipped. Godot web export takes seconds, 49 MB on disk, about 22 MB zipped. So the download size is a tie; the build wait is not.
- The Unity outline was invisible at 2.5 pixels, the same as Godot at 2.2. Both need about 5 pixels on this Retina screen.
- Unity self shadowing came out striped (shadow acne) with the hard on or off light. Reading the shadow a few centimetres off the surface fixed it.
- Godot screenshot runs kept quitting early while Yassine was using the Mac: the game window pops up in front and gets closed. Screenshots now come from the web builds in a hidden browser instead.
- A new GDScript class (class_name) is invisible to other scripts until an import pass refreshes Godot's class list: run make import after adding one, or every script that uses it fails to load.
- Additive glow (light added on top) goes white on sunny grass. Fire and sparks use normal see through colour instead; only the sword trail and the fireball core stay additive.
- Godot's toon material is lit by every lamp for free. The hand written Unity toon shader only knew the sun, so the fireball lit nothing until a loop over the other lights was added (two hard bands, which reads more cartoon and less soft than Godot).
- Unity has a built in TrailRenderer for the sword trail; Godot needed a 40 line ribbon mesh by hand.
