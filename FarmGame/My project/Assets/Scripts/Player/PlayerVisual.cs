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
        }

        void OnDamaged()
        {
            if (animator != null && !dead) animator.SetTrigger(HitHash);
        }

        void OnDied()
        {
            dead = true;
            if (animator == null) return;
            animator.SetFloat(SpeedHash, 0f);
            animator.SetTrigger(DieHash);
        }

        void OnRestarted()
        {
            dead = false;
            if (animator == null) return;
            animator.Rebind();
            animator.Play(IdleHash, 0, 0f);
        }
    }
}
