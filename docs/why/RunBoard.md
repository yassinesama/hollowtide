# RunBoard

1. Name: unity/Assets/Hollowtide/UI/Scripts/RunBoard.cs (IRunBoard, the RunLine it stores, RunBoardPlan: order, rank, the file's JSON) and its one store today, unity/Assets/Hollowtide/Bridge/LocalRunBoard.cs (a file under DataDir.Data; on the web that is the browser's database).
2. Job: keeps the finished runs (score line plus run summary) and answers the top N; two calls only, Submit and Top, both answering through a callback so a store over the network fits the same shape.
3. Why not an existing one: SaveSlot keeps one game to resume and Replays keeps films; neither keeps a list of finished runs, and the hosted leaderboard later must replace the store without touching the end screen or the menu board.
4. Who plugs in: the screens ask IUiGame.RunBoard (the bridge hands the local store); the end screen submits, the menu board reads the top 20. Those two screens, RunEnd and BoardPanel in UI/Scripts/LeaderboardScreens.cs, are not mechanisms: plain screens built on UiKit like NightPanel and StartMenu, nothing plugs into them, and no existing screen showed a finished run's rank and name or a list of runs. A hosted store is a second class behind the same interface, picked in the bridge; its server contract is docs/leaderboard-server.md.
5. Check: ui-check RunBoardPlanTests (order, ties, rank, the JSON both ways, a bad file reads as empty); the screens never compute a score, they copy the rules' RunScore through the bridge.

Approved: shift-audit, 21 Nov 2026 (condition: LocalRunBoard calls DataDir.Flush after each write, so the web keeps it)
