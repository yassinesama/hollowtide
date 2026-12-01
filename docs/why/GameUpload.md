# GameUpload (and HostedRunBoard)

1. Name: unity/Assets/Hollowtide/Bridge/GameUpload.cs with its browser side GameUpload.jslib, and unity/Assets/Hollowtide/Bridge/HostedRunBoard.cs; the server is game/server/worker.js (a Cloudflare Worker and a D1 database, tables in game/server/schema.sql).
2. Job: GameUpload sends each web player's game (the whole save text: header, then every command) to our server, so we can replay it on the build it was played on; HostedRunBoard sends finished runs to the shared leaderboard and reads it back.
3. Why not an existing one: RunLog writes the same commands but only to a file on the Mac; SaveSlot keeps one game on the device and is off for the tutorial; LocalRunBoard keeps runs on the device only. GameUpload reuses the sim's own save text (no second format) and HostedRunBoard wraps LocalRunBoard behind the same IRunBoard, as docs/leaderboard-server.md planned.
4. Who plugs in: RealSim calls GameUpload.Start at each run start and GameUpload.Tick after each tick; UiGameBridge hands HostedRunBoard as the run board; HostedRunBoard passes the typed name to GameUpload.Name. Nothing else.
5. Check: game/server/check.sh (make server-check) against the live server: a longer copy replaces a shorter one, a shorter one is ignored, a name sticks, one board line per device. Check runs (TestRun.Muted) never send.

Approved: feed-the-towers-lead, 1 Dec 2026 (his ask, jam day; shift-audit to look after the deadline)
