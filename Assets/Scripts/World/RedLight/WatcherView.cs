using UnityEngine;

namespace UltimoPiso
{
    public enum Signal { Green, Amber, Red }

    /// <summary>Vigilante y señales de la sala. La cabeza dice la verdad; las luces pueden mentir.</summary>
    public class WatcherView : MonoBehaviour
    {
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int Emission = Shader.PropertyToID("_EmissionColor");
        static readonly Color[] Colors = { new Color(0.1f, 1f, 0.25f), new Color(1f, 0.6f, 0.05f), new Color(1f, 0.05f, 0.03f) };

        public Transform head;
        public Transform eye;
        public Light[] signalLights;
        public LineRenderer beam;

        Renderer[] strips;
        MaterialPropertyBlock block;
        float beamLeft;
        bool looking;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            // Todas las piezas con material de señal: ojo y tiras de los muros.
            strips = System.Array.FindAll(transform.parent.GetComponentsInChildren<Renderer>(true),
                r => System.Array.Exists(r.sharedMaterials, m => m != null && m.name == "M_Senal"));
            beam.enabled = false;
        }

        public void SetLooking(bool value, bool instant = false)
        {
            looking = value;
            if (instant) head.localRotation = Quaternion.Euler(0, value ? 0 : 180, 0);
        }

        public void Show(Signal signal)
        {
            Color color = Colors[(int)signal];
            block.SetColor(BaseColor, color);
            block.SetColor(Emission, color * 2.2f);
            foreach (var r in strips)
                for (int i = 0; i < r.sharedMaterials.Length; i++)
                    if (r.sharedMaterials[i].name == "M_Senal") r.SetPropertyBlock(block, i);
            foreach (var l in signalLights) l.color = color;
        }

        public void Shoot(Vector3 target)
        {
            beam.SetPosition(0, eye.position);
            beam.SetPosition(1, target);
            beam.enabled = true;
            beamLeft = 0.45f;
        }

        void Update()
        {
            // Gira en unos 0,6 s, dentro del aviso ámbar.
            head.localRotation = Quaternion.RotateTowards(head.localRotation, Quaternion.Euler(0, looking ? 0 : 180, 0), 300f * Time.deltaTime);
            if (beam.enabled && (beamLeft -= Time.deltaTime) <= 0f) beam.enabled = false;
        }
    }
}
