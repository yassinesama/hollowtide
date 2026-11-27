using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // A box selection (left drag with nothing in hand): many buildings, wall pieces and units at
    // once. The panel lists them by type with counts ("12 stone walls"); a click on a row keeps only
    // that row. Each action applies to every member it fits, one command each, with the whole bill
    // on the button before the click (the game's Check per member, added up): Repair, Rebuild,
    // Upgrade, Take down for buildings and walls; Call and Move for units.
    public class GroupPanel
    {
        public enum Act { Restore, Repair, Rebuild, Upgrade, TakeDown, Call, Move, Dismiss, Copy, Relocate }
        static readonly (Act act, string verb)[] Acts =
        {
            (Act.Restore, "Restore"), (Act.Upgrade, LadderPlan.Word),   // Restore repairs the hurt and rebuilds the ruins in one press (18 Nov); Upgrade takes each member's next step (20 Nov)
            (Act.TakeDown, "Take down"), (Act.Call, "Call"), (Act.Move, "Move"), (Act.Dismiss, "Dismiss"),
            (Act.Copy, "Copy (Cmd/Ctrl C)"), (Act.Relocate, "Move buildings"),   // 14 Nov, Yassine: move and copy a group
        };
        const int MaxRows = 6;
        const string RuinTag = "ruin:";

        // A wall piece or gate rebuilt one step up in place (stone wall; next gate), or null at the top.
        // The same command the bar's wall tool sends; the sim refuses with its reason until it knows the chain.
        public static PlaceWall ReinforceCommand(UiWall w)
        {
            var next = w != null ? GroupPlan.ReinforcedKind(w.kind) : null;
            if (next == null) return null;
            var pw = new PlaceWall { kind = next, from = w.from, to = w.to };
            pw.points.Add(w.from); pw.points.Add(w.to);
            return pw;
        }

        readonly UiCatalog catalog;
        readonly RectTransform root;
        public RectTransform Root => root;
        readonly Text title, narrowHint;
        readonly Button[] rowButtons = new Button[MaxRows];
        readonly Text[] rowTexts = new Text[MaxRows];
        readonly Image[] rowPics = new Image[MaxRows];
        readonly Text[] rowCounts = new Text[MaxRows];
        readonly Image[] rowHealth = new Image[MaxRows];
        const float TileW = 98f, TileH = 98f, PicSize = 58f, TileGap = 6f;
        const int PerLine = 3;
        static Vector2 TilePos(int i) => new Vector2(12 + (i % PerLine) * (TileW + TileGap), -36 - (i / PerLine) * (TileH + TileGap));
        public string TileWords { get; private set; } = "";   // shots: "x6 Archer, x2 Knight"
        readonly Button[] actButtons = new Button[Acts.Length];
        readonly float[] farSeen = { -9f, -9f, -9f, -9f, -9f, -9f, -9f, -9f, -9f };   // per action: when the game last said too far
        readonly bool[] actFar = new bool[Acts.Length];
        public System.Action<Vector2> OnTooFar;   // a click on a greyed (too far) button: the message and the line to the hero
        readonly Text[] actTexts = new Text[Acts.Length];
        readonly List<GroupMember> members = new List<GroupMember>();
        readonly ItemLines costLines;
        List<GroupRow> rows = new List<GroupRow>();

        public bool Active => members.Count > 0;
        public IReadOnlyList<GroupMember> Members => members;
        // Move pressed: the next right click on the ground sends the units there.
        public bool MoveArmed { get; private set; }
        // Asks the game (read only) whether a command would work; null when it cannot tell yet.
        public System.Func<UiCommand, UiResult?> Check;
        // Sends one command; the position is where its answer floats.
        public System.Action<UiCommand, Vector2?> Send;
        public System.Action<List<(UiCommand cmd, Vector2 at)>, Vector2> WalkThenDo;   // walk the hero to the point, then send these
        public System.Action OnCopy, OnRelocate;   // the group in hand as a stamp, or to be moved (HollowtideUI.CopyGroup, MoveGroupNow)

        public GroupPanel(Transform canvas, UiCatalog catalog, float bottom)
        {
            this.catalog = catalog;
            var panel = UiLook.Card("Group", canvas);   // the card look (19 Nov)
            panel.raycastTarget = true;
            root = panel.rectTransform.Place(Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(8, bottom), new Vector2(330, 200));
            var t = panel.transform;
            title = UiKit.Label("title", t, "", 18, UiKit.Gold, TextAnchor.UpperLeft, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(12, -8), new Vector2(-24, 22));
            // Beside the count, small: what a row click does.
            narrowHint = UiKit.Label("narrow hint", t, "click one to keep it", 12, UiKit.TextDim, TextAnchor.UpperRight);
            narrowHint.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-12, -12), new Vector2(-24, 18));
            // One tile a kind (13 Nov, Yassine: "mostly their image, so it is visuals instead of reading"): the picture big,
            // "x6" on it, the name small under it, a thin health bar. A click keeps only that kind.
            for (int i = 0; i < MaxRows; i++)
            {
                int k = i;
                var b = UiKit.Button("group row " + i, t, "", 12, () => NarrowTo(k));
                b.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), TilePos(i), new Vector2(TileW, TileH));
                rowButtons[i] = b;
                rowTexts[i] = b.GetComponentInChildren<Text>();   // the name, small, under the picture
                rowTexts[i].fontSize = 12; rowTexts[i].alignment = TextAnchor.LowerCenter;
                rowTexts[i].horizontalOverflow = HorizontalWrapMode.Wrap; rowTexts[i].verticalOverflow = VerticalWrapMode.Truncate;
                rowTexts[i].rectTransform.offsetMin = new Vector2(2, 10); rowTexts[i].rectTransform.offsetMax = new Vector2(-2, 0);
                var pic = UiKit.Image("picture", b.transform, Color.white);
                pic.raycastTarget = false;
                pic.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -4), new Vector2(PicSize, PicSize));
                rowPics[i] = pic;
                var count = UiKit.Label("count", pic.transform, "", 18, Color.white, TextAnchor.LowerRight, true);
                count.raycastTarget = false;
                count.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(8, -6), Vector2.zero);
                count.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.95f);
                rowCounts[i] = count;
                var hpBack = UiKit.Image("health back", b.transform, new Color(0, 0, 0, 0.6f));
                hpBack.raycastTarget = false;
                hpBack.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 4), new Vector2(-12, 4));
                var hpFill = UiKit.Image("health", hpBack.transform, new Color(0.35f, 0.85f, 0.35f));
                hpFill.raycastTarget = false;
                hpFill.rectTransform.anchorMin = Vector2.zero; hpFill.rectTransform.anchorMax = Vector2.one; hpFill.rectTransform.offsetMin = hpFill.rectTransform.offsetMax = Vector2.zero;
                rowHealth[i] = hpFill;
            }
            for (int i = 0; i < Acts.Length; i++)
            {
                var act = Acts[i].act;
                var b = UiKit.Button("group " + Acts[i].verb.ToLowerInvariant(), t, Acts[i].verb, 13, () => Do(act));
                actButtons[i] = b;
                actTexts[i] = b.GetComponentInChildren<Text>();
                // The same letters as one building's card (17 Nov, Yassine: "When selecting a group, I'd like the same shortcut
                // to work, for building. R for rebuild"): each acts on every member that has that action.
                CardKeys.Bind(b, KeyOf(act));
            }
            costLines = new ItemLines(t, catalog);
            UiLook.Fonts(panel.transform);
            root.gameObject.SetActive(false);
        }

        static string KeyOf(Act act)
        {
            switch (act)
            {
                case Act.Restore: return CardKeyPlan.Restore;
                case Act.Upgrade: return CardKeyPlan.Upgrade;
                case Act.TakeDown: return null;   // no card key: X picks the Take down tool and nothing is taken until a click (FTT-257)
                case Act.Relocate: return CardKeyPlan.Edit;
            }
            return null;   // the unit orders (call, move, dismiss) and copy keep their own keys
        }

        // The last full price of each action (15 Nov, Yassine: the panel shook while the hero walked to a box of buildings).
        // Members out of reach answer too_far with no price, so the summed price line came and went and grew at every
        // step, and the panel resized under it. The line now keeps the last price the game gave with every member in
        // reach and nothing pending; walking only greys the button. Filled in place, nothing made per frame.
        readonly Dictionary<string, int>[] keptCost = new Dictionary<string, int>[Acts.Length];
        readonly bool[] hasKept = new bool[Acts.Length];
        void KeepCost(int i, GroupBill bill)
        {
            if (!bill.WholePrice) return;   // not the whole answer (pending, or too far with no price): keep what we had
            if (keptCost[i] == null) keptCost[i] = new Dictionary<string, int>();
            keptCost[i].Clear();
            foreach (var kv in bill.cost) keptCost[i][kv.Key] = kv.Value;
            hasKept[i] = true;
        }
        void ForgetCosts() { for (int i = 0; i < hasKept.Length; i++) { hasKept[i] = false; keptCost[i]?.Clear(); } }

        // Shots: the panel's box and how many things it shows, to prove it holds still while the hero walks.
        public Rect ScreenBox => root.gameObject.activeInHierarchy ? new Rect(root.anchoredPosition, root.sizeDelta) : default;
        // Proof runs (world, 15 Nov): what the game last answered for each shown action, one line. Built only when asked.
        public string Answers()
        {
            var s = lastState;
            if (s == null || members.Count == 0) return "";
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < Acts.Length; i++)
            {
                var a = Acts[i].act;
                if (a == Act.Move || a == Act.Call || a == Act.Dismiss || a == Act.Copy || a == Act.Relocate) continue;
                var bill = Bill(a, s);
                if (bill.asked == 0) continue;
                if (sb.Length > 0) sb.Append("; ");
                sb.Append(Acts[i].verb).Append(": asked ").Append(bill.asked).Append(", refused ").Append(bill.refused).Append(" (far ").Append(bill.far).Append(", priced ").Append(bill.farPriced).Append("), pending ").Append(bill.pending);
                if (bill.firstReason != null) sb.Append(", first no ").Append(bill.firstReason);
                sb.Append(", price ").Append(GroupPlan.CostWords(bill.cost, null));
                sb.Append(", line ").Append(hasKept[i] ? GroupPlan.CostWords(keptCost[i], null) : "none");
            }
            return sb.ToString();
        }
        public bool ShowsPrice => costLines.Root.gameObject.activeInHierarchy && costLines.Root.sizeDelta.y > 0f;
        public int ShownParts()
        {
            int n = 0;
            foreach (var r in root.GetComponentsInChildren<RectTransform>(false)) n++;
            return n;
        }
        public string LayoutKey()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(root.sizeDelta.x).Append('x').Append(root.sizeDelta.y);
            foreach (var r in root.GetComponentsInChildren<RectTransform>(false)) sb.Append('|').Append(r.anchoredPosition.x).Append(',').Append(r.anchoredPosition.y).Append(',').Append(r.sizeDelta.x).Append(',').Append(r.sizeDelta.y);
            return sb.ToString();
        }

        public void Set(List<GroupMember> list) { members.Clear(); members.AddRange(list); MoveArmed = false; dismissUntil = 0f; ForgetCosts(); }
        public void Clear() { members.Clear(); MoveArmed = false; ForgetCosts(); }

        void NarrowTo(int row)
        {
            if (row >= rows.Count) return;
            var keep = GroupPlan.Narrow(members, rows[row].type, rows[row].thing);
            Set(keep);
        }

        // Builds the members from the ids a box caught. Hidden things (fog) and the core stay out.
        public static List<GroupMember> From(UiState s, UiCatalog catalog, List<int> buildingIds, List<int> wallIds, List<int> unitIds, System.Func<Vector2, bool> isSeen)
        {
            var list = new List<GroupMember>();
            foreach (var id in buildingIds)
            {
                var b = s.buildings.Find(x => x.id == id);
                if (b == null && s.beltGaps.Exists(x => x.id == id && (isSeen == null || isSeen((x.from + x.to) / 2f)))) { list.Add(new GroupMember(id, GroupThing.Building, RuinTag + BeltRuinPlan.Tag, "Ruined piece")); continue; }   // FTT-317: a belt ruin rides with the building ruins
                if (b == null || id == s.hearthfire.id || (isSeen != null && !isSeen(b.pos))) continue;
                var row = catalog.Row(b.kind);
                string label = row != null ? row.label : b.kind;
                if (b.wrecked) list.Add(new GroupMember(id, GroupThing.Building, RuinTag + b.kind, "Ruined " + label.ToLowerInvariant()));
                else list.Add(new GroupMember(id, GroupThing.Building, b.kind, label));
            }
            foreach (var id in wallIds)
            {
                var w = s.walls.Find(x => x.id == id);
                if (w == null)
                {
                    var r = s.wallRuins.Find(x => x.id == id);
                    if (r == null || (isSeen != null && !isSeen((r.from + r.to) / 2f))) continue;
                    var rr = catalog.Row(r.kind);
                    list.Add(new GroupMember(id, GroupThing.Wall, RuinTag + r.kind, "Ruined " + (rr != null ? rr.label : r.kind).ToLowerInvariant()));
                    continue;
                }
                if (isSeen != null && !isSeen((w.from + w.to) / 2f)) continue;
                var row = catalog.Row(w.kind);
                list.Add(new GroupMember(id, GroupThing.Wall, w.kind, row != null ? row.label : w.kind));
            }
            foreach (var id in unitIds)
                for (int i = 0; i < s.unitCount; i++)
                    if (s.units[i].id == id)
                    {
                        var k = s.units[i].kind ?? "unit";
                        list.Add(new GroupMember(id, GroupThing.Unit, k, char.ToUpperInvariant(k[0]) + k.Substring(1)));
                        break;
                    }
            return list;
        }

        // One command per member the action fits, with where its answer floats.
        public List<(UiCommand cmd, Vector2 at)> Commands(Act act, UiState s)
        {
            if (act == Act.Restore) { var both = Commands(Act.Repair, s); both.AddRange(Commands(Act.Rebuild, s)); return both; }
            var list = new List<(UiCommand, Vector2)>();
            var unitIds = new List<int>();
            Vector2 unitsAt = Vector2.zero;
            foreach (var m in members)
            {
                if (m.thing == GroupThing.Unit)
                {
                    for (int i = 0; i < s.unitCount; i++) if (s.units[i].id == m.id) { unitIds.Add(m.id); unitsAt = s.units[i].pos; }
                    continue;
                }
                if (m.thing == GroupThing.Wall)
                {
                    var w = s.walls.Find(x => x.id == m.id);
                    if (w == null)
                    {
                        // A wall ruin: Restore builds it back, Take down clears it.
                        var r = s.wallRuins.Find(x => x.id == m.id);
                        if (r == null) continue;
                        var rm = (r.from + r.to) / 2f;
                        if (act == Act.Rebuild) list.Add((new RestoreWall { ruinId = r.id }, rm));
                        else if (act == Act.TakeDown) list.Add((new Remove { id = r.id }, rm));
                        continue;
                    }
                    var mid = (w.from + w.to) / 2f;
                    if (act == Act.Repair && w.hp < w.maxHp) list.Add((new RepairWall { id = w.id }, mid));
                    else if (act == Act.Upgrade) list.Add((new UpgradeBuilding { id = w.id }, mid));   // sim rules 40: a wall steps up its own chain
                    else if (act == Act.TakeDown) list.Add((new Remove { id = w.id }, mid));
                    continue;
                }
                var b = s.buildings.Find(x => x.id == m.id);
                if (b == null) { AddGapCommand(list, act, m.id, s); continue; }
                // A ruin by the game's flag or by how the box caught it: never reinforced, only rebuilt or taken down.
                bool ruin = b.wrecked || m.type.StartsWith(RuinTag);
                if (act == Act.Rebuild && ruin) list.Add((new Rebuild { id = b.id }, b.pos));
                else if (act == Act.Repair && !ruin && b.maxHp > 0 && b.hp < b.maxHp - 0.5f) list.Add((new RepairBuilding { id = b.id }, b.pos));   // sim 0edd38ca
                // Every member with a next step on its ladder, whatever the step (sim: each pays in turn until one says not_enough).
                else if (act == Act.Upgrade && !ruin && NextStep(b) != null) list.Add((new UpgradeBuilding { id = b.id }, b.pos));
                else if (act == Act.TakeDown) list.Add((new Remove { id = b.id }, b.pos));
            }
            if (unitIds.Count > 0 && act == Act.Call) { var c = new CallUnits(); c.ids.AddRange(unitIds); list.Add((c, unitsAt)); }
            return list;
        }

        // A belt ruin (FTT-317): Rebuild and Take down go to the rules by the gap's own id.
        static void AddGapCommand(List<(UiCommand cmd, Vector2 at)> list, Act act, int id, UiState s)
        {
            var gap = s.beltGaps.Find(x => x.id == id);
            if (gap == null) return;
            var at = (gap.from + gap.to) / 2f;
            if (act == Act.Rebuild) list.Add((new Rebuild { id = gap.id }, at));
            else if (act == Act.TakeDown) list.Add((new Remove { id = gap.id }, at));
        }

        // From the ladder on its bar row (the catalog's steps): null when it is at the top, or its kind has no ladder.
        UiStep NextStep(UiBuilding b) => catalog.Row(b.kind)?.NextStep(TowerLevelPlan.Level(b.level, b.stone), b.tier);

        int UnitCount() { int n = 0; foreach (var m in members) if (m.thing == GroupThing.Unit) n++; return n; }
        int WalkerCount() { int n = 0; foreach (var m in members) if (m.thing == GroupThing.Unit || m.thing == GroupThing.Hero) n++; return n; }

        // The summed bill of one action: every member's Check, added up.
        public GroupBill Bill(Act act, UiState s)
        {
            var bill = new GroupBill();
            foreach (var (cmd, _) in Commands(act, s))
            {
                var r = Check?.Invoke(cmd);
                bool known = r != null && r.Value.reason != "unchecked";
                // Take down gives back, it costs nothing: only its yes and no count.
                GroupPlan.Add(bill, known, known && r.Value.ok, known ? r.Value.reason : null, act == Act.TakeDown ? null : known ? r.Value.cost : null);
            }
            return bill;
        }

        // What a press sends: one command per member, or one RebuildAll for every ruin (sim, 9 Nov).
        List<(UiCommand cmd, Vector2 at)> ToSend(Act act, UiState s)
        {
            if (act == Act.Restore) { var both = ToSend(Act.Repair, s); both.AddRange(ToSend(Act.Rebuild, s)); return both; }
            var cmds = Commands(act, s);
            if (act != Act.Rebuild) return cmds;
            var all = new RebuildAll(); Vector2 at = Vector2.zero;
            var one = new List<(UiCommand, Vector2)>();
            foreach (var (cmd, pos) in cmds) if (cmd is Rebuild rb) { all.ids.Add(rb.id); at = pos; } else one.Add((cmd, pos));   // wall ruins go one by one
            if (all.ids.Count > 0) one.Add((all, at));
            return one;
        }

        // Where the hero must walk for this action, when distance is all that says no (9 Nov).
        bool WalkStop(Act act, UiState s, out Vector2 stop, out float metres)
        {
            stop = Vector2.zero; metres = 0f;
            float reach = s.buildCircles.Count > 0 ? s.buildCircles[0].radius : 0f;   // the hero's circle comes first
            var targets = new List<(float x, float y)>();
            foreach (var (_, at) in Commands(act, s)) targets.Add((at.x, at.y));
            var w = WalkPlan.Stop(s.hero.pos.x, s.hero.pos.y, targets, reach);
            if (!w.far) return false;
            stop = new Vector2(w.x, w.y); metres = w.metres;
            return true;
        }

        void Do(Act act)
        {
            var s = lastState;
            if (s == null) return;
            if (act == Act.Move) { MoveArmed = !MoveArmed; return; }
            if (act == Act.Copy) { OnCopy?.Invoke(); return; }
            if (act == Act.Relocate) { OnRelocate?.Invoke(); return; }
            if (act == Act.Dismiss)
            {
                // A second click within 3 s sends it (11 Nov); the first only arms.
                if (Time.unscaledTime >= dismissUntil) { dismissUntil = Time.unscaledTime + 3f; return; }
                dismissUntil = 0f;
                var dm = new DismissUnit();
                Vector2 at = Vector2.zero;
                foreach (var m in members)
                    if (m.thing == GroupThing.Unit)
                        for (int i = 0; i < s.unitCount; i++) if (s.units[i].id == m.id) { dm.ids.Add(m.id); at = s.units[i].pos; }
                if (dm.ids.Count > 0) Send?.Invoke(dm, at);
                return;
            }
            // Too far (greyed): the message says the hero needs to be closer, and he walks there and does it (14 Nov, Yassine).
            int ai = System.Array.FindIndex(Acts, x => x.act == act);
            if (ai >= 0 && actFar[ai])
            {
                var cmds = Commands(act, s);
                OnTooFar?.Invoke(cmds.Count > 0 ? cmds[0].at : s.hero.pos);
                if (WalkStop(act, s, out var stop, out _)) { WalkThenDo?.Invoke(ToSend(act, s), stop); return; }
                foreach (var (cmd, at) in ToSend(act, s)) Send?.Invoke(cmd, at);   // already close enough by now: just do it
                if (act == Act.TakeDown) Clear();
                return;
            }
            foreach (var (cmd, at) in ToSend(act, s)) Send?.Invoke(cmd, at);
            if (act == Act.TakeDown) Clear();
        }

        // Move armed and a right click on the ground: every unit of the group walks there, the hero
        // too when he is in it (one MoveUnits with his id, 10 Nov; his own HeroMove while the game has
        // not said his id).
        public bool TryMove(Vector2 ground, UiState s)
        {
            if (!MoveArmed && !OrderPlan.CanMove(members)) return false;
            MoveArmed = false;
            int heroId = s != null ? s.hero.id : 0;
            var mv = new MoveUnits { pos = ground };
            mv.ids.AddRange(OrderPlan.MoveIds(members, heroId));
            if (heroId == 0 && OrderPlan.HasHero(members)) Send?.Invoke(new HeroMove { pos = ground }, null);
            if (mv.ids.Count > 0) Send?.Invoke(mv, ground);
            UiVoice.Say(OrderPlan.VoiceKind(members), UiVoice.Move);
            return true;
        }

        UiState lastState;
        float dismissUntil;

        public void Refresh(UiState s)
        {
            lastState = s;
            // Gone since the box (taken down, killed): out of the group.
            members.RemoveAll(m => m.thing == GroupThing.Hero ? false : m.thing == GroupThing.Unit ? !UnitAlive(s, m.id) : m.thing == GroupThing.Wall ? !s.walls.Exists(w => w.id == m.id) && !s.wallRuins.Exists(r => r.id == m.id) : !s.buildings.Exists(b => b.id == m.id));
            if (members.Count == 0) { MoveArmed = false; root.gameObject.SetActive(false); return; }
            rows = GroupPlan.Rows(members);
            title.text = members.Count + " selected";
            narrowHint.enabled = rows.Count > 1;
            int shown = Mathf.Min(rows.Count, MaxRows);
            var tileWords = new System.Text.StringBuilder();
            for (int i = 0; i < MaxRows; i++)
            {
                bool on = i < shown;
                rowButtons[i].gameObject.SetActive(on);
                rowButtons[i].interactable = rows.Count > 1;
                if (!on) continue;
                var r = rows[i];
                rowTexts[i].text = r.label;
                rowCounts[i].text = "x" + r.count;
                UiIcons.Apply(rowPics[i], IconGroup(r.thing), IconKind(r), new Color(0.55f, 0.5f, 0.4f, 1f));
                float hp = RowHealth(s, r);
                rowHealth[i].transform.parent.gameObject.SetActive(hp >= 0f);
                if (hp >= 0f) { rowHealth[i].rectTransform.anchorMax = new Vector2(hp, 1); rowHealth[i].rectTransform.offsetMax = Vector2.zero; rowHealth[i].color = hp > 0.6f ? new Color(0.35f, 0.85f, 0.35f) : hp > 0.3f ? UiKit.Flame : UiKit.Bad; }
                if (tileWords.Length > 0) tileWords.Append(", ");
                tileWords.Append(rowCounts[i].text).Append(' ').Append(r.label);
            }
            TileWords = tileWords.ToString();
            int lines = (shown + PerLine - 1) / PerLine;
            float y = 36 + lines * (TileH + TileGap) + 4;
            if (ReadOnly) { ReadOnlyLayout(y); return; }
            // The prices first, as pictures and "have/need" (11 Nov): one line an action that costs.
            var bills = new GroupBill[Acts.Length];
            costLines.Begin(306f);
            for (int i = 0; i < Acts.Length; i++)
            {
                var a = Acts[i].act;
                if (a == Act.Move || a == Act.Call || a == Act.Dismiss || a == Act.TakeDown || a == Act.Copy || a == Act.Relocate) continue;
                bills[i] = Bill(a, s);
                KeepCost(i, bills[i]);
                if (bills[i].asked > 0 && hasKept[i] && keptCost[i].Count > 0) { costLines.Line(Acts[i].verb); costLines.Bill(keptCost[i], s.Pile); }
            }
            float costH = costLines.End();
            costLines.Root.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -y), new Vector2(306f, costH));
            if (costH > 0) y += costH + 6f;
            int placed = 0;
            for (int i = 0; i < Acts.Length; i++)
            {
                var act = Acts[i].act;
                var b = actButtons[i];
                bool show; string words; bool can;
                if (act == Act.Copy || act == Act.Relocate)
                {
                    int built = 0, walls = 0;
                    foreach (var m in members) { if (m.thing == GroupThing.Building && !m.type.StartsWith(RuinTag)) built++; else if (m.thing == GroupThing.Wall) walls++; }
                    show = act == Act.Copy ? built + walls > 0 : built > 0;
                    words = Acts[i].verb;
                    can = true;
                }
                else if (act == Act.Move || act == Act.Call || act == Act.Dismiss)
                {
                    int n = act == Act.Move ? WalkerCount() : UnitCount();
                    show = n > 0;
                    words = act == Act.Move ? (MoveArmed ? "Right click the ground" : "Move " + n)
                        : act == Act.Call ? "Call " + n
                        : Time.unscaledTime < dismissUntil ? "Click again to dismiss " + n : "Dismiss " + n;
                    can = true;
                }
                else
                {
                    var bill = bills[i] ?? Bill(act, s);
                    show = bill.asked > 0;
                    // A price shows above as pictures: the button keeps the verb and the count.
                    words = hasKept[i] && keptCost[i].Count > 0 ? GroupPlan.VerbWords(Acts[i].verb, bill) : GroupPlan.ButtonWords(Acts[i].verb, bill, catalog.ItemName, s.Pile);
                    bool pays = GroupPlan.CanPay(bill.cost, s.Pile);
                    // Too far only: grey, no distance (13 Nov, it changed at every step); a click says the hero needs to
                    // be closer. Held FarHold seconds after the last too far answer, so the edge does not flicker.
                    if (bill.OnlyFar) farSeen[i] = Time.unscaledTime;
                    bool far = bill.OnlyFar || (Time.unscaledTime - farSeen[i] < SelectionPanel.FarHold && bill.refused == 0);
                    actFar[i] = far;
                    if (far)
                    {
                        words = Acts[i].verb + " " + bill.asked;
                        can = true;
                    }
                    else
                    {
                        if (bill.pending == 0 && bill.Doable == 0 && bill.firstReason != null) words = Acts[i].verb + ": " + catalog.ReasonText(bill.firstReason).ToLowerInvariant();
                        // Not enough: the red counts above say it.
                        // Answers still coming for some members (a box of 16 walls asks 16 checks): the press goes, the game
                        // refuses one by one what it must (18 Nov evening, R on a box sent nothing while answers were pending).
                        can = (bill.Doable > 0 && pays) || bill.pending > 0;
                    }
                }
                b.gameObject.SetActive(show);
                if (!show) continue;
                actTexts[i].text = words;
                actTexts[i].color = actFar[i] ? UiKit.TextDim : UiKit.Text;   // too far: grey (13 Nov)
                b.interactable = can;
                b.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(12, -y - placed * 32), new Vector2(-24, 28));
                placed++;
            }
            root.sizeDelta = new Vector2(330, y + placed * 32 + 8);
            root.gameObject.SetActive(true);
        }

        // A film plays (23 Nov, replay-click): the rows still narrow the group, but no action, no price and no question to the game.
        public bool ReadOnly;
        public int ActionsShown { get { int n = 0; foreach (var b in actButtons) if (b.gameObject.activeSelf) n++; return n; } }   // shots
        void ReadOnlyLayout(float y)
        {
            costLines.Begin(306f); costLines.End();
            foreach (var b in actButtons) b.gameObject.SetActive(false);
            root.sizeDelta = new Vector2(330, y + 8);
            root.gameObject.SetActive(true);
        }

        static UiIcons.Group IconGroup(GroupThing thing) => thing == GroupThing.Unit || thing == GroupThing.Hero ? UiIcons.Group.Units : UiIcons.Group.Buildings;

        // The picture's kind: a ruin shows its building; the hero is "hero" (no picture yet: the coloured square).
        static string IconKind(GroupRow r)
        {
            if (r.thing == GroupThing.Hero) return "hero";
            return r.type != null && r.type.StartsWith(RuinTag) ? r.type.Substring(RuinTag.Length) : r.type;
        }

        // The kind's health, all its members together (0 to 1), -1 when none is known.
        float RowHealth(UiState s, GroupRow r)
        {
            float hp = 0f, max = 0f;
            foreach (var m in members)
            {
                if (m.thing != r.thing || m.type != r.type) continue;
                switch (m.thing)
                {
                    case GroupThing.Unit:
                        for (int i = 0; i < s.unitCount; i++) if (s.units[i].id == m.id) { hp += s.units[i].hp; max += s.units[i].maxHp; break; }
                        break;
                    case GroupThing.Hero: hp += s.hero.hp; max += s.hero.maxHp; break;
                    case GroupThing.Wall: { var w = s.walls.Find(x => x.id == m.id); if (w != null) { hp += w.hp; max += w.maxHp; } break; }
                    default: { var b = s.buildings.Find(x => x.id == m.id); if (b != null) { hp += b.hp; max += b.maxHp; } break; }
                }
            }
            return max > 0f ? Mathf.Clamp01(hp / max) : -1f;
        }

        static bool UnitAlive(UiState s, int id)
        {
            for (int i = 0; i < s.unitCount; i++) if (s.units[i].id == id) return true;
            return false;
        }
    }
}
