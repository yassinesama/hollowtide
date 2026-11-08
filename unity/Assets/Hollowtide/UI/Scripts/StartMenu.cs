using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The start menu: a full screen panel over the paused world with three big buttons, Play, First
    // Night and Sandbox. The top strip's Menu button, or Escape with nothing in hand, asks "Leave this
    // game?" first. 1, 2, 3 pick with a keyboard, Y and N answer the question. A save from an older
    // version offers Continue (old version) or New game, 1 and 2 on a keyboard.
    public class StartMenu
    {
        public const string Play = "play", FirstNight = "tutorial", Sandbox = "sandbox";

        // Credit lines the licences ask for, word for word from docs/sound/CREDITS.md. Add a line here for anything new.
        public static readonly string[] CreditLines =
        {
            "Thatched Villagers Kevin MacLeod (incompetech.com) Licensed under Creative Commons: By Attribution 4.0 License http://creativecommons.org/licenses/by/4.0/",
            "Grass footsteps: \"Footsteps on different surfaces\" by congusbongus (https://opengameart.org/content/footsteps-on-different-surfaces), made from \"footstep-grass.wav\" by swuing (https://freesound.org/people/swuing/sounds/38874/). Licence: CC-BY 3.0 (https://creativecommons.org/licenses/by/3.0/). Cut and levelled for this game.",
            "Models by KayKit and Quaternius, CC0",
        };

        readonly RectTransform root, choices, question, resume, credits;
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
            var cb = UiKit.Button("credits", choices, "Credits", 16, ShowCredits);
            cb.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -230), new Vector2(160, 44));

            credits = UiKit.Rect("credits", root).Fill();
            // A solid card behind the lines, so nothing of the game shows through the shade.
            var card = UiKit.Image("card", credits, new Color(0.07f, 0.06f, 0.05f, 0.97f));
            card.rectTransform.Place(new Vector2(0.06f, 0.08f), new Vector2(0.94f, 0.96f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var head = UiKit.Label("head", credits, "Credits", 30, UiKit.Gold, TextAnchor.MiddleCenter, true);
            head.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -60), new Vector2(600, 50));
            var body = UiKit.Label("lines", credits, string.Join("\n\n", CreditLines), 16, UiKit.Text, TextAnchor.UpperLeft);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.rectTransform.Place(new Vector2(0.1f, 0.2f), new Vector2(0.9f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -130), new Vector2(0, -130));
            var back = UiKit.Button("back", credits, "Back", 22, HideCredits);
            back.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 50), new Vector2(180, 56));
            credits.gameObject.SetActive(false);

            question = UiKit.Rect("question", root).Fill();
            var words = UiKit.Label("words", question, "Leave this game?", 30, UiKit.Text, TextAnchor.MiddleCenter, true);
            words.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(600, 50));
            Answer("Yes", -110, Leave);
            Answer("No", 110, Stay);

            resume = UiKit.Rect("resume", root).Fill();
            var old = UiKit.Label("words", resume, "This save comes from an older version of the game.\nIt may play differently now.", 24, UiKit.Text, TextAnchor.MiddleCenter, true);
            old.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 110), new Vector2(760, 80));
            ResumeChoice(0, K("1") + "Continue (old version)", Stay);
            ResumeChoice(1, K("2") + "New game", () => onStart(Play));
            resume.gameObject.SetActive(false);

            root.gameObject.SetActive(false);
        }

        void ShowCredits() { choices.gameObject.SetActive(false); credits.gameObject.SetActive(true); }
        void HideCredits() { credits.gameObject.SetActive(false); choices.gameObject.SetActive(true); }

        void ResumeChoice(int i, string name, System.Action act)
        {
            var b = UiKit.Button(name, resume, name, 24, () => act());
            b.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 10 - i * 84), new Vector2(460, 64));
        }

        // A save from an older version came back: stop the world and offer both ways on.
        public void AskResume()
        {
            onPause(true);
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            question.gameObject.SetActive(false);
            choices.gameObject.SetActive(false);
            credits.gameObject.SetActive(false);
            resume.gameObject.SetActive(true);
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
            resume.gameObject.SetActive(false);
            credits.gameObject.SetActive(false);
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

        public void Close()
        {
            resume.gameObject.SetActive(false);
            root.gameObject.SetActive(false);
        }

        // While open the keyboard belongs to the menu.
        public void Keys()
        {
            if (resume.gameObject.activeSelf)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1)) Stay();
                else if (Input.GetKeyDown(KeyCode.Alpha2)) onStart(Play);
                return;
            }
            if (credits.gameObject.activeSelf)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) HideCredits();
                return;
            }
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
