namespace Game.Editor.Build
{
    /// <summary>Where content lives in the project. The game itself never uses a path: it reaches
    /// everything from the references on AppRoot. Only editor tools and tests name these.</summary>
    public static class ContentPaths
    {
        const string Root = "Assets/_Project/";

        public const string Catalogue = Root + "Data/Catalogue/Catalogue.asset";
        public const string LevelDefinitions = Root + "Data/Levels/";
        public const string HazardDefinitions = Root + "Data/Hazards/";
        public const string PickupDefinitions = Root + "Data/Pickups/";
        public const string TuningProfiles = Root + "Data/Tuning/";
        public const string Cosmetics = Root + "Data/Cosmetics/";
        public const string RaftDefinitions = Root + "Data/Rafts/";
        public const string TextTable = Root + "Data/Text/text.csv";
        /// <summary>Holds "none" in the repository; a build writes its commit here and puts it back.</summary>
        public const string BuildStamp = Root + "Data/Build/stamp.txt";
        public const string LevelPrefabs = Root + "Prefabs/Levels/";
        public const string Interface = Root + "Art/UI/";
        public const string Effects = Root + "Art/Vfx/";

        public static string LevelPrefab(string file) => LevelPrefabs + file + ".prefab";
    }
}
