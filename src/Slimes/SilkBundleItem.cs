using GoodForBusiness.Logic;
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
            var ls = transform.lossyScale;
            pivot.transform.localScale = new Vector3(PropFit.InverseScale(ls.x), PropFit.InverseScale(ls.y), PropFit.InverseScale(ls.z));
            var bundle = SilkBundleLook.Build(pivot.transform);
            bundle.transform.localPosition = new Vector3(0f, 0.07f, 0f);
            mainObjectRenderer = bundle.GetComponent<MeshRenderer>();
        }
    }
}
