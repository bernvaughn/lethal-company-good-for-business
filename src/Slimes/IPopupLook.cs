using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// An item whose look is built in code on the live item. The vanilla "collected" pop-up copies the bare prefab,
    /// so it asks the live item to build the same look into the copy.
    /// </summary>
    internal interface IPopupLook
    {
        /// <param name="displayRoot">The pop-up copy. <paramref name="prefabScale"/> is the prefab root's local scale, to undo.</param>
        void BuildPopupLook(Transform displayRoot, Vector3 prefabScale);
    }
}
