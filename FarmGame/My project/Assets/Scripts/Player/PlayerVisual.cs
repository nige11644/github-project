using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 驱动主角模型的动画：移动时跑、停下时待机、受伤播受击、倒下播死亡。
    /// 只有用 KayKit 模型时才有 Animator，用几何体原型时这个脚本什么都不做。
    /// </summary>
    public class PlayerVisual : MonoBehaviour
    {
        static readonly int SpeedHash = Animator.StringToHash("Speed");
        static readonly int HitHash = Animator.StringToHash("Hit");
        static readonly int DieHash = Animator.StringToHash("Die");
        static readonly int IdleHash = Animator.StringToHash("Idle");

        // 攻击动作名（也是动画控制器里的触发器名），由各武器在出手时传进来。
        public const string Slash = "Slash";
        public const string Shoot = "Shoot";
        public const string Raise = "Raise";
        public const string Throw = "Throw";

        /// <summary>两次攻击动作之间至少隔多久，避免多把武器同时出手时动作抽搐。</summary>
        const float AttackInterval = 0.45f;
        float nextAttackTime;
        float attackEndTime;
        float attackWeight;

        Animator animator;
        PlayerController controller;
        PlayerHealth health;
        bool dead;

        void Start()
        {
            animator = GetComponentInChildren<Animator>();
            controller = GetComponent<PlayerController>();
            health = GetComponent<PlayerHealth>();
            if (health != null)
            {
                health.Damaged += OnDamaged;
                health.Died += OnDied;
            }
        }

        void OnDestroy()
        {
            if (health != null)
            {
                health.Damaged -= OnDamaged;
                health.Died -= OnDied;
            }
        }

        void OnEnable() => GameManager.Restarted += OnRestarted;
        void OnDisable() => GameManager.Restarted -= OnRestarted;

        /// <summary>按角色换模型：有 KayKit 模型就换成 hero_角色id，否则给几何体换颜色。</summary>
        public void SetCharacter(CharacterData character)
        {
            if (character == null) return;
            var library = ModelLibrary.Load();
            var entry = library != null ? library.Find("hero_" + character.id) : null;

            if (entry != null)
            {
                Transform old = transform.Find("Model");
                if (old != null) DestroyImmediate(old.gameObject); // 立刻删，避免下面收集渲染器时把旧模型也算进去
                var model = ModelLibrary.Spawn(entry, transform);
                model.name = "Model";
                model.transform.localPosition = new Vector3(0f, -1f, 0f);
                animator = model.GetComponentInChildren<Animator>();
                if (animator != null && library.heroController != null)
                    animator.runtimeAnimatorController = library.heroController;
            }
            else
            {
                var body = GetComponent<Renderer>();
                if (body != null) body.material.color = character.color;
            }

            if (health == null) health = GetComponent<PlayerHealth>();
            if (health != null) health.RefreshRenderers();
        }

        void Update()
        {
            if (animator == null || dead || controller == null) return;
            animator.SetFloat(SpeedHash, controller.MoveDirection.magnitude);

            // 攻击层只在出手的那一小段时间生效，其余时间权重为 0，完全不影响跑和待机。
            if (animator.runtimeAnimatorController == null) return;
            if (animator.layerCount > 1)
            {
                float target = Time.time < attackEndTime ? 1f : 0f;
                attackWeight = Mathf.MoveTowards(attackWeight, target, Time.deltaTime * 8f);
                animator.SetLayerWeight(1, attackWeight);
            }
        }

        /// <summary>播放一次上半身攻击动作，腿照样跑。</summary>
        public void PlayAttack(string trigger)
        {
            if (animator == null || dead || Time.time < nextAttackTime) return;
            if (animator.layerCount < 2) return; // 旧的动画控制器没有攻击层，重新运行一次 KayKit 设置菜单即可
            nextAttackTime = Time.time + AttackInterval;
            attackEndTime = Time.time + 0.5f;
            animator.SetTrigger(trigger);
        }

        /// <summary>技能用：不受攻击间隔限制，立刻播放。</summary>
        public void ForceAttack(string trigger)
        {
            nextAttackTime = 0f;
            PlayAttack(trigger);
        }

        void OnDamaged()
        {
            if (animator != null && !dead) animator.SetTrigger(HitHash);
        }

        void OnDied()
        {
            dead = true;
            if (animator == null) return;
            if (animator.layerCount > 1) animator.SetLayerWeight(1, 0f); // 倒下时不再叠加攻击动作
            animator.SetFloat(SpeedHash, 0f);
            animator.SetTrigger(DieHash);
        }

        void OnRestarted()
        {
            dead = false;
            if (animator == null) return;
            animator.Rebind();
            animator.Play(IdleHash, 0, 0f);
            attackWeight = 0f;
            attackEndTime = 0f;
            nextAttackTime = 0f;
        }
    }
}
