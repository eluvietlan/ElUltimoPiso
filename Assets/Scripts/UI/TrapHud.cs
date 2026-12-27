using UnityEngine;

namespace UltimoPiso
{
    /// <summary>Panel del saboteador: energía compartida y una tarjeta por trampa.</summary>
    public class TrapHud : MonoBehaviour
    {
        static readonly Color Ready = new Color(0.95f, 0.72f, 0.3f), Chosen = new Color(1f, 0.9f, 0.6f), Blocked = new Color(0.35f, 0.36f, 0.42f);

        public MatchController match;
        public SaboteurControl control;
        public GameObject panel;
        public RectTransform energyFill;
        public UnityEngine.UI.Text energyText;
        public UnityEngine.UI.Button[] cards;
        public UnityEngine.UI.Text[] labels;

        void Start()
        {
            for (int i = 0; i < cards.Length; i++)
            {
                int trap = i;
                cards[i].onClick.AddListener(() => control.Choose(trap));
            }
        }

        void Update()
        {
            var bank = match.Current.Bank;
            bool show = control.HumanActive && bank.Specs.Length > 0;
            panel.SetActive(show);
            if (!show) return;

            energyFill.anchorMax = new Vector2(bank.Energy / bank.Capacity, 1f);
            energyText.text = "Energía del equipo: " + Mathf.FloorToInt(bank.Energy) + " / " + Mathf.RoundToInt(bank.Capacity);
            for (int i = 0; i < cards.Length; i++)
            {
                bool exists = i < bank.Specs.Length;
                cards[i].gameObject.SetActive(exists);
                if (!exists) continue;
                float wait = bank.WaitLeft(i);
                labels[i].text = (i + 1) + "  " + bank.Specs[i].Name + "\n" + (wait > 0f ? Mathf.CeilToInt(wait) + " s" : "Coste " + bank.Specs[i].Cost);
                cards[i].targetGraphic.color = !bank.CanUse(i) || !match.Current.TrapAllowed(i) ? Blocked : control.Selected == i ? Chosen : Ready;
            }
        }
    }
}
