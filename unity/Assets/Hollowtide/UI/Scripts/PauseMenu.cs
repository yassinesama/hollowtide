using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The pause menu: Escape with nothing in hand, or the top strip's Menu button. The world stops
    // through the same pause as Space (SetSpeed 0), so the game's Paused and Unpaused sounds play and
    // the menu plays no click of its own when it opens or closes. Inside: Resume, two volume sliders
    // (music, effects), Restart, Back to menu and Exit game (12 Nov, Yassine), which asks once inside our own
    // panel ("Exit the game? Your game is saved.") before the game saves and quits. Escape closes it again.
    public class PauseMenu
    {
        readonly RectTransform root;
        readonly Slider music, effects;
        readonly Text musicValue, effectsValue;
        bool filling;   // setting the sliders from the game: no change goes back

        public bool Open => root.gameObject.activeSelf;
        public System.Action OnResume, OnRestart, OnMainMenu, OnExit;
        readonly RectTransform ask;
        readonly KeysPanel keys;   // FTT-485: every shortcut, over the menu
        public System.Func<string, string> KindLabel;   // a building's name on the bar, for the Keys list
        public bool Asking => ask.gameObject.activeSelf || keys.Shown;   // Escape closes the question or the Keys card first
        public System.Action<float> OnMusic, OnEffects;   // 0 to 1

        public PauseMenu(Transform parent)
        {
            var shade = UiKit.Image("PauseMenu", parent, new Color(0.02f, 0.02f, 0.05f, 0.6f));
            shade.raycastTarget = true;
            root = shade.rectTransform.Fill();
            var panel = UiLook.Card("panel", root);   // the card look (19 Nov)
            panel.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(440, 562));
            var t = panel.transform;
            var title = UiKit.Label("title", t, "Paused", 36, UiKit.Gold, TextAnchor.MiddleCenter, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -18), new Vector2(0, 46));

            Big(t, "resume", MenuPlan.Pause[0], -86, () => OnResume?.Invoke(), false);
            music = Row(t, "Music", -164, out musicValue, v => OnMusic?.Invoke(v));
            effects = Row(t, "Effects", -214, out effectsValue, v => OnEffects?.Invoke(v));
            Big(t, "restart", MenuPlan.Pause[1], -290, () => OnRestart?.Invoke(), true);
            Big(t, "keys", MenuPlan.Pause[2], -356, () => keys.Show(KindLabel), true);
            Big(t, "mainmenu", MenuPlan.Pause[3], -422, () => OnMainMenu?.Invoke(), true);   // saves first (11 Nov)
            Big(t, "exit", MenuPlan.Pause[4], -488, AskExit, true);

            // The one question before quitting, on a solid card over the menu.
            var card = UiLook.Card("exit ask", t);
            ask = card.rectTransform;
            ask.Place(new Vector2(0, 0), new Vector2(1, 1), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            card.raycastTarget = true;
            var words = UiKit.Label("words", ask, "Exit the game?\nYour game is saved.", 24, UiKit.Text, TextAnchor.MiddleCenter, true);
            words.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(-40, 80));
            var yes = UiKit.Button("exit yes", ask, "Exit", 22, () => { ask.gameObject.SetActive(false); OnExit?.Invoke(); });
            yes.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-90, -40), new Vector2(160, 52));
            var no = UiKit.Button("exit no", ask, "Stay", 22, () => ask.gameObject.SetActive(false));
            no.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(90, -40), new Vector2(160, 52));
            ask.gameObject.SetActive(false);
            keys = new KeysPanel(root);
            UiLook.Fonts(panel.transform);
            root.gameObject.SetActive(false);
        }

        static void Big(Transform t, string name, string words, float y, System.Action act, bool click)
        {
            var b = UiKit.Button(name, t, words, 22, act, click);
            b.GetComponent<RectTransform>().Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(300, 52));
        }

        // "Music  [=====o----]  70": the name, the slider and the number it is at.
        Slider Row(Transform t, string words, float y, out Text value, System.Action<float> changed)
        {
            var name = UiKit.Label(words.ToLowerInvariant() + " label", t, words, 18, UiKit.Text, TextAnchor.MiddleLeft, true);
            name.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, 1), new Vector2(-170, y), new Vector2(90, 30));
            var shown = UiKit.Label(words.ToLowerInvariant() + " value", t, "100", 18, UiKit.Gold, TextAnchor.MiddleRight, true);
            shown.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(1, 1), new Vector2(170, y), new Vector2(50, 30));
            value = shown;
            var s = UiKit.Slider(t, 0, 100, v => { shown.text = Mathf.RoundToInt(v).ToString(); if (!filling) changed(v / 100f); });
            s.name = words.ToLowerInvariant() + " slider";
            s.GetComponent<RectTransform>().Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y - 9), new Vector2(200, 12));
            return s;
        }

        // Opens with the sliders where the game says the volumes are.
        public void Show(float musicVolume, float effectsVolume)
        {
            filling = true;
            music.value = Mathf.Round(Mathf.Clamp01(musicVolume) * 100f);
            effects.value = Mathf.Round(Mathf.Clamp01(effectsVolume) * 100f);
            musicValue.text = Mathf.RoundToInt(music.value).ToString();
            effectsValue.text = Mathf.RoundToInt(effects.value).ToString();
            filling = false;
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
        }

        void AskExit() { ask.SetAsLastSibling(); ask.gameObject.SetActive(true); }
        public void CancelAsk() { ask.gameObject.SetActive(false); keys.Hide(); }

        public void Hide() { ask.gameObject.SetActive(false); keys.Hide(); root.gameObject.SetActive(false); }
        public KeysPanel Keys => keys;   // proof scenes

        // For the screenshot run: move a slider as if dragged.
        public void SetMusicSlider(float v01) => music.value = Mathf.Round(Mathf.Clamp01(v01) * 100f);
        public void SetEffectsSlider(float v01) => effects.value = Mathf.Round(Mathf.Clamp01(v01) * 100f);
    }
}
