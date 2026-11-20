using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The sections a building's card is made of, one class each: maker, gatherer, barracks, pick, info, ammo, tower numbers, tiers, range, passives, counters, focus.
    public partial class ThingCard
    {
        // ----- a maker: Recipes, the recipe's name, Input and Output, the progress bar or why it is idle -----
        sealed class MakerSection : Section
        {
            const float TileS = 58f, ItemS = 52f;
            public readonly RectTransform rect, recipeRow, inBox, outBox;
            readonly ThingCard card;
            readonly Text recipeName, startText, pctText, endText, idleText;
            readonly Image barFill;
            readonly List<UiLook.Tile> recipeTiles = new List<UiLook.Tile>();
            readonly List<(UiLook.Tile tile, Text amount, Text rate, string item, bool output)> lines = new List<(UiLook.Tile, Text, Text, string, bool)>();
            int shownRecipe = -1;
            public int picked = -1;

            public MakerSection(ThingCard card, RectTransform parent)
            {
                this.card = card;
                height = 372f;
                rect = UiKit.Rect("maker", parent).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, height));
                UiLook.Section(rect, "Recipes", -14, W - 40);
                recipeRow = UiKit.Rect("recipes", rect).Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -44), new Vector2(W - 40, TileS));
                recipeName = UiLook.Section(rect, "", -116, W - 40, 20, UiKit.Gold);
                var inHead = UiLook.Label("input", rect, "Input", 15, UiLook.Muted, TextAnchor.MiddleCenter, true);
                inHead.rectTransform.Place(new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(10, -150), new Vector2(-20, 22));
                var outHead = UiLook.Label("output", rect, "Output", 15, UiLook.Muted, TextAnchor.MiddleCenter, true);
                outHead.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(-10, -150), new Vector2(-20, 22));
                inBox = Box(new Vector2(0, 1), new Vector2(0.5f, 1), 18f);
                outBox = Box(new Vector2(0.5f, 1), new Vector2(1, 1), -18f);
                var arrow = UiLook.Label("arrow", rect, ">", 18, UiLook.Line, TextAnchor.MiddleCenter, true);
                arrow.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -236), new Vector2(20, 24));
                var back = UiLook.Round("bar", rect, UiLook.InkDeep);
                back.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -330), new Vector2(-80, 14));
                barFill = UiLook.Round("fill", back.transform, UiLook.Bar);
                barFill.rectTransform.anchorMin = Vector2.zero; barFill.rectTransform.anchorMax = new Vector2(0, 1);
                barFill.rectTransform.offsetMin = barFill.rectTransform.offsetMax = Vector2.zero;
                startText = Small("0 s", new Vector2(0, 1), TextAnchor.UpperLeft, new Vector2(40, -350));
                pctText = Small("", new Vector2(0.5f, 1), TextAnchor.UpperCenter, new Vector2(0, -350));
                endText = Small("", new Vector2(1, 1), TextAnchor.UpperRight, new Vector2(-40, -350));
                idleText = UiLook.Label("idle", rect, "", 13, UiKit.Flame, TextAnchor.MiddleCenter);
                idleText.horizontalOverflow = HorizontalWrapMode.Wrap;
                idleText.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -328), new Vector2(-40, 36));
            }

            RectTransform Box(Vector2 min, Vector2 max, float x)
            {
                var b = UiLook.Round("box", rect, new Color(1f, 1f, 1f, 0.045f));
                b.rectTransform.Place(min, max, new Vector2(0.5f, 1), new Vector2(x * 0.55f, -176), new Vector2(-30, 124));
                return b.rectTransform;
            }

            Text Small(string text, Vector2 anchor, TextAnchor align, Vector2 at)
            {
                var t = UiLook.Label("bar words", rect, text, 13, UiLook.Muted, align);
                t.rectTransform.Place(anchor, anchor, new Vector2(align == TextAnchor.UpperLeft ? 0 : align == TextAnchor.UpperRight ? 1 : 0.5f, 1), at, new Vector2(90, 18));
                return t;
            }

            // A new building: its own recipe tiles (the same layout can be another maker kind's... no: the key holds the kind).
            public void Rebuild(BarRow row)
            {
                picked = -1;
                foreach (var t in recipeTiles) Object.Destroy(t.rect.gameObject);
                recipeTiles.Clear();
                float total = row.recipes.Count * TileS + (row.recipes.Count - 1) * 12f;
                for (int i = 0; i < row.recipes.Count; i++)
                {
                    var tile = UiLook.MakeTile(recipeRow, TileS);
                    tile.rect.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-total / 2f + TileS / 2f + i * (TileS + 12f), 0), new Vector2(TileS, TileS));
                    string item = null; foreach (var kv in row.recipes[i].output) { item = kv.Key; break; }
                    if (item != null) UiIcons.Apply(tile.pic, UiIcons.Group.Items, item, card.catalog.ItemColor(item));
                    int k = i;
                    var btn = tile.rect.gameObject.AddComponent<Button>();
                    btn.targetGraphic = tile.fill;
                    tile.fill.raycastTarget = true;
                    btn.onClick.AddListener(() => picked = k);
                    if (item != null) UiKit.AddTip(tile.rect.gameObject, () => card.catalog.ItemName(item));
                    recipeTiles.Add(tile);
                }
                shownRecipe = -1;
            }

            public override void Refresh(ThingCard c, UiBuilding b, BarRow row, bool known)
            {
                var stats = c.stats;
                var outs = row.recipes.ConvertAll(r => (IDictionary<string, int>)r.output);
                string cooking = known ? stats.cookingItem : null;
                if (known && cooking == null) foreach (var m in stats.making) if (m.running && m.item != null) { cooking = m.item; break; }
                int active = MakerCardPlan.Active(outs, cooking);
                int show = picked >= 0 && picked < row.recipes.Count ? picked : active;
                for (int i = 0; i < recipeTiles.Count; i++) recipeTiles[i].ring.enabled = i == show;
                if (show != shownRecipe) BuildLines(row.recipes[show]);
                shownRecipe = show;
                var rc = row.recipes[show];
                string outItem = null; foreach (var kv in rc.output) { outItem = kv.Key; break; }
                recipeName.text = outItem != null ? c.catalog.ItemName(outItem) : row.label;
                bool running = show == active && cooking != null;
                foreach (var l in lines)
                {
                    // Running: the rate now. Idle: the full speed rate, greyed, as "up to" (18 Nov: "0/min" read as broken).
                    float rate = -1f, full = -1f;
                    if (known) foreach (var r in stats.rates) if (r.item == l.item) { rate = l.output ? r.madePerMinute : r.neededPerMinute; full = l.output ? r.ratedMadePerMinute : r.ratedNeededPerMinute; }
                    bool live = running && rate > 0f;
                    if (!known) continue;   // the stats answer comes a moment after the click: keep what shows until then
                    l.rate.text = live ? MakerCardPlan.Rate(rate) : full > 0f ? "up to " + MakerCardPlan.Rate(full) : "";
                    l.rate.color = live ? UiLook.Muted : new Color(0.5f, 0.48f, 0.45f);
                    int held = -1;
                    foreach (var st in l.output ? stats.stocksOut : stats.stocksIn) if (st.item == l.item) held = st.count;
                    if (held < 0 && !l.output && b.hopper.item == l.item) held = b.hopper.count;
                    UiLook.Badge(l.tile, held >= 0 ? held.ToString() : "");
                }
                float p = b.progress, left = known ? stats.secondsLeft : -1f;
                if (known)
                {
                    p = stats.progress;
                    foreach (var m in stats.making) if (m.item == outItem) { p = m.progress; break; }
                }
                if (!running) p = 0f;
                barFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(p), 1);
                barFill.transform.parent.gameObject.SetActive(running);
                startText.gameObject.SetActive(running);
                pctText.text = running ? MakerCardPlan.Percent(p) : "";
                endText.text = running ? MakerCardPlan.Seconds(MakerCardPlan.TotalSeconds(p, left)) : "";
                // The words already start with "Idle:" (18 Nov, it read twice).
                idleText.text = running ? "" : b.endBeside ? EndBeside : (LightWords.IdleLine(b.idle, null) ?? "Idle: waiting").TrimEnd('.');
            }

            void BuildLines(UiRecipe rc)
            {
                foreach (var l in lines) Object.Destroy(l.tile.rect.parent.gameObject);
                lines.Clear();
                Fill(inBox, rc.input, false);
                Fill(outBox, rc.output, true);
            }

            void Fill(RectTransform box, Dictionary<string, int> items, bool output)
            {
                int i = 0, n = items.Count;
                float rowH = 54f, top = (124f - n * rowH) / 2f;
                foreach (var kv in items)
                {
                    var line = UiKit.Rect("line " + kv.Key, box).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -top - i * rowH), new Vector2(0, rowH));
                    var tile = UiLook.MakeTile(line, ItemS);
                    tile.rect.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 2), new Vector2(ItemS, ItemS));
                    UiIcons.Apply(tile.pic, UiIcons.Group.Items, kv.Key, card.catalog.ItemColor(kv.Key));
                    var amount = UiLook.Label("amount", line, MakerCardPlan.Amount(kv.Value, card.catalog.ItemName(kv.Key)), 14, UiKit.Text, TextAnchor.LowerLeft);
                    amount.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 0), new Vector2(ItemS + 18, 0), new Vector2(-ItemS - 22, 18));
                    amount.horizontalOverflow = HorizontalWrapMode.Overflow;
                    var rate = UiLook.Label("rate", line, "", 12, UiLook.Muted, TextAnchor.UpperLeft);
                    rate.horizontalOverflow = HorizontalWrapMode.Overflow;   // a narrow box wrapped "up to 30/min" and the cut line showed nothing (21:47 shot)
                    rate.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 1), new Vector2(ItemS + 18, -1), new Vector2(-ItemS - 22, 16));
                    lines.Add((tile, amount, rate, kv.Key, output));
                    i++;
                }
            }
        }

        // ----- a gatherer (lumber camp, mine): what it digs, its rate a minute, what it holds, its ring, or why it is idle -----
        sealed class GatherSection : Section
        {
            const float ItemS = 52f;
            public readonly RectTransform rect;
            readonly List<(string item, UiLook.Tile tile, Text rate)> lines = new List<(string, UiLook.Tile, Text)>();
            readonly Text ring, idle;

            public GatherSection(ThingCard card, RectTransform parent, BarRow row)
            {
                var items = new List<string>(row.makes);
                height = 34f + Mathf.Max(1, items.Count) * 60f + 60f;
                rect = UiKit.Rect("gathers", parent).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, height));
                UiLook.Section(rect, "Gathers", -4, W - 40);
                for (int i = 0; i < items.Count; i++)
                {
                    string item = items[i];
                    float y = -34f - i * 60f;
                    var tile = UiLook.MakeTile(rect, ItemS);
                    tile.rect.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(26, y), new Vector2(ItemS, ItemS));
                    UiIcons.Apply(tile.pic, UiIcons.Group.Items, item, card.catalog.ItemColor(item));
                    var name = UiLook.Label("name", rect, card.catalog.ItemName(item), 14, UiKit.Text, TextAnchor.UpperLeft);
                    name.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(26 + ItemS + 14, y - 4), new Vector2(-ItemS - 60, 18));
                    var rate = UiLook.Label("rate", rect, "", 13, UiLook.Muted, TextAnchor.UpperLeft);
                    rate.horizontalOverflow = HorizontalWrapMode.Overflow;
                    rate.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(26 + ItemS + 14, y - 24), new Vector2(-ItemS - 60, 18));
                    lines.Add((item, tile, rate));
                }
                float below = -34f - Mathf.Max(1, items.Count) * 60f;
                ring = UiLook.Label("ring", rect, row.workRadius > 0 ? "Works " + (row.Traits.worksTrees ? "trees" : "rocks") + " in a " + Mathf.RoundToInt(row.workRadius) + " m ring" : "", 13, UiLook.Muted, TextAnchor.MiddleCenter);
                ring.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, below), new Vector2(-40, 20));
                idle = UiLook.Label("idle", rect, "", 13, UiKit.Flame, TextAnchor.MiddleCenter);
                idle.horizontalOverflow = HorizontalWrapMode.Wrap;
                idle.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, below - 22), new Vector2(-40, 34));
            }

            public override void Refresh(ThingCard c, UiBuilding b, BarRow row, bool known)
            {
                var stats = c.stats;
                bool idleNow = !string.IsNullOrEmpty(b.idle) && b.idle != "None";
                foreach (var l in lines)
                {
                    if (!known) continue;   // keep what shows until the stats answer comes
                    float live = -1f, full = -1f;
                    foreach (var r in stats.rates) if (r.item == l.item) { live = r.madePerMinute; full = r.ratedMadePerMinute; }
                    l.rate.text = !idleNow && live > 0f ? MakerCardPlan.Rate(live) : full > 0f ? "up to " + MakerCardPlan.Rate(full) : "";
                    int held = -1;
                    foreach (var st in stats.stocksOut) if (st.item == l.item) held = st.count;
                    UiLook.Badge(l.tile, held >= 0 ? held.ToString() : "");
                }
                idle.text = idleNow ? (LightWords.IdleLine(b.idle, null) ?? "Idle").TrimEnd('.') : "";
            }
        }

        // ----- a barracks: Trains, a tile per unit it makes (the one training framed), its price, the progress, the units it has -----
        sealed class BarracksSection : Section
        {
            const float S = 56f;
            public readonly RectTransform rect;
            readonly List<(string unit, UiLook.Tile tile)> tiles = new List<(string, UiLook.Tile)>();
            readonly List<UiRecipe> recipes = new List<UiRecipe>();
            readonly Text name, price, count, idle, pct;
            readonly Image barFill;

            public BarracksSection(ThingCard card, RectTransform parent, BarRow row)
            {
                foreach (var r in row.recipes) if (!string.IsNullOrEmpty(r.unit)) recipes.Add(r);
                height = 34f + S + 128f;
                rect = UiKit.Rect("trains", parent).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, height));
                UiLook.Section(rect, "Trains", -4, W - 40);
                float step = S + 10f, x0 = -(recipes.Count - 1) * step / 2f;
                for (int i = 0; i < recipes.Count; i++)
                {
                    string u = recipes[i].unit;
                    var t = UiLook.MakeTile(rect, S);
                    t.rect.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x0 + i * step, -34), new Vector2(S, S));
                    UiIcons.Apply(t.pic, UiIcons.Group.Units, u, UiKit.Gold, UiKit.Circle);
                    t.fill.raycastTarget = true;
                    UiKit.AddTip(t.rect.gameObject, () => char.ToUpperInvariant(u[0]) + u.Substring(1));
                    tiles.Add((u, t));
                }
                float y = -34f - S - 8f;
                name = UiLook.Label("name", rect, "", 16, UiKit.Gold, TextAnchor.MiddleCenter, true);
                name.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(-40, 22));
                price = UiLook.Label("price", rect, "", 13, UiLook.Muted, TextAnchor.MiddleCenter);
                price.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, y - 22), new Vector2(-40, 20));
                var back = UiLook.Round("bar", rect, UiLook.InkDeep);
                back.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, y - 50), new Vector2(-80, 14));
                barFill = UiLook.Round("fill", back.transform, UiLook.Bar);
                barFill.rectTransform.anchorMin = Vector2.zero; barFill.rectTransform.anchorMax = new Vector2(0, 1);
                barFill.rectTransform.offsetMin = barFill.rectTransform.offsetMax = Vector2.zero;
                pct = UiLook.Label("pct", rect, "", 13, UiLook.Muted, TextAnchor.MiddleCenter);
                pct.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, y - 68), new Vector2(-40, 18));
                idle = UiLook.Label("idle", rect, "", 13, UiKit.Flame, TextAnchor.MiddleCenter);
                idle.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, y - 50), new Vector2(-40, 20));
                count = UiLook.Label("count", rect, "", 13, UiKit.Text, TextAnchor.MiddleCenter);
                count.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, y - 92), new Vector2(-40, 20));
            }

            public override void Refresh(ThingCard c, UiBuilding b, BarRow row, bool known)
            {
                var stats = c.stats;
                string training = known ? stats.cookingUnit : null;
                int show = 0;
                for (int i = 0; i < tiles.Count; i++) if (tiles[i].unit == training) show = i;
                for (int i = 0; i < tiles.Count; i++) tiles[i].tile.ring.enabled = training != null && i == show;
                if (recipes.Count == 0) return;
                var rc = recipes[show];
                name.text = char.ToUpperInvariant(rc.unit[0]) + rc.unit.Substring(1);
                var parts = new List<string>();
                foreach (var kv in rc.input) parts.Add(MakerCardPlan.Amount(kv.Value, c.catalog.ItemName(kv.Key)));
                price.text = parts.Count > 0 ? "Each costs " + string.Join(", ", parts) : "";
                bool running = training != null;
                float p = known ? stats.progress : 0f;
                barFill.transform.parent.gameObject.SetActive(running);
                barFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(p), 1);
                pct.text = running ? MakerCardPlan.Percent(p) : "";
                idle.text = running ? "" : (LightWords.IdleLine(b.idle, null) ?? "Idle: waiting").TrimEnd('.');
                // Its units out in the world, and the room the base gives (the cap is shared by every barracks).
                int mine = 0;
                var st = c.shownState;
                if (st != null) for (int i = 0; i < st.unitCount; i++) if (st.units[i].homeId == b.id) mine++;
                count.text = st != null && st.hearthfire.unitCap > 0 ? mine + " of its units out, room for " + st.hearthfire.unitCap + " in all" : mine + " of its units out";
            }
        }

        // ----- the unloader's item (Gives) or the filter's (Turns aside), with Pick (G) -----
        sealed class PickSection : Section
        {
            public readonly RectTransform rect;
            readonly UiLook.Tile tile;
            readonly Text name;
            UiBuilding shown;

            public PickSection(ThingCard card, RectTransform parent, string head)
            {
                height = 34f + 60f;
                rect = UiKit.Rect("pick", parent).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, height));
                UiLook.Section(rect, head, -4, W - 40);
                tile = UiLook.MakeTile(rect, 52f);
                tile.rect.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(26, -34), new Vector2(52, 52));
                name = UiLook.Label("name", rect, "", 14, UiKit.Text, TextAnchor.MiddleLeft);
                name.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(92, -46), new Vector2(-210, 26));
                var pick = UiKit.Button("card pick", rect, "Pick", 13, () => { if (shown != null) card.OnPick?.Invoke(shown.id, shown.pos); });
                pick.GetComponent<RectTransform>().Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -44), new Vector2(96, 30));
                CardKeys.Bind(pick, CardKeyPlan.Pick);
            }

            public override void Refresh(ThingCard c, UiBuilding b, BarRow row, bool known)
            {
                shown = b;
                string item = PickOf(b);
                tile.pic.enabled = item != null;
                if (item != null) UiIcons.Apply(tile.pic, UiIcons.Group.Items, item, c.catalog.ItemColor(item));
                name.text = item != null ? c.catalog.ItemName(item) : "Nothing picked";
                name.color = item != null ? UiKit.Text : UiLook.Muted;
            }
        }

        // ----- what it is and what it does now, in the selection card's own words (a gate open or closed, a watcher on, a hint) -----
        sealed class InfoSection : Section
        {
            public readonly RectTransform rect;
            readonly Text words;

            public InfoSection(ThingCard card, RectTransform parent, BarRow row)
            {
                height = 64f;
                rect = UiKit.Rect("info", parent).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, height));
                words = UiLook.Label("words", rect, "", 13, UiLook.Muted, TextAnchor.UpperLeft);
                words.horizontalOverflow = HorizontalWrapMode.Wrap;
                words.verticalOverflow = VerticalWrapMode.Truncate;
                words.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(-44, 56));
            }

            public override void Refresh(ThingCard c, UiBuilding b, BarRow row, bool known)
            {
                string w = c.Info != null ? c.Info() : null;
                words.text = string.IsNullOrEmpty(w) ? row.hint ?? "" : w;
                if (b.endBeside) words.text = EndBeside + "\n" + words.text;
            }
        }

        // ----- a tower: Ammo, one line per kind it is fed, its picture with the shots held, the shots and one shot's damage -----
        sealed class AmmoSection : Section
        {
            const float ItemS = 48f, RowH = 58f;
            public readonly RectTransform rect;
            readonly List<(string item, UiLook.Tile tile, Text held, Text damage)> lines = new List<(string, UiLook.Tile, Text, Text)>();
            // The ammo it fires now (19 Nov, the Tutorial's ammo step): its damage in gold and bigger, its tile ringed, and a pulse
            // for 2 s when it changes, so the switch from wood to stone arrows is seen.
            string firing; float changedAt = -10f;
            public string Firing => firing;   // shots

            public AmmoSection(ThingCard card, RectTransform parent, UiBuilding b, BarRow row)
            {
                var items = new List<string>();
                foreach (var k in row.eats) if (!items.Contains(k)) items.Add(k);
                if (items.Count == 0) foreach (var a in b.ammo) if (!items.Contains(a.item)) items.Add(a.item);
                height = 34f + Mathf.Max(1, items.Count) * RowH + 6f;
                rect = UiKit.Rect("ammo", parent).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, height));
                UiLook.Section(rect, "Ammo", -4, W - 40);
                for (int i = 0; i < items.Count; i++)
                {
                    string item = items[i];
                    float y = -34f - i * RowH;
                    var tile = UiLook.MakeTile(rect, ItemS);
                    tile.rect.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(26, y), new Vector2(ItemS, ItemS));
                    UiIcons.Apply(tile.pic, UiIcons.Group.Items, item, card.catalog.ItemColor(item));
                    UiKit.AddTip(tile.rect.gameObject, () => EndlessAmmo ? "Fire " + card.catalog.ItemName(item) + " (it never runs dry here)" : card.catalog.ItemName(item));
                    tile.fill.raycastTarget = true;
                    // The Range (19 Nov): a click on an ammo picks what the tower fires; it never runs dry there.
                    var pick = tile.rect.gameObject.AddComponent<Button>();
                    pick.targetGraphic = tile.fill;
                    int towerId = b.id; Vector2 towerAt = b.pos;
                    pick.onClick.AddListener(() => { if (EndlessAmmo) card.Send?.Invoke(new SetTowerAmmo { id = towerId, item = item }, towerAt); });
                    var name = UiLook.Label("name", rect, card.catalog.ItemName(item), 14, UiKit.Text, TextAnchor.UpperLeft);
                    name.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(26 + ItemS + 14, y - 2), new Vector2(-ItemS - 60, 18));
                    var held = UiLook.Label("held", rect, "", 13, UiKit.Text, TextAnchor.UpperLeft);
                    held.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(26 + ItemS + 14, y - 22), new Vector2(-ItemS - 60, 18));
                    var damage = UiLook.Label("damage", rect, "", 13, UiLook.Muted, TextAnchor.UpperRight);
                    damage.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-26, y - 22), new Vector2(200, 20));
                    lines.Add((item, tile, held, damage));
                }
                if (items.Count == 0)
                {
                    var none = UiLook.Label("none", rect, "Fed by belts: nothing yet", 13, UiLook.Muted, TextAnchor.MiddleCenter);
                    none.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(-40, 20));
                }
            }

            public override void Refresh(ThingCard c, UiBuilding b, BarRow row, bool known)
            {
                string now = null;
                foreach (var a in b.ammo) if (a.shots > 0) { now = a.item; break; }
                if (EndlessAmmo && b.chosenAmmo != null) now = b.chosenAmmo;   // the picked one, marked as firing
                if (now != firing) { if (firing != null || now != null) changedAt = Time.unscaledTime; firing = now; }
                float pulse = Mathf.Clamp01(1f - (Time.unscaledTime - changedAt) / 2f);
                foreach (var l in lines)
                {
                    UiAmmoLine? line = null;
                    foreach (var a in b.ammo) if (a.item == l.item) line = a;
                    int shots = line != null ? line.Value.shots : 0, max = line != null ? line.Value.maxShots : 0;
                    l.held.text = CountPlan.Text(shots, 0, max) + " shots";
                    l.held.color = UiKit.ToneColor(CountPlan.ToneOf(shots, 1, max));
                    UiLook.Badge(l.tile, shots > 0 ? shots.ToString() : "");
                    float dmg = row.damage.TryGetValue(l.item, out var d) ? d : 0f;
                    if (dmg <= 0 && known && b.ammo.Count > 0 && b.ammo[0].item == l.item) dmg = c.stats.damagePerShot;
                    bool cur = l.item == firing;
                    l.damage.text = dmg > 0 ? (cur ? "Firing: " : "") + Mathf.RoundToInt(dmg) + " damage a shot" : "";
                    l.damage.fontSize = cur ? 15 : 13;
                    l.damage.color = cur ? Color.Lerp(UiKit.Gold, Color.white, pulse * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f))) : UiLook.Muted;
                    l.tile.ring.enabled = cur;
                    l.tile.rect.localScale = Vector3.one * (cur ? 1f + 0.12f * pulse : 1f);
                }
            }
        }

        // ----- a tower's numbers: its range, its shots a minute (with the hero's ring), or why it holds fire -----
        sealed class TowerNumbers : Section
        {
            public readonly RectTransform rect;
            readonly Text range, rate, hero;

            public TowerNumbers(ThingCard card, RectTransform parent)
            {
                height = 34f + 3 * 24f + 6f;
                rect = UiKit.Rect("numbers", parent).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, height));
                UiLook.Section(rect, "Numbers", -4, W - 40);
                range = Line("Range", 0);
                rate = Line("Shots a minute", 1);
                // The hero's line is a sentence of its own across the row (21:47 shot: it printed over its label).
                hero = UiLook.Label("hero", rect, "", 13, UiLook.Muted, TextAnchor.MiddleLeft);
                hero.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(26, -34 - 2 * 24), new Vector2(-52, 22));
            }

            Text Line(string what, int i)
            {
                var name = UiLook.Label(what, rect, what, 14, UiLook.Muted, TextAnchor.MiddleLeft);
                name.rectTransform.Place(new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(0, 1), new Vector2(26, -34 - i * 24), new Vector2(0, 22));
                var value = UiLook.Label(what + " value", rect, "", 14, UiKit.Text, TextAnchor.MiddleRight);
                value.rectTransform.Place(new Vector2(0.3f, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-26, -34 - i * 24), new Vector2(-26, 22));
                return value;
            }

            public override void Refresh(ThingCard c, UiBuilding b, BarRow row, bool known)
            {
                var stats = c.stats;
                float r = known && stats.range > 0 ? stats.range : row.range;
                range.text = r > 0 ? Mathf.RoundToInt(r) + " m" : "...";
                bool rangeUp = known && stats.plainRange > 0 && stats.range > stats.plainRange + 0.01f;
                range.color = rangeUp ? UiKit.Gold : UiKit.Text;
                rate.text = known ? Mathf.RoundToInt(stats.shotsPerMinute) + " of " + Mathf.RoundToInt(stats.maxShotsPerMinute) : "...";
                rate.color = UiKit.Text;
                hero.text = b.heroBoosted ? HeroBoostPlan.TowerLine(c.catalog.heroBoostPct) : HeroBoostPlan.NotNear;
                hero.color = b.heroBoosted ? UiKit.Gold : UiLook.Muted;
                if (b.heroBoosted && known) { rate.text = HeroBoostPlan.Rate(stats.maxShotsPerMinute, c.catalog.heroBoostPct); rate.color = UiKit.Gold; }
                var hold = LightWords.IdleLine(b.idle, b.holdFire);
                if (hold != null) { rate.text = hold; rate.color = UiKit.Flame; }
            }
        }

        // ----- A tower's Upgrade (19 Nov, Yassine: the arrow tower upgraded with planks from its card): its tier, the numbers that
        // change (now, then after), the price as pictures with have and need, and the button (Y), greyed with the game's reason -----
        public static string TierWord => MiniJson.Str(MiniJson.Obj(ContentData.Words, "tower_upgrade"), "displayName") ?? "Upgrade";
        public string TierShown { get; private set; } = "";   // shots
        sealed class TierSection : Section
        {
            const float TileS = 40f;
            public readonly RectTransform rect;
            readonly Text tierLine, rateLine, damageLine, hpLine;
            readonly List<(UiLook.Tile tile, Text words)> tiles = new List<(UiLook.Tile, Text)>();
            readonly Button button;
            Text buttonText;
            readonly string[] tipItems = new string[3];
            int id; Vector2 at;

            public TierSection(ThingCard card, RectTransform parent, UiBuilding b)
            {
                height = 34f + 4 * 22f + TileS + 26f + 40f;
                rect = UiKit.Rect("tier", parent).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, height));
                UiLook.Section(rect, TierWord, -4, W - 40);
                Text L(string n, int i, Color c)
                {
                    var t = UiLook.Label(n, rect, "", 14, c, TextAnchor.MiddleLeft);
                    t.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(26, -34 - i * 22), new Vector2(-52, 20));
                    return t;
                }
                tierLine = L("tier", 0, UiKit.Gold);
                rateLine = L("rate", 1, UiKit.Text);
                damageLine = L("damage", 2, UiKit.Text);
                hpLine = L("hp", 3, UiKit.Text);
                for (int i = 0; i < 3; i++)
                {
                    var t = UiLook.MakeTile(rect, TileS);
                    t.rect.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(26 + i * (TileS + 64f), -34 - 4 * 22 - 4), new Vector2(TileS, TileS));
                    t.fill.raycastTarget = true;
                    int slot = i;
                    UiKit.AddTip(t.rect.gameObject, () => tipItems[slot] != null ? card.catalog.ItemName(tipItems[slot]) : "");
                    var w = UiLook.Label("have", rect, "", 13, UiKit.Text, TextAnchor.MiddleLeft);
                    w.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(26 + i * (TileS + 64f) + TileS + 6f, -34 - 4 * 22 - 4 - 10), new Vector2(60, 20));
                    tiles.Add((t, w));
                }
                button = UiKit.Button("card tier up", rect, TierWord, 13, () => { if (id != 0) card.Send?.Invoke(new UpgradeBuilding { id = id }, at); });   // the one upgrade order: the next step of its ladder
                button.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -height + 36f), new Vector2(-36, 30));
                CardKeys.Bind(button, CardKeyPlan.TierUp);
            }

            static string N(float v) => v >= 10f ? Mathf.RoundToInt(v).ToString() : v.ToString("0.#");

            public override void Refresh(ThingCard c, UiBuilding b, BarRow row, bool known)
            {
                id = b.id; at = b.pos;
                bool top = b.tierMax <= 0 || b.tier >= b.tierMax;
                // The rules have one order for every step. This button is the tier's: when the next step of the ladder changes the
                // material (stone, iron), that step is Reinforce's, and this button waits for it.
                bool mine = ContentData.Traits(b.kind).NextStepChangesMaterial(TowerLevelPlan.Level(b.level, b.stone), b.tier) != true;
                tierLine.text = TierWord + ": tier " + (b.tier + 1) + " of " + (b.tierMax + 1) + (top ? ", the top" : "");
                var stats = c.stats;
                float rate = known ? stats.maxShotsPerMinute : 0f, dmg = known ? stats.damagePerShot : 0f;
                rateLine.text = rate > 0 ? "Shots a minute " + N(rate) + (top ? "" : "  >  " + N(rate * b.nextRateScale)) : "";
                damageLine.text = dmg > 0 ? "Damage a shot " + N(dmg) + (top ? "" : "  >  " + N(dmg * b.nextDamageScale)) : "";
                hpLine.text = !top && b.nextHp > 0f ? "Health " + N(b.maxHp) + "  >  " + N(b.nextHp) : "";
                foreach (var l in new[] { rateLine, damageLine, hpLine }) l.color = top ? UiLook.Muted : UiKit.Text;
                var r = top || !mine ? null : c.Check?.Invoke(new UpgradeBuilding { id = b.id });
                var price = r != null && r.Value.cost != null ? r.Value.cost : null;
                int k = 0;
                if (price != null)
                    foreach (var p in PricePlan.Rows(price, c.pile))
                    {
                        if (k >= tiles.Count) break;
                        var (t, w) = tiles[k++];
                        t.rect.gameObject.SetActive(true); w.gameObject.SetActive(true);
                        UiIcons.Apply(t.pic, UiIcons.Group.Items, p.item, c.catalog.ItemColor(p.item));
                        tipItems[k - 1] = p.item;
                        w.text = LevelGoalPlan.Words(p.have, p.need);
                        w.color = p.enough ? UiKit.Good : UiKit.Bad;
                    }
                for (; k < tiles.Count; k++) { tiles[k].tile.rect.gameObject.SetActive(false); tiles[k].words.gameObject.SetActive(false); }
                bool ok = !top && r != null && r.Value.ok;
                button.gameObject.SetActive(!top && mine);
                button.interactable = ok;
                buttonText ??= button.GetComponentInChildren<Text>();
                buttonText.text = ok || r == null ? TierWord : c.catalog.ReasonText(r.Value.reason);
                buttonText.color = ok ? UiKit.Text : UiKit.TextDim;
                c.TierShown = tierLine.text + " | " + rateLine.text + " | " + damageLine.text + " | " + buttonText.text;
            }
        }

        // ----- The Range's readout (19 Nov): this tower's damage and kills by enemy kind, the last 20 s and since built or reset,
        // each kind as its picture; Reset sets this tower's counts back to 0 -----
        public static bool RangeOn, EndlessAmmo;
        public static List<UiTowerCount> Counts;
        public string RangeShown { get; private set; } = "";   // shots
        sealed class RangeSection : Section
        {
            const int Rows = 5; const float RowH = 34f;
            public readonly RectTransform rect;
            readonly Text total;
            readonly List<(UiLook.Tile tile, Text words)> rows = new List<(UiLook.Tile, Text)>();
            readonly string[] kinds = new string[Rows];
            readonly Button reset;
            int id; Vector2 at;

            public RangeSection(ThingCard card, RectTransform parent)
            {
                height = 34f + 22f + Rows * RowH + 40f;
                rect = UiKit.Rect("range", parent).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, height));
                UiLook.Section(rect, "Range counts", -4, W - 40);
                total = UiLook.Label("total", rect, "", 13, UiKit.Gold, TextAnchor.MiddleLeft);
                total.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(26, -34), new Vector2(-52, 20));
                for (int i = 0; i < Rows; i++)
                {
                    var t = UiLook.MakeTile(rect, 28f);
                    t.rect.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(26, -58 - i * RowH), new Vector2(28, 28));
                    t.fill.raycastTarget = true;
                    int k = i;
                    UiKit.AddTip(t.rect.gameObject, () => kinds[k] != null ? MiniJson.Str(ContentData.Enemy(kinds[k]), "displayName") ?? kinds[k] : "a shot whose target was gone");
                    var w = UiLook.Label("counts", rect, "", 13, UiKit.Text, TextAnchor.MiddleLeft);
                    w.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(62, -58 - i * RowH - 4), new Vector2(-88, 20));
                    rows.Add((t, w));
                }
                reset = UiKit.Button("card range reset", rect, "Reset this tower's counts", 13, () => { if (id != 0) card.Send?.Invoke(new ResetTowerCounters { id = id }, at); });
                reset.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -height + 36f), new Vector2(-36, 28));
            }

            public override void Refresh(ThingCard c, UiBuilding b, BarRow row, bool known)
            {
                id = b.id; at = b.pos;
                float d20 = 0, d = 0; int k20 = 0, k = 0, n = 0;
                if (Counts != null)
                    foreach (var x in Counts)
                    {
                        if (x.tower != b.id) continue;
                        d20 += x.damage20; d += x.damage; k20 += x.kills20; k += x.kills;
                        if (n >= Rows) continue;
                        var (t, w) = rows[n];
                        kinds[n] = x.kind;
                        t.rect.gameObject.SetActive(true); w.gameObject.SetActive(true);
                        UiIcons.Apply(t.pic, UiIcons.Group.Enemies, x.kind ?? "unknown", Color.white);
                        w.text = Mathf.RoundToInt(x.damage20) + " damage, " + x.kills20 + " killed in 20 s   (" + Mathf.RoundToInt(x.damage) + ", " + x.kills + " in all)";
                        n++;
                    }
                for (int i = n; i < Rows; i++) { rows[i].tile.rect.gameObject.SetActive(false); rows[i].words.gameObject.SetActive(false); kinds[i] = null; }
                total.text = "Last 20 s: " + Mathf.RoundToInt(d20) + " damage, " + k20 + " killed.  In all: " + Mathf.RoundToInt(d) + ", " + k + " killed";
                c.RangeShown = total.text;
            }
        }

        // ----- Passives (19 Nov): what a building or wall does by itself, from content's "passives", a picture and a line each -----
        sealed class PassiveSection : Section
        {
            const float S = 26f, RowH = 30f;
            public readonly RectTransform rect;
            readonly List<(UiLook.Tile tile, Text words)> rows = new List<(UiLook.Tile, Text)>();

            public PassiveSection(RectTransform parent)
            {
                rect = UiKit.Rect("passives", parent).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 0));
                UiLook.Section(rect, "Passive", -4, W - 40);
            }

            // Fills the rows; the height is 0 when there is none, so the card does not grow for nothing.
            public void Set(List<(string icon, string line)> list)
            {
                while (rows.Count < list.Count)
                {
                    var tile = UiLook.MakeTile(rect, S);
                    var words = UiLook.Label("passive", rect, "", 13, UiKit.Text, TextAnchor.MiddleLeft);
                    words.horizontalOverflow = HorizontalWrapMode.Wrap;
                    words.resizeTextForBestFit = true; words.resizeTextMinSize = 10; words.resizeTextMaxSize = 13;
                    rows.Add((tile, words));
                }
                for (int i = 0; i < rows.Count; i++)
                {
                    bool on = i < list.Count;
                    rows[i].tile.rect.gameObject.SetActive(on); rows[i].words.gameObject.SetActive(on);
                    if (!on) continue;
                    float y = -32f - i * RowH;
                    rows[i].tile.rect.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(26, y), new Vector2(S, S));
                    var (icon, line) = list[i];
                    int slash = icon != null ? icon.IndexOf('/') : -1;
                    var group = UiIcons.Group.Controls; string kind = icon;
                    if (slash > 0 && System.Enum.TryParse<UiIcons.Group>(icon.Substring(0, slash), out var g)) { group = g; kind = icon.Substring(slash + 1); }
                    UiIcons.Apply(rows[i].tile.pic, group, kind, UiKit.Gold);
                    rows[i].words.text = line;
                    rows[i].words.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(26 + S + 10, y), new Vector2(-(26 + S + 10) - 26, S + 2));
                }
                height = list.Count == 0 ? 0f : 32f + list.Count * RowH + 4f;
                rect.sizeDelta = new Vector2(0, height);
                rect.gameObject.SetActive(list.Count > 0);
            }

            public override void Refresh(ThingCard c, UiBuilding b, BarRow row, bool known) { }
        }

        // ----- Against (19 Nov, Yassine: from content only): the monsters it hits hard and the ones it barely scratches, as pictures,
        // from content's "vs" (strong 1.5 or more, weak 0.5 or less), then content's counter line and, from its feeds, what an ammo changes.
        sealed class CounterSection : Section
        {
            const float S = 26f, LabelW = 70f;
            string feedTip;   // what an ammo with its own "vs" changes, on the Strong label's tip
            public readonly RectTransform rect;

            public CounterSection(ThingCard card, RectTransform parent, string kind)
            {
                var row = ContentData.Building(kind);
                var vs = MiniJson.Obj(row, "vs");
                rect = UiKit.Rect("against", parent).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 10));
                UiLook.Section(rect, "Against", -4, W - 40);
                var feedLines = new List<string>();
                var feeds = MiniJson.Obj(row, "feeds");
                if (feeds != null)
                    foreach (var f in feeds)
                    {
                        var up = CounterPlan.Strong(MiniJson.Obj(f.Value as Dictionary<string, object>, "vs"));
                        if (up.Count > 0) feedLines.Add("With " + card.catalog.ItemName(f.Key) + ": strong against " + string.Join(", ", CounterPlan.MonstersOf(ContentData.Enemies, up).ConvertAll(card.catalog.EnemyName)));
                    }
                feedTip = feedLines.Count > 0 ? string.Join("\n", feedLines) : null;
                float y = 32f;
                y = Row(card, "Strong", CounterPlan.MonstersOf(ContentData.Enemies, CounterPlan.Strong(vs)), UiKit.Good, y);
                y = Row(card, "Weak", CounterPlan.MonstersOf(ContentData.Enemies, CounterPlan.Weak(vs)), UiKit.Bad, y);
                var lines = new List<string>();
                string counter = MiniJson.Str(row, "counter");
                bool dome = CounterPlan.WeakUnderDome(row);
                if (!string.IsNullOrEmpty(counter) || dome) lines.Add(((counter ?? "") + (dome ? " Weak under a dome." : "")).Trim());
                if (lines.Count > 0)
                {
                    var t = UiLook.Label("counter", rect, string.Join("\n", lines), 13, UiLook.Muted, TextAnchor.UpperLeft);
                    t.horizontalOverflow = HorizontalWrapMode.Wrap;
                    t.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -y), new Vector2(-52, 10));
                    float h = 4f;   // about 46 letters a line at this size and width
                    foreach (var ln in lines) h += 17f * Mathf.Max(1, Mathf.CeilToInt(ln.Length / 46f));
                    t.rectTransform.sizeDelta = new Vector2(-52, h);
                    y += h + 4f;
                }
                height = y + 6f;
                rect.sizeDelta = new Vector2(0, height);
            }

            float Row(ThingCard card, string word, List<string> kinds, Color tint, float y)
            {
                if (kinds.Count == 0) return y;
                var l = UiLook.Label(word, rect, word, 14, tint, TextAnchor.MiddleLeft, true);
                l.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(26, -y), new Vector2(LabelW, S));
                if (word == "Strong" && feedTip != null) { l.raycastTarget = true; string tip = feedTip; UiKit.AddTip(l.gameObject, () => tip); l.text = word + " *"; }
                int fit = Mathf.FloorToInt((W - 52 - LabelW) / (S + 4f));
                for (int i = 0; i < kinds.Count && i < fit; i++)
                {
                    string k = kinds[i];
                    var tile = UiLook.MakeTile(rect, S);
                    tile.rect.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(26 + LabelW + i * (S + 4f), -y), new Vector2(S, S));
                    UiIcons.Apply(tile.pic, UiIcons.Group.Enemies, k, card.catalog.EnemyColor(k));
                    tile.fill.raycastTarget = true;
                    UiKit.AddTip(tile.rect.gameObject, () => card.catalog.EnemyName(k));
                }
                return y + S + 4f;
            }

            public override void Refresh(ThingCard c, UiBuilding b, BarRow row, bool known) { }
        }

        // ----- Focus first: the tower's target rules and focus words as picture buttons, the lit one framed -----
        sealed class FocusSection : Section
        {
            const float S = 40f;
            public readonly RectTransform rect;
            readonly UiLook.Tile[] tiles = new UiLook.Tile[FocusPlan.TowerRow.Length];
            string shownFocus;

            public string PictureKeys { get { var sb = new System.Text.StringBuilder(); foreach (var t in tiles) sb.Append(FocusSlots.PictureKey(t.rect)).Append('|'); return sb.ToString(); } }   // shots
            public FocusSection(ThingCard card, RectTransform parent)
            {
                height = 34f + S + 12f;
                rect = UiKit.Rect("focus", parent).Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, height));
                UiLook.Section(rect, "Focus first", -4, W - 40);
                int n = FocusPlan.TowerRow.Length;
                float step = S + 6f, x0 = -(n - 1) * step / 2f;
                for (int i = 0; i < n; i++)
                {
                    var (ri, word) = FocusPlan.TowerRow[i];
                    var tile = UiLook.MakeTile(rect, S);
                    tile.rect.name = FocusSlots.Name(i);   // the shots press them by name
                    tile.rect.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x0 + i * step, -34), new Vector2(S, S));
                    tile.pic.gameObject.SetActive(false);
                    var btn = tile.rect.gameObject.AddComponent<Button>();
                    btn.targetGraphic = tile.fill;
                    tile.fill.raycastTarget = true;
                    if (ri >= 0)
                    {
                        var rule = (UiTargetRule)ri;
                        // A rule clears a focus the tower had, so one slot is lit at a time.
                        btn.onClick.AddListener(() => { if (!string.IsNullOrEmpty(shownFocus)) card.OnFocus?.Invoke(card.shownId, null); card.OnRule?.Invoke(card.shownId, rule); });
                        FocusSlots.Picture(tile.rect, i);
                        int slot = i;
                        UiKit.AddTip(tile.rect.gameObject, () => FocusSlots.Tip(slot));
                    }
                    else
                    {
                        btn.onClick.AddListener(() => card.OnFocus?.Invoke(card.shownId, FocusPlan.Click(shownFocus, word)));
                        FocusSlots.Picture(tile.rect, i);
                        int slot = i;
                        UiKit.AddTip(tile.rect.gameObject, () => FocusSlots.Tip(slot) + ". Click again to clear");
                    }
                    tiles[i] = tile;
                }
            }

            public override void Refresh(ThingCard c, UiBuilding b, BarRow row, bool known) => Set(b.targetRule, b.focus);

            // A tower's or a unit's rule and focus word: the one lit.
            public void Set(UiTargetRule rule, string focus)
            {
                shownFocus = focus;
                int lit = FocusPlan.TowerLit((int)rule, focus);
                for (int i = 0; i < tiles.Length; i++) tiles[i].ring.enabled = i == lit;
            }
        }
    }
}
