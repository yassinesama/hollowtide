using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The pause menu: Escape with nothing in hand, or the top strip's Menu button. The world stops
    // through the same pause as Space (SetSpeed 0), so the game's Paused and Unpaused sounds play and
    // the menu plays no click of its own when it opens or closes. Inside: Resume, two volume sliders
    // (music, effects), Restart and Main menu. Escape closes it again.
    public class PauseMenu
    {
        readonly RectTransform root;
        readonly Slider music, effects;
        readonly Text musicValue, effectsValue;
        bool filling;   // setting the sliders from the game: no change goes back

        public bool Open => root.gameObject.activeSelf;
        public System.Action OnResume, OnRestart, OnMainMenu;
        public System.Action<float> OnMusic, OnEffects;   // 0 to 1

        public PauseMenu(Transform parent)
        {
            var shade = UiKit.Image("PauseMenu", parent, new Color(0.02f, 0.02f, 0.05f, 0.6f));
            shade.raycastTarget = true;
            root = shade.rectTransform.Fill();
            var panel = UiKit.Framed("panel", root, UiKit.Panel);
            panel.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(440, 430));
            var t = panel.transform;
            var title = UiKit.Label("title", t, "Paused", 36, UiKit.Gold, TextAnchor.MiddleCenter, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -18), new Vector2(0, 46));

            Big(t, "resume", "Resume", -86, () => OnResume?.Invoke(), false);
            music = Row(t, "Music", -164, out musicValue, v => OnMusic?.Invoke(v));
            effects = Row(t, "Effects", -214, out effectsValue, v => OnEffects?.Invoke(v));
            Big(t, "restart", "Restart", -290, () => OnRestart?.Invoke(), true);
            Big(t, "mainmenu", "Back to menu", -356, () => OnMainMenu?.Invoke(), true);   // saves first (11 Nov)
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

        public void Hide() => root.gameObject.SetActive(false);

        // For the screenshot run: move a slider as if dragged.
        public void SetMusicSlider(float v01) => music.value = Mathf.Round(Mathf.Clamp01(v01) * 100f);
        public void SetEffectsSlider(float v01) => effects.value = Mathf.Round(Mathf.Clamp01(v01) * 100f);
    }
}
