namespace PanelGame.Core
{
    /// <summary>The game's version. Bump it with every tested build: the build's GitHub commit starts with "v" + Number,
    /// and CHANGELOG.md gets an entry for it.</summary>
    public static class GameVersion
    {
        public const string Number = "1.3.1";
        public const string Title = "v" + Number + ": GFCI on every tankless";
    }
}
