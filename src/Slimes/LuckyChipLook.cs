using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>The Lucky Chip look, built in code: a deep-red poker chip disc with six white stripes round the rim.</summary>
    internal static class LuckyChipLook
    {
        public static readonly Color Red = new Color(0.62f, 0.06f, 0.1f);
        public static readonly Color White = new Color(0.96f, 0.95f, 0.92f);
        private const float Radius = 0.1f, Thick = 0.03f;
        private static Mesh? _disc, _inlay;

        public static GameObject Build(Transform parent)
        {
            var root = new GameObject("LuckyChip");
            root.transform.SetParent(parent, false);
            _disc ??= BananaLook.ToMesh(ChipMesh.Disc(Radius, Thick, 24), "GoodForBusiness_LuckyChip");
            _inlay ??= BananaLook.ToMesh(ChipMesh.Disc(Radius * 0.62f, Thick * 1.1f, 24), "GoodForBusiness_LuckyChipInlay");
            root.AddComponent<MeshFilter>().sharedMesh = _disc;
            root.AddComponent<MeshRenderer>().sharedMaterial = BananaLook.Solid(Red);
            var inlay = new GameObject("Inlay");
            inlay.transform.SetParent(root.transform, false);
            inlay.AddComponent<MeshFilter>().sharedMesh = _inlay;
            inlay.AddComponent<MeshRenderer>().sharedMaterial = BananaLook.Solid(White);
            // Six white stripes on the rim: thin boxes that stand out a little from the side.
            for (int i = 0; i < 6; i++)
            {
                var stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(stripe.GetComponent<Collider>());
                stripe.name = "Stripe";
                stripe.transform.SetParent(root.transform, false);
                float ang = i * 60f;
                stripe.transform.localRotation = Quaternion.Euler(0f, ang, 0f);
                stripe.transform.localPosition = stripe.transform.localRotation * new Vector3(Radius, 0f, 0f);
                stripe.transform.localScale = new Vector3(0.012f, Thick * 1.05f, 0.03f);
                stripe.GetComponent<MeshRenderer>().sharedMaterial = BananaLook.Solid(White);
            }
            return root;
        }
    }
}
