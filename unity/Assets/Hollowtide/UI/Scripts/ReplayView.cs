using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The replay viewer's bar (13 Nov, Yassine): the normal world with no building tools, and at the bottom play and
    // pause, jump back and forward, speeds 1, 2, 3, 5, 10, follow the hero, back to the list, and a scrub line with a
    // mark per night (blue) and per moment (gold: dusk, lowest Hearthfire, first big loss, the end). Top left, the
    // game's numbers so far. Keys: space, left and right, 1 to 5, Escape back to the list. Everything it shows is
    // read from the game's UiReplay each frame (follow hero too: dragging the camera turns it off on the world side).
    public class ReplayView
    {
        readonly RectTransform root, line, cursor, marks;
        readonly Text playText, timeText, numbers, followText, momentText;
        readonly Button playButton, backJump, fwdJump, followButton;
        readonly List<Button> speedButtons = new List<Button>();
        readonly List<Image> markPool = new List<Image>();
        readonly Image lineFill;
        UiReplay last;

        public System.Action<UiReplayCommand> Send;
        public System.Action OnBack;
        public RectTransform Root => root;
        RectTransform numbersBox;
        public RectTransform NumbersBox => numbersBox;   // top left: the one card stays under it (CardPlan.CardRoom)
        public bool Shown => root.gameObject.activeSelf;

        const float LineWidth = 900f;

        public ReplayView(Transform parent)
        {
            root = UiKit.Rect("ReplayView", parent).Fill();
            var bar = UiKit.Framed("bar", root, UiKit.Panel);
            bar.raycastTarget = true;
            bar.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, ReplayPlan.BarBottom), new Vector2(980, ReplayPlan.BarHeight));
            var b = bar.transform;

            // Row 1: the buttons.
            float x = -460f;
            Button Btn(string name, string words, float w, System.Action act)
            {
                var bt = UiKit.Button(name, b, words, 16, () => act());
                bt.GetComponent<RectTransform>().Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, 1), new Vector2(x, -8), new Vector2(w, 36));
                x += w + 6f;
                return bt;
            }
            backJump = Btn("jump back", "<< 10 s", 84, () => Send?.Invoke(new UiReplayCommand { jumpSeconds = -ReplayPlan.JumpSeconds }));
            playButton = Btn("play", "Play", 84, PressPlay);
            playText = playButton.GetComponentInChildren<Text>();
            fwdJump = Btn("jump forward", "10 s >>", 84, () => Send?.Invoke(new UiReplayCommand { jumpSeconds = ReplayPlan.JumpSeconds }));
            x += 10f;
            foreach (int sp in ReplayPlan.Speeds) { int v = sp; speedButtons.Add(Btn("speed " + v, v + "x", 50, () => Send?.Invoke(new UiReplayCommand { speed = v }))); }
            x += 10f;
            followButton = Btn("follow hero", "Follow hero", 130, () => Send?.Invoke(new UiReplayCommand { followHero = !(last != null && last.followHero) }));
            followText = followButton.GetComponentInChildren<Text>();
            Btn("back to list", "Back to list", 130, () => OnBack?.Invoke());

            // Row 2: the scrub line, its marks, the cursor, the time.
            var lineImg = UiKit.Image("scrub line", b, new Color(0, 0, 0, 0.55f));
            line = lineImg.rectTransform;
            line.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 0.5f), new Vector2(-460f, 30f), new Vector2(LineWidth - 120f, 12f));
            lineImg.raycastTarget = true;
            var click = lineImg.gameObject.AddComponent<Button>();
            click.transition = Selectable.Transition.None;
            click.onClick.AddListener(SeekAtMouse);
            lineFill = UiKit.Image("played", line, new Color(UiKit.Gold.r, UiKit.Gold.g, UiKit.Gold.b, 0.45f));
            lineFill.raycastTarget = false;
            lineFill.rectTransform.anchorMin = Vector2.zero; lineFill.rectTransform.anchorMax = new Vector2(0, 1); lineFill.rectTransform.offsetMin = lineFill.rectTransform.offsetMax = Vector2.zero;
            marks = UiKit.Rect("marks", line).Fill();
            var cur = UiKit.Image("cursor", line, Color.white);
            cur.raycastTarget = false;
            cursor = cur.rectTransform;
            cursor.anchorMin = cursor.anchorMax = new Vector2(0, 0.5f); cursor.pivot = new Vector2(0.5f, 0.5f); cursor.sizeDelta = new Vector2(4, 22);
            timeText = UiKit.Label("time", b, "", 15, UiKit.Text, TextAnchor.MiddleRight, true);
            timeText.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(1, 0.5f), new Vector2(480f, 30f), new Vector2(110, 24));
            momentText = UiKit.Label("moment", b, "", 13, UiKit.Gold, TextAnchor.MiddleLeft);
            momentText.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 0.5f), new Vector2(-460f, 50f), new Vector2(LineWidth - 120f, 18));

            // The numbers so far, top left, under the top strip and its "a minute" line, which stay on with the film's pile (22 Nov).
            var panel = UiKit.Framed("numbers", root, UiKit.Panel);
            numbersBox = panel.rectTransform;
            panel.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(10, -76), new Vector2(240, 150));
            numbers = UiKit.Label("lines", panel.transform, "", 15, UiKit.Text, TextAnchor.UpperLeft);
            numbers.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-20, -16));
            root.gameObject.SetActive(false);
        }

        public void Show(bool on) { if (root.gameObject.activeSelf != on) root.gameObject.SetActive(on); if (on) root.SetAsLastSibling(); }

        void SeekAtMouse()
        {
            if (last == null || last.seeking) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(line, Input.mousePosition, null, out var local)) return;
            float x01 = (local.x + line.rect.width * line.pivot.x) / line.rect.width;
            Send?.Invoke(new UiReplayCommand { seekTick = ReplayPlan.TickAt(x01, last.ticks) });
        }

        // Play or pause; at the film's end, from the start again.
        void PressPlay()
        {
            if (last != null && ReplayPlan.Over(last.tick, last.ticks)) Send?.Invoke(new UiReplayCommand { seekTick = 0, play = true });
            else Send?.Invoke(new UiReplayCommand { play = !(last != null && last.playing) });
        }
        public bool OverShown => momentText != null && momentText.text == ReplayPlan.OverWords;   // shots

        // Once a frame while a replay is on. keys: the keyboard belongs to the viewer (not in a scripted shot).
        public void Frame(UiReplay r, bool keys, System.Func<string, string> name)
        {
            last = r;
            if (r == null) { timeText.text = "Loading..."; return; }
            bool busy = r.seeking;
            bool over = ReplayPlan.Over(r.tick, r.ticks);
            playText.text = busy ? "..." : over ? ReplayPlan.WatchAgain : r.playing ? "Pause" : "Play";
            playButton.interactable = backJump.interactable = fwdJump.interactable = !busy;
            for (int i = 0; i < speedButtons.Count; i++)
            {
                var t = speedButtons[i].GetComponentInChildren<Text>();
                t.color = ReplayPlan.Speeds[i] == r.speed ? UiKit.Gold : UiKit.Text;
            }
            followText.color = r.followHero ? UiKit.Gold : UiKit.Text;
            timeText.text = busy ? "Loading..." : ReplayPlan.Time(r.tick, r.ticks, r.tps);

            // The line: played part, cursor, one mark per night and per moment.
            float at = ReplayPlan.At(r.tick, r.ticks), w = line.rect.width;
            lineFill.rectTransform.anchorMax = new Vector2(at, 1); lineFill.rectTransform.offsetMax = Vector2.zero;
            cursor.anchoredPosition = new Vector2(at * w, 0);
            int used = 0; string nearMoment = null; int nearGap = int.MaxValue;
            foreach (var m in r.marks)
            {
                while (markPool.Count <= used) { var im = UiKit.Image("mark", marks, Color.white); im.raycastTarget = false; im.rectTransform.anchorMin = im.rectTransform.anchorMax = new Vector2(0, 0.5f); im.rectTransform.pivot = new Vector2(0.5f, 0.5f); markPool.Add(im); }
                var mk = markPool[used++];
                mk.gameObject.SetActive(true);
                bool night = ReplayPlan.IsNight(m.kind);
                mk.color = night ? new Color(0.45f, 0.6f, 1f, 0.9f) : UiKit.Gold;
                mk.rectTransform.sizeDelta = night ? new Vector2(3, 12) : new Vector2(6, 18);
                mk.rectTransform.anchoredPosition = new Vector2(ReplayPlan.At(m.tick, r.ticks) * w, 0);
                // The moment just passed or just ahead names itself above the line.
                int gap = System.Math.Abs(m.tick - r.tick);
                if (!night && gap < nearGap && gap < r.tps * 20f) { nearGap = gap; nearMoment = m.label; }
            }
            for (int i = used; i < markPool.Count; i++) markPool[i].gameObject.SetActive(false);
            momentText.text = over ? ReplayPlan.OverWords : nearMoment ?? "";

            numbers.text = string.Join("\n", ReplayPlan.Lines(r.night, r.hearthHp, r.hearthMax, r.killsBy, name));

            if (!keys || busy) return;
            if (Input.GetKeyDown(KeyCode.Space)) PressPlay();
            else if (Input.GetKeyDown(KeyCode.LeftArrow)) Send?.Invoke(new UiReplayCommand { jumpSeconds = -ReplayPlan.JumpSeconds });
            else if (Input.GetKeyDown(KeyCode.RightArrow)) Send?.Invoke(new UiReplayCommand { jumpSeconds = ReplayPlan.JumpSeconds });
            else if (Input.GetKeyDown(KeyCode.Escape)) OnBack?.Invoke();
            else for (int d = 1; d <= ReplayPlan.Speeds.Length; d++) if (Input.GetKeyDown(KeyCode.Alpha0 + d)) { Send?.Invoke(new UiReplayCommand { speed = ReplayPlan.SpeedOfKey(d) }); break; }
        }
    }
}
