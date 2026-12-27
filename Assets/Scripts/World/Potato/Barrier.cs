using System.Collections.Generic;
using UnityEngine;

namespace UltimoPiso
{
    /// <summary>Barrera retráctil: asoma, sube, aguanta y vuelve a bajar.</summary>
    public class Barrier : MonoBehaviour
    {
        public Transform wall;
        public Collider solid;
        public float height = 2.35f, warnTime = 0.6f, riseTime = 0.25f, holdTime = 4f, sinkTime = 0.5f;

        float clock = -1f;

        public bool Busy => clock >= 0f;
        public bool Raised => clock > warnTime + riseTime && clock < warnTime + riseTime + holdTime;

        void Awake() { Stop(); }

        public void Fire() { clock = 0f; }

        public void Stop()
        {
            clock = -1f;
            Move(0f);
        }

        void Move(float k)
        {
            wall.localPosition = Vector3.up * (k - 1f) * height;
            solid.enabled = k > 0.3f;
        }

        /// <summary>Mientras sube, aparta a quien esté encima para que nadie quede dentro.</summary>
        public void PushAway(IEnumerable<PlayerActor> players)
        {
            if (clock < warnTime * 0.8f || clock > warnTime + riseTime + 0.1f) return;
            foreach (var p in players)
            {
                Vector3 local = transform.InverseTransformPoint(p.transform.position);
                if (Mathf.Abs(local.x) > 2.3f || Mathf.Abs(local.z) > 0.75f || local.y > 2f) continue;
                p.Carry(transform.forward * (local.z >= 0f ? 6f : -6f));
            }
        }

        public void Present(float dt)
        {
            if (clock < 0f) return;
            clock += dt;
            float up = warnTime + riseTime, down = up + holdTime;
            if (clock < warnTime) Move(0.05f + 0.03f * Mathf.Sin(clock * 40f));
            else if (clock < up) Move((clock - warnTime) / riseTime);
            else if (clock < down) Move(1f);
            else if (clock < down + sinkTime) Move(1f - (clock - down) / sinkTime);
            else Stop();
        }

        public void Sync(StateStream s)
        {
            s.Sync(ref clock);
            if (!s.Writing && clock < 0f) Move(0f);
        }
    }
}
