using System.Collections.Generic;
using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 敌人射出的魔法弹（骷髅法师用）。统一更新，碰到主角造成伤害。
    /// 用红紫色，和主角的蓝白色攻击一眼分开。
    /// </summary>
    public class EnemyProjectiles : MonoBehaviour
    {
        public static EnemyProjectiles Instance { get; private set; }

        public Color color = new Color(0.85f, 0.2f, 0.75f);
        public float size = 0.4f;
        public float lifetime = 4f;
        public float hitRadius = 0.6f;

        class Shot
        {
            public Transform transform;
            public Vector3 velocity;
            public float damage;
            public float lifeLeft;
        }

        readonly List<Shot> shots = new List<Shot>();
        readonly Stack<Transform> idle = new Stack<Transform>();
        Transform container;

        void Awake()
        {
            Instance = this;
            container = new GameObject("EnemyProjectiles").transform;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnEnable() => GameManager.Restarted += OnRestarted;
        void OnDisable() => GameManager.Restarted -= OnRestarted;

        public void Fire(Vector3 from, Vector3 direction, float speed, float damage)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) return;

            Transform t = idle.Count > 0 ? idle.Pop() : CreateModel();
            from.y = 0.8f;
            t.position = from + direction.normalized * 0.6f;
            t.gameObject.SetActive(true);
            var trail = t.GetComponent<TrailRenderer>();
            if (trail != null) trail.Clear();
            shots.Add(new Shot { transform = t, velocity = direction.normalized * speed, damage = damage, lifeLeft = lifetime });
        }

        Transform CreateModel()
        {
            var go = Prims.Create(PrimitiveType.Sphere, color, Vector3.one * size, container, "EnemyShot", false);
            Vfx.AddTrail(go, color, 0.3f, 0.2f);
            return go.transform;
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.IsPlaying || gm.Player == null) return;

            float dt = Time.deltaTime;
            Vector3 player = gm.Player.position;
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                Shot s = shots[i];
                s.transform.position += s.velocity * dt;
                s.lifeLeft -= dt;

                Vector3 d = s.transform.position - player;
                bool hit = d.x * d.x + d.z * d.z <= hitRadius * hitRadius;
                if (hit && gm.PlayerHealth != null) gm.PlayerHealth.TakeDamage(s.damage);
                if (hit || s.lifeLeft <= 0f) Recycle(i);
            }
        }

        void Recycle(int index)
        {
            Transform t = shots[index].transform;
            t.gameObject.SetActive(false);
            idle.Push(t);
            shots.RemoveAt(index);
        }

        void OnRestarted()
        {
            for (int i = shots.Count - 1; i >= 0; i--) Recycle(i);
        }
    }
}
