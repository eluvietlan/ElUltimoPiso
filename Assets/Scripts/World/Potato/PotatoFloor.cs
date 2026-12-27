using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace UltimoPiso
{
    /// <summary>Piso 3. La bomba pasa al tocar a otro. Quien la tenga al llegar a cero queda fuera.</summary>
    public class PotatoFloor : Minigame
    {
        public const int Wall = 0, Mud = 1, Hurry = 2;

        static readonly TrapSpec[] Specs =
        {
            new TrapSpec("Barrera", 30f, 5f, true),
            new TrapSpec("Zona lenta", 30f, 6f, true),
            new TrapSpec("Acelerar 2 s", 50f, 10f, false),
        };

        class BotMind { public float NextLook; public Vector3 Heading; }

        public Transform bomb, spark, blast;
        public Light bombLight;
        public Barrier[] barriers;
        public GameObject mudPrefab;
        public float fuseTime = 28f, passRange = 1.15f, passPause = 0.9f, mudRadius = 2.2f, mudTime = 6f;
        public Vector2 half = new Vector2(9.4f, 9.4f);
        public Vector3 middle = new Vector3(0, 0, 13);

        readonly PatchSet mud = new PatchSet();
        readonly Dictionary<int, BotMind> minds = new Dictionary<int, BotMind>();
        float fuse, passLock, blastLeft, spin;
        int holder = -1, booms, boomsShown;
        Vector3 blastAt;

        public override string Title => "PAPA CALIENTE";
        public override string Hint => "Quien lleva la bomba corre un poco más. Toca a otro para pasársela.\nPierde quien la tenga cuando llegue a cero.";
        public override TrapSpec[] TrapSpecs => Specs;
        public int Holder => holder;
        public float Fuse => fuse;
        public int MudCount => mud.Count;

        protected override string Describe()
        {
            if (holder < 0) return "La bomba está a punto de aparecer";
            return Mathf.CeilToInt(Mathf.Max(0f, fuse)) + " s   |   " + (IsLocal(holder) ? "¡TIENES LA BOMBA!" : "La bomba: " + NameOf(holder));
        }

        protected override string NoticeText(int code, bool me, string who) { return me ? "¡Te ha explotado!" : "Le ha explotado a " + who; }

        protected override void OnBegin()
        {
            OnClear();
            minds.Clear();
            foreach (var r in racers) minds[r.Id] = new BotMind();
            booms = boomsShown = 0;
            fuse = fuseTime;
        }

        protected override void OnClear()
        {
            holder = -1;
            blastLeft = 0f;
            mud.Clear();
            foreach (var b in barriers) b.Stop();
            foreach (var r in racers) r.SpeedScale = 1f;
            bomb.gameObject.SetActive(false);
            blast.gameObject.SetActive(false);
        }

        protected override void Simulate(float dt)
        {
            mud.Tick(dt);
            passLock -= dt;
            foreach (var r in racers)
            {
                if (!Active(r)) continue;
                r.Frozen = Held(r);
                r.SpeedScale = r.Id == holder ? 1.12f : 1f;
                EmptyElevator(r);
                if (mud.Touches(r.transform.position)) r.Slow(0.1f);
                Think(r);
            }
            foreach (var b in barriers) b.PushAway(ActiveRacers);

            // La bomba aparece cuando todos han salido.
            if (holder < 0)
            {
                if (clock < 3f) return;
                var options = ActiveRacers.ToList();
                holder = options[Random.Range(0, options.Count)].Id;
                passLock = passPause;
                return;
            }
            fuse -= dt;
            var carrier = racers.First(r => r.Id == holder);
            if (fuse <= 0f) { Explode(carrier); return; }
            if (passLock > 0f) return;
            foreach (var r in ActiveRacers)
            {
                Vector3 d = r.transform.position - carrier.transform.position;
                if (r == carrier || Mathf.Abs(d.y) > 1.2f || new Vector2(d.x, d.z).magnitude > passRange) continue;
                holder = r.Id;
                passLock = passPause;
                return;
            }
        }

        void Explode(PlayerActor carrier)
        {
            blastAt = carrier.transform.position + Vector3.up;
            booms++;
            Notice(0, carrier.Id);
            Out(carrier);
            holder = -1;
            foreach (var r in ActiveRacers)
            {
                Vector3 away = Vector3.ProjectOnPlane(r.transform.position - carrier.transform.position, Vector3.up);
                if (away.magnitude < 4f) r.Hit(away.normalized * 9f);
            }
            if (outs.Count < Quota)
            {
                fuse = fuseTime;
                var next = ActiveRacers.OrderByDescending(r => (r.transform.position - carrier.transform.position).sqrMagnitude).First();
                holder = next.Id;
                passLock = 2f;
                return;
            }
            // Los que quedan empatan: el orden solo afecta a la lista.
            Finish(r => r.Id);
        }

        protected override void Present(float dt)
        {
            mud.Show(mudPrefab, transform, mudTime, 1f);
            foreach (var b in barriers) b.Present(dt);

            var body = holder >= 0 ? ActorOf(holder) : null;
            bomb.gameObject.SetActive(body != null);
            if (body != null)
            {
                float urgency = Mathf.Clamp01(1f - fuse / fuseTime);
                spin += dt * Mathf.Lerp(3f, 16f, urgency);
                float pulse = 0.5f + 0.5f * Mathf.Sin(spin);
                bomb.position = body.transform.position + Vector3.up * 2.25f;
                bomb.localScale = Vector3.one * (1f + 0.18f * pulse * (0.4f + urgency));
                bomb.Rotate(0f, 70f * dt, 0f);
                bombLight.intensity = Mathf.Lerp(4f, 26f, urgency) * pulse;
                spark.localScale = Vector3.one * (0.7f + 0.6f * pulse);
            }
            if (boomsShown != booms) { boomsShown = booms; blastLeft = 0.5f; }
            blastLeft -= dt;
            blast.gameObject.SetActive(blastLeft > 0f);
            if (blastLeft <= 0f) return;
            blast.position = blastAt;
            blast.localScale = Vector3.one * Mathf.Lerp(5f, 0.6f, blastLeft / 0.5f);
        }

        protected override void OnSync(StateStream s)
        {
            s.Sync(ref holder);
            s.Sync(ref fuse);
            s.Sync(ref booms);
            s.Sync(ref blastAt);
            mud.Sync(s);
            foreach (var b in barriers) b.Sync(s);
        }

        // ---------- Bots ----------

        void Think(PlayerActor r)
        {
            Vector3 p = r.transform.position;
            r.Careful = true;
            if (p.z < 3.2f) { r.Goal = new Vector3(Mathf.Clamp(p.x, -0.9f, 0.9f), 0f, 5f); return; }
            var m = minds[r.Id];
            if (clock < m.NextLook) { r.Goal = p + m.Heading * 2f; return; }
            m.NextLook = clock + Random.Range(0.15f, 0.4f);

            bool chasing = r.Id == holder;
            var others = ActiveRacers.Where(o => o != r).ToList();
            PlayerActor prey = chasing ? others.OrderBy(o => (o.transform.position - p).sqrMagnitude).FirstOrDefault() : null;
            PlayerActor threat = !chasing && holder >= 0 ? racers.First(o => o.Id == holder) : null;

            float best = float.MinValue;
            for (int i = 0; i < 16; i++)
            {
                Vector3 dir = Quaternion.Euler(0, i * 22.5f, 0) * Vector3.forward;
                Vector3 next = p + dir * 2.5f;
                float score = Vector3.Dot(dir, m.Heading) * 0.5f + Random.Range(0f, 0.6f);
                if (Mathf.Abs(next.x - middle.x) > half.x || Mathf.Abs(next.z - middle.z) > half.y) score -= 8f;
                if (Blocked(p, dir, 2.2f)) score -= 6f;
                if (prey != null) score += Vector3.Dot(dir, Vector3.ProjectOnPlane(prey.transform.position - p, Vector3.up).normalized) * 5f;
                if (threat != null)
                {
                    float now = (threat.transform.position - p).magnitude, then = (threat.transform.position - next).magnitude;
                    score += (then - now) * Mathf.Clamp(6f / now, 0.3f, 3f);
                }
                score -= (next - middle).magnitude * 0.12f;
                if (score > best) { best = score; m.Heading = dir; }
            }
            r.Goal = p + m.Heading * 2f;
        }

        static bool Blocked(Vector3 p, Vector3 dir, float far)
        {
            foreach (var hit in Physics.SphereCastAll(p + Vector3.up * 1.1f, 0.4f, dir, far, ~0, QueryTriggerInteraction.Ignore))
                if (hit.collider.GetComponentInParent<PlayerActor>() == null) return true;
            return false;
        }

        // ---------- Trampas ----------

        public override Vector3 SnapTrap(int trap, Vector3 point)
        {
            if (trap == Wall) return Vector3.Scale(Nearest(point).transform.position, new Vector3(1, 0, 1));
            return new Vector3(Mathf.Clamp(point.x, -half.x, half.x), 0f, Mathf.Clamp(point.z, middle.z - half.y, middle.z + half.y));
        }

        Barrier Nearest(Vector3 point) { return barriers.OrderBy(b => (b.transform.position - point).sqrMagnitude + (b.Busy ? 1000f : 0f)).First(); }

        public override bool TrapAllowed(int trap)
        {
            if (trap == Wall) return barriers.Any(b => !b.Busy);
            return trap != Hurry || holder >= 0 && fuse > 4f;
        }

        protected override void FireTrap(int trap, Vector3 point)
        {
            if (trap == Wall) Nearest(point).Fire();
            else if (trap == Mud) mud.Add(point, mudRadius, mudTime);
            else fuse -= 2f;
        }

        public override bool SuggestTrap(out int trap, out Vector3 point)
        {
            trap = -1;
            point = Vector3.zero;
            if (holder < 0) return false;
            var options = Enumerable.Range(0, Specs.Length).Where(i => Bank.CanUse(i) && TrapAllowed(i)).ToList();
            if (options.Count == 0) return false;
            trap = options[Random.Range(0, options.Count)];
            var carrier = racers.First(r => r.Id == holder);
            point = carrier.transform.position + carrier.transform.forward * 2.5f;
            return true;
        }
    }
}
