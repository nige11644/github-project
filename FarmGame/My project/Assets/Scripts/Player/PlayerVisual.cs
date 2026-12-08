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

        // 技能动作（全身）
        public const string Dash = "Dash";
        public const string Backstep = "Backstep";
        public const string Spin = "Spin";
        public const string Leap = "Leap";
        public const string Nova = "Nova";
        public const string Summon = "Summon";
        public const string ShootUp = "ShootUp";

        [Tooltip("技能和攻击动作的整体快慢，1 = 默认。觉得动作跟不上特效就调大，可以边玩边调")]
        [Range(0.5f, 3f)] public float actionSpeed = 1f;
        static readonly int ActionSpeedHash = Animator.StringToHash("ActionSpeed");
        bool hasActionSpeed;

        float skillUntil;

        // 由代码驱动的整身旋转（旋风斩）
        Transform spinModel;
        Quaternion spinBaseRotation;
        float spinStart, spinDuration, spinDegrees;
        readonly System.Collections.Generic.HashSet<string> parameters = new System.Collections.Generic.HashSet<string>();
        bool warnedMissing;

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
            LoadParameters();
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
                BoomerangModel.EquipHero(model, character.id, library.HeroControllerFor(entry));
                animator = model.GetComponentInChildren<Animator>();
                var heroController = library.HeroControllerFor(entry);
                if (animator != null && heroController != null)
                    animator.runtimeAnimatorController = heroController;
                parameters.Clear();
                hasActionSpeed = false;
                LoadParameters();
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
            if (hasActionSpeed) animator.SetFloat(ActionSpeedHash, actionSpeed);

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
            if (animator == null || dead || Time.time < nextAttackTime || Time.time < skillUntil) return;
            if (animator.layerCount < 2) return; // 旧的动画控制器没有攻击层，重新运行一次 KayKit 设置菜单即可
            nextAttackTime = Time.time + AttackInterval;
            attackEndTime = Time.time + 0.45f;
            // 出手瞬间直接满权重（以前要 0.12 秒淡入，动作会慢半拍），结束时再淡出
            attackWeight = 1f;
            animator.SetLayerWeight(1, 1f);
            animator.SetTrigger(trigger);
        }

        /// <summary>
        /// 播放全身技能动作（冲刺翻滚、旋风斩、跳劈、施法……），lockSeconds 内武器的上半身攻击动作不打断它。
        /// </summary>
        public void PlaySkill(string trigger, float lockSeconds)
        {
            if (animator == null || dead) return;
            if (!HasParameter(trigger)) return;
            skillUntil = Time.time + lockSeconds;
            attackEndTime = 0f;
            if (animator.layerCount > 1) { attackWeight = 0f; animator.SetLayerWeight(1, 0f); }
            animator.SetTrigger(trigger);
        }

        void LoadParameters()
        {
            if (parameters.Count > 0 || animator == null || animator.runtimeAnimatorController == null) return;
            foreach (var p in animator.parameters) parameters.Add(p.name);
            hasActionSpeed = parameters.Contains("ActionSpeed");
        }

        bool HasParameter(string name)
        {
            LoadParameters();
            if (parameters.Contains(name)) return true;
            if (!warnedMissing)
            {
                warnedMissing = true;
                Debug.LogWarning(animator.runtimeAnimatorController == null
                    ? "勇者模型没有动画控制器：请停止运行后点菜单「CuteSurvivors → 设置 KayKit 模型和动画」。"
                    : $"动画控制器里没有「{name}」动作：请停止运行后重新点菜单「CuteSurvivors → 设置 KayKit 模型和动画」。");
            }
            return false;
        }

        /// <summary>技能用：不受攻击间隔限制，立刻播放。</summary>
        public void ForceAttack(string trigger)
        {
            nextAttackTime = 0f;
            PlayAttack(trigger);
        }

        /// <summary>让模型原地转 turns 圈（只转模型，不影响移动和朝向）。</summary>
        public void SpinModel(int turns, float duration, bool counterClockwise)
        {
            Transform model = transform.Find("Model");
            if (model == null) return;
            if (spinModel != null && spinDuration > 0f) spinModel.localRotation = spinBaseRotation; // 上一次没转完先复位
            spinModel = model;
            spinBaseRotation = model.localRotation;
            spinStart = Time.time;
            spinDuration = Mathf.Max(0.05f, duration);
            // Unity 里绕 Y 轴正角度是从上往下看顺时针
            spinDegrees = 360f * turns * (counterClockwise ? -1f : 1f);
        }

        void LateUpdate()
        {
            if (spinModel == null || spinDuration <= 0f) return;
            float t = (Time.time - spinStart) / spinDuration;
            if (t >= 1f)
            {
                spinModel.localRotation = spinBaseRotation;
                spinDuration = 0f;
                return;
            }
            spinModel.localRotation = spinBaseRotation * Quaternion.Euler(0f, spinDegrees * t, 0f);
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
            skillUntil = 0f;
        }
    }
}
