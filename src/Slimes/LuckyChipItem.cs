using GoodForBusiness.Patches;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>The Lucky Chip: scrap with a code-built look, a striped poker chip. A too-big Casino Slime spits it when it cannot find the casino's own Chips.</summary>
    public class LuckyChipItem : PhysicsProp, IPopupLook
    {
        private bool _built;

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            BuildLook();
        }

        private void BuildLook()
        {
            if (_built) return;
            _built = true;
            var pivot = new GameObject("Visual");
            pivot.transform.SetParent(transform, false);
            mainObjectRenderer = BuildBody(pivot.transform, transform.lossyScale).GetComponent<MeshRenderer>();
        }

        private static GameObject BuildBody(Transform pivot, Vector3 rootScale)
        {
            pivot.localScale = new Vector3(PropFit.InverseScale(rootScale.x), PropFit.InverseScale(rootScale.y), PropFit.InverseScale(rootScale.z));
            var bundle = LuckyChipLook.Build(pivot);
            bundle.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            return bundle;
        }

        public void BuildPopupLook(Transform displayRoot, Vector3 prefabScale)
        {
            var pivot = new GameObject("PopupVisual");
            pivot.transform.SetParent(displayRoot, false);
            BuildBody(pivot.transform, prefabScale);
            ScrapPopupLook.Tilt(pivot.transform);
        }
    }
}
