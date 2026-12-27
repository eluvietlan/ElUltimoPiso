using System;

namespace UltimoPiso
{
    [Serializable]
    public class TrapSpec
    {
        public string Name;
        public float Cost;
        public float Cooldown;
        /// <summary>Si necesita que se señale un punto del piso.</summary>
        public bool NeedsPoint;

        public TrapSpec(string name, float cost, float cooldown, bool needsPoint)
        {
            Name = name;
            Cost = cost;
            Cooldown = cooldown;
            NeedsPoint = needsPoint;
        }
    }

    /// <summary>Energía y cooldowns compartidos por todo el equipo saboteador. Sin dependencias de Unity.</summary>
    public class TrapBank
    {
        /// <summary>Parte de la capacidad que se recupera cada segundo.</summary>
        public const float RegenPerSecond = 0.08f;

        float[] waits = new float[0];

        public TrapSpec[] Specs { get; private set; } = new TrapSpec[0];
        public float Capacity { get; private set; }
        public float Energy { get; private set; }

        public void Reset(TrapSpec[] specs, int saboteurs)
        {
            Specs = specs;
            waits = new float[specs.Length];
            Capacity = Energy = MatchRules.EnergyCapacity(saboteurs);
        }

        public float WaitLeft(int trap) { return waits[trap]; }

        public void Tick(float dt)
        {
            Energy = Math.Min(Capacity, Energy + Capacity * RegenPerSecond * dt);
            for (int i = 0; i < waits.Length; i++) waits[i] = Math.Max(0f, waits[i] - dt);
        }

        public void Sync(StateStream s)
        {
            float energy = Energy, capacity = Capacity;
            s.Sync(ref energy);
            s.Sync(ref capacity);
            for (int i = 0; i < waits.Length; i++) s.Sync(ref waits[i]);
            Energy = energy;
            Capacity = capacity;
        }

        public bool CanUse(int trap)
        {
            return trap >= 0 && trap < Specs.Length && waits[trap] <= 0f && Energy >= Specs[trap].Cost;
        }

        public bool TryUse(int trap)
        {
            if (!CanUse(trap)) return false;
            Energy -= Specs[trap].Cost;
            waits[trap] = Specs[trap].Cooldown;
            return true;
        }
    }
}
