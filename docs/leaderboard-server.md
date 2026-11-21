# Leaderboard server: the contract (not built)

Today every run is kept on the device, in leaderboard.json under the game's data folder (the browser's database on the web), by unity/Assets/Hollowtide/Bridge/LocalRunBoard.cs. Later a small server keeps them for everyone. The screens do not change: a second class behind the same two calls (IRunBoard.Submit and IRunBoard.Top in unity/Assets/Hollowtide/UI/Scripts/RunBoard.cs) talks to the server, and UiGameBridge.RunBoard hands that one instead. Hosting is picked on the leaderboard card (Cloudflare Worker plus D1 is the pick; AWS API Gateway, Lambda and DynamoDB would take the same contract).

## One run line (the same fields as the file)

- runId: a random id naming the run. Today the end screen makes it when the fire goes out; with a server it is the run ticket's id, asked when the run starts (below).
- device: the hidden random id of this device, made once and kept in the file.
- name: what the player typed, at most 16 letters, "Keeper" when empty. No email, no account.
- map: "abbey" (the only board for now).
- nights: nights held. seconds: seconds held into the night it fell. fireHp: the Hearthfire's life at the last dawn.
- date: when it ended, UTC ("2026-11-21T10:00:00Z"). build: the build stamp ("21 Nov 18:00 quick").
- summary: cause (the enemy kind that put the fire out, or null), killed (monsters), built (buildings), minutes (played).

Order, best first: more nights, then more seconds, then more fire, then the older run (RunBoardPlan.Compare; the server sorts the same way).

## Endpoints

- POST /ticket with {device, map, build}: answers {runId, issuedAt}. Asked when a run starts. The server keeps it.
- POST /runs with one run line: answers {ok, rank, of}. The same runId sent again replaces that run (a new name typed after the end). Refused when: the runId has no ticket, the run claims more play time than has passed since its ticket (too fast for its ticket), the device sends too often (a limit per address and per device), or the name is rude (it is then stored as "Keeper").
- GET /top?map=abbey&n=20: the best line of each device, best first. One device is one line on the public board.
- GET /board: the public page, the same top 20.

## When the server is down

The game carries on. The run is still written to the device file; the hosted store sends what is waiting the next time it can, and Top falls back to the device's own runs. A run never blocks the end screen.
