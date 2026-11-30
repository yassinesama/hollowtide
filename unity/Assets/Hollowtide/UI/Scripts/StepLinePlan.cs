using System;
using System.Collections.Generic;
using System.Text;

namespace Hollowtide.UI
{
    // The first day one step at a time (19 Nov, Yassine: "go one by one, don't tell it to do everything at once"): a step's one
    // line with item and building ids in braces, "The turret needs {wood} to shoot.", drawn as words and icons. Pure, tested in Check~.
    public static class StepLinePlan
    {
        // One word or one icon of the line; glued: no space before it ("{wood}." keeps its full stop on the icon).
        // key (30 Nov, his words: "show key of keyboard image"): a keycap drawn with its text, from "{key:X}" or a building's own keys.
        public struct Piece { public bool icon; public string text; public bool glued; public bool key; }

        public const string KeyPrefix = "key:";

        public static List<Piece> Pieces(string line)
        {
            var list = new List<Piece>();
            if (string.IsNullOrEmpty(line)) return list;
            var word = new StringBuilder();
            bool glue = false;   // the word being read touches the piece before it
            void Flush()
            {
                if (word.Length == 0) return;
                list.Add(new Piece { text = word.ToString(), glued = glue });
                word.Clear();
            }
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '{')
                {
                    int end = line.IndexOf('}', i + 1);
                    if (end > i + 1)
                    {
                        bool touches = word.Length > 0 || (i > 0 && line[i - 1] != ' ' && list.Count > 0);
                        Flush();
                        string inner = line.Substring(i + 1, end - i - 1).Trim();
                        bool isKey = inner.StartsWith(KeyPrefix);
                        list.Add(new Piece { icon = !isKey, key = isKey, text = isKey ? inner.Substring(KeyPrefix.Length) : inner, glued = touches && list.Count > 0 });
                        i = end;
                        glue = i + 1 < line.Length && line[i + 1] != ' ';
                        continue;
                    }
                }
                if (c == ' ') { Flush(); glue = false; continue; }
                if (word.Length == 0 && list.Count > 0 && i > 0 && line[i - 1] == '}') glue = true;
                word.Append(c);
            }
            Flush();
            return list;
        }

        // 30 Nov (his words: "everytime the text mention a building ... It should show the icon + shortcut to do it"): after each building
        // icon, its keys as keycaps ("1 then 1" gives 1 and 1). keysOf answers a building id with its keys, null for none (an item, a monster).
        public static List<Piece> WithKeys(List<Piece> pieces, Func<string, string[]> keysOf)
        {
            if (keysOf == null) return pieces;
            var list = new List<Piece>(pieces.Count + 4);
            foreach (var p in pieces)
            {
                list.Add(p);
                if (!p.icon) continue;
                var keys = keysOf(p.text);
                if (keys == null) continue;
                foreach (var k in keys) list.Add(new Piece { key = true, text = k });
            }
            return list;
        }

        // The line in plain words, each icon by its name: the shots and the screen reader of tests.
        public static string Plain(string line, Func<string, string> name)
        {
            var sb = new StringBuilder();
            foreach (var p in Pieces(line))
            {
                if (sb.Length > 0 && !p.glued) sb.Append(' ');
                sb.Append(p.icon ? (name?.Invoke(p.text) ?? p.text) : p.text);
            }
            return sb.ToString();
        }

        // FTT-475 (his rule 28 Nov: a game word in the tutorial shows its square icon BESIDE the word): each icon piece followed by its
        // name as a word, "[wood] wood". A full stop glued to the icon stays glued, now to the name. The step card only (InlineWords.NameBeside).
        public static List<Piece> WithNames(List<Piece> pieces, Func<string, string> name)
        {
            var list = new List<Piece>(pieces.Count * 2);
            foreach (var p in pieces)
            {
                list.Add(p);
                if (p.icon) list.Add(new Piece { text = name?.Invoke(p.text) ?? p.text, glued = false });
            }
            return list;
        }

        // "Step 2 of 6" from the game's 0 based step, nothing for a single step.
        public static string StepWords(int step, int steps) => steps > 1 ? "Step " + (Math.Max(0, step) + 1) + " of " + steps : "";

        // The first day's checklist one row at a time, until sim runs the steps itself: the first ticking row not done, its
        // number among the ticking rows and their count; (-1, 0, n) when all are done.
        public static (int index, int step, int steps) Current(IReadOnlyList<(bool ticks, bool done)> rows)
        {
            int steps = 0, at = -1, step = 0;
            if (rows == null) return (-1, 0, 0);
            for (int i = 0; i < rows.Count; i++)
            {
                if (!rows[i].ticks) continue;
                if (at < 0 && !rows[i].done) { at = i; step = steps; }
                steps++;
            }
            return (at, at < 0 ? 0 : step, steps);
        }
    }
}
