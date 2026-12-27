using System.Collections.Generic;
using UnityEngine;

namespace UltimoPiso
{
    /// <summary>Pistón de pared: avisa, sale y empuja hacia el lado contrario.</summary>
    public class SidePiston : MonoBehaviour
    {
        public Transform head;
        public float stroke = 4.5f, halfWidth = 0.8f;
        public float warnTime = 0.6f, pushTime = 0.35f, backTime = 0.8f;
        public float force = 12f;

        readonly HashSet<PlayerActor> hit = new HashSet<PlayerActor>();
        List<PlayerActor> targets;
        Vector3 rest;
        float clock = -1f;

        public bool Busy => clock >= 0f;
        /// <summary>Sentido de salida, hacia el centro de la sala.</summary>
        public Vector3 Direction => -transform.right;

        void Awake() { rest = head.localPosition; }

        public void Fire(List<PlayerActor> players)
        {
            targets = players;
            hit.Clear();
            clock = 0f;
        }

        public void Stop()
        {
            clock = -1f;
            head.localPosition = rest;
        }

        /// <summary>El cliente solo mueve la pieza: sin objetivos no empuja a nadie.</summary>
        public void Sync(StateStream s)
        {
            s.Sync(ref clock);
            if (s.Writing) return;
            targets = new List<PlayerActor>();
            if (clock < 0f) Stop();
        }

        void Update()
        {
            if (clock < 0f) return;
            clock += Time.deltaTime;
            float t = clock - warnTime, reach;
            if (t < 0f) reach = 0.12f * Mathf.Abs(Mathf.Sin(clock * 30f)); // tiembla antes de salir
            else if (t < pushTime) reach = stroke * (1f - Mathf.Pow(1f - t / pushTime, 2f));
            else if (t < pushTime + backTime) reach = stroke * (1f - (t - pushTime) / backTime);
            else { Stop(); return; }
            // El modelo sale hacia -X local.
            head.localPosition = rest + Vector3.left * reach;

            if (t < 0f || t >= pushTime) return;
            foreach (var p in targets)
            {
                Vector3 local = transform.InverseTransformPoint(p.transform.position);
                if (Mathf.Abs(local.z) > halfWidth + 0.3f || local.y > 1.5f || -local.x > reach + 1.1f || !hit.Add(p)) continue;
                p.Hit(Direction * force);
            }
        }
    }
}
