using System.Collections.Generic;
using UnityEngine;

namespace UltimoPiso
{
    /// <summary>Cuerpo de un jugador: aplica sus órdenes, se mueve, empuja y se anima.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerActor : MonoBehaviour
    {
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        public float speed = 5.5f;
        public float acceleration = 45f;
        public float jumpSpeed = 6.5f;
        public float gravity = 18f;
        public float pushRange = 1.3f;
        public float pushForce = 7f;
        public float pushCooldown = 0.8f;

        CharacterController body;
        Transform armL, armR, legL, legR, torso, head;
        Vector3 run, knock, carried;
        float fall, stride, pushLeft, pushPose, slipLeft, slowLeft, lying, pace;
        bool onGround = true;

        public int Id { get; private set; }
        public ICommandSource Source { get; set; }
        /// <summary>Destino de los bots.</summary>
        public Vector3? Goal { get; set; }
        public bool Frozen { get; set; }
        /// <summary>Derribado: queda tumbado hasta que se le recoloca.</summary>
        public bool Down { get; set; }
        /// <summary>Un bot cuidadoso no se desvía ni salta porque sí.</summary>
        public bool Careful { get; set; }
        /// <summary>Un piso pide a su bot que salte.</summary>
        public bool JumpHint { get; set; }
        public float SpeedScale { get; set; } = 1f;
        public bool Grounded => onGround;
        /// <summary>Copia en un cliente: la mueve la red, no la física.</summary>
        public bool Puppet { get; private set; }
        /// <summary>Velocidad horizontal real, incluidos empujones y resbalones.</summary>
        public float GroundSpeed => new Vector2(body.velocity.x, body.velocity.z).magnitude;

        void Awake() { body = GetComponent<CharacterController>(); }

        public void Setup(int id, Color color, ICommandSource source)
        {
            Id = id;
            Source = source;
            foreach (var t in GetComponentsInChildren<Transform>())
            {
                switch (t.name)
                {
                    case "Brazo_Izq": armL = t; break;
                    case "Brazo_Der": armR = t; break;
                    case "Pierna_Izq": legL = t; break;
                    case "Pierna_Der": legR = t; break;
                    case "Torso": torso = t; break;
                    case "Cabeza": head = t; break;
                }
            }
            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColor, color);
            foreach (var r in GetComponentsInChildren<Renderer>())
                for (int i = 0; i < r.sharedMaterials.Length; i++)
                    if (r.sharedMaterials[i].name == "M_Traje") r.SetPropertyBlock(block, i);
        }

        public void Place(Vector3 position, Quaternion rotation)
        {
            // CharacterController ignora los cambios de transform mientras está activo.
            body.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            body.enabled = true;
            run = knock = Vector3.zero;
            fall = 0f;
            Goal = null;
            Down = false;
            carried = Vector3.zero;
            slipLeft = slowLeft = lying = 0f;
            Careful = JumpHint = false;
            SpeedScale = 1f;
            transform.GetChild(0).localRotation = Quaternion.identity;
        }

        /// <summary>Pierde agarre durante un momento: le cuesta arrancar, girar y frenar.</summary>
        public void Slip(float seconds) { slipLeft = Mathf.Max(slipLeft, seconds); }

        /// <summary>Camina a menos de la mitad durante un momento.</summary>
        public void Slow(float seconds) { slowLeft = Mathf.Max(slowLeft, seconds); }

        /// <summary>Arrastre de este fotograma: viento, rodillos.</summary>
        public void Carry(Vector3 velocity) { carried += velocity; }

        public void Hit(Vector3 velocity) { knock += velocity; }

        // ---------- Red ----------

        public void SetPuppet(bool value)
        {
            Puppet = value;
            body.enabled = !value;
        }

        public PlayerPose Pose => new PlayerPose
        {
            Visible = gameObject.activeSelf, Position = transform.position, Yaw = transform.eulerAngles.y,
            Pace = pace, Ground = onGround, Down = Down, Push = pushPose,
        };

        public void Apply(PlayerPose pose)
        {
            if (gameObject.activeSelf != pose.Visible) gameObject.SetActive(pose.Visible);
            transform.SetPositionAndRotation(pose.Position, Quaternion.Euler(0, pose.Yaw, 0));
            pace = pose.Pace;
            onGround = pose.Ground;
            Down = pose.Down;
            if (pose.Push > pushPose + 0.3f) pushPose = pose.Push;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (Puppet) { Animate(dt); return; }
            var command = Frozen || Source == null ? default : Source.Read(this);
            bool grounded = body.isGrounded;

            onGround = grounded;
            slipLeft -= dt;
            slowLeft -= dt;
            float grip = slipLeft > 0f ? 0.08f : 1f;
            run = Vector3.MoveTowards(run, command.Move * (speed * SpeedScale * (slowLeft > 0f ? 0.4f : 1f)), acceleration * grip * dt);
            knock = Vector3.MoveTowards(knock, Vector3.zero, 14f * dt);
            if (grounded && fall < 0f) fall = -2f;
            if (grounded && command.Jump) fall = jumpSpeed;
            fall -= gravity * dt;
            body.Move((run + knock + carried + Vector3.up * fall) * dt);
            carried = Vector3.zero;

            if (command.Move.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(command.Move), 720f * dt);

            pushLeft -= dt;
            if (command.Push && pushLeft <= 0f) Push();
            pace = Mathf.Min(1.2f, run.magnitude / speed);
            Animate(dt);
        }

        void Push()
        {
            pushLeft = pushCooldown;
            pushPose = 1f;
            var pushed = new HashSet<PlayerActor>();
            foreach (var hit in Physics.OverlapSphere(transform.position + Vector3.up + transform.forward * 0.6f, pushRange * 0.6f))
            {
                var other = hit.GetComponentInParent<PlayerActor>();
                if (other != null && other != this && pushed.Add(other)) other.Hit(transform.forward * pushForce);
            }
        }

        void Animate(float dt)
        {
            lying = Mathf.MoveTowards(lying, Down ? 1f : 0f, dt * 3f);
            transform.GetChild(0).localRotation = Quaternion.Euler(-88f * lying, 0, 0);
            stride += pace * 11f * dt;
            float swing = onGround ? Mathf.Sin(stride) * 38f * pace : 28f;
            pushPose = Mathf.MoveTowards(pushPose, 0f, dt * 4f);
            float reach = -85f * pushPose;

            legL.localRotation = Quaternion.Euler(swing, 0, 0);
            legR.localRotation = Quaternion.Euler(-swing, 0, 0);
            armL.localRotation = Quaternion.Euler(-swing * 0.8f + reach, 0, 4f);
            armR.localRotation = Quaternion.Euler(swing * 0.8f + reach, 0, -4f);
            torso.localRotation = Quaternion.Euler(pace * 7f, 0, 0);
            float breathe = Mathf.Sin(Time.time * 2f + Id) * 2f * (1f - pace);
            head.localRotation = Quaternion.Euler(breathe, 0, 0);
        }
    }
}
