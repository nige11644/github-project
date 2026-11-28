using System.Collections.Generic;
using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 经验宝石：敌人死亡时掉落，主角进入拾取范围后宝石加速飞向主角，碰到就加经验。
    /// 所有宝石由这里统一更新，不用每颗写 Update。
    /// </summary>
    public class PickupManager : MonoBehaviour
    {
        [Header("宝石外观（原型）")]
        public Color smallGemColor = new Color(0.35f, 0.9f, 1f);   // 1 点
        public Color mediumGemColor = new Color(0.3f, 0.45f, 1f);  // 5 点
        public Color largeGemColor = new Color(1f, 0.35f, 0.45f);  // 20 点

        [Header("吸附")]
        public float startSpeed = 4f;
        public float acceleration = 40f;
        public float collectDistance = 0.6f;
        [Tooltip("场上宝石上限，超出时新宝石的经验直接并入最老的那颗")]
        public int maxGems = 400;

        class Gem
        {
            public Transform transform;
            public int value;
            public int tier;
            public bool attracted;
            public float speed;
        }

        readonly List<Gem> gems = new List<Gem>();
        // 按大小分三档各自复用：0 小、1 中、2 大。
        readonly Stack<Transform>[] idle = { new Stack<Transform>(), new Stack<Transform>(), new Stack<Transform>() };
        Transform container;

        void Awake()
        {
            container = new GameObject("Gems").transform;
        }

        void OnEnable()
        {
            EnemyManager.EnemyKilled += OnEnemyKilled;
            GameManager.Restarted += OnRestarted;
        }

        void OnDisable()
        {
            EnemyManager.EnemyKilled -= OnEnemyKilled;
            GameManager.Restarted -= OnRestarted;
        }

        void OnEnemyKilled(Enemy enemy)
        {
            if (enemy.experience > 0) SpawnGem(enemy.transform.position, enemy.experience);
        }

        public void SpawnGem(Vector3 position, int value)
        {
            if (gems.Count >= maxGems)
            {
                gems[0].value += value;
                return;
            }

            int tier = value >= 20 ? 2 : value >= 5 ? 1 : 0;
            Transform t = TakeModel(tier);
            position.y = 0.35f;
            t.position = position;
            gems.Add(new Gem { transform = t, value = value, tier = tier, attracted = false, speed = startSpeed });
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.IsPlaying || gm.Player == null) return;

            Transform player = gm.Player;
            var stats = player.GetComponent<PlayerStats>();
            var experience = player.GetComponent<PlayerExperience>();
            float radius = stats != null ? stats.PickupRadius : 2f;
            float radiusSqr = radius * radius;
            float dt = Time.deltaTime;
            Vector3 target = player.position;
            target.y = 0.35f;

            for (int i = gems.Count - 1; i >= 0; i--)
            {
                Gem g = gems[i];
                Vector3 pos = g.transform.position;
                Vector3 toPlayer = target - pos;
                float distSqr = toPlayer.sqrMagnitude;

                if (!g.attracted && distSqr <= radiusSqr) g.attracted = true;

                if (g.attracted)
                {
                    if (distSqr <= collectDistance * collectDistance)
                    {
                        if (experience != null) experience.Add(g.value);
                        Recycle(i);
                        continue;
                    }
                    g.speed += acceleration * dt;
                    float step = Mathf.Min(g.speed * dt, Mathf.Sqrt(distSqr));
                    g.transform.position = pos + toPlayer.normalized * step;
                }

                g.transform.Rotate(0f, 180f * dt, 0f, Space.World);
            }
        }

        Transform TakeModel(int tier)
        {
            if (idle[tier].Count > 0)
            {
                Transform reused = idle[tier].Pop();
                reused.gameObject.SetActive(true);
                return reused;
            }

            Color color = tier == 2 ? largeGemColor : tier == 1 ? mediumGemColor : smallGemColor;
            float size = tier == 2 ? 0.45f : tier == 1 ? 0.35f : 0.25f;

            // 一颗斜放的小方块，看起来像菱形宝石。
            var root = new GameObject("Gem").transform;
            root.SetParent(container, false);
            var cube = Prims.Create(PrimitiveType.Cube, color, Vector3.one * size, root, "Shape", false);
            cube.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
            return root;
        }

        void Recycle(int index)
        {
            Gem g = gems[index];
            g.transform.gameObject.SetActive(false);
            idle[g.tier].Push(g.transform);
            gems.RemoveAt(index);
        }

        void OnRestarted()
        {
            for (int i = gems.Count - 1; i >= 0; i--) Recycle(i);
        }
    }
}
