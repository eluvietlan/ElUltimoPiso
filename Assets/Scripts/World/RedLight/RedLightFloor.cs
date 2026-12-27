using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace UltimoPiso
{
    /// <summary>
    /// Piso 1. Avanza en verde y quédate quieto, o a cubierto, en rojo.
    /// La primera vez que te ven vuelves a la salida; la segunda quedas fuera, salvo en un piso de aviso.
    /// </summary>
    public class RedLightFloor : Minigame
    {
        public const int Oil = 0, Piston = 1, FakeLight = 2;

        static readonly TrapSpec[] Specs =
        {
            new TrapSpec("Aceite", 30f, 6f, true),
            new TrapSpec("Pistón", 40f, 8f, true),
            new TrapSpec("Luz falsa", 50f, 12f, false),
        };

        /// <summary>Decisión de un bot ante la última luz que vio.</summary>
        class BotMind { public float Lane, ActAt; public bool Moving, Next; }

        public WatcherView watcher;
        public Collider[] covers;
        public SidePiston[] pistons;
        public GameObject oilPrefab;
        public float goalZ = 42f, startZ = 4.2f, halfWidth = 5.4f;
        public float amberTime = 0.8f, grace = 0.3f, moveLimit = 0.6f;
        public Vector2 greenTime = new Vector2(2.4f, 4.6f), redTime = new Vector2(2f, 3.2f);
        public float oilTime = 6f, oilRadius = 2f, fakeTime = 1.2f;

        readonly HashSet<int> seenOnce = new HashSet<int>();
        readonly Dictionary<int, BotMind> minds = new Dictionary<int, BotMind>();
        readonly PatchSet puddles = new PatchSet();
        float phaseLeft, phaseAge, fakeLeft;
        int shots, shotsShown;
        Vector3 shotAt;
        Signal shown;

        public override string Title => "LUZ ROJA, LUZ VERDE";
        public override string Hint => "Avanza en verde. En rojo, quieto o a cubierto. Si te ven dos veces, fuera.\nLa luz puede mentir; el vigilante, no.";
        public override TrapSpec[] TrapSpecs => Specs;
        public Signal Real { get; private set; }
        public Signal Shown => shown;
        public bool Faking => fakeLeft > 0f;
        public int PuddleCount => puddles.Count;

        protected override string Describe()
        {
            return Seconds + " s   |   " + (Warning ? "Piso de aviso: si te ven, vuelves a la salida" : "Eliminados: " + outs.Count + " de " + losers);
        }

        protected override string NoticeText(int code, bool me, string who)
        {
            if (code == 1) return me ? "¡Te han descubierto!" : "Descubierto: " + who;
            return me ? "¡Te han visto! Vuelves a la salida" : who + " vuelve a la salida";
        }

        protected override void OnBegin()
        {
            seenOnce.Clear();
            minds.Clear();
            OnClear();
            shots = shotsShown = 0;
            foreach (var r in racers) minds[r.Id] = new BotMind { Lane = Random.Range(-4.5f, 4.5f) };
            Enter(Signal.Green);
            watcher.SetLooking(false, true);
            Display(Signal.Green);
        }

        protected override void OnClear()
        {
            puddles.Clear();
            foreach (var p in pistons) p.Stop();
            fakeLeft = 0f;
        }

        void Enter(Signal next)
        {
            Real = next;
            phaseAge = 0f;
            phaseLeft = next == Signal.Green ? Random.Range(greenTime.x, greenTime.y)
                : next == Signal.Amber ? amberTime : Random.Range(redTime.x, redTime.y);
            watcher.SetLooking(next != Signal.Green);
        }

        protected override void Simulate(float dt)
        {
            phaseAge += dt;
            if ((phaseLeft -= dt) <= 0f)
                Enter(Real == Signal.Green ? Signal.Amber : Real == Signal.Amber ? Signal.Red : Signal.Green);

            fakeLeft -= dt;
            Signal now = fakeLeft > 0f && Real != Signal.Amber ? (Real == Signal.Red ? Signal.Green : Signal.Red) : Real;
            if (now != shown) Display(now);

            puddles.Tick(dt);
            foreach (var r in racers)
            {
                if (!Active(r)) continue;
                if (puddles.Touches(r.transform.position)) r.Slip(0.15f);
                r.Frozen = Held(r);
                Steer(r);
                if (r.transform.position.z >= goalZ) Arrive(r);
                else if (Real == Signal.Red && phaseAge > grace && r.GroundSpeed > moveLimit && Sees(r)) Catch(r);
                // En un piso de aviso basta con saber quién llega el último.
                if (outs.Count >= Quota || arrivals.Count >= racers.Count - Quota || clock >= limit)
                {
                    Finish(x => x.transform.position.z);
                    return;
                }
            }
        }

        protected override void Present(float dt)
        {
            puddles.Show(oilPrefab, transform, oilTime, 1f);
            if (shotsShown == shots) return;
            shotsShown = shots;
            watcher.Shoot(shotAt);
        }

        protected override void OnSync(StateStream s)
        {
            int real = (int)Real, light = (int)shown;
            s.Sync(ref real);
            s.Sync(ref light);
            s.Sync(ref shots);
            s.Sync(ref shotAt);
            puddles.Sync(s);
            foreach (var p in pistons) p.Sync(s);
            if (s.Writing) return;
            Real = (Signal)real;
            watcher.SetLooking(Real != Signal.Green);
            if (light != (int)shown) Display((Signal)light);
        }

        void Display(Signal signal)
        {
            shown = signal;
            watcher.Show(signal);
            foreach (var m in minds.Values)
            {
                m.Next = signal == Signal.Green;
                m.ActAt = clock + Random.Range(0.1f, 0.45f);
                // De vez en cuando un bot se confía y frena tarde.
                if (signal == Signal.Amber && Random.value < 0.07f) m.ActAt += amberTime + grace;
                // Medio grupo sospecha de un verde sin que el vigilante se gire.
                if (signal == Signal.Green && Real == Signal.Red && Random.value < 0.5f) m.Next = false;
            }
        }

        /// <summary>El vigilante ve a quien no tenga una cobertura entre el ojo y el cuerpo.</summary>
        public bool Sees(PlayerActor r)
        {
            return Clear(r.transform.position + Vector3.up * 1f) || Clear(r.transform.position + Vector3.up * 1.5f);
        }

        bool Clear(Vector3 point)
        {
            Vector3 eye = watcher.eye.position, to = point - eye;
            var ray = new Ray(eye, to);
            foreach (var c in covers) if (c.Raycast(ray, out _, to.magnitude)) return false;
            return true;
        }

        void Catch(PlayerActor r)
        {
            shots++;
            shotAt = r.transform.position + Vector3.up;
            if (!seenOnce.Add(r.Id) && !Warning)
            {
                Notice(1, r.Id);
                Out(r);
                return;
            }
            Notice(0, r.Id);
            SendBack(r, new Vector3(Mathf.Clamp(r.transform.position.x, -4f, 4f), 0.02f, startZ), 1f);
        }

        // ---------- Bots ----------

        void Steer(PlayerActor r)
        {
            var m = minds[r.Id];
            if (clock >= m.ActAt) m.Moving = m.Next;
            if (!m.Moving) { r.Goal = null; return; }

            Vector3 p = r.transform.position;
            if (p.z < 3.4f) { r.Goal = new Vector3(Mathf.Clamp(p.x, -0.9f, 0.9f), 0f, 4.4f); return; }

            var goal = new Vector3(m.Lane, 0f, p.z + 5f);
            foreach (var c in covers)
            {
                Bounds b = c.bounds;
                float front = b.min.z - p.z, half = b.extents.x + 0.55f;
                if (b.max.z < p.z - 0.3f || front > 4f || Mathf.Abs(m.Lane - b.center.x) >= half) continue;
                float side = p.x >= b.center.x ? 1f : -1f;
                if (Mathf.Abs(b.center.x + side * (half + 0.6f)) > halfWidth) side = -side;
                // Margen mayor que la distancia a la que un bot da por alcanzado su destino.
                goal.x = b.center.x + side * (half + 0.6f);
                // Pegado a la cobertura: rodearla antes de seguir.
                if (front < 0.9f && Mathf.Abs(p.x - b.center.x) < half) goal.z = p.z - 0.2f;
            }
            r.Goal = goal;
        }

        // ---------- Trampas ----------

        public override Vector3 SnapTrap(int trap, Vector3 point)
        {
            if (trap == Piston)
            {
                var piston = Nearest(point);
                Vector3 mid = piston.transform.position + piston.Direction * (piston.stroke * 0.5f);
                return new Vector3(mid.x, 0f, mid.z);
            }
            return new Vector3(Mathf.Clamp(point.x, -4f, 4f), 0f, Mathf.Clamp(point.z, 6f, goalZ - 2f));
        }

        SidePiston Nearest(Vector3 point)
        {
            return pistons.OrderBy(p => (p.transform.position + p.Direction * (p.stroke * 0.5f) - point).sqrMagnitude).First();
        }

        protected override void FireTrap(int trap, Vector3 point)
        {
            if (trap == Oil) puddles.Add(point, oilRadius, oilTime);
            else if (trap == Piston) Nearest(point).Fire(ActiveRacers.ToList());
            else fakeLeft = fakeTime;
        }

        public override bool SuggestTrap(out int trap, out Vector3 point)
        {
            trap = -1;
            point = Vector3.zero;
            var active = ActiveRacers.Where(r => r.transform.position.z > 5f).ToList();
            if (active.Count == 0) return false;
            var target = active[Random.Range(0, active.Count)].transform.position;

            var options = new List<int>();
            if (Bank.CanUse(Oil) && Real == Signal.Green) options.Add(Oil);
            if (Bank.CanUse(FakeLight) && Real != Signal.Amber && phaseAge > 0.6f && phaseLeft > 0.8f) options.Add(FakeLight);
            if (Bank.CanUse(Piston) && active.Any(r => InLane(r.transform.position))) options.Add(Piston);
            if (options.Count == 0) return false;

            trap = options[Random.Range(0, options.Count)];
            point = trap == Oil ? target + Vector3.forward * 3f
                : trap == Piston ? active.First(r => InLane(r.transform.position)).transform.position : target;
            return true;
        }

        bool InLane(Vector3 p)
        {
            var piston = Nearest(p);
            return !piston.Busy && Mathf.Abs(piston.transform.position.z - p.z) < 1.5f;
        }
    }
}
