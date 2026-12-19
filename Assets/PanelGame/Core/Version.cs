namespace PanelGame.Core
{
    /// <summary>The game's version. Bump it with every tested build: the build's GitHub commit starts with "v" + Number,
    /// and CHANGELOG.md gets an entry for it.</summary>
    public static class GameVersion
    {
        /// <summary>The game's name (renamed from "Panel Game" at v1.4; the code's namespace is still PanelGame).</summary>
        public const string GameName = "Michaels Electrical Simulator";
        public const string Number = "1.8";
        public const string Title = "v" + Number + ": surge protectors, job skipping, car glass";
    }
}
