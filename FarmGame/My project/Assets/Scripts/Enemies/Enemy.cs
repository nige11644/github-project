using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 一只敌人的运行时状态和受击表现。它自己不写 Update，移动和攻击由 EnemyManager 统一处理，
    /// 这样几百只同屏也不卡。
    /// </summary>
    public class Enemy : MonoBehaviour
    {
        public EnemyData Data { get; private set; }
        public bool IsElite { get; private set; }
        public bool IsBoss => Data != null && Data.behavior == EnemyBehavior.Boss;

        public float MaxHealth { get; private set; }
        public float Health { get; private set; }
        public float MoveSpeed { get; private set; }
        public float ContactDamage { get; private set; }
        public int Experience { get; private set; }
        /// <summary>碰撞半径，用于互相推开、被打中、碰到主角。</summary>
        public float Radius { get; private set; }
        public bool IsAlive => Health > 0f;

        // 以下由 EnemyManager 使用。
        internal int listIndex = -1;
        internal object poolKey;
        internal Vector3 knockback;
        internal float actionTimer;   // 远程：下次射击；Boss：下次冲锋
        internal float dashUntil;
        internal Vector3 dashDirection;

        float flashUntil;
        Renderer[] renderers;
        MaterialPropertyBlock block;
        Animator animator;
        bool hasTint;
        Color tint = Color.white;

        static readonly Color FlashColor = new Color(1f, 0.35f, 0.35f);
        static readonly int CastHash = Animator.StringToHash("Cast");
        static readonly int DashHash = Animator.StringToHash("Dash");
        static readonly int WalkHash = Animator.StringToHash("Walk");
        static readonly int AttackHash = Animator.StringToHash("Attack");
        static readonly int SmashHash = Animator.StringToHash("Smash");
        float nextAttackTime;

        void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>();
            block = new MaterialPropertyBlock();
            animator = GetComponentInChildren<Animator>();
            if (animator != null)
            {
                animator.cullingMode = AnimatorCullingMode.CullCompletely;
                var library = ModelLibrary.Load();
                if (library != null && library.skeletonController != null)
                    animator.runtimeAnimatorController = library.skeletonController;
            }
        }

        /// <summary>给模型整体染一层颜色（精英怪用金色），null 表示不染色。</summary>
        public void SetTint(Color? color)
        {
            hasTint = color.HasValue;
            tint = color ?? Color.white;
            SetFlash(false);
        }

        // ---------- 动画（有 KayKit 模型时才有效） ----------

        internal void PlayWalk()
        {
            if (animator == null) return;
            animator.Play(WalkHash, 0, Random.value); // 随机起始帧，避免整群同步走路
            nextAttackTime = 0f;
            animator.SetBool(DashHash, false);
        }

        internal void PlayCast()
        {
            if (animator != null) animator.SetTrigger(CastHash);
        }

        /// <summary>贴近主角时挥一下武器。每只骷髅约 1.2 秒最多一次，骷髅王用双手重劈。</summary>
        internal void PlayAttack(float now)
        {
            if (animator == null || now < nextAttackTime || animator.layerCount < 2) return;
            nextAttackTime = now + Random.Range(1.0f, 1.4f);
            animator.SetTrigger(IsBoss ? SmashHash : AttackHash);
        }

        internal void SetDashing(bool dashing)
        {
            if (animator != null) animator.SetBool(DashHash, dashing);
        }

        public void Setup(EnemyData data, bool elite, float health, float speed, float damage, int experience, float radius)
        {
            Data = data;
            IsElite = elite;
            MaxHealth = health;
            Health = health;
            MoveSpeed = speed;
            ContactDamage = damage;
            Experience = experience;
            Radius = radius;
            knockback = Vector3.zero;
            actionTimer = data != null && data.behavior == EnemyBehavior.Boss ? data.dashInterval : Random.Range(0.5f, 1.5f);
            dashUntil = 0f;
            SetFlash(false);
        }

        /// <param name="pushDirection">击退方向，一般是攻击的方向。</param>
        /// <param name="pushForce">击退力度，0 表示不击退。精英和 Boss 不太吃击退。</param>
        public void TakeDamage(float amount, Vector3 pushDirection, float pushForce)
        {
            if (!IsAlive) return;

            Health -= amount;
            SetFlash(true);
            DamageNumbers.Add(transform.position, amount);
            Vfx.HitSpark(transform.position + Vector3.up * Mathf.Max(0.6f, Radius * 1.4f));
            Sfx.Hit();

            Push(pushDirection, pushForce);

            if (!IsAlive && EnemyManager.Instance != null)
                EnemyManager.Instance.Kill(this);
        }

        /// <summary>只击退不造成伤害（升级冲击波用）。精英和 Boss 不太吃击退。</summary>
        public void Push(Vector3 direction, float force)
        {
            float resistance = IsBoss ? 0.05f : IsElite ? 0.3f : 1f;
            direction.y = 0f;
            if (force > 0f && direction.sqrMagnitude > 0.0001f)
                knockback += direction.normalized * force * resistance;
        }

        /// <summary>每帧由 EnemyManager 调用，处理闪白结束等计时。</summary>
        internal void Tick()
        {
            if (flashUntil > 0f && Time.time >= flashUntil) SetFlash(false);
        }

        void SetFlash(bool on)
        {
            flashUntil = on ? Time.time + 0.1f : 0f;
            if (renderers == null) return;
            foreach (var r in renderers)
            {
                if (on || hasTint)
                {
                    block.Clear();
                    block.SetColor(ShaderIds.BaseColor, on ? FlashColor : tint);
                    r.SetPropertyBlock(block);
                }
                else
                {
                    r.SetPropertyBlock(null);
                }
            }
        }
    }
}
