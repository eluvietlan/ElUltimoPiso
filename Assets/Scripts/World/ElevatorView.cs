using UnityEngine;
using UnityEngine.UI;

namespace UltimoPiso
{
    public enum MarkerState { Empty, Survivor, Saboteur }

    /// <summary>Puertas, marcador, pantalla y luces del elevador. Solo muestra; no decide reglas.</summary>
    public class ElevatorView : MonoBehaviour
    {
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int Emission = Shader.PropertyToID("_EmissionColor");

        public Transform doorLeft, doorRight;
        public Renderer[] buttons;
        public Text screen;
        public Light ceiling, alarm;
        public Renderer ceilingPanel;
        public float doorTravel = 1.5f;

        MaterialPropertyBlock block;
        float leftX, rightX, open, target, doorSpeed = 1f, ceilingPower;
        bool tense;

        public bool DoorsOpen => open > 0.99f;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            leftX = doorLeft.localPosition.x;
            rightX = doorRight.localPosition.x;
            ceilingPower = ceiling.intensity;
        }

        public void OpenDoors(float seconds) { target = 1f; doorSpeed = 1f / Mathf.Max(0.1f, seconds); }

        public void ShutDoors() { target = open = 0f; MoveDoors(); }

        public void SetMarker(int index, MarkerState state)
        {
            Color color = state == MarkerState.Survivor ? new Color(1f, 0.72f, 0.38f)
                : state == MarkerState.Saboteur ? new Color(1f, 0.05f, 0.03f) : new Color(0.03f, 0.03f, 0.04f);
            Paint(buttons[index], color, state == MarkerState.Empty ? 0f : 1.6f);
        }

        public void SetScreen(string text) { if (screen.text != text) screen.text = text; }

        public void SetTense(bool value) { tense = value; }

        void Paint(Renderer r, Color color, float power)
        {
            block.SetColor(BaseColor, color);
            block.SetColor(Emission, color * power);
            for (int i = 0; i < r.sharedMaterials.Length; i++)
                if (r.sharedMaterials[i].name == "M_LuzCalida") r.SetPropertyBlock(block, i);
        }

        void Update()
        {
            if (!Mathf.Approximately(open, target))
            {
                open = Mathf.MoveTowards(open, target, doorSpeed * Time.deltaTime);
                MoveDoors();
            }
            float pulse = tense ? 0.5f + 0.5f * Mathf.Sin(Time.time * 9f) : 0f;
            alarm.intensity = pulse * 14f;
            float dim = Mathf.MoveTowards(ceiling.intensity / ceilingPower, tense ? 0.15f : 1f, Time.deltaTime * 2f);
            ceiling.intensity = ceilingPower * dim;
            Paint(ceilingPanel, new Color(1f, 0.72f, 0.38f), 1.6f * dim);
        }

        void MoveDoors()
        {
            // El modelo mira hacia +Z: Puerta_Izq se nombra desde fuera y se abre hacia +X.
            float k = Mathf.SmoothStep(0f, 1f, open) * doorTravel;
            doorLeft.localPosition = new Vector3(leftX + k, doorLeft.localPosition.y, doorLeft.localPosition.z);
            doorRight.localPosition = new Vector3(rightX - k, doorRight.localPosition.y, doorRight.localPosition.z);
        }
    }
}
