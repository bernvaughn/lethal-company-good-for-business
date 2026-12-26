using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>The Silk Bundle: scrap with a code-built look. A grown-up Rescue Slime spits it after it digests a spider.</summary>
    public class SilkBundleItem : PhysicsProp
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
            var bundle = SilkBundleLook.Build(pivot.transform);
            bundle.transform.localPosition = new Vector3(0f, 0.07f, 0f);
            mainObjectRenderer = bundle.GetComponent<MeshRenderer>();
        }
    }
}
