using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>The Slime Banana: scrap with a code-built banana look. Used when Lethal Gorilla has no banana we can find.</summary>
    public class SlimeBananaItem : PhysicsProp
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
            var banana = BananaLook.Build(pivot.transform);
            banana.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            mainObjectRenderer = banana.GetComponent<MeshRenderer>();
        }
    }
}
