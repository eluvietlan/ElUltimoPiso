using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace UltimoPiso
{
    /// <summary>
    /// Piso 2. Cada losa cae poco después de pisarla y vuelve al rato, cada vez más tarde.
    /// La primera caída te devuelve a una losa; la segunda te deja fuera.
    /// </summary>
    public class LavaFloor : Minigame
    {
        public const int Break = 0, Wind = 1, Debris = 2;
        public const int Columns = 7, Rows = 8;
        const float Side = 2f;
        enum Tile { Solid, Shaking, Gone }

        static readonly TrapSpec[] Specs =
        {
            new TrapSpec("Romper losa", 25f, 3f, true),
            new TrapSpec("Turbina", 40f, 8f, true),
            new TrapSpec("Escombro", 50f, 10f, true),
        };

        class Rock { public Vector3 At; public float Age; public bool Landed; }
        class BotMind { public float NextLook; }

        /// <summary>Losas por filas, desde la puerta hacia el fondo.</summary>
        public Transform[] tiles;
        public Turbine[] turbines;
        public GameObject rockPrefab, shadowPrefab;
        public float firstRow = 4f;
        public float shakeTime = 0.9f, brokenTime = 10f;
        /// <summary>Tiempo para repartirse antes de que las losas empiecen a ceder.</summary>
        public float calm = 4f;
        /// <summary>A partir de aquí las losas ya no vuelven.</summary>
        public float lastReturn = 40f;
        public float rockFall = 1.1f, rockRadius = 1.6f;

        readonly int[] state = new int[Columns * Rows];
        readonly float[] left = new float[Columns * Rows];
        readonly float[] drop = new float[Columns * Rows];
        readonly HashSet<int> fellOnce = new HashSet<int>();
        readonly List<Rock> rocks = new List<Rock>();
        readonly List<GameObject> rockViews = new List<GameObject>(), shadowViews = new List<GameObject>();
        readonly Dictionary<int, BotMind> minds = new Dictionary<int, BotMind>();
        Collider[] solids;
        float decay;

        public override string Title => "EL SUELO ES LAVA";
        public override string Hint => "Las losas caen poco después de pisarlas. No te pares y salta los huecos.\nLa primera caída te devuelve; la segunda te deja fuera.";
        public override TrapSpec[] TrapSpecs => Specs;
        public int SolidCount => state.Count(s => s == (int)Tile.Solid);
        public int RockCount => rocks.Count;

        protected override string Describe()
        {
            return (clock < calm ? "¡Repartíos! Aún no caen" : clock < lastReturn ? "Las losas vuelven" : "Las losas ya no vuelven") + "   |   "
                + (Warning ? "Piso de aviso" : "Caídos: " + outs.Count + " de " + losers);
        }

        protected override string NoticeText(int code, bool me, string who) 
        {
            if (code == 1) return me ? "¡Has caído otra vez!" : who + " ha caído y queda fuera";
            return me ? "¡Has caído! Te queda una oportunidad" : who + " ha caído";
        }

        protected override void OnBegin()
        {
            if (solids == null) solids = tiles.Select(t => t.GetComponent<Collider>()).ToArray();
            OnClear();
            minds.Clear();
            fellOnce.Clear();
            decay = 0f;
            foreach (var r in racers) minds[r.Id] = new BotMind();
        }

        protected override void OnClear()
        {
            rocks.Clear();
            foreach (var v in rockViews.Concat(shadowViews)) if (v != null) v.SetActive(false);
            foreach (var t in turbines) t.Stop();
            for (int i = 0; i < state.Length; i++)
            {
                state[i] = 0;
                left[i] = drop[i] = 0f;
                Pose(i, 0f);
            }
        }

        // ---------- Losas ----------

        public Vector3 Center(int i)
        {
            return new Vector3((i % Columns - (Columns - 1) / 2) * Side, 0f, firstRow + i / Columns * Side);
        }

        public int TileAt(Vector3 p)
        {
            int c = Mathf.RoundToInt(p.x / Side) + (Columns - 1) / 2, r = Mathf.RoundToInt((p.z - firstRow) / Side);
            return c < 0 || c >= Columns || r < 0 || r >= Rows ? -1 : r * Columns + c;
        }

        public bool IsSolid(int i) { return i >= 0 && state[i] == (int)Tile.Solid; }
        bool Holds(int i) { return i >= 0 && state[i] != (int)Tile.Gone; }

        void Shake(int i)
        {
            if (!IsSolid(i)) return;
            state[i] = (int)Tile.Shaking;
            left[i] = shakeTime;
        }

        void Collapse(int i, float seconds)
        {
            if (i < 0) return;
            state[i] = (int)Tile.Gone;
            left[i] = seconds;
        }

        void TickTiles(float dt)
        {
            for (int i = 0; i < state.Length; i++)
            {
                if (state[i] == (int)Tile.Solid || (left[i] -= dt) > 0f) continue;
                if (state[i] == (int)Tile.Shaking) Collapse(i, Mathf.Lerp(3.5f, 8f, clock / lastReturn));
                else if (clock < lastReturn) state[i] = (int)Tile.Solid;
            }
            if (clock < lastReturn + 5f || (decay -= dt) > 0f) return;
            // Final asegurado: las losas que queden caen solas.
            decay = 0.35f;
            var alive = Enumerable.Range(0, state.Length).Where(IsSolid).ToList();
            if (alive.Count > 0) Shake(alive[Random.Range(0, alive.Count)]);
        }

        void Pose(int i, float dt)
        {
            float target = state[i] == (int)Tile.Gone ? 9f : 0f;
            drop[i] = Mathf.MoveTowards(drop[i], target, dt * (target > 0f ? 4f + drop[i] * 3f : 14f));
            bool shaking = state[i] == (int)Tile.Shaking;
            Vector3 at = Center(i) + Vector3.down * drop[i];
            if (shaking) at += new Vector3(Mathf.Sin(clock * 55f + i) * 0.05f, -0.06f, Mathf.Cos(clock * 47f + i) * 0.05f);
            tiles[i].localPosition = at;
            bool solid = state[i] != (int)Tile.Gone && drop[i] < 0.5f;
            if (solids != null && solids[i].enabled != solid) solids[i].enabled = solid;
        }

        // ---------- Partida ----------

        protected override void Simulate(float dt)
        {
            TickTiles(dt);
            TickRocks(dt);
            foreach (var r in racers)
            {
                if (!Active(r)) continue;
                r.Frozen = Held(r);
                EmptyElevator(r);
                Vector3 p = r.transform.position;
                if (clock > calm && r.Grounded && p.y > -0.3f && p.y < 0.3f && p.z > firstRow - Side / 2f) Shake(TileAt(p));
                foreach (var t in turbines) if (t.Blows(p)) r.Carry(t.Wind);
                Think(r);
                if (p.y > -2.5f) continue;
                if (fellOnce.Add(r.Id) && SafeTile(out int back))
                {
                    Notice(0, r.Id);
                    SendBack(r, Center(back) + Vector3.up * 0.02f, 0.5f);
                    continue;
                }
                Notice(1, r.Id);
                Out(r);
                r.gameObject.SetActive(false);
                if (outs.Count < Quota) continue;
                Finish(x => x.transform.position.y);
                Rescue();
                return;
            }
        }

        /// <summary>La losa firme con más losas firmes alrededor.</summary>
        bool SafeTile(out int best)
        {
            best = -1;
            float top = float.MinValue;
            for (int i = 0; i < state.Length; i++)
            {
                if (!IsSolid(i)) continue;
                float score = Around(i) + Random.value;
                foreach (var r in ActiveRacers) if ((r.transform.position - Center(i)).sqrMagnitude < 4f) score -= 3f;
                if (score > top) { top = score; best = i; }
            }
            return best >= 0;
        }

        int Around(int i)
        {
            int n = 0;
            for (int c = -1; c <= 1; c++)
                for (int w = -1; w <= 1; w++)
                    if (Neighbour(i, c, w)) n++;
            return n;
        }

        /// <summary>Al acabar, quien estuviera en el aire vuelve a pisar una losa.</summary>
        void Rescue()
        {
            foreach (var r in ActiveRacers)
                if (r.transform.position.y < -0.05f)
                    r.Place(new Vector3(Mathf.Clamp(r.transform.position.x, -6f, 6f), 0.02f, Mathf.Clamp(r.transform.position.z, 4f, 18f)), r.transform.rotation);
        }

        void TickRocks(float dt)
        {
            foreach (var rock in rocks)
            {
                rock.Age += dt;
                if (rock.Landed || rock.Age < rockFall) continue;
                rock.Landed = true;
                for (int i = 0; i < state.Length; i++)
                    if ((Center(i) - rock.At).magnitude < rockRadius) Collapse(i, brokenTime);
                foreach (var r in ActiveRacers)
                {
                    Vector3 away = Vector3.ProjectOnPlane(r.transform.position - rock.At, Vector3.up);
                    if (away.magnitude < rockRadius + 0.6f) r.Hit(away.normalized * 7f);
                }
            }
            rocks.RemoveAll(r => r.Age > rockFall + 1.2f);
        }

        protected override void Present(float dt)
        {
            for (int i = 0; i < state.Length; i++) Pose(i, dt);
            foreach (var t in turbines) t.Present(dt);
            while (rockViews.Count < rocks.Count)
            {
                rockViews.Add(Instantiate(rockPrefab, transform));
                shadowViews.Add(Instantiate(shadowPrefab, transform));
            }
            for (int i = 0; i < rockViews.Count; i++)
            {
                bool on = i < rocks.Count;
                rockViews[i].SetActive(on);
                shadowViews[i].SetActive(on && rocks[i].Age < rockFall);
                if (!on) continue;
                float k = rocks[i].Age / rockFall;
                rockViews[i].transform.position = rocks[i].At + Vector3.up * (k < 1f ? 13f * (1f - k * k) + 0.8f : 0.8f - (k - 1f) * (k - 1f) * 14f);
                rockViews[i].transform.rotation = Quaternion.Euler(rocks[i].Age * 90f, rocks[i].At.x * 40f, rocks[i].Age * 60f);
                shadowViews[i].transform.position = rocks[i].At + Vector3.up * 0.05f;
                float size = Mathf.Lerp(0.6f, 1f, k) * rockRadius * 2f;
                shadowViews[i].transform.localScale = new Vector3(size, 0.01f, size);
            }
        }

        protected override void OnSync(StateStream s)
        {
            for (int i = 0; i < state.Length; i++)
            {
                // Dos bits bastarían, pero así el envío sigue siendo pequeño y simple.
                s.Sync(ref state[i]);
            }
            foreach (var t in turbines) t.Sync(s);
            int n = rocks.Count;
            s.Sync(ref n);
            if (!s.Writing)
            {
                rocks.Clear();
                for (int i = 0; i < n; i++) rocks.Add(new Rock());
            }
            foreach (var rock in rocks)
            {
                s.Sync(ref rock.At);
                s.Sync(ref rock.Age);
            }
        }

        // ---------- Bots ----------

        void Think(PlayerActor r)
        {
            r.Careful = true;
            Vector3 p = r.transform.position;
            if (p.z < 3.1f) { r.Goal = new Vector3(Mathf.Clamp(p.x, -0.9f, 0.9f), 0f, 4.2f); return; }

            // Hueco delante: saltar justo en el borde.
            if (r.Goal.HasValue)
            {
                Vector3 to = Vector3.ProjectOnPlane(r.Goal.Value - p, Vector3.up);
                if (to.magnitude > 0.6f && r.Grounded && !Holds(TileAt(p + to.normalized * 0.75f))) r.JumpHint = true;
            }
            var m = minds[r.Id];
            if (clock < m.NextLook || !r.Grounded) return;
            m.NextLook = clock + Random.Range(0.25f, 0.55f);

            int best = -1;
            float bestScore = float.MinValue;
            for (int i = 0; i < state.Length; i++)
            {
                float far = Vector3.ProjectOnPlane(Center(i) - p, Vector3.up).magnitude;
                if (!IsSolid(i) || far > 4.3f || far < 0.9f) continue;
                float score = Random.Range(0f, 2.5f) - Mathf.Abs(far - 2f) * 1.2f;
                score += Around(i) * 0.5f;
                foreach (var other in ActiveRacers)
                    if (other != r && (other.transform.position - Center(i)).sqrMagnitude < 4f) score -= 1.5f;
                foreach (var rock in rocks) if (!rock.Landed && (rock.At - Center(i)).sqrMagnitude < 6f) score -= 6f;
                if (score > bestScore) { bestScore = score; best = i; }
            }
            if (best >= 0) r.Goal = Center(best);
        }

        bool Neighbour(int i, int dc, int dr)
        {
            int c = i % Columns + dc, w = i / Columns + dr;
            return c >= 0 && c < Columns && w >= 0 && w < Rows && IsSolid(w * Columns + c);
        }

        // ---------- Trampas ----------

        public override Vector3 SnapTrap(int trap, Vector3 point)
        {
            if (trap == Wind)
            {
                var t = Nearest(point);
                return new Vector3(Mathf.Clamp(point.x, -6f, 6f), 0f, t.transform.position.z);
            }
            float edge = (Columns - 1) / 2 * Side;
            point = new Vector3(Mathf.Clamp(point.x, -edge, edge), 0f, Mathf.Clamp(point.z, firstRow, firstRow + (Rows - 1) * Side));
            return trap == Break ? Center(TileAt(point)) : point;
        }

        Turbine Nearest(Vector3 point) { return turbines.OrderBy(t => Mathf.Abs(t.transform.position.z - point.z) + (t.Busy ? 100f : 0f)).First(); }

        public override bool TrapAllowed(int trap) { return trap != Wind || turbines.Any(t => !t.Busy); }

        protected override void FireTrap(int trap, Vector3 point)
        {
            if (trap == Break)
            {
                int i = TileAt(point);
                if (IsSolid(i)) Shake(i);
                if (state[i] == (int)Tile.Shaking) left[i] = Mathf.Min(left[i], 0.3f);
            }
            else if (trap == Wind) Nearest(point).Fire();
            else rocks.Add(new Rock { At = point });
        }

        public override bool SuggestTrap(out int trap, out Vector3 point)
        {
            trap = -1;
            point = Vector3.zero;
            var active = ActiveRacers.Where(r => r.transform.position.z > 3.5f).ToList();
            if (active.Count == 0 || clock < 3f) return false;
            var options = Enumerable.Range(0, Specs.Length).Where(i => Bank.CanUse(i) && TrapAllowed(i)).ToList();
            if (options.Count == 0) return false;
            trap = options[Random.Range(0, options.Count)];
            var target = active[Random.Range(0, active.Count)];
            point = target.transform.position + target.transform.forward * (trap == Debris ? 2f : trap == Break ? 1.5f : 0f);
            return true;
        }
    }
}
