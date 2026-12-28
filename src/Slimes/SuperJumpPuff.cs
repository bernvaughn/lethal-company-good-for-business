using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>A small one-shot puff of dust at the ground, built in code. Visual only, every peer draws its own.</summary>
    internal static class SuperJumpPuff
    {
        private static Material? _mat;

        internal static void At(Vector3 position)
        {
            try
            {
                var go = new GameObject("GfbSuperJumpPuff");
                go.transform.position = position + Vector3.up * 0.1f;
                var ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.duration = 0.4f;
                main.loop = false;
                main.startLifetime = 0.6f;
                main.startSpeed = 2.2f;
                main.startSize = 0.35f;
                main.startColor = new Color(0.85f, 0.9f, 0.8f, 0.6f);
                main.gravityModifier = -0.05f;
                main.playOnAwake = false;
                var emission = ps.emission;
                emission.rateOverTime = 0f;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 10) });
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = 0.4f;
                var rend = go.GetComponent<ParticleSystemRenderer>();
                if (_mat == null)
                {
                    var shader = Shader.Find("Sprites/Default");
                    if (shader != null) _mat = new Material(shader);
                }
                if (_mat != null) rend.sharedMaterial = _mat;
                ps.Play();
                Object.Destroy(go, 1.5f);
            }
            catch (System.Exception)
            {
                // A missing shader or particle module must never break a flight.
            }
        }
    }
}
