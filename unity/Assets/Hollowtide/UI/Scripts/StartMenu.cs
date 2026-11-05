using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The start menu: a full screen panel over the paused world with three big buttons, Play, First
    // Night and Sandbox. The top strip's Menu button, or Escape with nothing in hand, asks "Leave this
    // game?" first. 1, 2, 3 pick with a keyboard, Y and N answer the question.
    public class StartMenu
    {
        public const string Play = "play", FirstNight = "tutorial", Sandbox = "sandbox";

        readonly RectTransform root, choices, question;
        readonly System.Action<string> onStart;
        readonly System.Action<bool> onPause;   // true: stop the world, false: carry on

        public bool Open => root.gameObject.activeSelf;

        public StartMenu(Transform parent, bool touch, System.Action<string> onStart, System.Action<bool> onPause)
        {
            this.onStart = onStart; this.onPause = onPause;
            string K(string key) => touch ? "" : key + "   ";   // a phone has no 1 2 3
            var shade = UiKit.Image("Menu", parent, new Color(0.02f, 0.02f, 0.05f, 0.78f));
            shade.raycastTarget = true;
            root = shade.rectTransform;
            root.Fill();

            choices = UiKit.Rect("choices", root).Fill();
            var title = UiKit.Label("title", choices, "Hollowtide", 44, UiKit.Gold, TextAnchor.MiddleCenter, true);
            title.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 190), new Vector2(600, 70));
            Choice(0, K("1") + "Play", "The first map, from level 1. The real game.", Play);
            Choice(1, K("2") + "First Night", "A short tutorial: five minutes, two nights.", FirstNight);
            Choice(2, K("3") + "Sandbox", "Everything open, try anything.", Sandbox);

            question = UiKit.Rect("question", root).Fill();
            var words = UiKit.Label("words", question, "Leave this game?", 30, UiKit.Text, TextAnchor.MiddleCenter, true);
            words.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(600, 50));
            Answer("Yes", -110, Leave);
            Answer("No", 110, Stay);

            root.gameObject.SetActive(false);
        }

        void Choice(int i, string name, string line, string mode)
        {
            var b = UiKit.Button(mode, choices, name, 24, () => onStart(mode));
            b.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 100 - i * 110), new Vector2(460, 64));
            var l = UiKit.Label("line", choices, line, 15, UiKit.TextDim, TextAnchor.MiddleCenter);
            l.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 58 - i * 110), new Vector2(460, 22));
        }

        void Answer(string name, float x, System.Action act)
        {
            var b = UiKit.Button(name, question, name, 22, () => act());
            b.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, -20), new Vector2(180, 60));
        }

        // The top strip's Menu button, or Escape with nothing in hand: stop the world and ask.
        public void Ask()
        {
            onPause(true);
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            question.gameObject.SetActive(true);
            choices.gameObject.SetActive(false);
        }

        void Leave()
        {
            question.gameObject.SetActive(false);
            choices.gameObject.SetActive(true);
        }

        void Stay()
        {
            root.gameObject.SetActive(false);
            onPause(false);
        }

        public void Close() => root.gameObject.SetActive(false);

        // While open the keyboard belongs to the menu.
        public void Keys()
        {
            if (question.gameObject.activeSelf)
            {
                if (Input.GetKeyDown(KeyCode.Y)) Leave();
                else if (Input.GetKeyDown(KeyCode.N) || Input.GetKeyDown(KeyCode.Escape)) Stay();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Alpha1)) onStart(Play);
            else if (Input.GetKeyDown(KeyCode.Alpha2)) onStart(FirstNight);
            else if (Input.GetKeyDown(KeyCode.Alpha3)) onStart(Sandbox);
        }
    }
}
