using UnityEngine;

namespace UltimoPiso
{
    /// <summary>Tramo de puente que tiembla, se abre hacia abajo y vuelve a cerrarse.</summary>
    public class Trapdoor : MonoBehaviour
    {
        public Transform leaf;
        public Collider solid;
        public float warnTime = 0.5f, openTime = 0.2f, holdTime = 2.2f, closeTime = 0.4f;

        float clock = -1f;

        public bool Busy => clock >= 0f;
        public Vector3 Center => solid.transform.position;

        public void Fire() { clock = 0f; }

        public void Stop()
        {
            clock = -1f;
            Swing(0f);
        }

        void Swing(float k)
        {
            leaf.localRotation = Quaternion.Euler(-88f * k, 0f, 0f);
            solid.enabled = k < 0.25f;
        }

        public void Present(float dt)
        {
            if (clock < 0f) return;
            clock += dt;
            float open = warnTime + openTime, end = open + holdTime;
            if (clock < warnTime) Swing(0.02f + 0.02f * Mathf.Sin(clock * 50f));
            else if (clock < open) Swing((clock - warnTime) / openTime);
            else if (clock < end) Swing(1f);
            else if (clock < end + closeTime) Swing(1f - (clock - end) / closeTime);
            else Stop();
        }

        public void Sync(StateStream s)
        {
            s.Sync(ref clock);
            if (!s.Writing && clock < 0f) Swing(0f);
        }
    }
}
