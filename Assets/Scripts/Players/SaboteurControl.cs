using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace UltimoPiso
{
    /// <summary>Órdenes del equipo saboteador: teclas 1-4 y clic del humano, y jugadas de los bots.</summary>
    public class SaboteurControl : MonoBehaviour
    {
        public MatchController match;
        public Camera view;
        public Transform marker;
        public Vector2 botPause = new Vector2(2.5f, 5f);

        float botWait = 3f;

        public int Selected { get; private set; }
        public bool HumanActive => match.Session.State == MatchState.Minigame && match.Current.Running && match.Human.Role == Role.Saboteur;

        void Update()
        {
            bool human = HumanActive;
            if (human) Human(match.Current); else marker.gameObject.SetActive(false);
            if (match.Session.State == MatchState.Minigame && match.Current.Running && !match.IsClient) Bots(match.Current, match.Session.With(Role.Saboteur).Any(p => !p.IsBot));
            else botWait = 3f;
        }

        /// <summary>Tarjeta del panel: elige la trampa y, si no necesita punto, la lanza.</summary>
        public void Choose(int trap)
        {
            if (!HumanActive || trap >= match.Current.Bank.Specs.Length) return;
            Selected = trap;
            if (!match.Current.Bank.Specs[trap].NeedsPoint) match.RequestTrap(trap, Vector3.zero);
        }

        void Human(Minigame floor)
        {
            var specs = floor.Bank.Specs;
            Selected = Mathf.Clamp(Selected, 0, Mathf.Max(0, specs.Length - 1));
            Vector3 point = Vector3.zero;
            bool aimed = specs.Length > 0 && Mouse.current != null && Aim(Mouse.current.position.ReadValue(), out point);

            var keys = Keyboard.current;
            for (int i = 0; keys != null && i < Mathf.Min(4, specs.Length); i++)
                if (keys[Key.Digit1 + i].wasPressedThisFrame || keys[Key.Numpad1 + i].wasPressedThisFrame)
                {
                    Selected = i;
                    if (aimed || !specs[i].NeedsPoint) match.RequestTrap(i, point);
                }

            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (aimed && !overUi && Mouse.current.leftButton.wasPressedThisFrame) match.RequestTrap(Selected, point);

            bool show = aimed && !overUi && specs[Selected].NeedsPoint && floor.Bank.CanUse(Selected) && floor.TrapAllowed(Selected);
            marker.gameObject.SetActive(show);
            if (show) marker.position = floor.SnapTrap(Selected, point) + Vector3.up * 0.04f;
        }

        /// <summary>Punto del suelo bajo el cursor.</summary>
        public bool Aim(Vector2 screen, out Vector3 point)
        {
            Ray ray = view.ScreenPointToRay(screen);
            bool ok = new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float far);
            point = ok ? ray.GetPoint(far) : Vector3.zero;
            return ok;
        }

        void Bots(Minigame floor, bool withHuman)
        {
            if (!match.Session.With(Role.Saboteur).Any(p => p.IsBot)) return;
            botWait -= Time.deltaTime;
            if (botWait > 0f) return;
            // Con un humano en el equipo, los bots le dejan más de la mitad de la energía.
            if (withHuman && floor.Bank.Energy < floor.Bank.Capacity * 0.85f) { botWait = 1f; return; }
            if (floor.SuggestTrap(out int trap, out Vector3 point) && floor.UseTrap(trap, point))
                // Cuantos más son, más a menudo actúan, igual que crece su energía.
                botWait = Random.Range(botPause.x, botPause.y) * (withHuman ? 2f : 1f) * 100f / floor.Bank.Capacity;
            else botWait = 0.4f;
        }
    }
}
