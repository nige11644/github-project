using UnityEngine;
using UnityEngine.InputSystem;

namespace CuteSurvivors
{
    /// <summary>
    /// 主角移动：WASD / 方向键 / 手柄左摇杆。方向跟着镜头走，角色转向移动方向。
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public float moveSpeed = 5f;
        [Tooltip("转身速度，度/秒")]
        public float turnSpeed = 720f;
        [Tooltip("活动范围半边长，超出就挡住")]
        public float arenaHalfSize = 95f;

        public Vector3 MoveDirection { get; private set; }
        /// <summary>最后一次移动的方向，没在动时也保留，供武器朝前攻击用。</summary>
        public Vector3 FacingDirection { get; private set; } = Vector3.forward;

        CharacterController controller;
        PlayerStats stats;
        Vector3 spawnPosition;
        float verticalVelocity;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            spawnPosition = transform.position;
        }

        void OnEnable() => GameManager.Restarted += OnRestarted;
        void OnDisable() => GameManager.Restarted -= OnRestarted;

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm != null && !gm.IsPlaying)
            {
                MoveDirection = Vector3.zero;
                return;
            }

            Vector3 direction = ToWorldDirection(ReadInput());
            MoveDirection = direction;
            if (direction.sqrMagnitude > 0.001f) FacingDirection = direction.normalized;

            verticalVelocity = controller.isGrounded ? -1f : verticalVelocity + Physics.gravity.y * Time.deltaTime;
            if (stats == null) stats = GetComponent<PlayerStats>();
            float speed = moveSpeed * (stats != null ? stats.MoveSpeedMultiplier : 1f);
            Vector3 motion = direction * speed;
            motion.y = verticalVelocity;
            controller.Move(motion * Time.deltaTime);

            ClampToArena();

            if (direction.sqrMagnitude > 0.001f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(direction);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
            }
        }

        static Vector2 ReadInput()
        {
            Vector2 input = Vector2.zero;
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) input.y += 1f;
                if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) input.y -= 1f;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) input.x += 1f;
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) input.x -= 1f;
            }

            var gamepad = Gamepad.current;
            if (gamepad != null)
            {
                Vector2 stick = gamepad.leftStick.ReadValue();
                if (stick.sqrMagnitude > input.sqrMagnitude) input = stick;
            }

            return Vector2.ClampMagnitude(input, 1f);
        }

        static Vector3 ToWorldDirection(Vector2 input)
        {
            Camera cam = Camera.main;
            if (cam == null) return new Vector3(input.x, 0f, input.y);

            Vector3 forward = cam.transform.forward;
            forward.y = 0f;
            forward.Normalize();
            Vector3 right = cam.transform.right;
            right.y = 0f;
            right.Normalize();
            return forward * input.y + right * input.x;
        }

        void ClampToArena()
        {
            Vector3 p = transform.position;
            float x = Mathf.Clamp(p.x, -arenaHalfSize, arenaHalfSize);
            float z = Mathf.Clamp(p.z, -arenaHalfSize, arenaHalfSize);
            if (!Mathf.Approximately(x, p.x) || !Mathf.Approximately(z, p.z))
                Teleport(new Vector3(x, p.y, z));
        }

        void Teleport(Vector3 position)
        {
            // CharacterController 开着时直接改 position 会被覆盖，先关再开。
            controller.enabled = false;
            transform.position = position;
            controller.enabled = true;
        }

        void OnRestarted()
        {
            Teleport(spawnPosition);
            transform.rotation = Quaternion.identity;
            FacingDirection = Vector3.forward;
            verticalVelocity = 0f;
        }
    }
}
