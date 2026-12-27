using System;
using System.Collections.Generic;
using System.Linq;

namespace UltimoPiso
{
    /// <summary>Resultado de un piso, igual para todos los minijuegos.</summary>
    public class MinigameResult
    {
        /// <summary>Supervivientes ordenados de peor a mejor.</summary>
        public List<int> WorstFirst = new List<int>();
        /// <summary>Quienes completaron el objetivo. En el último piso decide quién gana.</summary>
        public HashSet<int> Finished = new HashSet<int>();
    }

    /// <summary>
    /// Máquina de estados de la partida. Es la única que cambia equipos y puntos:
    /// en red solo la ejecutará el servidor.
    /// </summary>
    public class MatchSession
    {
        public float ElevatorSeconds = 10f;
        public float DoorSeconds = 2.5f;
        public float ResultSeconds = 5f;

        readonly Random random;
        MinigameResult pending;

        public IReadOnlyList<PlayerInfo> Players { get; private set; } = new List<PlayerInfo>();
        public MatchState State { get; private set; } = MatchState.Lobby;
        public int Floor { get; private set; }
        public float SecondsLeft { get; private set; }
        public int FirstSaboteur { get; private set; } = -1;
        public bool SurvivorsWon { get; private set; }
        /// <summary>Eliminados en el último piso jugado.</summary>
        public List<int> LastLosers { get; } = new List<int>();
        /// <summary>Jugador avisado en un piso sin eliminación, o -1.</summary>
        public int LastWarned { get; private set; } = -1;

        public event Action<MatchState> StateChanged;

        public MatchSession(int? seed = null) { random = seed.HasValue ? new Random(seed.Value) : new Random(); }

        public IEnumerable<PlayerInfo> With(Role role) { return Players.Where(p => p.Role == role); }
        public PlayerInfo Get(int id) { return Players.First(p => p.Id == id); }

        public void Begin(List<PlayerInfo> players, MatchSettings settings)
        {
            if (players.Count < MatchRules.MinPlayers || players.Count > MatchRules.MaxPlayers)
                throw new ArgumentException("La partida necesita de 3 a 8 jugadores.");
            Players = players;
            FirstSaboteur = MatchRules.PickSaboteur(players, settings, random);
            foreach (var p in players)
            {
                p.Role = p.Id == FirstSaboteur ? Role.Saboteur : Role.Survivor;
                p.Score = p.SaboteurFloors = 0;
                p.StartDelay = 0f;
            }
            settings.LastSaboteur = players.FindIndex(p => p.Id == FirstSaboteur);
            LastLosers.Clear();
            LastWarned = -1;
            SurvivorsWon = false;
            pending = null;
            Floor = 1;
            Enter(MatchState.Elevator, ElevatorSeconds);
        }

        public void Tick(float dt)
        {
            if (State == MatchState.Lobby || State == MatchState.Finished || State == MatchState.Minigame) return;
            SecondsLeft -= dt;
            if (SecondsLeft > 0f) return;

            switch (State)
            {
                case MatchState.Elevator: Enter(MatchState.Doors, DoorSeconds); break;
                case MatchState.Doors: Enter(MatchState.Minigame, 0f); break;
                case MatchState.Results:
                    if (Floor == MatchRules.Floors) Enter(MatchState.Finished, 0f);
                    else { Floor++; Enter(MatchState.Elevator, ElevatorSeconds); }
                    break;
            }
        }

        /// <summary>El minijuego entrega su resultado una sola vez.</summary>
        public void Report(MinigameResult result)
        {
            if (State != MatchState.Minigame) return;
            pending = result;
            Resolve();
            Enter(MatchState.Results, ResultSeconds);
        }

        public void ReturnToLobby()
        {
            Floor = 0;
            Enter(MatchState.Lobby, 0f);
        }

        /// <summary>
        /// Copia completa de la partida. El anfitrión la escribe en cada cambio y el cliente la adopta:
        /// devuelve en qué estado queda y avisa solo si ha cambiado.
        /// </summary>
        public void Sync(StateStream s)
        {
            int state = (int)State, floor = Floor, first = FirstSaboteur, warned = LastWarned;
            float seconds = SecondsLeft;
            bool won = SurvivorsWon;
            s.Sync(ref state);
            s.Sync(ref floor);
            s.Sync(ref seconds);
            s.Sync(ref first);
            s.Sync(ref warned);
            s.Sync(ref won);
            s.Sync(LastLosers);
            if (s.Writing) return;
            bool changed = state != (int)State || floor != Floor;
            Floor = floor;
            FirstSaboteur = first;
            LastWarned = warned;
            SurvivorsWon = won;
            if (changed) Enter((MatchState)state, seconds);
            else SecondsLeft = seconds;
        }

        /// <summary>En un cliente: adopta la lista de jugadores del anfitrión.</summary>
        public void Adopt(IReadOnlyList<PlayerInfo> players) { Players = players; }

        /// <summary>En un cliente: solo cuenta atrás; los cambios de estado llegan por la red.</summary>
        public void CountDown(float dt) { SecondsLeft = Math.Max(0f, SecondsLeft - dt); }

        void Resolve()
        {
            LastLosers.Clear();
            LastWarned = -1;
            foreach (var p in With(Role.Saboteur)) p.SaboteurFloors++;
            foreach (var p in Players) p.StartDelay = 0f;
            var ranking = pending.WorstFirst.Where(id => Get(id).Role == Role.Survivor).ToList();

            if (Floor == MatchRules.Floors)
            {
                SurvivorsWon = ranking.Any(pending.Finished.Contains);
                foreach (var p in Players)
                {
                    if (p.Role == Role.Saboteur) { if (!SurvivorsWon) p.Score += 100 * p.SaboteurFloors; }
                    else if (pending.Finished.Contains(p.Id)) p.Score += 300;
                    else LastLosers.Add(p.Id);
                }
                return;
            }

            int losers = MatchRules.LosersOn(Players.Count, Floor);
            LastLosers.AddRange(ranking.Take(losers));
            if (losers == 0 && ranking.Count > 0)
            {
                LastWarned = ranking[0];
                Get(LastWarned).StartDelay = MatchRules.WarningDelay;
            }
            foreach (int id in LastLosers) Get(id).Role = Role.Saboteur;
            foreach (var p in With(Role.Survivor)) p.Score += 100;
        }

        void Enter(MatchState state, float seconds)
        {
            State = state;
            SecondsLeft = seconds;
            StateChanged?.Invoke(state);
        }
    }
}
