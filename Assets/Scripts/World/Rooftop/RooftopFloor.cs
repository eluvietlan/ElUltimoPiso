using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace UltimoPiso
{
    /// <summary>
    /// Piso 4. Carrera por la azotea hasta el helicóptero: puentes, rodillos y péndulos.
    /// Caer devuelve al último tejado. Los supervivientes ganan si llega al menos uno.
    /// </summary>
    public class RooftopFloor : Minigame
    {
        public const int Invert = 0, Hatch = 1, Ball = 2;

        static readonly TrapSpec[] Specs =
        {
            new TrapSpec("Invertir rodillos", 30f, 8f, false),
            new TrapSpec("Trampilla", 35f, 5f, true),
            new TrapSpec("Bola gigante", 45f, 8f, true),
        };

        class Boulder { public float Z, Dir, Age; public HashSet<int> Hit = new HashSet<int>(); }

        public Transform[] rollers, pendulums;
        public Trapdoor[] trapdoors;
        public Transform rotor, tailRotor;
        public GameObject ballPrefab, markPrefab;
        /// <summary>Principio y final, en Z, de cada tejado.</summary>
        public Vector2[] roofs;
        public float goalZ = 57f, rollerHalfLength = 1.65f, rollerSpeed = 1.7f, invertedSpeed = 3.2f, invertTime = 4f;
        public float swing = 50f, swingRate = 1.7f, cable = 4.1f, ballWarn = 0.8f, ballSpeed = 8f;

        readonly List<Boulder> balls = new List<Boulder>();
        readonly List<GameObject> ballViews = new List<GameObject>(), markViews = new List<GameObject>();
        readonly Dictionary<int, int> checkpoint = new Dictionary<int, int>();
        readonly Dictionary<int, float> hitAt = new Dictionary<int, float>();
        readonly Dictionary<int, float> nerve = new Dictionary<int, float>();
        float invertLeft, turn;

        public override string Title => "LA AZOTEA";
        public override string Hint => "Llega al helicóptero antes de que despegue. Si caes, retrocedes.\nBasta con que llegue uno para ganar.";
        public override TrapSpec[] TrapSpecs => Specs;
        public bool Inverted => invertLeft > 0f;
        public int BallCount => balls.Count;

        protected override string Describe() { return Seconds + " s para despegar   |   En el helicóptero: " + Arrived; }

        protected override string NoticeText(int code, bool me, string who)
        {
            if (code == 1) return me ? "¡Has llegado!" : who + " ha llegado al helicóptero";
            return me ? "¡Has caído! Vuelves al último tejado" : who + " ha caído";
        }

        /// <summary>Con dos corredores hay el doble de opciones de llegar, así que hay menos tiempo.</summary>
        protected override float LimitFor(int players) { return timeLimit - (players > 1 ? 10f : 0f); }

        protected override void OnBegin()
        {
            OnClear();
            checkpoint.Clear();
            hitAt.Clear();
            nerve.Clear();
            foreach (var r in racers)
            {
                checkpoint[r.Id] = 0;
                hitAt[r.Id] = -1f;
                nerve[r.Id] = Random.Range(0.75f, 1.25f);
            }
        }

        protected override void OnClear()
        {
            invertLeft = 0f;
            balls.Clear();
            foreach (var v in ballViews.Concat(markViews)) if (v != null) v.SetActive(false);
            foreach (var t in trapdoors) t.Stop();
        }

        // ---------- Partida ----------

        float RollerCarry(int i) { return (i % 2 == 0 ? 1f : -1f) * (Inverted ? -invertedSpeed : rollerSpeed); }
        float Angle(int i, float at) { return swing * Mathf.Sin(at * swingRate + i * 2.1f); }
        /// <summary>Posición lateral de la bola de un péndulo en un momento dado.</summary>
        public float PendulumX(int i, float at) { return pendulums[i].position.x + Mathf.Sin(Angle(i, at) * Mathf.Deg2Rad) * cable; }

        protected override void Simulate(float dt)
        {
            invertLeft -= dt;
            foreach (var r in racers)
            {
                if (!Active(r)) continue;
                r.Frozen = Held(r);
                EmptyElevator(r);
                Vector3 p = r.transform.position;
                for (int i = 0; i < roofs.Length; i++)
                    if (r.Grounded && p.y > -0.5f && p.z > roofs[i].x + 0.5f && p.z < roofs[i].y) checkpoint[r.Id] = Mathf.Max(checkpoint[r.Id], i);
                for (int i = 0; i < rollers.Length; i++)
                    if (r.Grounded && Mathf.Abs(p.y) < 0.4f && OnRoller(p, i)) r.Carry(Vector3.right * RollerCarry(i));
                Pendulums(r, p);
                Balls(r, p);
                Think(r);
                if (p.y < -3f) Fall(r);
                else if (p.z >= goalZ && p.y > -0.5f) 
                {
                    Notice(1, r.Id);
                    // Deja libre la meta: espera junto al helicóptero.
                    r.Place(new Vector3(3f + arrivals.Count % 2 * 1f, 0.02f, 57.6f + arrivals.Count / 2 * 1f), Quaternion.Euler(0, 180, 0));
                    Arrive(r);
                }
            }
            foreach (var b in balls) b.Age += dt;
            balls.RemoveAll(b => b.Age > ballWarn + 2.6f);
            if (arrivals.Count == racers.Count || clock >= limit) Finish(r => checkpoint[r.Id] * 1000f + r.transform.position.z);
        }

        bool OnRoller(Vector3 p, int i)
        {
            return Mathf.Abs(p.z - rollers[i].position.z) < rollerHalfLength && Mathf.Abs(p.x - rollers[i].position.x) < 1.2f;
        }

        void Pendulums(PlayerActor r, Vector3 p)
        {
            if (clock < hitAt[r.Id] + 0.6f) return;
            for (int i = 0; i < pendulums.Length; i++)
            {
                float x = PendulumX(i, clock);
                if (Mathf.Abs(p.z - pendulums[i].position.z) > 0.95f || Mathf.Abs(p.x - x) > 1.05f || p.y > 2f || p.y < -1f) continue;
                hitAt[r.Id] = clock;
                r.Hit(Vector3.right * (Mathf.Sign(PendulumX(i, clock + 0.02f) - x) * 9f));
            }
        }

        // Cruza el tejado de lado a lado: cae al entrar y se despeña al salir.
        Vector3 BallAt(Boulder b)
        {
            float x = -8f + Mathf.Max(0f, b.Age - ballWarn) * ballSpeed, over = Mathf.Max(0f, Mathf.Abs(x) - 4.4f);
            float y = 1.13f + (x < 0f ? over * 1.4f : over * 0.5f - over * over * 0.35f);
            return new Vector3(x * b.Dir, y, b.Z);
        }

        void Balls(PlayerActor r, Vector3 p)
        {
            foreach (var b in balls)
            {
                if (b.Age < ballWarn || b.Hit.Contains(r.Id)) continue;
                Vector3 at = BallAt(b);
                if (at.y > 2.4f || p.y > at.y + 0.9f || new Vector2(p.x - at.x, p.z - at.z).magnitude > 1.5f) continue;
                b.Hit.Add(r.Id);
                r.Hit(new Vector3(b.Dir * 12f, 0f, Mathf.Sign(p.z - at.z) * 2f));
            }
        }

        void Fall(PlayerActor r)
        {
            Notice(0, r.Id);
            Vector2 roof = roofs[checkpoint[r.Id]];
            SendBack(r, new Vector3(Random.Range(-1.5f, 1.5f), 0.02f, roof.x + 1.3f), 1f);
            r.Careful = true;
        }

        protected override void Present(float dt)
        {
            turn += dt;
            for (int i = 0; i < rollers.Length; i++) rollers[i].Rotate(0f, 0f, -RollerCarry(i) * Mathf.Rad2Deg * dt, Space.World);
            for (int i = 0; i < pendulums.Length; i++) pendulums[i].localRotation = Quaternion.Euler(0f, 0f, Angle(i, clock));
            foreach (var t in trapdoors) t.Present(dt);
            rotor.Rotate(0f, 700f * dt, 0f, Space.Self);
            tailRotor.Rotate(900f * dt, 0f, 0f, Space.Self);

            while (ballViews.Count < balls.Count)
            {
                ballViews.Add(Instantiate(ballPrefab, transform));
                markViews.Add(Instantiate(markPrefab, transform));
            }
            for (int i = 0; i < ballViews.Count; i++)
            {
                bool on = i < balls.Count;
                ballViews[i].SetActive(on);
                markViews[i].SetActive(on);
                if (!on) continue;
                Vector3 at = BallAt(balls[i]);
                ballViews[i].transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 0f, -at.x / 1.13f * Mathf.Rad2Deg));
                markViews[i].transform.position = new Vector3(0f, 0.02f, balls[i].Z);
            }
        }

        protected override void OnSync(StateStream s)
        {
            s.Sync(ref invertLeft);
            foreach (var t in trapdoors) t.Sync(s);
            int n = balls.Count;
            s.Sync(ref n);
            if (!s.Writing)
            {
                balls.Clear();
                for (int i = 0; i < n; i++) balls.Add(new Boulder());
            }
            foreach (var b in balls)
            {
                s.Sync(ref b.Z);
                s.Sync(ref b.Dir);
                s.Sync(ref b.Age);
            }
        }

        // ---------- Bots ----------

        void Think(PlayerActor r)
        {
            r.Careful = true;
            Vector3 p = r.transform.position;
            if (p.z < 3.1f) { r.Goal = new Vector3(Mathf.Clamp(p.x, -0.9f, 0.9f), 0f, 4.2f); return; }

            // Primer tramo: un puente a cada lado. Después, todo por el centro.
            float lane = p.z < roofs[1].x + 0.8f ? (r.Id % 2 == 0 ? -2.5f : 2.5f) : 0f;
            float edge = roofs.Where(f => p.z >= f.x && p.z <= f.y).Select(f => f.y).DefaultIfEmpty(1000f).First();
            bool aligned = Mathf.Abs(p.x - lane) < 0.35f;
            var goal = new Vector3(lane, 0f, p.z + 1.6f);
            // Antes de dejar el tejado, ponerse en línea.
            if (!aligned && edge - p.z < 1.8f) goal.z = edge - 1.3f;

            for (int i = 0; i < rollers.Length; i++)
                if (OnRoller(p, i)) goal.x -= RollerCarry(i) * 0.45f;
            if (Stop(r, p)) goal = new Vector3(lane, 0f, p.z);
            foreach (var b in balls)
                if (Mathf.Abs(b.Z - p.z) < 2f && b.Age < ballWarn + 2f && p.z < edge) goal = new Vector3(p.x, 0f, p.z >= b.Z ? Mathf.Min(p.z + 2f, edge - 0.3f) : p.z - 2f);
            r.Goal = goal;
        }

        /// <summary>Espera ante una trampilla abierta o un péndulo que va a pasar.</summary>
        bool Stop(PlayerActor r, Vector3 p)
        {
            foreach (var t in trapdoors)
                if (t.Busy && Mathf.Abs(t.Center.x - p.x) < 1.2f && t.Center.z - p.z > 0.9f && t.Center.z - p.z < 1.9f) return true;
            for (int i = 0; i < pendulums.Length; i++)
            {
                float far = pendulums[i].position.z - p.z;
                if (far < 1f || far > 1.7f) continue;
                for (float d = far - 0.95f; d < far + 0.95f; d += 0.25f)
                    if (Mathf.Abs(PendulumX(i, clock + d / 4.4f) - p.x) < 1.15f * nerve[r.Id]) return true;
            }
            return false;
        }

        // ---------- Trampas ----------

        public override Vector3 SnapTrap(int trap, Vector3 point)
        {
            if (trap == Hatch) return Vector3.Scale(Nearest(point).Center, new Vector3(1, 0, 1));
            if (trap != Ball) return point;
            Vector2 roof = roofs.OrderBy(f => Mathf.Abs((f.x + f.y) / 2f - point.z)).First();
            return new Vector3(0f, 0f, Mathf.Clamp(point.z, roof.x + 1.2f, roof.y - 1.2f));
        }

        Trapdoor Nearest(Vector3 point) { return trapdoors.OrderBy(t => (t.Center - point).sqrMagnitude + (t.Busy ? 10000f : 0f)).First(); }

        public override bool TrapAllowed(int trap) { return trap == Hatch ? trapdoors.Any(t => !t.Busy) : trap != Invert || !Inverted; }

        protected override void FireTrap(int trap, Vector3 point)
        {
            if (trap == Invert) invertLeft = invertTime;
            else if (trap == Hatch) Nearest(point).Fire();
            else balls.Add(new Boulder { Z = point.z, Dir = Random.value < 0.5f ? -1f : 1f });
        }

        public override bool SuggestTrap(out int trap, out Vector3 point)
        {
            trap = -1;
            point = Vector3.zero;
            foreach (var r in ActiveRacers.OrderByDescending(r => r.transform.position.z))
            {
                Vector3 p = r.transform.position;
                if (Bank.CanUse(Invert) && TrapAllowed(Invert) && Enumerable.Range(0, rollers.Length).Any(i => OnRoller(p, i))) { trap = Invert; return true; }
                if (Bank.CanUse(Hatch) && trapdoors.Any(t => !t.Busy && Mathf.Abs(t.Center.x - p.x) < 1.2f && t.Center.z - p.z > -0.6f && t.Center.z - p.z < 2.6f)) { trap = Hatch; point = p + Vector3.forward; return true; }
                if (Bank.CanUse(Ball) && p.z > 5f && roofs.Any(f => p.z > f.x && p.z < f.y - 1f)) { trap = Ball; point = p + Vector3.forward * 1.5f; return true; }
            }
            return false;
        }
    }
}
