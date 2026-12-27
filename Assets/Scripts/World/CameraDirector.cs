using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace UltimoPiso
{
    /// <summary>Una sola cámara con tres modos: elevador, tercera persona y vista de control.</summary>
    [RequireComponent(typeof(Camera))]
    public class CameraDirector : MonoBehaviour
    {
        enum Mode { Fixed, Follow, Control }

        public Transform elevatorView;
        public float distance = 4f, height = 1.6f, sensitivity = 0.12f, panSpeed = 16f;

        Camera cam;
        Mode mode;
        Transform target;
        float yaw, pitch = 14f;
        Rect area;

        void Awake() { cam = GetComponent<Camera>(); }
        void OnDisable() { Lock(false); }

        public void ShowElevator() { Fix(elevatorView, 62f); }

        /// <summary>Vista aérea libre: WASD desplaza y la rueda acerca.</summary>
        public void ShowControl(Transform view, Rect limits)
        {
            Fix(view, 50f);
            mode = Mode.Control;
            area = limits;
        }

        public void Follow(Transform who, float startYaw)
        {
            mode = Mode.Follow;
            target = who;
            yaw = startYaw;
            pitch = 14f;
            cam.fieldOfView = 60f;
            Lock(true);
        }

        void Fix(Transform view, float fov)
        {
            mode = Mode.Fixed;
            transform.SetPositionAndRotation(view.position, view.rotation);
            cam.fieldOfView = fov;
            Lock(false);
        }

        static void Lock(bool on)
        {
            Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !on;
        }

        void LateUpdate()
        {
            if (mode == Mode.Control) Pan();
            if (mode != Mode.Follow || target == null) return;

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Lock(false);
            if (Mouse.current != null && Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 delta = Mouse.current.delta.ReadValue() * sensitivity;
                yaw += delta.x;
                pitch = Mathf.Clamp(pitch - delta.y, -15f, 60f);
            }
            else if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame
                && !(EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())) Lock(true);

            Quaternion look = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 pivot = target.position + Vector3.up * height;
            Vector3 back = look * Vector3.back;
            float free = distance;
            // Acercar la cámara si hay una pared detrás; ignora a los jugadores.
            foreach (var hit in Physics.SphereCastAll(pivot, 0.2f, back, distance))
                if (hit.distance > 0f && hit.collider.GetComponentInParent<PlayerActor>() == null)
                    free = Mathf.Min(free, hit.distance);
            transform.SetPositionAndRotation(pivot + back * free, look);
        }

        void Pan()
        {
            Vector3 p = transform.position;
            var keys = Keyboard.current;
            if (keys != null)
            {
                p.x += ((keys.dKey.isPressed ? 1 : 0) - (keys.aKey.isPressed ? 1 : 0)) * panSpeed * Time.deltaTime;
                p.z += ((keys.wKey.isPressed ? 1 : 0) - (keys.sKey.isPressed ? 1 : 0)) * panSpeed * Time.deltaTime;
            }
            if (Mouse.current != null) p += transform.forward * (Mathf.Clamp(Mouse.current.scroll.ReadValue().y, -1f, 1f) * 1.5f);
            transform.position = new Vector3(Mathf.Clamp(p.x, area.xMin, area.xMax), Mathf.Clamp(p.y, 8f, 24f), Mathf.Clamp(p.z, area.yMin, area.yMax));
        }
    }
}
