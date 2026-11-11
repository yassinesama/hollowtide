namespace Hollowtide.UI
{
    // The unit voice lines (10 Nov): the UI calls UnitVoice(kind, line) once per order, kind the
    // unit kind ("archer", "knight", "pyromancer") or "hero", line "select", "move" or "attack".
    // shift-feel subscribes and owns the clips, the repeat guard and the mute.
    public static class UiVoice
    {
        public const string Select = "select", Move = "move", Attack = "attack";
        public static System.Action<string, string> UnitVoice;

        public static void Say(string kind, string line)
        {
            if (kind != null) UnitVoice?.Invoke(kind, line);
        }
    }
}
