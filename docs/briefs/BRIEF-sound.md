# Brief for shift-sound: the game's sounds

Written 2026-11-05 by shift-game-design (the session that coordinates the workers). Plain words, full paths.

## Your job

Yassine, 5 Nov 17:35: "one session for the sound, because the walking is very ugly at the moment. Make it return a few choices for me, and then it fits the speed." You own the sounds: the files under /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/Assets/Hollowtide/Art/Audio/ (taken over from shift-content today), the table /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/content/sounds.json (which clip plays on which event, volume, how often; the sim's event names are listed in docs/CONTRACT.md) and the review pages under /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/sound/. You never edit anything else; playback code is shift-world's, ask shift-game-design when a new hook or a change in playback (pitch, spacing, fade) is needed.

## Read first

- /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/CONTRACT.md sections 1, 7b2 and 8, and the events list (search "Events returned by").
- /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/content/sounds.json and its "note" fields: HeroStep plays every 0.35 s while the hero walks.
- /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/DESIGN.md decisions log entry "Sound (Yassine, 5 Nov 15:00)": two toggles, music and sounds, the winter wind bug.
- The skill /Users/yassineboujida/.claude/skills/visual-review-page/SKILL.md: how Yassine wants review pages (colour, icons, one line each, details in tooltips).

## First task: the hero's footsteps

1. Find 3 or 4 candidate footstep sets, free to use (CC0 or CC-BY with the credit noted): grass or earth steps for a medieval hero, short, dry, no reverb. Sources: freesound.org, kenney.nl, opengameart.org, sonniss GDC packs. Keep the source URL and licence for each in docs/sound/CREDITS.md.
2. Build one page, /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/docs/sound/footsteps.html, following the skill: one card per candidate with a play button for a single step and a play button for a 4 second walk loop at the hero's real pace (the hero walks at hero.json speed with a step every 0.35 s today; if the pace should come from the speed, say the number you used). Also the current sound as card 0 so he hears the difference. Tooltips carry source, licence, length, loudness. Run the skill's page_test.py.
3. Send shift-game-design the full path. Yassine picks; then you cut the chosen set into 4 to 6 step variants (no two identical steps in a row), normalise loudness, export as .ogg, put them in Art/Audio/, and update sounds.json so the step rate follows the hero's actual speed (if that needs a playback change, ask: shift-world owns playback).
4. After footsteps, go through the rest the same way, worst first: the axe hit, the pick, belt hum, tower shots, enemy deaths, the dawn and dusk cues, the winter day music overlap bug (two music loops at once in winter days). Every change gets a card on a page before it lands; nothing lands unheard by Yassine except obvious fixes.

## How to work

- No Unity runs of your own (builds, shots, playtests): ask shift-game-design for a grant. While a run is in flight ("run in flight: no saves") do not save under unity/ or content/; wait for "saves are fine".
- Audio files are imported by Unity on the next build; keep every clip short and in .ogg; the web build applies its own quality settings (shift-world's SmallerImports.cs).
- Commit only your files, by explicit path, plain messages, no AI attribution lines, never push. One changelog line per commit, sent to shift-game-design.
- No subagents. One bash command per call. Plain beginner-friendly language. No em dashes, en dashes or double hyphens. Full absolute paths and full URLs when you name a file or a page.
