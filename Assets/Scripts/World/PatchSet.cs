using System.Collections.Generic;
using UnityEngine;

namespace UltimoPiso
{
    /// <summary>Manchas temporales en el suelo: aceite o zona lenta.</summary>
    public class PatchSet
    {
        class Patch { public Vector3 At; public float Radius, Total, Left; }

        readonly List<Patch> patches = new List<Patch>();
        readonly List<GameObject> views = new List<GameObject>();

        public int Count => patches.Count;

        public void Add(Vector3 at, float radius, float seconds)
        {
            patches.Add(new Patch { At = at, Radius = radius, Total = seconds, Left = seconds });
        }

        public void Tick(float dt)
        {
            foreach (var p in patches) p.Left -= dt;
            patches.RemoveAll(p => p.Left <= 0f);
        }

        // Se extiende en medio segundo y se seca al final.
        static float Size(Patch p) { return Mathf.Clamp01(Mathf.Min((p.Total - p.Left) * 2f, p.Left * 2f)); }

        public bool Touches(Vector3 feet)
        {
            foreach (var p in patches)
            {
                Vector3 d = feet - p.At;
                if (d.y < 0.3f && new Vector2(d.x, d.z).magnitude < p.Radius * Size(p)) return true;
            }
            return false;
        }

        public void Show(GameObject prefab, Transform parent, float total, float scale)
        {
            while (views.Count < patches.Count) views.Add(Object.Instantiate(prefab, parent));
            for (int i = 0; i < views.Count; i++)
            {
                bool on = i < patches.Count;
                if (views[i].activeSelf != on) views[i].SetActive(on);
                if (!on) continue;
                var p = patches[i];
                float size = Mathf.Max(0.05f, Size(p)) * scale;
                views[i].transform.SetPositionAndRotation(p.At + Vector3.up * 0.005f, Quaternion.Euler(0, p.At.x * 97f + p.At.z * 31f, 0));
                views[i].transform.localScale = new Vector3(size, 1f, size);
            }
        }

        public void Clear()
        {
            patches.Clear();
            foreach (var v in views) if (v != null) v.SetActive(false);
        }

        public void Sync(StateStream s)
        {
            int n = patches.Count;
            s.Sync(ref n);
            if (!s.Writing)
            {
                patches.Clear();
                for (int i = 0; i < n; i++) patches.Add(new Patch());
            }
            foreach (var p in patches)
            {
                s.Sync(ref p.At);
                s.Sync(ref p.Radius);
                s.Sync(ref p.Total);
                s.Sync(ref p.Left);
            }
        }
    }
}
