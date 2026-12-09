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
        internal float windupUntil;   // Charger：蓄力结束时间
        internal float fuseAt;        // Exploder：自爆时间（0 = 还没点燃）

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

        // 减速
        internal float slowUntil;
        internal float slowFactor = 1f;
        bool slowedTintApplied;
        bool savedHasTint;
        Color savedTint;

        // 受击时模型一缩一弹
        Transform visual;
        Vector3 visualScale;
        Vector3 visualPosition;

        // 从地里钻出来
        static readonly int SpawnHash = Animator.StringToHash("Spawn");
        float emergeStart, emergeTime, emergeDepth;
        /// <summary>正在从地里钻出来：不能移动、不能攻击。</summary>
        public bool IsEmerging => Time.time < emergeStart + emergeTime;
        float punchUntil;
        const float PunchTime = 0.12f;

        void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>();
            block = new MaterialPropertyBlock();
            if (transform.childCount > 0)
            {
                visual = transform.GetChild(0);
                visualScale = visual.localScale;
                visualPosition = visual.localPosition;
            }
            animator = GetComponentInChildren<Animator>();
            if (animator != null)
            {
                animator.cullingMode = AnimatorCullingMode.CullCompletely;
                // 模型自己带了控制器（Quaternius 怪物、Boss）就用自己的；只有没有的才套骷髅通用控制器。
                // 以前不管三七二十一都套骷髅的，怪物骨骼对不上，走路、攻击、施法动作全没了。
                var library = ModelLibrary.Load();
                if (animator.runtimeAnimatorController == null && library != null && library.skeletonController != null)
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

        /// <summary>
        /// 从地里钻出来：模型从地下升上来，有爬出动作就播爬出动作；泥土飞溅、扬尘、地上留一个坑。
        /// 精英和 Boss 钻得更慢、动静更大。
        /// </summary>
        internal void Emerge()
        {
            emergeStart = Time.time;
            emergeTime = IsBoss ? 1.6f : IsElite ? 1.1f : 0.8f;
            bool hasClip = animator != null && animator.runtimeAnimatorController != null && animator.HasState(0, SpawnHash);
            // 爬出动作本身就是从地上爬起来，不再额外下沉；没有爬出动作时只沉半个身子（冒出来的效果）
            float height = Mathf.Max(1.2f, Radius * 3.2f);
            emergeDepth = hasClip ? 0f : height * 0.45f;

            if (hasClip)
            {
                animator.Play(SpawnHash, 0, 0f);
                animator.SetBool(DashHash, false);
                animator.speed = 1f;
            }
            else
            {
                PlayWalk();
            }
            if (visual != null) visual.localPosition = visualPosition + Vector3.down * emergeDepth;

            Vector3 at = transform.position;
            float size = Mathf.Max(0.8f, Radius * 2.2f);
            Color dirt = new Color(0.42f, 0.34f, 0.28f);
            Vfx.Debris(at, dirt, IsBoss ? 30 : IsElite ? 14 : 6, IsBoss ? 6f : 3.5f);
            Vfx.Smoke(at, IsBoss ? 10 : IsElite ? 5 : 2, new Color(0.45f, 0.4f, 0.36f, 0.5f), size * 0.6f);
            Vfx.Scorch(at, size, new Color(0.08f, 0.06f, 0.05f, 0.75f), 4f);
            Sfx.Emerge();
            if (IsBoss) CameraFollow.Shake(0.5f, 0.6f);
            else if (IsElite) CameraFollow.Shake(0.15f, 0.25f);
        }

        internal void PlayWalk()
        {
            if (animator == null) return;
            animator.Play(WalkHash, 0, Random.value); // 随机起始帧，避免整群同步走路
            nextAttackTime = 0f;
            animator.SetBool(DashHash, false);
            animator.speed = 1f;
        }

        /// <summary>双手重劈（Boss 招式用，不受普通攻击冷却限制）。</summary>
        internal void PlaySmash()
        {
            if (animator != null && animator.layerCount >= 2) animator.SetTrigger(SmashHash);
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

        /// <summary>减速到 factor 倍速度，持续 seconds 秒。会冒冰蓝色的光点。</summary>
        public void Slow(float factor, float seconds)
        {
            slowFactor = Mathf.Clamp(factor, 0.1f, 1f);
            slowUntil = Mathf.Max(slowUntil, Time.time + seconds);
            if (!slowedTintApplied)
            {
                // 记住原来的颜色（精英是金色），减速结束后还原。
                savedHasTint = hasTint;
                savedTint = tint;
                slowedTintApplied = true;
                SetTint(new Color(0.6f, 0.85f, 1f));
            }
        }

        void RestoreTintAfterSlow()
        {
            if (!slowedTintApplied) return;
            slowedTintApplied = false;
            SetTint(savedHasTint ? savedTint : (Color?)null);
        }

        /// <summary>
        /// 冲刺动作。直接切到 Dash 状态（不等过渡条件，施法、挥砍中途也能切），
        /// 并把动画加速，跑步动作才跟得上冲刺的速度，不会像在地上滑。
        /// </summary>
        internal void SetDashing(bool dashing, float animSpeed = 1f)
        {
            if (animator == null) return;
            // 冲锋怪每帧都会调 SetDashing(false)：状态没变就什么都不做，免得每帧重置走路动画
            if (animator.GetBool(DashHash) == dashing) return;
            animator.SetBool(DashHash, dashing);
            if (dashing && animator.HasState(0, DashHash)) animator.CrossFadeInFixedTime(DashHash, 0.08f, 0);
            else if (!dashing && animator.HasState(0, WalkHash)) animator.CrossFadeInFixedTime(WalkHash, 0.15f, 0);
            animator.speed = dashing ? animSpeed : 1f;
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
            actionTimer = data == null ? 1f
                : data.behavior == EnemyBehavior.Boss ? data.dashInterval
                : data.behavior == EnemyBehavior.Charger ? data.dashInterval * Random.Range(0.4f, 0.8f)
                : data.behavior == EnemyBehavior.Summoner ? data.shootInterval * 0.5f
                : Random.Range(0.5f, 1.5f);
            dashUntil = 0f;
            windupUntil = 0f;
            fuseAt = 0f;
            RestoreTintAfterSlow();
            slowUntil = 0f;
            slowFactor = 1f;
            punchUntil = 0f;
            if (visual != null) visual.localScale = visualScale;
            SetFlash(false);
        }

        /// <param name="pushDirection">击退方向，一般是攻击的方向。</param>
        /// <param name="pushForce">击退力度，0 表示不击退。精英和 Boss 不太吃击退。</param>
        /// <param name="source">伤害来源（武器/技能/道具名），用于结算界面的伤害统计。</param>
        public void TakeDamage(float amount, Vector3 pushDirection, float pushForce, string source = null)
        {
            if (!IsAlive) return;

            amount = Crit.Roll(amount, out int critTier);
            DamageStats.Record(source, Mathf.Min(amount, Health));
            Health -= amount;
            SetFlash(true);
            punchUntil = Time.time + PunchTime;
            DamageNumbers.Add(transform.position, amount, critTier);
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
            if (Data != null) resistance *= 1f - Data.knockbackResistance;
            direction.y = 0f;
            // force 为负时是往反方向拽（骑士天赋「漩涡」）
            if (Mathf.Abs(force) > 0f && direction.sqrMagnitude > 0.0001f)
                knockback += direction.normalized * force * resistance;
        }

        /// <summary>每帧由 EnemyManager 调用，处理闪白结束等计时。</summary>
        internal void Tick()
        {
            if (flashUntil > 0f && Time.time >= flashUntil) SetFlash(false);

            if (visual != null && emergeDepth > 0f)
            {
                float t = Mathf.Clamp01((Time.time - emergeStart) / Mathf.Max(0.01f, emergeTime));
                float eased = 1f - (1f - t) * (1f - t);
                visual.localPosition = visualPosition + Vector3.down * emergeDepth * (1f - eased);
                if (t >= 1f) { emergeDepth = 0f; visual.localPosition = visualPosition; }
            }

            if (visual != null && punchUntil > 0f)
            {
                float t = 1f - Mathf.Clamp01((punchUntil - Time.time) / PunchTime);
                // 先压扁变宽，再弹回原样
                float squash = Mathf.Sin(t * Mathf.PI) * 0.22f;
                visual.localScale = Vector3.Scale(visualScale, new Vector3(1f + squash, 1f - squash, 1f + squash));
                if (t >= 1f) { punchUntil = 0f; visual.localScale = visualScale; }
            }

            if (slowUntil > 0f && Time.time >= slowUntil)
            {
                slowUntil = 0f;
                slowFactor = 1f;
                RestoreTintAfterSlow();
            }
        }

        /// <summary>闪一下白（自爆骷髅引信、冲锋蓄力时用）。</summary>
        internal void Blink() => SetFlash(true);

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
