using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 所有武器的共同部分：数据、等级、冷却、读取主角属性加成。
    /// 子类只需要实现 Fire()：「冷却好了以后怎么攻击」。
    /// 武器作为组件挂在主角身上，由 UpgradeManager 添加和升级。
    /// </summary>
    public abstract class WeaponBase : MonoBehaviour
    {
        public WeaponData Data { get; private set; }
        public int Level { get; private set; } = 1;
        public bool IsMaxLevel => Data != null && Level >= Data.MaxLevel;

        protected PlayerStats stats;
        protected PlayerController controller;
        PlayerVisual visual;

        /// <summary>出手时主角播放的攻击动作（PlayerVisual.Slash 等），null 表示不播（比如环绕飞斧）。</summary>
        protected virtual string AttackAnimation => null;
        float cooldownTimer;

        /// <summary>当前等级的数值。</summary>
        protected WeaponLevel Current => Data.GetLevel(Level);

        /// <summary>稀有/史诗/传说升级累计给这把武器的额外伤害（+0.15 = +15%）。</summary>
        public float BonusDamage { get; set; }

        protected float Damage => Current.damage * (1f + BonusDamage) * (stats != null ? stats.DamageMultiplier : 1f);
        protected float Cooldown => Current.cooldown * (stats != null ? stats.CooldownMultiplier : 1f);
        protected int Amount => Mathf.Max(1, Current.amount + (UsesAmountBonus && stats != null ? stats.ExtraAmount : 0));

        /// <summary>「多重卷轴」是否对这把武器生效。</summary>
        protected virtual bool UsesAmountBonus => true;

        protected static bool Playing => GameManager.Instance != null && GameManager.Instance.IsPlaying;

        /// <summary>武器发射点：主角脚下稍高一点。</summary>
        protected Vector3 Origin
        {
            get
            {
                Vector3 p = transform.position;
                p.y = 0.6f;
                return p;
            }
        }

        /// <summary>这次出手的攻击方向；子类在 Fire 里设置，出手后主角会转向它。</summary>
        protected Vector3 aimUsed;

        /// <summary>
        /// 自动瞄准：range 米内最近的敌人方向；附近没有敌人就用主角面朝的方向。近战武器用它，背后有怪也能回身砍。
        /// </summary>
        protected Vector3 AimDirection(float range)
        {
            var enemies = EnemyManager.Instance;
            Enemy target = enemies != null ? enemies.FindNearest(transform.position, range) : null;
            if (target == null) return Flat(Facing, Vector3.forward);
            return Flat(target.transform.position - transform.position, Facing);
        }

        /// <summary>主角面朝的方向（站着不动时保留最后一次移动的方向）。</summary>
        protected Vector3 Facing => controller != null ? controller.FacingDirection : transform.forward;

        public void Init(WeaponData data, int level)
        {
            Data = data;
            Level = Mathf.Clamp(level, 1, Mathf.Max(1, data.MaxLevel));
            stats = GetComponent<PlayerStats>();
            controller = GetComponent<PlayerController>();
            visual = GetComponent<PlayerVisual>();
            cooldownTimer = 0f;
            OnInit();
        }

        public void LevelUp()
        {
            if (IsMaxLevel) return;
            Level++;
            OnLevelChanged();
        }

        protected virtual void OnInit() { }
        protected virtual void OnLevelChanged() { }

        /// <summary>移除武器前调用，清掉它生成的子弹和特效。</summary>
        public virtual void Cleanup() { }

        protected virtual void Update()
        {
            if (Data == null || !Playing) return;

            cooldownTimer -= Time.deltaTime;
            if (cooldownTimer > 0f) return;

            // 没打出去（比如附近没有敌人）就稍后再试，不浪费冷却。
            aimUsed = Vector3.zero;
            if (Fire())
            {
                cooldownTimer = Cooldown;
                // 主角转向这次的攻击方向，动作和攻击方向一致
                if (controller != null && aimUsed.sqrMagnitude > 0.001f) controller.FaceAttack(aimUsed);
                if (visual != null && AttackAnimation != null) visual.PlayAttack(AttackAnimation);
            }
            else
            {
                cooldownTimer = 0.1f;
            }
        }

        /// <summary>冷却好了时调用。返回 true 表示这次攻击打出去了。</summary>
        protected abstract bool Fire();

        /// <summary>按数量把方向左右展开，用于多发子弹。</summary>
        protected static Vector3 Spread(Vector3 direction, int index, int count, float angleBetween)
        {
            float angle = angleBetween * (index - (count - 1) * 0.5f);
            return Quaternion.Euler(0f, angle, 0f) * direction;
        }

        protected static Vector3 Flat(Vector3 v, Vector3 fallback)
        {
            v.y = 0f;
            return v.sqrMagnitude > 0.0001f ? v.normalized : fallback;
        }
    }
}
