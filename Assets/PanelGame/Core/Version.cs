namespace PanelGame.Core
{
    /// <summary>The game's version. Bump it with every tested build: the build's GitHub commit starts with "v" + Number,
    /// and CHANGELOG.md gets an entry for it.</summary>
    public static class GameVersion
    {
        /// <summary>The game's name (renamed from "Panel Game" at v1.4, then from "Michaels Electrical Simulator" at v1.12.1; the code's namespace is still PanelGame).</summary>
        public const string GameName = "Up To Code";
        public const string Number = "1.15";
        public const string Title = "v" + Number + ": real appliances, beds, cabinets and decor";
    }
}
