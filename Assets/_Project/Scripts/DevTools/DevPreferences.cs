using System.Collections.Generic;
using System.IO;

namespace Game.DevTools
{
    /// <summary>The faults that are kept in files until the next start (each is used once and then deleted).
    /// This shows what is armed and clears it without a reinstall; with adb the same is done by deleting the
    /// listed files from the app's data folder.</summary>
    public static class DevPreferences
    {
        public const string PseudoFile = "dev_pseudo.txt";
        public static readonly string[] Files = { FaultingSaveStore.Preference, StageHang.Preference };

        public static List<string> Armed(string folder)
        {
            var found = new List<string>();
            foreach (var name in Files)
            {
                var path = Path.Combine(folder, name);
                if (File.Exists(path)) found.Add(name + " = " + File.ReadAllText(path).Trim());
            }
            return found;
        }

        /// <summary>Returns how many were cleared.</summary>
        public static int ClearAll(string folder)
        {
            var cleared = 0;
            foreach (var name in Files)
            {
                var path = Path.Combine(folder, name);
                if (!File.Exists(path)) continue;
                File.Delete(path);
                cleared++;
            }
            return cleared;
        }
    }
}
