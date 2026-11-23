# The concept learner (23 Nov)

His idea: "having the different concepts of the game understood by the bot. But then it's kind of adding a weight on it. Like what's more important between two concepts at this moment? ... So it reinforce based on concept being used and not starting from zero." (docs/DESIGN.md, "Three bots side by side").

His goal since the afternoon of 23 Nov: every test game on the abbey arrives at night 9, the last winter night (holds nights 1 to 8). "Drop lane bot", "they should have all the choices", and never a total as the measure.

## What it is

The plan bot of tools/headless runs with an empty plan (base.json: no moves) and every concept it has (PlanBot.Concepts: rebuild, repair, aim, the build of each building kind of content/buildings.json placed from the map, upgrades, layouts...). Each time a concept would run, the plan bot asks this learner first, through its Chooser hook, and the learner says yes or no. The concept functions are the bots' own: nothing here copies them, and a new concept arrives here by itself.

The learner looks at the situation (Chooser.cs, Situation.Parts: the night, wood, planks and stone in the pile, the fire's life, towers standing, buildings hurt, whether a tank, runners, wood burners or a boss come, and how many buildings of each role stand, the roles read from the rules). For each concept it holds one weight per part of the situation. A concept runs when the weights times the situation, summed, is above zero.

## How it learns

The same shape as tools/learner: the cross-entropy method. A bell curve per weight; each generation 16 choosers drawn from it play the same fresh seeds (10000 and up, never the test seeds 1 to 4) up to night 9; the curves move to the best quarter. Reward: 100 per night held, up to 50 for the fire's lowest life over the nights, a quarter point per second the game lasted, a twentieth of a point per kill and a quarter point per kill on the night it falls (so games that fall on the same night are still told apart).

## Running it

- `bash tools/concept-learner/chunks.sh 4`: train without end, chunks of 4 minutes, each through the make target under the build lock, then the test games. Ends when every test game holds nights 1 to 8, or when tools/concept-learner/out/stop exists.
- `make concept-learner-chunk ARGS="train --minutes 4"`: one chunk, resumed from out/state.json
- `make concept-learner-chunk ARGS="eval"`: the best chooser on seeds 1 to 4: the night each game falls on, what hurt the fire that night, and the advice (out/advice.txt). A record (every sorted game as late or later, one later) goes to out/records.log and is filmed.
- `make concept-learner-chunk ARGS="films"`: its best and worst test game, filmed by the bots' film writer, added to his Replays menu as "Concept learner" (the other films stay)
