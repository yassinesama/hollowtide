# Guard weights

Frozen copies of the brain for the other sessions' guards (their before and after games). Copy a file to tools/concept-learner/out/NAME.json and pass `--state NAME --stage 3 --camp-cap 0 --hidden 12`.

Which weights a file plays: since commit 837821bc (24 Nov) every mode plays the CENTRE of the bell curve (the weights' averages) unless `--play best` is passed; before that commit every mode played the best copy so far.

- brain-round-81.json: frozen for its BEST COPY (round 81, night 4 held 4 of 4 in the full game and with the towers alone on seeds 1 to 4, scripts 9da86170, content 04062310). On 837821bc or newer pass `--play best` to play that brain; without it the file's centre is played, which is another brain.
- brain-round-83-centre.json: the CENTRE at round 83 (nights 1 to 5 held 4 of 4 in the full game and with the towers alone on seeds 1 to 4, night 6 in 1 of 4 full games; pin c18ce450, content 04062310). Its best copy is set equal to its centre, so it plays the same brain on any commit, with or without `--play`.
- brain-round-90-centre.json: the CENTRE at round 90 (nights 1 to 5 held 4 of 4, night 6 in 2 of 4 full games; pin 74b098ff, content 04062310, stage 3). It overbuilds (about 22 towers on night 6, 7 never fed) and shows 189 goods a game on belts to towers that cannot take them: the brain to replay that fault with. Plays the same on any commit.
- brain-round-95-centre-set-aside.json: the CENTRE at round 95, trained on code before the towers first split and set aside (training went on from round 90 instead). Kept for the split leak on night 6 (129 goods a game in the full game, pin 482f3600, stage 3). Plays the same on any commit.
- brain-round-90-passed-night6.json: the CENTRE at round 90 as it passed night 6 on 24 Nov (full game 8 of 8 on the wide test seeds 1, 3, 4, 8, 9, 14, 15, 17; pin 40e7926a, content 04062310, stage 3). The same weights as brain-round-90-centre.json, with the nudge sizes of need:repair and need:upgrade widened (that changes training, not play). Plays the same on any commit.

New guard files are centres made the same way, so `--play` never matters for them.
