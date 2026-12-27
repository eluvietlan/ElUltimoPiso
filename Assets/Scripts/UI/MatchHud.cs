using System.Linq;
using UnityEngine;

namespace UltimoPiso
{
    /// <summary>Lobby, avisos y resultado final. Lee la sesión; no decide reglas.</summary>
    public class MatchHud : MonoBehaviour
    {
        static readonly string[] PickNames = { "Voluntario", "Al azar", "Elige el anfitrión", "Por turnos" };

        public MatchController match;
        public GameObject lobby, banner, final, statusBar;
        public UnityEngine.UI.Text playersText, pickText, extraLabel, extraText, bannerTitle, bannerBody, finalTitle, finalBody, statusText, startText, backText, exitText;
        public UnityEngine.UI.Button playersLess, playersMore, pickLess, pickMore, extraLess, extraMore, start, back, exit;
        public GameObject extraRow;
        public float introSeconds = 4f;

        float playing;

        void Start()
        {
            playersLess.onClick.AddListener(() => match.SetPlayers(match.Roster.Count - 1));
            playersMore.onClick.AddListener(() => match.SetPlayers(match.Roster.Count + 1));
            pickLess.onClick.AddListener(() => CyclePick(-1));
            pickMore.onClick.AddListener(() => CyclePick(1));
            extraLess.onClick.AddListener(() => ChangeExtra(-1));
            extraMore.onClick.AddListener(() => ChangeExtra(1));
            start.onClick.AddListener(match.StartMatch);
            back.onClick.AddListener(match.BackToLobby);
            exit.onClick.AddListener(Exit);
        }

        /// <summary>Desde una partida vuelve al lobby; desde el lobby cierra el juego.</summary>
        void Exit()
        {
            if (match.Session.State == MatchState.Lobby) Application.Quit();
            else match.BackToLobby();
        }

        void CyclePick(int step)
        {
            int n = PickNames.Length;
            match.Settings.Pick = (SaboteurPick)(((int)match.Settings.Pick + step + n) % n);
        }

        void ChangeExtra(int step)
        {
            int n = match.Roster.Count;
            if (match.Settings.Pick == SaboteurPick.Volunteer) match.SetVolunteer(!match.Human.Volunteer);
            else match.Settings.HostChoice = (match.Settings.HostChoice + step + n) % n;
        }

        void Update()
        {
            var s = match.Session;
            lobby.SetActive(s.State == MatchState.Lobby);
            final.SetActive(s.State == MatchState.Finished);
            // Con el cursor libre: siempre en las vistas fijas y con Esc al jugar.
            exit.gameObject.SetActive(Cursor.lockState != CursorLockMode.Locked);
            exitText.text = lobby.activeSelf ? "SALIR DEL JUEGO" : "DEJAR LA PARTIDA";
            // Tras la presentación, el cartel deja libre la vista del piso.
            bool inFloor = s.State == MatchState.Minigame;
            playing = inFloor ? playing + Time.deltaTime : 0f;
            banner.SetActive(!lobby.activeSelf && !final.activeSelf && playing < introSeconds);
            statusBar.SetActive(inFloor && !banner.activeSelf && match.Current.Status != "");
            if (statusBar.activeSelf) statusText.text = match.Current.Status;

            if (lobby.activeSelf) DrawLobby();
            else if (final.activeSelf) DrawFinal(s);
            else DrawBanner(s);
        }

        void DrawLobby()
        {
            playersText.text = match.Roster.Count + " jugadores";
            var pick = match.Settings.Pick;
            pickText.text = PickNames[(int)pick];
            // Un cliente solo decide si se ofrece como saboteador.
            bool host = !match.IsClient;
            foreach (var b in new[] { playersLess, playersMore, pickLess, pickMore, start }) b.interactable = host;
            extraLess.interactable = extraMore.interactable = host || pick == SaboteurPick.Volunteer;
            startText.text = host ? "EMPEZAR" : "ESPERANDO AL ANFITRIÓN";
            extraRow.SetActive(pick == SaboteurPick.Volunteer || pick == SaboteurPick.Host);
            extraLabel.text = pick == SaboteurPick.Volunteer ? "¿Te ofreces?" : "Saboteador";
            extraText.text = pick == SaboteurPick.Volunteer ? (match.Human.Volunteer ? "Sí" : "No")
                : match.NameOf(match.Settings.HostChoice);
        }

        void DrawBanner(MatchSession s)
        {
            bool saboteur = match.Human.Role == Role.Saboteur;
            string teams = "Supervivientes: " + s.With(Role.Survivor).Count() + "   |   Saboteadores: " + s.With(Role.Saboteur).Count();
            switch (s.State)
            {
                case MatchState.Elevator:
                    bannerTitle.text = "Próximo: piso " + s.Floor + " de " + MatchRules.Floors;
                    bannerBody.text = (s.Floor == 1 ? "Controla las trampas: " + match.NameOf(s.FirstSaboteur) : Fallen(s)) + "\n" + teams;
                    break;
                case MatchState.Results:
                    bannerTitle.text = "Fin del piso " + s.Floor;
                    bannerBody.text = Fallen(s) + "\n" + teams;
                    break;
                default:
                    bannerTitle.text = match.Current.Title;
                    bannerBody.text = !saboteur ? match.Current.Hint
                        : match.Current.TrapSpecs.Length == 0 ? "Eres saboteador. Este piso aún no tiene trampas."
                        : "Eres saboteador. Teclas 1 a " + match.Current.TrapSpecs.Length + " o clic para lanzar trampas.\nWASD mueve la cámara y la rueda acerca.";
                    break;
            }
        }

        string Fallen(MatchSession s)
        {
            if (s.LastLosers.Count > 0)
                return "Pasan a sabotear: " + string.Join(", ", s.LastLosers.Select(match.NameOf));
            return s.LastWarned >= 0 ? "Aviso: " + match.NameOf(s.LastWarned) + " saldrá 2 s tarde" : "Nadie eliminado";
        }

        void DrawFinal(MatchSession s)
        {
            back.interactable = !match.IsClient;
            backText.text = match.IsClient ? "ESPERANDO AL ANFITRIÓN" : "VOLVER AL LOBBY";
            finalTitle.text = s.SurvivorsWon ? "GANAN LOS SUPERVIVIENTES" : "GANAN LOS SABOTEADORES";
            finalBody.text = string.Join("\n", s.Players.OrderByDescending(p => p.Score)
                .Select(p => match.NameOf(p.Id) + (p.Role == Role.Saboteur ? " (saboteador)" : "") + ": " + p.Score));
        }
    }
}
