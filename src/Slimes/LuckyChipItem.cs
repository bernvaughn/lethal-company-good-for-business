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
            float w = transform.lossyScale.x;
            pivot.transform.localScale = Vector3.one * (w > 0.001f ? 1f / w : 1f);
            var bundle = LuckyChipLook.Build(pivot.transform);
            bundle.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            mainObjectRenderer = bundle.GetComponent<MeshRenderer>();
        }
    }
}
