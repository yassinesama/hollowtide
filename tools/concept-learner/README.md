# The concept learner (23 Nov)

His idea: "having the different concepts of the game understood by the bot. But then it's kind of adding a weight on it. Like what's more important between two concepts at this moment? ... So it reinforce based on concept being used and not starting from zero." (docs/DESIGN.md, "Three bots side by side").

## What it is

The plan bot of tools/headless plays the lane plan (tools/headless/bots/lane.json) with its 16 concepts (rebuild, repair, upgrade, grow, spare, counter, aim, stone, stonearrows, junctions, overflow, belts, camps, depot, sight, offroad; PlanBot.Concepts says what each does). Each time a concept would run, the plan bot asks this learner first, through its Chooser hook, and the learner says yes or no. The concept functions are the bots' own: nothing here copies them.

The learner looks at the situation (Chooser.cs, Situation.Parts: the night, wood, planks and stone in the pile, the fire's life, towers standing, buildings hurt, whether a tank, runners, wood burners or a boss come). For each concept it holds one weight per part of the situation. A concept runs when the weights times the situation, summed, is above zero. 16 concepts times 12 parts: 192 numbers.

It does not start from zero: it starts as the lane bot (the concepts lane knows lean +1, belts leans -1, every other weight 0), so its first game is lane's game. Learning then finds when a concept should be off, or on when lane has it off.

## How it learns

The same shape as tools/learner: the cross-entropy method. A bell curve per weight; each generation 16 choosers drawn from it play the same fresh seeds (10000 and up, never the test seeds 1 to 4); the curves move to the best quarter. Reward: 100 per night held, up to 50 for the fire's lowest life over the nights, a quarter point per second the game lasted, a twentieth of a point per kill and a quarter point per kill on the night it falls. The last three are there because every chooser fell on night 4 in the first run: without them all games scored the same and nothing was learnt.

## Running it

- `make concept-learner-chunk ARGS="train --minutes 4"`: one chunk, resumed from out/state.json
- `make concept-learner-chunk ARGS="eval"`: the best chooser and lane on seeds 1 to 4, then the advice: when each concept ran and which concepts weigh most in which situation (out/advice.txt, out/best-chooser.json)
- `make concept-learner-chunk ARGS="films"`: its best and worst test game, filmed by the bots' film writer, added to his Replays menu as "Concept learner" (the other films stay)
