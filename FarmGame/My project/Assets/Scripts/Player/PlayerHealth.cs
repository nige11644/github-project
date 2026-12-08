using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 主角生命：受伤后短暂无敌并闪白，归零时通知 GameManager。
    /// </summary>
    public class PlayerHealth : MonoBehaviour
    {
        public float maxHealth = 100f;
        [Tooltip("受伤后的无敌时间，秒")]
        public float invulnerableTime = 0.5f;

        [Tooltip("护甲减伤后，每次至少受到多少伤害")]
        public float minDamage = 1f;

        /// <summary>受到伤害时触发（播受击动画等）。</summary>
        public event System.Action Damaged;
        /// <summary>生命归零时触发（播倒下动画等）。</summary>
        public event System.Action Died;

        public float Current { get; private set; }
        public bool IsDead => Current <= 0f;

        float invulnerableUntil;
        float graceUntil;

        /// <summary>闪避无敌：这段时间不受伤害，但不闪烁（冲刺、技能用）。</summary>
        public void GrantGrace(float seconds) => graceUntil = Mathf.Max(graceUntil, Time.time + seconds);
        public bool InGrace => Time.time < graceUntil;
        PlayerStats stats;
        Renderer[] renderers;
        MaterialPropertyBlock block;
        bool flashing;

        float baseMaxHealth;

        void Awake()
        {
            baseMaxHealth = maxHealth;
            Current = maxHealth;
            renderers = GetComponentsInChildren<Renderer>();
            block = new MaterialPropertyBlock();
        }

        void OnEnable() => GameManager.Restarted += OnRestarted;
        void OnDisable() => GameManager.Restarted -= OnRestarted;

        public void TakeDamage(float amount)
        {
            if (IsDead || Time.time < invulnerableUntil || Time.time < graceUntil) return;

            if (stats == null) stats = GetComponent<PlayerStats>();
            float armor = stats != null ? stats.Armor : 0f;
            amount = Mathf.Max(minDamage, amount - armor);

            Current = Mathf.Max(0f, Current - amount);
            invulnerableUntil = Time.time + invulnerableTime;

            CameraFollow.Shake(0.25f, 0.18f);
            HitStop.Do(0.06f);
            HUD.FlashHurt();
            Sfx.Hurt();
            if (IsDead) Died?.Invoke();
            else Damaged?.Invoke();

            if (IsDead && GameManager.Instance != null)
                GameManager.Instance.OnPlayerDied();
        }

        /// <summary>按生命加成（角色 + 局外强化）设置上限并回满，选角时调用。</summary>
        public void ApplyHealthBonus(float bonus)
        {
            maxHealth = baseMaxHealth * (1f + bonus);
            Current = maxHealth;
        }

        /// <summary>换了模型后重新收集要闪红的渲染器。</summary>
        public void RefreshRenderers() => renderers = GetComponentsInChildren<Renderer>();

        public void Heal(float amount)
        {
            if (IsDead) return;
            Current = Mathf.Min(maxHealth, Current + amount);
        }

        void Update()
        {
            // 无敌期间每 0.05 秒闪一下白。
            bool shouldFlash = Time.time < invulnerableUntil && Mathf.Repeat(Time.time * 20f, 2f) < 1f;
            if (shouldFlash == flashing) return;
            flashing = shouldFlash;

            foreach (var r in renderers)
            {
                if (flashing)
                {
                    block.Clear();
                    block.SetColor(ShaderIds.BaseColor, new Color(1f, 0.35f, 0.35f));
                    r.SetPropertyBlock(block);
                }
                else
                {
                    r.SetPropertyBlock(null);
                }
            }
        }

        void OnRestarted()
        {
            Current = maxHealth;
            invulnerableUntil = 0f;
            graceUntil = 0f;
        }
    }
}
