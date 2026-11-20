# things_check

1. Name: docs/tools/architecture/things_check.py with things.schema.json.
2. Job: Says what every monster, building, unit and item must have (values, icon, something that draws it, cast row, a wave, cost).
3. Why not an existing one: Half done things reached his build (no icon, a box for a model); nothing listed what a thing needs.
4. Who plugs in: A new need is a word in the schema plus one small function in the file (recipe at its top).
5. Check: The commit gate refuses an incomplete thing; make recipe proves a new monster and building end complete with no code.

Approved: shift-audit, 20 Nov 2026 (written after the fact)
