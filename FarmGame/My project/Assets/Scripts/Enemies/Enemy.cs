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

        void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>();
            block = new MaterialPropertyBlock();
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

            float resistance = IsBoss ? 0.05f : IsElite ? 0.3f : 1f;
            pushDirection.y = 0f;
            if (pushForce > 0f && pushDirection.sqrMagnitude > 0.0001f)
                knockback += pushDirection.normalized * pushForce * resistance;

            if (!IsAlive && EnemyManager.Instance != null)
                EnemyManager.Instance.Kill(this);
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
                if (on)
                {
                    block.Clear();
                    block.SetColor(ShaderIds.BaseColor, Color.white);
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
