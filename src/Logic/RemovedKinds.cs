namespace GoodForBusiness.Logic
{
    /// <summary>Kinds that no longer exist. A save that holds one drops it on load.</summary>
    public static class RemovedKinds
    {
        public const int BananaId = 6;
        public const string BananaName = "Banana";
        public const int ProspectorId = 7;
        public const string ProspectorName = "Prospector";
        public const int BatteryId = 8;
        public const string BatteryName = "Battery";

        private static readonly (int Id, string Name)[] Table =
        {
            (BananaId, BananaName),
            (ProspectorId, ProspectorName),
            (BatteryId, BatteryName),
        };

        public static bool IsRemoved(int id)
        {
            foreach (var r in Table) if (r.Id == id) return true;
            return false;
        }

        public static bool IsRemoved(string? name)
        {
            foreach (var r in Table) if (r.Name == name) return true;
            return false;
        }

        public static string NameOf(int id)
        {
            foreach (var r in Table) if (r.Id == id) return r.Name;
            return id.ToString();
        }

        public static string LogLine(string name) => $"Removed kind in save: {name}, dropped";
    }
}
