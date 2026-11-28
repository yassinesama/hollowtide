# ParadeRegistry

1. Name: Parade.Registry.cs (the Scene method and SceneBody in the partial class Parade, unity/Assets/Hollowtide/World/Game/) with unity/tools/parade_registry.py and the folder unity/tools/parade-scenes/.
2. Job: a proof scene names itself with one registration line in its own file (name, map, window, front, limit, the function it runs), so a new scene is a new file and never a new line in Parade.cs or parade.sh.
3. Why not an existing one: the old switch in Parade.Run and the table in parade.sh were two hand lists that every new scene had to grow (145 commits on Parade.cs in 7 days); the per game resets (PerRun) already show the shape, a static field in a partial class, so this is the same trick, not reflection (IL2CPP can strip a method nobody names).
4. Who plugs in: each Parade.<Name>.cs adds one static field line; parade.sh reads the lines through parade_registry.py table; a scene that needs more than its row (extra launch words, a folder copied first) adds unity/tools/parade-scenes/<scene>.sh.
5. Check: python3 -I unity/tools/parade_registry.py check (every line well formed, no scene or word twice); the game refuses a name registered twice on its first scene run; parade.sh refuses a scene with no registration.

Approved: shift-audit, 28 Nov 2026 (FTT-461)
