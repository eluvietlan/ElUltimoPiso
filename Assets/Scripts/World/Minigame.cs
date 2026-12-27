using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace UltimoPiso
{
    /// <summary>
    /// Base de todos los pisos: tiempo, eliminados, llegadas, avisos y trampas.
    /// Simulate decide y solo corre en el anfitrión; Present dibuja el estado y corre en todos.
    /// </summary>
    public abstract class Minigame : MonoBehaviour
    {
        static readonly TrapSpec[] NoTraps = new TrapSpec[0];

        public Transform controlView;
        /// <summary>Zona, en X y Z del mundo, por la que se mueve la cámara de control.</summary>
        public Rect controlArea = new Rect(-6, 0, 12, 24);
        public float timeLimit = 75f;

        protected readonly List<int> outs = new List<int>();
        protected readonly Dictionary<int, float> arrivals = new Dictionary<int, float>();
        protected readonly Dictionary<int, float> frozenUntil = new Dictionary<int, float>();
        protected List<PlayerActor> racers = new List<PlayerActor>();
        protected int losers;
        protected float clock;
        /// <summary>Tiempo real de esta ronda; por defecto, el del piso.</summary>
        protected float limit;

        int arrived, noticeCode, noticeId;
        float noticeLeft;

        public abstract string Title { get; }
        public abstract string Hint { get; }
        public virtual TrapSpec[] TrapSpecs => NoTraps;

        public TrapBank Bank { get; } = new TrapBank();
        public bool Running { get; protected set; }
        /// <summary>Copia en un cliente: muestra el estado del anfitrión y no decide nada.</summary>
        public bool Mirror { get; private set; }
        public MinigameResult Result { get; private set; }
        public float Clock => clock;
        public IReadOnlyList<int> Outs => outs;
        public int Arrived => arrived;

        /// <summary>Los pone el controlador: nombre visto por quien juega aquí, y cuerpo de cada jugador.</summary>
        public Func<int, string> NameOf { get; set; } = id => id.ToString();
        public Func<int, bool> IsLocal { get; set; } = id => false;
        public Func<int, PlayerActor> ActorOf { get; set; } = id => null;

        /// <summary>Un jugador queda fuera antes de que termine el piso.</summary>
        public event Action<int> PlayerOut;

        protected bool Warning => losers == 0;
        protected int Quota => Mathf.Max(1, losers);
        protected int Seconds => Mathf.CeilToInt(Mathf.Max(0f, limit - clock));

        /// <summary>Línea corta que se muestra durante el piso.</summary>
        public string Status => noticeLeft > 0f ? NoticeText(noticeCode, IsLocal(noticeId), NameOf(noticeId)) : Describe();
        protected abstract string Describe();
        protected virtual string NoticeText(int code, bool me, string who) { return ""; }

        // ---------- Ciclo ----------

        public void Begin(List<PlayerActor> survivors, MatchSession session)
        {
            Mirror = false;
            racers = survivors;
            limit = LimitFor(survivors.Count);
            losers = session.Floor < MatchRules.Floors ? MatchRules.LosersOn(session.Players.Count, session.Floor) : 0;
            Open(session);
            foreach (var r in racers)
            {
                frozenUntil[r.Id] = session.Get(r.Id).StartDelay;
                r.Frozen = true;
            }
            OnBegin();
        }

        public void BeginMirror(MatchSession session)
        {
            Mirror = true;
            racers = new List<PlayerActor>();
            Open(session);
            OnBegin();
        }

        void Open(MatchSession session)
        {
            Result = null;
            Running = true;
            outs.Clear();
            arrivals.Clear();
            frozenUntil.Clear();
            clock = noticeLeft = 0f;
            arrived = 0;
            Bank.Reset(TrapSpecs, session.With(Role.Saboteur).Count());
        }

        /// <summary>Corta el piso sin resultado, por ejemplo al abandonar la partida.</summary>
        public void Cancel()
        {
            Running = false;
            Result = null;
            OnClear();
        }

        protected virtual float LimitFor(int players) { return timeLimit; }
        protected abstract void OnBegin();
        /// <summary>Devuelve el decorado y las trampas a su sitio.</summary>
        protected abstract void OnClear();
        protected abstract void Simulate(float dt);
        protected virtual void Present(float dt) { }

        void Update()
        {
            if (!Running) return;
            float dt = Time.deltaTime;
            clock += dt;
            noticeLeft -= dt;
            Bank.Tick(dt);
            if (!Mirror) Simulate(dt);
            if (Running) Present(dt);
        }

        // ---------- Jugadores ----------

        protected bool Active(PlayerActor r) { return !outs.Contains(r.Id) && !arrivals.ContainsKey(r.Id); }
        protected IEnumerable<PlayerActor> ActiveRacers => racers.Where(Active);
        protected bool Held(PlayerActor r) { return clock < frozenUntil[r.Id]; }

        protected void Notice(int code, int id)
        {
            noticeCode = code;
            noticeId = id;
            noticeLeft = 2f;
        }

        protected void Out(PlayerActor r)
        {
            outs.Add(r.Id);
            r.Goal = null;
            r.Frozen = r.Down = true;
            // En un piso de aviso nadie cambia de equipo.
            if (!Warning) PlayerOut?.Invoke(r.Id);
        }

        protected void Arrive(PlayerActor r)
        {
            arrivals[r.Id] = clock;
            arrived = arrivals.Count;
            r.Goal = null;
            r.Frozen = true;
        }

        protected void SendBack(PlayerActor r, Vector3 position, float hold)
        {
            r.Place(position, Quaternion.identity);
            r.Frozen = true;
            frozenUntil[r.Id] = clock + hold;
        }

        /// <summary>Nadie puede quedarse a vivir en el elevador.</summary>
        protected void EmptyElevator(PlayerActor r)
        {
            if (clock > frozenUntil[r.Id] + 4f && r.transform.position.z < 3.1f)
                r.Carry(new Vector3(-Mathf.Clamp(r.transform.position.x, -1f, 1f) * 4f, 0f, 6f));
        }

        /// <summary>Cierra el piso: primero los eliminados, luego el resto de peor a mejor y al final quienes llegaron.</summary>
        protected void Finish(Func<PlayerActor, float> progress)
        {
            Running = false;
            OnClear();
            Result = new MinigameResult { Finished = new HashSet<int>(arrivals.Keys) };
            Result.WorstFirst.AddRange(outs);
            Result.WorstFirst.AddRange(ActiveRacers.OrderBy(progress).Select(r => r.Id));
            Result.WorstFirst.AddRange(arrivals.OrderByDescending(a => a.Value).Select(a => a.Key));
            foreach (var r in racers)
            {
                r.Frozen = true;
                r.Goal = null;
            }
        }

        // ---------- Trampas ----------

        /// <summary>Punto real donde actuará la trampa al señalar uno cualquiera.</summary>
        public virtual Vector3 SnapTrap(int trap, Vector3 point) { return point; }

        /// <summary>Si la trampa tiene sentido ahora mismo, aparte de la energía.</summary>
        public virtual bool TrapAllowed(int trap) { return true; }

        /// <summary>Valida, cobra y activa una trampa. En red solo lo ejecuta el anfitrión.</summary>
        public bool UseTrap(int trap, Vector3 point)
        {
            if (Mirror || !Running || !Bank.CanUse(trap) || !TrapAllowed(trap) || !Bank.TryUse(trap)) return false;
            FireTrap(trap, SnapTrap(trap, point));
            return true;
        }

        protected virtual void FireTrap(int trap, Vector3 point) { }

        /// <summary>Propone una jugada a los bots saboteadores.</summary>
        public virtual bool SuggestTrap(out int trap, out Vector3 point)
        {
            trap = -1;
            point = Vector3.zero;
            return false;
        }

        // ---------- Red ----------

        /// <summary>Estado completo del piso, para que perder un envío no deje a nadie desfasado.</summary>
        public void Sync(StateStream s)
        {
            s.Sync(ref clock);
            s.Sync(ref limit);
            s.Sync(ref losers);
            s.Sync(ref arrived);
            s.Sync(ref noticeCode);
            s.Sync(ref noticeId);
            s.Sync(ref noticeLeft);
            s.Sync(outs);
            Bank.Sync(s);
            OnSync(s);
        }

        protected abstract void OnSync(StateStream s);

        /// <summary>El anfitrión ya terminó el piso.</summary>
        public void EndMirror()
        {
            if (!Mirror || !Running) return;
            Running = false;
            OnClear();
        }
    }
}
