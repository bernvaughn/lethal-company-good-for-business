using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>A test aid: shows the one ship exit for a while. Three spheres (inside, threshold, outside) and an arrow along the normal.</summary>
    internal static class ShipExitMarkers
    {
        private static GameObject? _root;

        public static void Show(StartOfRound round, float seconds, Transform? player = null)
        {
            if (player != null)
            {
                var l = round.elevatorTransform.InverseTransformPoint(player.position);
                var f = round.elevatorTransform.InverseTransformDirection(player.forward);
                float yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
                var ax = GoodForBusiness.Logic.DoorPointExit.SnapDir(f.x, f.z);
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Player ship-local ({l.x:0.00}, {l.y:0.00}, {l.z:0.00}), facing ({f.x:0.00}, {f.z:0.00}) yaw {yaw:0} deg, nearest axis ({ax.x:0}, {ax.z:0}).");
            }
            var exit = ShipExit.Get(round);
            if (exit == null)
            {
                GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] Ship exit markers: no ship exit is known yet.");
                return;
            }
            if (_root != null) Object.Destroy(_root);
            var ship = round.elevatorTransform;
            _root = new GameObject("GoodForBusiness ShipExitMarkers");
            _root.transform.SetParent(ship, false);
            Sphere("inside", exit.Inside, new Color(0.2f, 0.5f, 1f), 0.25f);
            Sphere("threshold", exit.Threshold, new Color(0.2f, 1f, 0.3f), 0.35f);
            Sphere("outside", exit.Outside, new Color(1f, 0.3f, 0.2f), 0.25f);
            var arrow = new GameObject("normal");
            arrow.transform.SetParent(_root.transform, false);
            var lr = arrow.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.widthMultiplier = 0.06f;
            lr.material = new Material(Shader.Find("Sprites/Default")) { color = Color.yellow };
            var a = exit.Threshold + Vector3.up * 0.3f;
            var b = a + exit.Normal * 1.5f;
            var side = new Vector3(-exit.Normal.z, 0f, exit.Normal.x) * 0.25f;
            lr.positionCount = 5;
            lr.SetPositions(new[] { a, b, b - exit.Normal * 0.3f + side, b, b - exit.Normal * 0.3f - side });
            Object.Destroy(_root, seconds);
            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship exit markers ({exit.Source}{(exit.Fallback ? ", fallback" : "")}) for {seconds:0} s: {exit.Describe()}.");
        }

        private static void Sphere(string name, Vector3 local, Color colour, float size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(_root!.transform, false);
            go.transform.localPosition = local + Vector3.up * 0.2f;
            go.transform.localScale = Vector3.one * size;
            var r = go.GetComponent<Renderer>();
            r.material = new Material(Shader.Find("Sprites/Default")) { color = colour };
        }
    }
}
