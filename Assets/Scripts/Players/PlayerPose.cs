using UnityEngine;

namespace UltimoPiso
{
    /// <summary>Lo mínimo para dibujar a un jugador en otro equipo.</summary>
    public struct PlayerPose
    {
        public bool Visible, Ground, Down;
        public Vector3 Position;
        public float Yaw, Pace, Push;

        public void Sync(StateStream s)
        {
            s.Sync(ref Visible);
            s.Sync(ref Ground);
            s.Sync(ref Down);
            s.Sync(ref Position);
            s.Sync(ref Yaw);
            s.Sync(ref Pace);
            s.Sync(ref Push);
        }

        public static PlayerPose Lerp(PlayerPose a, PlayerPose b, float t)
        {
            // Un salto grande es una recolocación, no un movimiento.
            if (!a.Visible || (a.Position - b.Position).sqrMagnitude > 9f) return b;
            b.Position = Vector3.Lerp(a.Position, b.Position, t);
            b.Yaw = Mathf.LerpAngle(a.Yaw, b.Yaw, t);
            b.Pace = Mathf.Lerp(a.Pace, b.Pace, t);
            return b;
        }
    }
}
