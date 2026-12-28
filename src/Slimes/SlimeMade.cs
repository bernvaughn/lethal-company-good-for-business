using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// The "made by a slime" mark. It sits on the item's own object, so a bounce, a roll, a new parent or a new position cannot lose it.
    /// It goes when the item is despawned. A Forager brings a marked item home whatever group the item is in.
    /// </summary>
    internal sealed class SlimeMadeMark : MonoBehaviour { }

    internal static class SlimeMade
    {
        public static void Mark(GrabbableObject? g)
        {
            if (g != null && g.GetComponent<SlimeMadeMark>() == null) g.gameObject.AddComponent<SlimeMadeMark>();
        }

        public static bool Has(GrabbableObject? g) => g != null && g.GetComponent<SlimeMadeMark>() != null;
    }
}
