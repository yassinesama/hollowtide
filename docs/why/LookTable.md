# LookTable

1. Name: unity/Assets/Hollowtide/World/Game/LookTable.cs, the only reader of World/Resources/World/Looks.json.
2. Job: Says how every monster, soldier, building and wall is drawn: which code, model, colours, clips, and the words the moving code asks for.
3. Why not an existing one: Before it, the same facts were name lists typed in six drawing files (132 monster names, 174 building names); no table existed to extend.
4. Who plugs in: A new thing is a row in Looks.json; drawing code asks LookTable.By, BuildingIs, BuildingWord, Unit, MotionOf, never a kind by name.
5. Check: Checks B1a, B1b, B1c count kind names typed in drawing code; things_check.py's look rule asks every thing for a row or a model.

Approved: shift-audit, 20 Nov 2026 (written after the fact)
