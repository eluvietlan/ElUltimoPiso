using UnityEngine;
using UnityEngine.InputSystem;

namespace UltimoPiso
{
    /// <summary>Lo único que un jugador, humano o bot, puede pedir. En red viajará al servidor.</summary>
    public struct PlayerCommand
    {
        public Vector3 Move; // dirección en el mundo, longitud máxima 1
        public bool Jump;
        public bool Push;
    }

    public interface ICommandSource
    {
        PlayerCommand Read(PlayerActor self);
    }

    public class HumanCommands : ICommandSource
    {
        readonly Transform view;
        public HumanCommands(Transform view) { this.view = view; }

        public PlayerCommand Read(PlayerActor self)
        {
            var command = new PlayerCommand();
            var keys = Keyboard.current;
            if (keys == null) return command;

            float x = (keys.dKey.isPressed ? 1 : 0) - (keys.aKey.isPressed ? 1 : 0);
            float z = (keys.wKey.isPressed ? 1 : 0) - (keys.sKey.isPressed ? 1 : 0);
            Vector3 forward = Vector3.ProjectOnPlane(view.forward, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            command.Move = Vector3.ClampMagnitude(right * x + forward * z, 1f);
            command.Jump = keys.spaceKey.wasPressedThisFrame;
            command.Push = keys.eKey.wasPressedThisFrame
                // Con el cursor libre, el clic es para la interfaz.
                || (Cursor.lockState == CursorLockMode.Locked && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
            return command;
        }
    }

    /// <summary>Órdenes que llegan por la red. Sin noticias durante medio segundo, el jugador se detiene.</summary>
    public class RemoteCommands : ICommandSource
    {
        Vector3 move;
        float heardAt = -1f;
        int jumps, pushes;
        bool jump, push, started;

        /// <summary>Saltos y empujones viajan como contadores: perder un envío no pierde la pulsación.</summary>
        public void Receive(Vector3 direction, int jumpCount, int pushCount)
        {
            bool valid = float.IsFinite(direction.x) && float.IsFinite(direction.z);
            move = valid ? Vector3.ClampMagnitude(new Vector3(direction.x, 0f, direction.z), 1f) : Vector3.zero;
            heardAt = Time.unscaledTime;
            if (started)
            {
                jump |= jumpCount != jumps;
                push |= pushCount != pushes;
            }
            started = true;
            jumps = jumpCount;
            pushes = pushCount;
        }

        public PlayerCommand Read(PlayerActor self)
        {
            var command = new PlayerCommand { Jump = jump, Push = push };
            jump = push = false;
            if (Time.unscaledTime - heardAt < 0.5f) command.Move = move;
            return command;
        }
    }

    /// <summary>Bot de prueba: camina hacia un objetivo con velocidad y errores propios.</summary>
    public class BotCommands : ICommandSource
    {
        readonly float skill = Random.Range(0.65f, 1f);
        readonly float phase = Random.Range(0f, 10f);
        float nextJump = Random.Range(1f, 4f);

        public PlayerCommand Read(PlayerActor self)
        {
            var command = new PlayerCommand();
            if (!self.Goal.HasValue) return command;

            Vector3 to = Vector3.ProjectOnPlane(self.Goal.Value - self.transform.position, Vector3.up);
            if (to.magnitude < 0.4f) return command;
            Vector3 side = Vector3.Cross(Vector3.up, to.normalized) * (Mathf.Sin(Time.time * 1.7f + phase) * (self.Careful ? 0f : 0.35f));
            command.Move = (to.normalized + side).normalized * skill;

            if (self.JumpHint)
            {
                self.JumpHint = false;
                command.Jump = true;
            }
            if (self.Careful) return command;
            nextJump -= Time.deltaTime;
            if (nextJump <= 0f)
            {
                command.Jump = true;
                nextJump = Random.Range(2f, 5f);
            }
            return command;
        }
    }
}
