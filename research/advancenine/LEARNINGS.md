# What advancenine (Ryan) actually does to build a big game alone, and what SHIFT should take from it

Written 2026-11-03 from 16 transcribed videos plus his Steam posts. Sources and file locations: /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/research/advancenine/SOURCES.md. Every claim below names the video and the minute. Timestamps are from auto subtitles, so they can be off by a few seconds.

One honest warning before the list. His headline is "I build systems so the game builds itself". When you look at what he shows, the generation is almost all on the ART side (textures, materials, trees, scatter, animation) plus the ENGINE side (object pools, data-oriented enemy systems, procedural terrain). He never shows enemies, towers, waves or balance being generated from data. Those he still designs by hand, one at a time, and he ships a small count of them (18 enemy types and 20 buildings after more than a year). So the lesson for SHIFT is his mindset and his art and engine tricks, not a ready-made content generator.

## (a) What he generates instead of hand-making, from what, with what tool

| What is generated | Input | Tool | Where he says it |
|---|---|---|---|
| Every ground texture (cliff, rock, dirt, grass), seamless and in endless variations | a "graph": noise patterns, tile samplers and blends, with knobs he can turn | Substance Designer | How To Make A Big Game (Alone) 02:32 to 03:34. "Instead of creating hundreds of hand-painted textures, I created a recipe that paints them for me." |
| Surface relief (rocky cliffs, grass blades) on flat geometry | the same graph outputs a normal map, which is a picture that tells the light how bumpy a flat surface should look | Substance Designer | Big Game 03:34 to 04:06 |
| Painted buildings: edge wear, dirt in crevices, colour variation | the 3D model's shape; a "smart material" reacts to edges and cavities | Substance Painter | Big Game 04:37 |
| Trees | simple spheres placed on a trunk; a scatter rule puts six-sided leaf cards over the spheres | Blender geometry nodes | Big Game 05:07 |
| The healing of the planet (dead ground to grass to clean water) | gameplay data: how much the player has built and terraformed | his own shaders and rules, "the art responds to gameplay" | Big Game 05:07 to 05:37. "I did not create every version of this planet. I created a set of rules to generate it automatically." |
| Player aiming animation for every weapon | the weapon is rotated to the target and the body follows, instead of a hand-made animation per weapon | his own code in Unity | Big Game 06:07 to 06:38 |
| Terrain of the regions | a procedural terrain system, details not shown | his own Unity tool | Steam post 17 Mar 2026, "allows me to create and iterate on environments much faster" |
| Rivers that fit the terrain | control points he clicks on the map (position, rotation, width); a mesh is rebuilt on every change, and texture coordinates carry flow direction and speed to the water shader | his own Unity editor script | Devlog 1 05:37 to 06:37; still his method two years later per I MADE An Open World Game 03:44 ("useful for fast prototyping, and fast is the name of the game") |
| Hanging ropes and magic trails | three points; a curve (a Bezier curve, the same maths that draws smooth car bodies) sags between them | his own Unity script | Secret Caverns 05:10 and 06:43 |
| Terrain colouring | a "triplanar" shader: grass goes on top, rock on the sides, automatically, whatever the shape | his own shader | Devlog 1 04:35, "it colors the objects automatically... I will need help painting it" |
| Soft edges where trees and rocks meet the ground | a coverage mask in the shader with noise on the border, per object type | his own shader | Nature 03:03 to 04:04 |
| Variety of a whole world | ONLY 5 trees, 3 rocks, 2 flowers and grass (Night Stones), or 3 terrain pieces, 3 trees and 4 rock formations (Project Tomorrow), placed with random rotation and scale within a range | Prefab Painter 2 (asset store), then his own placement | Nature 00:30 and 01:01; YOU Can Make Your Own Video Game 10:44 to 11:15 |
| Many different-looking NPCs from one model | a colour-shift shader on one mesh | his own shader | New Town 06:37 |
| "Lights" at night | bloom (a blur on bright pixels) instead of real lights, because real lights cost performance | Unity post-processing | New Town 07:10 to 08:42 |
| The whole game's colour mood | a LUT (a small colour lookup image) edited in Photoshop from one screenshot, applied to every frame | Unity post-processing and Photoshop | Nature 06:36 to 07:06 |
| Infinite variety from one sound | pitch and equalisation nudged a little on every play | FMOD now, Audacity before | YOU Can 12:46 to 13:16 |
| A spell sound | three sounds in sequence: cast, shoot, impact; swap any one phase and you have a new spell | bought sound bundle from WOW Sound, layered by him | Trailer Broke My Game 03:31 to 04:31 |
| Music that reacts | per-region theme with a day and a night variant; layers change when the player starts moving or swimming | composer John, adaptive music | Music 03:20 to 06:27; Internet Played My Game 03:33; I MADE 09:18 |

Things he does NOT generate, and says so or shows so: enemy types (each one is designed with its own rule, like the fang weed that only dies from behind, Kickstarter devlog 04:38 to 05:11), towers and buildings, waves, puzzles, towns (hand built, New Town 06:06), dialogue (written in Yarn Spinner, Abilities 06:36), balance (tuned by playtest feedback, see section c).

## (b) The shape of his pipeline and workflow

**Engine and the prototype-first rule.** Unity, C#. He starts every feature with the ugliest version that can be played: "I always have an idea of how something will look and feel, but my feeling is rarely right. Getting something I can play with helps me understand what I actually need to do" (Devlog 1 02:33 to 03:04). He grabbed an asset store character and Mixamo animations to get moving on day one (Devlog 1 03:04 to 03:34). "I like to get something in place quickly and then iteratively improve it over time" (Nature 07:37). "Build one small part at a time... I started by moving the player in a vast world of nothingness" (YOU Can 06:08 to 06:38).

**Tools live inside the engine.** When a workflow needs two programs he writes an editor tool instead. Rivers: "export the terrain into Blender, build the rivers, then import back... that is a pretty bad workflow since I will constantly be switching between two programs. So I will create a custom script that lets me build the rivers directly in Unity" (Devlog 1 05:06 to 05:37). Same pattern for ropes (Secret Caverns 05:10).

**Data drives the picture, not the other way round.** "Because the environment is driven by data, it can react in real time. The art responds to gameplay, not the other way around" (Big Game 05:07). The world state (how healed the planet is) is numbers; shaders read the numbers.

**How a new enemy gets in (as far as he shows it).** The enemy is a rule plus a look. The rule is designed by hand (moves only when you move, dies only from behind, blocks magic trails). The look is a model from an asset pack he modifies ("I do make use of asset packs, but I modify them so no one knows", YOU Can 10:44), coloured by shader, textured by smart material. At runtime enemies are not individual objects with their own brain: movement is one system, targeting another, damage another, and each system updates every enemy at once (the Unity DOTS approach, Big Game 08:09 to 09:09). Bullets, explosions and enemies are recycled from pools instead of created and destroyed (Big Game 07:39).

**How a new region gets in.** Procedural terrain (Steam 17 Mar 2026), a region goal (restore enough settlements, reach a population number, Steam 25 May 2026), a handful of new enemies and turrets per region (Steam 15 Sep and 6 Oct 2026), its own music theme (Music 01:02). Three regions in total for Early Access.

**Audio pipeline.** Sounds bought from Audio Jungle and WOW Sound, then combined and edited (Audacity before, FMOD now). Footsteps fire from animation events. Volume falls with distance using the real physics rule, the inverse square law (double the distance, a quarter of the volume), because the ear notices when that is wrong (Music 02:49 to 03:51). Music: Bosca Ceoil or BeepBox for a non-musician (YOU Can 12:16).

**Art pipeline.** Blender for modelling and rigging. Aseprite for pixel art. Lospec for a colour palette he never deviates from: "the easiest way to get a consistent art style is to use a color palette and do not deviate from it. This step alone will massively improve the look of your game" (YOU Can 09:44). Stylised on purpose because he cannot draw realistic art (YOU Can 09:12). Run cycle traced from Preston Blair keyframes (New Town 02:02). Glider traced from a da Vinci drawing (Abilities 09:08).

**Playtest pipeline.** Alpha testers from Kickstarter and Discord get builds on Steam (Windows, Mac, Linux, Steam Deck, New Town 02:32). He watches their recordings and fixes what they break (Kickstarter 06:12 to 08:15, Internet 06:08). Decisions by data when he can: cover art chosen by running Facebook ad variants and measuring clicks and wishlists (One Month 01:02 to 02:04).

**Daily workflow.** One hour at 8 am, one hour at 8 pm, on a four-year-old laptop. "I never, ever sit and think at my desk. I can think later." A to-do list in a Word document. "If I hit a roadblock on one task, I stop doing that task and move on to the next task" (Job and Kids 01:02 to 02:03). "Make fast, good decisions instead of spending three days trying to make the perfect one" (YOU Can 04:37).

**Trailer as a design tool.** He made the trailer before the game was done, showing what it WILL look like, because it "forces you to think through all the game's visuals and helps identify issues in the storyline" (Trailer 00:00 to 00:31).

## (c) What he says about scope and what to cut

- **Short is a feature.** A Short Hike "taught me that short games are a thing, and they should be a thing." He aimed Night Stones at a three-hour main quest (Devlog 1 01:02 to 02:33).
- **Tiny asset list, big world.** Five trees, three rocks, two flowers (Nature 00:30). Three terrain pieces, three trees, four rocks for all of Project Tomorrow (YOU Can 10:44). Variety comes from scale, rotation, colour and shader, not from more assets.
- **Three pacing ingredients, no more.** "As a solo developer I do not have the bandwidth to support a lot of elements, so my plan is to use exploration, story and puzzles as the pacing elements" (New Town 04:35 to 05:05). He picks which few things alternate and refuses the rest.
- **Cut grass.** Literally: too much grass looked noisy AND took forever to paint, so he deleted it and used a better base texture (Nature 02:03 to 02:33). Anything that is both slow to make and not clearly better goes.
- **Cheap stand-ins for expensive things.** Bloom instead of lights (New Town 07:10), noise textures instead of fluid simulation (Devlog 1 05:06), normal maps instead of geometry (Big Game 03:34), a blink routine instead of a face rig (Abilities 04:35).
- **Biggest regret: the demo came too late.** "The biggest mistake I have made on the project is not releasing a demo earlier. I released a playable demo in December, nine months into the project, and as soon as I did I knew a significant portion of the game would have to be redone: too much dialogue, no one liked the controls, the camera moved too much, the puzzles were way too easy" (1 Year 02:01 to 02:32). After Project Tomorrow's demo he shipped two overhauls in three weeks (TechTimes, Steam 21 Aug and 1 Sep 2026).
- **Players want content and feel, not more story.** "What most people did not like was the lack of game content" after the Kickstarter (Kickstarter 04:06 to 04:38). The fixes after Next Fest were all feel: separate jump and interact buttons, a weapon, small treasure scattered everywhere instead of two coins in a chest, less camera movement, a harder first cave (Internet 04:38 to 07:38).
- **Build the risky ability early even if it unlocks late.** He built flying in month two "to be sure the player cannot fly off the map anywhere during gameplay" (Abilities 08:37).
- **Design rules that make a feature cheap.** Enemies move only when you move, "a turn-based mechanic in real time", which removes the need for enemy AI timing and difficulty tuning (1 Year 06:07; I MADE 07:17). No death, a checkpoint reset instead (1 Year 03:33). Caves double as fast travel so one asset serves two jobs (Secret Caverns 03:33 to 04:03).
- **Do the hardest localisation case first.** Chinese first because it has thousands of characters, "complexity I would rather figure out now" (Cozy 08:42).
- **Schedule slips are allowed, once and openly.** He moved the release from June to October when the audience called the plan aggressive (Abilities 01:31).
- **Pick the engine in a day.** "The only wrong choice is spending so long trying to pick the perfect engine that you never start" (YOU Can 04:07).

## (d) Engine and tools he uses

- Engine: Unity, C#. Performance stack for Project Tomorrow: DOTS (systems update arrays of enemies, all CPU cores), Burst compiler, object pooling (Big Game 07:39 to 09:09).
- 3D: Blender (modelling, rigging, geometry nodes for trees). Mixamo for starter animations.
- Textures: Substance Designer (procedural seamless textures and normal maps), Substance Painter (smart materials on models).
- 2D: Aseprite. Palettes from Lospec.
- Scatter: Prefab Painter 2 (Unity asset store). Nature pack and character from the asset store, modified.
- Shaders: hand written, his main art tool ("painters have paint to apply colour and I have shaders", 1 Year 01:31 to 02:01).
- Camera: Cinemachine following an invisible "ghost" that lags the player for smooth motion (Devlog 1 03:34).
- Dialogue: Yarn Spinner, free and open source, scripts read like a play (Abilities 06:36 to 07:06).
- Audio: FMOD (now), Audacity (before), Audio Jungle and WOW Sound libraries, ChipTone on itch for a synth beep (Abilities 08:07), Bosca Ceoil or BeepBox suggested for music.
- Particles: Unity particle system plus the Cartoon Coffee effects pack (Trailer 05:01).
- Post-processing: LUT colour grading, bloom.
- Distribution and feedback: Steam builds for Windows, Mac, Linux and Steam Deck; Discord; Kickstarter alpha testers; Facebook ads as an A/B test tool.

## (e) Apply to SHIFT: a one-month jam with reusable modules

SHIFT, as drafted in /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/DESIGN.md, is 2.5D top-down, medieval fantasy, three tower types, three shifts, outposts for intel, a pure simulation module under sim/ with the engine on the other side of two doors. Engine still open between Godot GDScript and C#.

### Take these

1. **Rules not assets, applied to sprites.** His whole art method is "one base thing, many looks by rule". For 2.5D sprites that means: one enemy body sprite per silhouette, with palette swaps per enemy type (his NPC colour shader, New Town 06:37), scale and rotation jitter per instance (YOU Can 10:44), and a palette locked from Lospec (YOU Can 09:44). Fits a jam because it turns "18 enemies to draw" into "4 silhouettes to draw plus a table of colours and sizes". Put the table in sim/ data and the swap in the engine layer.

2. **Tiny asset list written down on day one.** Decide the list the way he did (five trees, three rocks) before drawing anything: for SHIFT something like 4 ground tiles, 3 tree sprites, 2 rock sprites, 1 wall, 3 tower bases, 4 enemy silhouettes. Everything else is colour, scale, rotation and shader. Reason: a month cannot absorb an open asset list, and his worlds prove the small list reads as rich.

3. **Procedural ground textures, free version.** His Substance Designer recipe (noise plus tiling plus blend) exists free as Material Maker (open source, Godot based, outputs PNG) or as a 100-line Python noise script. Generate the 4 ground tiles and their variations from noise instead of painting them, and regenerate when the palette changes. Fits because the outputs are plain PNGs, so the module is engine independent.

4. **Coverage mask and triplanar thinking for 2.5D.** The 2D version of his soft-edge trick is an auto-tiling rule plus a noisy blend sprite at every tile boundary. One shader or one generated edge-sprite set replaces hand-placed transitions (Nature 03:03). Worth it only if the map is generated; on a handmade map it is a nice-to-have.

5. **Data drives the picture.** Season and day-night shifts in SHIFT should be numbers in sim state that the engine's shader reads (tint, snow coverage, light level), exactly like his planet healing (Big Game 05:07). One shader parameter per shift beats three art sets per tile.

6. **Pools and systems over objects.** His DOTS idea without DOTS: in sim/ keep enemies, projectiles and towers as arrays of plain data updated by a few functions (move all, target all, damage all), not as one object with a brain each. That is already the shape of a pure deterministic sim, and it makes thousands of enemies cheap in any engine. On the engine side, recycle sprites from a pool (Big Game 07:39). Fits the module goal directly.

7. **Editor tools inside the engine for anything you place more than ten times.** His river tool rule (Devlog 1 05:06). For SHIFT: a path-point tool that rebuilds the enemy road mesh, and a scatter brush with random scale and rotation. Only if the map is handmade; if the map is generated the generator is the tool.

8. **Sound by recipe.** Three-phase spell sounds (cast, shoot, impact) from a small library, and pitch jitter on every repeat (Trailer 03:31, YOU Can 12:46). Three towers times three phases from maybe eight source clips. Cheap, big payoff on the Audio voting category. Music with BeepBox, one theme with a day and a night layer like his composer did (Music 04:54).

9. **Playable before pretty, demo in week one.** His biggest regret was nine months without a demo. For a month, the equivalent is an ugly playable build at the end of week one in front of two or three people, then the two-overhaul habit. Also his list of what testers actually complained about (controls, camera, too easy, too little content, two coins in a chest) is a free checklist.

10. **Build the scariest system first.** He built flying early because it could break the whole map. For SHIFT that is the shift mechanic itself (season or day-night changing tower and enemy rules), because if it is not fun the theme interpretation score dies with it.

11. **Three pacing ingredients, named.** He chose exploration, story, puzzles. SHIFT should name its three (defend wave, feed towers, scout outpost) and refuse a fourth during the jam.

12. **A trailer-style storyboard on day two.** A 30-second mock of the finished game (he made the trailer first, Trailer 00:00) is a cheap way to agree on the look and catch missing pieces before coding them. For a jam this can be three drawn frames, not a video.

### Leave these

- **Substance Designer and Painter.** Paid, built for 3D materials with normal maps. Nothing to paint smart materials onto in a sprite game. Use Material Maker or a noise script for the tile textures instead (see point 3).
- **DOTS and Burst.** Unity only, steep setup, and only needed for thousands of enemies. The sim-as-arrays design (point 6) gives most of the benefit in any engine. Revisit after the jam if the module is reused for a bigger game.
- **Blender geometry-node trees and smart-material buildings.** 3D pipeline. In 2.5D a tree is one sprite plus scale and colour variants.
- **A composer, Kickstarter, Facebook ad tests, Next Fest.** Audience and marketing machinery for a two-year commercial project. For a jam the vote page is the test.
- **Procedural terrain as he does it.** He built it after a year and still tunes regions by hand. For a month, follow DESIGN.md open question 3: one handmade map unless the generator is also the editor and exists by week one. Generate decoration (scatter, ground variation) in any case, since that is cheap and his method proves it.
- **Hand-designed enemy per rule, eighteen of them.** His enemy count after a year is 18 and each one took a video. SHIFT's "many enemy types with many answers" needs a different method than his: an enemy table (speed, armour, weakness, resist, silhouette, palette) in sim/ data and a generator that combines rows, which he does not do. His only transferable enemy trick is the cheap rule that removes a whole system (enemies move only when you move removed AI timing), which for a tower defence could be "enemies only walk during the day shift, towers only reload at night" or similar.
- **Yarn Spinner dialogue.** SHIFT has no dialogue budget in a month. Outpost intel can be one line of data per outpost.

### One-line summary

Copy his mindset (a small list of base things, variety by rule, data drives the picture, systems over objects, demo early) and his cheap tricks (palette lock, scale and rotation jitter, noise textures, coverage edges, pooled sprites, three-phase sounds with pitch jitter), and skip his tool choices, because they are a 3D Unity pipeline for a two-year commercial game, not a one-month 2.5D jam.
