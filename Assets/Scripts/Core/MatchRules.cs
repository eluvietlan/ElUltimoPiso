using System;
using System.Collections.Generic;
using System.Linq;

namespace UltimoPiso
{
    public enum Role { Survivor, Saboteur }
    public enum SaboteurPick { Volunteer, Random, Host, Rotation }
    public enum MatchState { Lobby, Elevator, Doors, Minigame, Results, Finished }

    [Serializable]
    public class PlayerInfo
    {
        public int Id;
        public string Name;
        public bool IsBot;
        /// <summary>Conexión que lo controla: 0 es el anfitrión y -1 un bot.</summary>
        public int Owner = -1;
        public bool Volunteer;
        public Role Role;
        /// <summary>Pisos jugados como saboteador; premia a quien lo fue antes.</summary>
        public int SaboteurFloors;
        /// <summary>Segundos de retraso en la próxima salida.</summary>
        public float StartDelay;
        public int Score;
    }

    [Serializable]
    public class MatchSettings
    {
        public SaboteurPick Pick = SaboteurPick.Volunteer;
        public int HostChoice;
        public int LastSaboteur = -1;
    }

    /// <summary>Reglas de la partida. Sin dependencias de Unity para poder ejecutarlas en un servidor.</summary>
    public static class MatchRules
    {
        public const int MinPlayers = 3;
        public const int MaxPlayers = 8;
        public const int Floors = 4;
        public const float WarningDelay = 2f;

        // Supervivientes al empezar y tras los pisos 1, 2 y 3.
        static readonly int[][] Survivors =
        {
            new[] { 2, 2, 2, 1 }, // 3 jugadores
            new[] { 3, 3, 3, 2 },
            new[] { 4, 4, 3, 2 },
            new[] { 5, 4, 3, 2 },
            new[] { 6, 4, 3, 2 },
            new[] { 7, 5, 3, 2 }, // 8 jugadores
        };

        public static int SurvivorsAfter(int players, int floor)
        {
            if (players < MinPlayers || players > MaxPlayers) throw new ArgumentOutOfRangeException(nameof(players));
            return Survivors[players - MinPlayers][floor];
        }

        /// <summary>Eliminados en un piso (1 a 3). Cero significa piso de aviso.</summary>
        public static int LosersOn(int players, int floor)
        {
            return SurvivorsAfter(players, floor - 1) - SurvivorsAfter(players, floor);
        }

        /// <summary>Energía compartida: 100 % con uno y 25 % más por cada compañero.</summary>
        public static float EnergyCapacity(int saboteurs)
        {
            return saboteurs <= 0 ? 0f : 100f * (1f + 0.25f * (saboteurs - 1));
        }

        public static int PickSaboteur(IReadOnlyList<PlayerInfo> players, MatchSettings settings, Random random)
        {
            switch (settings.Pick)
            {
                case SaboteurPick.Host:
                    return players[Math.Max(0, Math.Min(settings.HostChoice, players.Count - 1))].Id;
                case SaboteurPick.Rotation:
                    return players[(settings.LastSaboteur + 1) % players.Count].Id;
                case SaboteurPick.Volunteer:
                    var volunteers = players.Where(p => p.Volunteer).ToList();
                    if (volunteers.Count > 0) return volunteers[random.Next(volunteers.Count)].Id;
                    break;
            }
            return players[random.Next(players.Count)].Id;
        }
    }
}
