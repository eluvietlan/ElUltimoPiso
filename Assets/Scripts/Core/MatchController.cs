using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace UltimoPiso
{
    /// <summary>
    /// Une la sesión con la escena: crea jugadores y reacciona a cada estado.
    /// En local y como anfitrión decide; como cliente solo refleja lo que recibe.
    /// </summary>
    public class MatchController : MonoBehaviour
    {
        public static readonly Color[] Colors =
        {
            new Color(0.95f, 0.75f, 0.15f), new Color(0.20f, 0.55f, 0.95f), new Color(0.25f, 0.75f, 0.35f), new Color(0.95f, 0.45f, 0.15f),
            new Color(0.65f, 0.35f, 0.90f), new Color(0.95f, 0.45f, 0.70f), new Color(0.15f, 0.75f, 0.75f), new Color(0.85f, 0.85f, 0.88f),
        };

        public PlayerActor actorPrefab;
        public ElevatorView elevator;
        public CameraDirector cameras;
        /// <summary>Un minijuego por piso, en orden.</summary>
        public Minigame[] floors;

        readonly List<PlayerActor> actors = new List<PlayerActor>();
        List<PlayerInfo> roster = new List<PlayerInfo>();
        int localId;
        bool controlling;

        public MatchSession Session { get; private set; }
        public MatchSettings Settings { get; } = new MatchSettings();
        public IReadOnlyList<PlayerInfo> Roster => roster;
        public IReadOnlyList<PlayerActor> Actors => actors;
        public PlayerInfo Human => roster[localId];
        public Minigame Current => floors[Mathf.Clamp(Session.Floor, 1, floors.Length) - 1];

        /// <summary>Refleja la partida de otro equipo.</summary>
        public bool IsClient { get; private set; }
        /// <summary>Peticiones de un cliente que debe llevar la red.</summary>
        public event Action<int, Vector3> TrapRequested;
        public event Action<bool> VolunteerRequested;

        void Awake()
        {
            Session = new MatchSession();
            Session.StateChanged += OnState;
            foreach (var f in floors.Distinct())
            {
                f.PlayerOut += OnPlayerOut;
                f.NameOf = NameOf;
                f.IsLocal = id => id == localId;
                f.ActorOf = id => id >= 0 && id < actors.Count ? actors[id] : null;
            }
        }

        void Start() { SetPlayers(6); OnState(MatchState.Lobby); }

        /// <summary>Nombre visto desde este equipo.</summary>
        public string NameOf(int id)
        {
            return id == localId ? "Tú" : id >= 0 && id < roster.Count ? roster[id].Name : "?";
        }

        // ---------- Jugadores ----------

        /// <summary>Cambia el número de jugadores en el lobby. Los bots ocupan los huecos.</summary>
        public void SetPlayers(int count)
        {
            if (IsClient || Session.State != MatchState.Lobby) return;
            count = Mathf.Clamp(count, MatchRules.MinPlayers, MatchRules.MaxPlayers);
            while (roster.Count > count && roster[roster.Count - 1].IsBot) RemoveLast();
            while (roster.Count < count) AddPlayer(NewBot(roster.Count));
            if (roster[0].IsBot) Claim(0, 0, new HumanCommands(cameras.transform));
            Refresh();
        }

        static PlayerInfo NewBot(int id)
        {
            return new PlayerInfo { Id = id, IsBot = true, Name = "Bot " + id, Volunteer = Random.value < 0.3f };
        }

        void AddPlayer(PlayerInfo info)
        {
            roster.Add(info);
            var actor = Instantiate(actorPrefab, transform);
            actor.Setup(info.Id, Colors[info.Id], IsClient ? null : new BotCommands());
            actor.name = "Jugador " + (info.Id + 1);
            if (IsClient) actor.SetPuppet(true);
            actors.Add(actor);
        }

        void RemoveLast()
        {
            Destroy(actors[actors.Count - 1].gameObject);
            actors.RemoveAt(actors.Count - 1);
            roster.RemoveAt(roster.Count - 1);
        }

        void Refresh()
        {
            Settings.HostChoice = Mathf.Min(Settings.HostChoice, roster.Count - 1);
            Board(roster);
            RefreshMarkers();
        }

        void Claim(int id, int owner, ICommandSource source)
        {
            roster[id].IsBot = false;
            roster[id].Owner = owner;
            roster[id].Volunteer = false;
            roster[id].Name = "Jugador " + (id + 1);
            actors[id].Source = source;
        }

        /// <summary>Anfitrión: da a quien se conecta el puesto de un bot. Devuelve -1 si no cabe.</summary>
        public int AddRemote(int owner, ICommandSource source)
        {
            if (Session.State != MatchState.Lobby) return -1;
            int id = roster.FindIndex(p => p.IsBot);
            if (id < 0)
            {
                if (roster.Count >= MatchRules.MaxPlayers) return -1;
                id = roster.Count;
                AddPlayer(NewBot(id));
                Refresh();
            }
            Claim(id, owner, source);
            return id;
        }

        /// <summary>Anfitrión: quien se desconecta pasa a ser un bot y la partida sigue.</summary>
        public void DropRemote(int owner)
        {
            int id = roster.FindIndex(p => !p.IsBot && p.Owner == owner);
            if (id < 0) return;
            roster[id].IsBot = true;
            roster[id].Owner = -1;
            roster[id].Name = "Bot " + id;
            actors[id].Source = new BotCommands();
        }

        public void SetVolunteer(bool value)
        {
            if (IsClient) VolunteerRequested?.Invoke(value);
            else if (Session.State == MatchState.Lobby) Human.Volunteer = value;
        }

        public void SetVolunteer(int owner, bool value)
        {
            var info = roster.Find(p => !p.IsBot && p.Owner == owner);
            if (info != null && Session.State == MatchState.Lobby) info.Volunteer = value;
        }

        // ---------- Partida ----------

        public void StartMatch() { if (!IsClient && Session.State == MatchState.Lobby) Session.Begin(roster, Settings); }

        public void BackToLobby() { if (!IsClient) Session.ReturnToLobby(); }

        public void RequestTrap(int trap, Vector3 point)
        {
            if (IsClient) TrapRequested?.Invoke(trap, point);
            else if (Human.Role == Role.Saboteur) Current.UseTrap(trap, point);
        }

        /// <summary>Anfitrión: petición de otro equipo. Solo vale si de verdad es saboteador.</summary>
        public bool RemoteTrap(int owner, int trap, Vector3 point)
        {
            var info = roster.Find(p => !p.IsBot && p.Owner == owner);
            bool finite = float.IsFinite(point.x) && float.IsFinite(point.y) && float.IsFinite(point.z);
            if (info == null || !finite || Session.State != MatchState.Minigame || info.Role != Role.Saboteur) return false;
            return Current.UseTrap(trap, point);
        }

        // ---------- Red ----------

        /// <summary>Empieza a reflejar una partida ajena.</summary>
        public void EnterClient()
        {
            if (Session.State != MatchState.Lobby) Session.ReturnToLobby();
            IsClient = true;
            while (roster.Count > 0) RemoveLast();
            localId = 0;
            AddPlayer(NewBot(0));
            Session.Adopt(roster);
        }

        /// <summary>Vuelve a una partida propia, con bots.</summary>
        public void LeaveClient()
        {
            if (!IsClient) return;
            IsClient = false;
            while (roster.Count > 0) RemoveLast();
            localId = 0;
            for (int i = 0; i < 6; i++) AddPlayer(NewBot(i));
            Claim(0, 0, new HumanCommands(cameras.transform));
            Session.ReturnToLobby();
        }

        /// <summary>Estado fiable de la partida: jugadores, opciones y fase.</summary>
        public void SyncMatch(StateStream s, int me)
        {
            int n = roster.Count, pick = (int)Settings.Pick, choice = Settings.HostChoice;
            s.Sync(ref n);
            s.Sync(ref pick);
            s.Sync(ref choice);
            if (!s.Writing)
            {
                while (roster.Count > n) RemoveLast();
                while (roster.Count < n) AddPlayer(NewBot(roster.Count));
                Settings.Pick = (SaboteurPick)pick;
                Settings.HostChoice = choice;
                Session.Adopt(roster);
            }
            foreach (var p in roster)
            {
                int role = (int)p.Role;
                s.Sync(ref p.Name);
                s.Sync(ref p.IsBot);
                s.Sync(ref p.Owner);
                s.Sync(ref p.Volunteer);
                s.Sync(ref role);
                s.Sync(ref p.Score);
                s.Sync(ref p.StartDelay);
                p.Role = (Role)role;
            }
            if (!s.Writing) localId = Mathf.Max(0, roster.FindIndex(p => p.Owner == me));
            Session.Sync(s);
            if (!s.Writing) RefreshMarkers();
        }

        /// <summary>Estado del piso en curso: solo se aplica si coincide con la fase.</summary>
        public void SyncFloor(StateStream s)
        {
            Current.Sync(s);
            // Eliminado a mitad de piso: su vista pasa a la de control.
            if (!s.Writing && !controlling && Current.Outs.Contains(localId) && Human.Role == Role.Survivor
                && MatchRules.LosersOn(roster.Count, Mathf.Min(Session.Floor, 3)) > 0) OnPlayerOut(localId);
        }

        // ---------- Escena ----------

        /// <summary>Coloca a los jugadores en dos filas dentro del elevador, mirando a la puerta.</summary>
        void Board(IEnumerable<PlayerInfo> riders)
        {
            if (IsClient) return;
            int i = 0;
            foreach (var p in riders)
            {
                var spot = new Vector3(2.0f - (i % 4) * 1.25f, 0.02f, 1.0f - (i / 4) * 1.6f);
                actors[p.Id].gameObject.SetActive(true);
                actors[p.Id].Place(elevator.transform.TransformPoint(spot), elevator.transform.rotation);
                actors[p.Id].Frozen = false;
                i++;
            }
        }

        void RefreshMarkers()
        {
            bool playing = Session.State != MatchState.Lobby;
            for (int i = 0; i < elevator.buttons.Length; i++)
                elevator.SetMarker(i, i >= roster.Count ? MarkerState.Empty
                    : playing && roster[i].Role == Role.Saboteur ? MarkerState.Saboteur : MarkerState.Survivor);
        }

        /// <summary>Solo está activo el decorado del piso actual.</summary>
        void ShowFloor()
        {
            foreach (var f in floors) f.gameObject.SetActive(f == Current);
        }

        void OnPlayerOut(int id) { if (id == localId) Control(); }

        void Control()
        {
            controlling = true;
            cameras.ShowControl(Current.controlView, Current.controlArea);
        }

        void OnState(MatchState state)
        {
            controlling = false;
            switch (state)
            {
                case MatchState.Lobby:
                    foreach (var f in floors) f.Cancel();
                    ShowFloor();
                    elevator.ShutDoors();
                    elevator.SetTense(false);
                    Board(roster);
                    cameras.ShowElevator();
                    break;
                case MatchState.Elevator:
                    elevator.ShutDoors();
                    ShowFloor();
                    if (!IsClient) foreach (var p in Session.With(Role.Saboteur)) actors[p.Id].gameObject.SetActive(false);
                    Board(Session.With(Role.Survivor));
                    cameras.ShowElevator();
                    break;
                case MatchState.Doors:
                    elevator.SetTense(false);
                    elevator.OpenDoors(Session.DoorSeconds * 0.9f);
                    foreach (var a in actors) a.Frozen = true;
                    if (Human.Role == Role.Survivor) cameras.Follow(actors[Human.Id].transform, elevator.transform.eulerAngles.y); // siempre hacia la puerta
                    else Control();
                    break;
                case MatchState.Minigame:
                    if (IsClient) Current.BeginMirror(Session);
                    else Current.Begin(Session.With(Role.Survivor).Select(p => actors[p.Id]).ToList(), Session);
                    break;
                case MatchState.Results:
                    if (IsClient) Current.EndMirror();
                    break;
                case MatchState.Finished:
                    Control(); // libera el cursor para el botón
                    break;
            }
            RefreshMarkers();
        }

        void Update()
        {
            if (IsClient) Session.CountDown(Time.deltaTime);
            else
            {
                Session.Tick(Time.deltaTime);
                if (Session.State == MatchState.Minigame && !Current.Running && Current.Result != null)
                    Session.Report(Current.Result);
            }

            int seconds = Mathf.CeilToInt(Session.SecondsLeft);
            bool riding = Session.State == MatchState.Elevator;
            elevator.SetTense(riding && seconds <= 3);
            elevator.SetScreen(Session.State == MatchState.Lobby ? "EL ÚLTIMO PISO"
                : riding ? "PISO " + Session.Floor + "   " + seconds : "PISO " + Session.Floor);
        }
    }
}
