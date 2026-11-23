# The learner (22 Nov)

His ask: "a bot that starts from the rules and reinforce learn somehow to then learn to play the game better and better ... He should control the hero and build things and try things out."

## What it can do

Only a player's commands, paid from the pile, the hero walking to anything out of reach (Player.cs):

- build any building kind the content lists up to the fire's third level (each kind is one action, read from buildings.json, so a new kind needs no code): towers at the spot that reaches the most road no tower reaches yet, camps and mines where the most untouched trees or rocks are, makers by the fire on the side of the camps
- lay a belt from a camp or maker with nowhere to send its goods: three actions, to the fire, to a tower with no belt in, to a maker (the rules' own belt route); one weight for all belts sent every camp to the fire and the towers stood empty all night
- a wooden wall line across each road at 10, 14, 18 or 22 m from the fire
- upgrade a tower, repair what is under 60 percent, rebuild a ruin, grow the fire
- the hero gathers wood by day and unloads it at the fire, or into the emptiest tower when its "hero.feed" weight says so; at nightfall he walks to a spot toward the road, and the towers and the hero get a focus (their own, archers first, the boss, the weakest)

## How it decides

Every game second each action (at night too, the hero kept at his spot unless a build walks him) gets a score: a weight times each thing it looks at (the day, wood, planks, stone, towers standing, camps, towers with no belt in, the fire's level, time left in the day, and how good that action's best spot is), summed. The best action above zero is tried. A few more weights say how to pick a tower spot, where belts go, which wall distances come first, where the hero stands and which focus to use. about 250 numbers in all, every one starting at zero: the bot starts knowing the rules and the commands, and nothing about what works.

## How it learns

The cross-entropy method, a kind of reinforcement learning that needs no gradient and no graphics card. It keeps a bell curve for every weight. Each generation draws 24 policies from it; each plays the same 4 fresh seeds (seeds 10000 and up, never the test seeds 1 to 12); the curves move to the best quarter. The reward is 100 per night held, up to 50 for how far into the losing night it lasted, up to 50 for the fire's lowest life each night, and a quarter point per monster killed. That last one is a hint on the way: without it the first run (24 generations) learnt that walls alone last longest into night 1 and never built a tower. Picked because a game is long (thousands of decisions, the reward only at each dawn), a game takes about a second on this Mac, and the CPUs play 10 games at a time: a method that only needs each game's score fits; one that needs a neural network and millions of steps does not.

## Running it

- `make learner-chunk ARGS="train --minutes 4"`: one chunk, resumed from tools/learner/out/state.json (under the build lock)
- `make learner-chunk ARGS="eval --seeds 1-12"`: the best policy so far on the test seeds, one line per game
- `make learner-chunk ARGS="play --seed 1"`: one game with every move it made
- `bash tools/learner/night.sh 08:00`: chunks until 08:00 with a pause between them, each waiting for `make quiet`; an eval every 5 chunks into out/evals.log; `touch tools/learner/out/stop` ends it after the chunk under way
- `bash tools/learner/films.sh --seeds 1-4`: the best policy plays the test seeds through the bots' own game loop (Tournament.Play, its outside bot hook), filmed in their format; its best and worst game join the films already in his Replays menu as "Brute force learner" (merge_films.py keeps the others)
- The bar: lane.json on the same seeds, out/lane-bar.txt
