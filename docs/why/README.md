# Why notes: one per shared mechanism

A shared mechanism is code other parts are meant to plug into or ask (a table reader, a presenter, a registry, a hook point, a check). Before a new one is written, its note goes here: five lines, plain words, then shift-audit's yes on the last line. The commit that adds the mechanism's file names its note, and the commit gate refuses a new class file in a shared folder that no note names.

The five lines:

1. Name: the class or file.
2. Job: the one job it does, in one sentence.
3. Why not an existing one: which mechanism was looked at first, and why it could not be extended.
4. Who plugs in: what other code calls it or adds to it, and how (a row, a word, a hook).
5. Check: what refuses a wrong use of it.

Approved: shift-audit, <date>

Notes written after the fact for the mechanisms of the 19 and 20 Nov refactor are in this folder too, so the next session sees why each exists.
