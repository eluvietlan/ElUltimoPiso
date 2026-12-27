using UnityEngine;

namespace UltimoPiso
{
    /// <summary>Turbina lateral: arranca, sopla sobre una franja y se detiene.</summary>
    public class Turbine : MonoBehaviour
    {
        public Transform blades;
        /// <summary>Estelas que cruzan la franja mientras sopla.</summary>
        public Transform[] streaks;
        public float warnTime = 0.6f, blowTime = 2.5f, halfWidth = 1.7f, power = 4.2f;

        float clock = -1f, spin;

        public bool Busy => clock >= 0f;
        bool Blowing => clock >= warnTime;
        /// <summary>Hacia el centro de la sala. El modelo sopla hacia -X local.</summary>
        public Vector3 Wind => -transform.right * power;

        public void Fire() { clock = 0f; }

        public void Stop()
        {
            clock = -1f;
            foreach (var s in streaks) s.gameObject.SetActive(false);
        }

        public bool Blows(Vector3 p) { return Blowing && p.y > -1f && Mathf.Abs(p.z - transform.position.z) < halfWidth; }

        public void Present(float dt)
        {
            if (clock >= 0f && (clock += dt) > warnTime + blowTime) clock = -1f;
            spin = Mathf.MoveTowards(spin, clock >= 0f ? 1100f : 60f, dt * 1500f);
            blades.Rotate(spin * dt, 0f, 0f, Space.Self);
            for (int i = 0; i < streaks.Length; i++)
            {
                if (streaks[i].gameObject.activeSelf != Blowing) streaks[i].gameObject.SetActive(Blowing);
                if (!Blowing) continue;
                float along = Mathf.Repeat(clock * 13f + i * 3.7f, 14f), row = i % 5 / 4f * 2f - 1f;
                streaks[i].localPosition = new Vector3(-1.2f - along, 0.5f + i * 0.61f % 1.9f, row * halfWidth * 0.85f);
            }
        }

        public void Sync(StateStream s) { s.Sync(ref clock); }
    }
}
