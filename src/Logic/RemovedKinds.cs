namespace GoodForBusiness.Logic
{
    /// <summary>Kinds that no longer exist. A save that holds one drops it on load.</summary>
    public static class RemovedKinds
    {
        public const int BananaId = 6;
        public const string BananaName = "Banana";

        public static bool IsRemoved(int id) => id == BananaId;

        public static bool IsRemoved(string? name) => name == BananaName;

        public static string NameOf(int id) => id == BananaId ? BananaName : id.ToString();

        public static string LogLine(string name) => $"Removed kind in save: {name}, dropped";
    }
}
