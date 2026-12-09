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

        [Header("冲刺")]
        public float dashDistance = 5.5f;
        public float dashDuration = 0.18f;
        public float dashCooldown = 1.6f;

        public Vector3 MoveDirection { get; private set; }
        public bool IsDashing => dashTimeLeft > 0f;
        /// <summary>冲刺冷却进度，0 表示可以冲刺。</summary>
        public float DashCooldown01 => dashCooldown > 0f ? Mathf.Clamp01(dashCooldownLeft / dashCooldown) : 0f;
        /// <summary>最后一次移动的方向，没在动时也保留，供武器朝前攻击用。</summary>
        public Vector3 FacingDirection { get; private set; } = Vector3.forward;

        Vector3 attackDirection;
        float attackFaceUntil;

        /// <summary>
        /// 出手攻击时转向攻击方向，保持一小会儿（边跑边打会侧身 / 回身出招），之后再转回移动方向。
        /// </summary>
        public void FaceAttack(Vector3 direction, float hold = 0.4f)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.001f) return;
            attackDirection = direction.normalized;
            attackFaceUntil = Time.time + hold;
            // 出手瞬间就基本转过去，不然动作和攻击方向对不上
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(attackDirection), 0.85f);
        }

        CharacterController controller;
        PlayerStats stats;
        Vector3 spawnPosition;
        float verticalVelocity;
        float dashTimeLeft, dashCooldownLeft, dashSpeed;
        Vector3 dashDirection;
        PlayerHealth health;
        TrailRenderer dashTrail;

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

            if (dashCooldownLeft > 0f) dashCooldownLeft -= Time.deltaTime;
            if (DashPressed() && dashCooldownLeft <= 0f && !IsDashing)
            {
                Dash(direction.sqrMagnitude > 0.001f ? direction : FacingDirection, dashDistance, dashDuration);
                dashCooldownLeft = dashCooldown;
            }

            verticalVelocity = controller.isGrounded ? -1f : verticalVelocity + Physics.gravity.y * Time.deltaTime;
            if (stats == null) stats = GetComponent<PlayerStats>();
            float speed = moveSpeed * (stats != null ? stats.MoveSpeedMultiplier : 1f);
            Vector3 motion = direction * speed;
            if (IsDashing)
            {
                dashTimeLeft -= Time.deltaTime;
                motion = dashDirection * dashSpeed;
                if (!IsDashing && dashTrail != null) dashTrail.emitting = false;
            }
            motion.y = verticalVelocity;
            controller.Move(motion * Time.deltaTime);
            // 被墓碑、树干、石头挡住：推出来（贴着障碍物滑过去）
            Vector3 here = transform.position, pushed = here;
            if (Obstacles.Resolve(ref pushed, 0.45f)) controller.Move(pushed - here);

            ClampToArena();

            if (Time.time < attackFaceUntil && !IsDashing)
            {
                // 攻击中：面朝攻击方向
                Quaternion attackRotation = Quaternion.LookRotation(attackDirection);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, attackRotation, turnSpeed * 2f * Time.deltaTime);
            }
            else if (direction.sqrMagnitude > 0.001f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(direction);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
            }
        }

        /// <summary>
        /// 朝 direction 快速位移 distance 米，期间无敌。冲刺键和游侠的后跳都用它。
        /// </summary>
        public void Dash(Vector3 direction, float distance, float duration, bool playAnimation = true)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.001f) direction = FacingDirection;
            dashDirection = direction.normalized;
            dashTimeLeft = Mathf.Max(0.05f, duration);
            dashSpeed = distance / dashTimeLeft;

            if (health == null) health = GetComponent<PlayerHealth>();
            if (health != null) health.GrantGrace(dashTimeLeft + 0.12f);

            if (dashTrail == null)
            {
                dashTrail = Vfx.AddTrail(gameObject, new Color(0.75f, 0.9f, 1f), 0.9f, 0.25f);
                dashTrail.emitting = false;
            }
            dashTrail.Clear();
            dashTrail.emitting = true;

            Vfx.Burst(transform.position, new Color(0.8f, 0.9f, 1f), 12, 4f, 0.2f, 0.3f);
            Sfx.Dash();
            if (playAnimation)
            {
                // 翻滚方向要和动作一致：转身朝向冲刺方向
                transform.rotation = Quaternion.LookRotation(dashDirection);
                var visual = GetComponent<PlayerVisual>();
                if (visual != null) visual.PlaySkill(PlayerVisual.Dash, duration + 0.1f);
            }
        }

        static bool DashPressed()
        {
            var k = Keyboard.current;
            var g = Gamepad.current;
            return (k != null && (k.spaceKey.wasPressedThisFrame || k.leftShiftKey.wasPressedThisFrame)) ||
                   (g != null && (g.buttonSouth.wasPressedThisFrame || g.rightShoulder.wasPressedThisFrame));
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
            float half = GameBootstrap.ArenaHalf;
            float x = Mathf.Clamp(p.x, -half, half);
            float z = Mathf.Clamp(p.z, -half, half);
            if (!Mathf.Approximately(x, p.x) || !Mathf.Approximately(z, p.z))
                Teleport(new Vector3(x, p.y, z));
        }

        /// <summary>瞬移到某处（盗贼影袭用）。</summary>
        public void TeleportTo(Vector3 position) => Teleport(position);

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
            dashTimeLeft = 0f;
            dashCooldownLeft = 0f;
            if (dashTrail != null) { dashTrail.emitting = false; dashTrail.Clear(); }
        }
    }
}
