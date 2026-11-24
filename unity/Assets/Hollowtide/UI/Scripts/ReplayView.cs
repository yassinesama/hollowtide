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
    // On a touch screen (24 Nov) the slim form: one top line, one low bar with a single speed button, fading while the film
    // plays and back on a tap, and two small round switches (the panels, the minimap). ReplayPlan holds its rules.
    public class ReplayView
    {
        readonly RectTransform root;
        RectTransform line, cursor, marks, fading;
        Text playText, timeText, numbers, followText, momentText, topLine, panelsText, mapText;
        Button playButton, backJump, fwdJump, followButton;
        readonly List<Button> speedButtons = new List<Button>();
        readonly List<Image> markPool = new List<Image>();
        Image lineFill;
        CanvasGroup fade;
        UiReplay last;
        readonly bool slim;
        float lastTouch;
        bool barShown = true;

        public System.Action<UiReplayCommand> Send;
        public System.Action OnBack, OnPanels, OnMap;
        public RectTransform Root => root;
        RectTransform numbersBox;
        public RectTransform NumbersBox => numbersBox;   // top left: the one card stays under it (CardPlan.CardRoom)
        public bool Shown => root.gameObject.activeSelf;
        public bool Slim => slim;
        public bool BarShown => barShown;   // shots: the slim bar is up

        const float LineWidth = 900f;

        public ReplayView(Transform parent, bool slim)
        {
            this.slim = slim;
            root = UiKit.Rect("ReplayView", parent).Fill();
            if (slim) BuildSlim(); else BuildFull();
            root.gameObject.SetActive(false);
        }

        void BuildFull()
        {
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
            Transport(Btn, 84f, false);
            x += 10f;
            foreach (int sp in ReplayPlan.Speeds) { int v = sp; speedButtons.Add(Btn("speed " + v, v + "x", 50, () => Send?.Invoke(new UiReplayCommand { speed = v }))); }
            x += 10f;
            Ends(Btn, 130f);

            // Row 2: the scrub line, its marks, the cursor, the time.
            ScrubLine(b);
            line.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 0.5f), new Vector2(-460f, 30f), new Vector2(LineWidth - 120f, 12f));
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
        }

        // The touch form: a top line and a low bar that fade together, and the two round switches that never fade.
        void BuildSlim()
        {
            fading = UiKit.Rect("fading", root).Fill();
            fade = fading.gameObject.AddComponent<CanvasGroup>();

            var top = UiKit.Image("top line", fading, new Color(0.06f, 0.05f, 0.04f, 0.7f));
            top.raycastTarget = false;
            numbersBox = top.rectTransform;
            numbersBox.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(-50, -4), new Vector2(-140, 28));
            topLine = UiKit.Label("words", top.transform, "", 14, UiKit.Text, TextAnchor.MiddleCenter, true);
            topLine.rectTransform.Fill();

            var bar = UiKit.Framed("bar", fading, UiKit.Panel);
            bar.raycastTarget = true;
            bar.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 6), new Vector2(-24, ReplayPlan.SlimBarHeight));
            var b = bar.transform;
            float x = 10f;
            Button Btn(string name, string words, float w, System.Action act)
            {
                var bt = UiKit.Button(name, b, words, 14, () => act());
                bt.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -5), new Vector2(w, 30));
                x += w + 5f;
                return bt;
            }
            Transport(Btn, 64f, true);
            speedButtons.Add(Btn("speed", "1x", 50, () => Send?.Invoke(new UiReplayCommand { speed = ReplayPlan.NextSpeed(last != null ? last.speed : 1) })));
            Ends(Btn, 86f);
            timeText = UiKit.Label("time", b, "", 13, UiKit.Text, TextAnchor.MiddleRight, true);
            timeText.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-10, -5), new Vector2(100, 30));
            momentText = UiKit.Label("moment", b, "", 12, UiKit.Gold, TextAnchor.MiddleLeft);
            momentText.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 0), new Vector2(12, 2), new Vector2(-24, 18));
            ScrubLine(b);
            line.Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0.5f), new Vector2(0, 14), new Vector2(-24, 10));

            Text Switch(string name, string words, float fromRight, System.Action act)
            {
                var bt = UiKit.Button(name, root, words, 11, () => act());
                bt.GetComponent<RectTransform>().Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-fromRight, -2), new Vector2(46, 32));
                return bt.GetComponentInChildren<Text>();
            }
            panelsText = Switch("panels switch", "Panels", 8, () => OnPanels?.Invoke());
            mapText = Switch("map switch", "Map", 60, () => OnMap?.Invoke());
        }

        delegate Button MakeButton(string name, string words, float w, System.Action act);

        // Back 10 s, play or pause, forward 10 s: both forms.
        void Transport(MakeButton btn, float w, bool shortWords)
        {
            backJump = btn("jump back", shortWords ? "-10 s" : "<< 10 s", w, () => Send?.Invoke(new UiReplayCommand { jumpSeconds = -ReplayPlan.JumpSeconds }));
            playButton = btn("play", "Play", w, PressPlay);
            playText = playButton.GetComponentInChildren<Text>();
            fwdJump = btn("jump forward", shortWords ? "+10 s" : "10 s >>", w, () => Send?.Invoke(new UiReplayCommand { jumpSeconds = ReplayPlan.JumpSeconds }));
        }

        // Follow hero and back to the list: both forms.
        void Ends(MakeButton btn, float w)
        {
            followButton = btn("follow hero", "Follow hero", w, () => Send?.Invoke(new UiReplayCommand { followHero = !(last != null && last.followHero) }));
            followText = followButton.GetComponentInChildren<Text>();
            btn("back to list", "Back to list", w, () => OnBack?.Invoke());
        }

        // The scrub line, its played part, marks and cursor; the caller places it.
        void ScrubLine(Transform b)
        {
            var lineImg = UiKit.Image("scrub line", b, new Color(0, 0, 0, 0.55f));
            line = lineImg.rectTransform;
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
        }

        public void Show(bool on)
        {
            if (root.gameObject.activeSelf != on) { root.gameObject.SetActive(on); if (on) lastTouch = Time.unscaledTime; }
            if (on) root.SetAsLastSibling();
        }

        // The slim form's words and switches, from the film's state (HollowtideUI fills them).
        public void SetTop(string words, bool panels, bool map)
        {
            if (!slim) return;
            topLine.text = words;
            panelsText.color = panels ? UiKit.Gold : UiKit.Text;
            mapText.color = map ? UiKit.Gold : UiKit.Text;
        }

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

        // The slim bar: shown for BarFade seconds after a touch while the film plays, always while paused; a tap brings it back.
        // While hidden it lets taps through to the world. Says so on the console each time it changes (shift-audit's web check).
        void FadeFrame(UiReplay r)
        {
            if (!slim) return;
            if (Input.touchCount > 0 || Input.GetMouseButtonDown(0)) lastTouch = Time.unscaledTime;
            bool playing = r != null && r.playing && !r.seeking && !ReplayPlan.Over(r.tick, r.ticks);
            bool want = ReplayPlan.BarShown(Time.unscaledTime - lastTouch, playing);
            fade.alpha = Mathf.MoveTowards(fade.alpha, want ? 1f : 0f, Time.unscaledDeltaTime * 4f);
            fade.blocksRaycasts = fade.interactable = want;
            if (want == barShown) return;
            barShown = want;
            Debug.Log("replay bar: " + (want ? "shown" : "hidden"));
        }

        // Once a frame while a replay is on. keys: the keyboard belongs to the viewer (not in a scripted shot).
        public void Frame(UiReplay r, bool keys, System.Func<string, string> name)
        {
            last = r;
            FadeFrame(r);
            if (r == null) { timeText.text = "Loading..."; return; }
            bool busy = r.seeking;
            bool over = ReplayPlan.Over(r.tick, r.ticks);
            playText.text = busy ? "..." : over ? ReplayPlan.WatchAgain : r.playing ? "Pause" : "Play";
            playButton.interactable = backJump.interactable = fwdJump.interactable = !busy;
            SpeedFrame(r.speed);
            followText.color = r.followHero ? UiKit.Gold : UiKit.Text;
            timeText.text = busy ? "Loading..." : ReplayPlan.Time(r.tick, r.ticks, r.tps);

            // The line: played part, cursor, one mark per night and per moment.
            float at = ReplayPlan.At(r.tick, r.ticks), w = line.rect.width;
            lineFill.rectTransform.anchorMax = new Vector2(at, 1); lineFill.rectTransform.offsetMax = Vector2.zero;
            cursor.anchoredPosition = new Vector2(at * w, 0);
            string nearMoment = Marks(r, w);
            momentText.text = over ? ReplayPlan.OverWords : nearMoment ?? "";

            if (numbers != null) numbers.text = string.Join("\n", ReplayPlan.Lines(r.night, r.hearthHp, r.hearthMax, r.killsBy, name));

            if (!keys || busy) return;
            if (Input.GetKeyDown(KeyCode.Space)) PressPlay();
            else if (Input.GetKeyDown(KeyCode.LeftArrow)) Send?.Invoke(new UiReplayCommand { jumpSeconds = -ReplayPlan.JumpSeconds });
            else if (Input.GetKeyDown(KeyCode.RightArrow)) Send?.Invoke(new UiReplayCommand { jumpSeconds = ReplayPlan.JumpSeconds });
            else if (Input.GetKeyDown(KeyCode.Escape)) OnBack?.Invoke();
            else for (int d = 1; d <= ReplayPlan.Speeds.Length; d++) if (Input.GetKeyDown(KeyCode.Alpha0 + d)) { Send?.Invoke(new UiReplayCommand { speed = ReplayPlan.SpeedOfKey(d) }); break; }
        }

        // The full bar golds the speed it plays at; the slim one names it on its single button.
        void SpeedFrame(int speed)
        {
            if (slim) { speedButtons[0].GetComponentInChildren<Text>().text = speed + "x"; return; }
            for (int i = 0; i < speedButtons.Count; i++)
                speedButtons[i].GetComponentInChildren<Text>().color = ReplayPlan.Speeds[i] == speed ? UiKit.Gold : UiKit.Text;
        }

        // One mark per night and per moment on the line; returns the moment just passed or just ahead, to name above the line.
        string Marks(UiReplay r, float w)
        {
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
                int gap = System.Math.Abs(m.tick - r.tick);
                if (!night && gap < nearGap && gap < r.tps * 20f) { nearGap = gap; nearMoment = m.label; }
            }
            for (int i = used; i < markPool.Count; i++) markPool[i].gameObject.SetActive(false);
            return nearMoment;
        }
    }
}
