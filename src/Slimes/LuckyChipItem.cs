using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>The Lucky Chip: scrap with a code-built look, a striped poker chip. A too-big Casino Slime spits it when it cannot find the casino's own Chips.</summary>
    public class LuckyChipItem : PhysicsProp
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
            var ls = transform.lossyScale;
            pivot.transform.localScale = new Vector3(PropFit.InverseScale(ls.x), PropFit.InverseScale(ls.y), PropFit.InverseScale(ls.z));
            var bundle = LuckyChipLook.Build(pivot.transform);
            bundle.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            mainObjectRenderer = bundle.GetComponent<MeshRenderer>();
        }
    }
}
