using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 一只敌人的数据和受击表现。它自己不写 Update，移动由 EnemyManager 统一处理，
    /// 这样几百只同屏也不卡。
    /// </summary>
    public class Enemy : MonoBehaviour
    {
        public float maxHealth = 10f;
        public float moveSpeed = 2f;
        public float contactDamage = 5f;
        [Tooltip("碰撞半径，用于互相推开、被子弹打中、碰到主角")]
        public float radius = 0.5f;
        [Tooltip("死亡时掉落的经验")]
        public int experience = 1;

        public float Health { get; private set; }
        public bool IsAlive => Health > 0f;

        /// <summary>在 EnemyManager 活动列表里的下标，用来 O(1) 移除。</summary>
        internal int listIndex = -1;
        internal Vector3 knockback;

        float flashUntil;
        Renderer[] renderers;
        MaterialPropertyBlock block;

        void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>();
            block = new MaterialPropertyBlock();
        }

        public void ResetEnemy(float health, float speed, float damage, int experience)
        {
            this.experience = experience;
            maxHealth = health;
            Health = health;
            moveSpeed = speed;
            contactDamage = damage;
            knockback = Vector3.zero;
            SetFlash(false);
        }

        /// <param name="pushDirection">击退方向，一般是子弹飞行方向。</param>
        /// <param name="pushForce">击退力度，0 表示不击退。</param>
        public void TakeDamage(float amount, Vector3 pushDirection, float pushForce)
        {
            if (!IsAlive) return;

            Health -= amount;
            SetFlash(true);

            pushDirection.y = 0f;
            if (pushForce > 0f && pushDirection.sqrMagnitude > 0.0001f)
                knockback += pushDirection.normalized * pushForce;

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
