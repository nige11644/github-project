using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 按 WaveTable 刷怪：持续刷的普通怪、定时触发的特殊事件（包围圈、冲锋群）、
    /// 每隔几分钟一只精英（掉宝箱）、第 10 分钟出 Boss。所有怪都在画面外生成。
    /// </summary>
    public class EnemySpawner : MonoBehaviour
    {
        public WaveTable Waves { get; private set; }

        float[] accumulators = new float[0];
        bool[] eventFired = new bool[0];
        float nextEliteMinute;
        bool bossSpawned;

        void OnEnable() => GameManager.Restarted += ResetState;
        void OnDisable() => GameManager.Restarted -= ResetState;

        public void Setup(WaveTable waves)
        {
            Waves = waves;
            ResetState();
        }

        void ResetState()
        {
            if (Waves == null) return;
            accumulators = new float[Waves.entries.Length];
            eventFired = new bool[Waves.events.Length];
            nextEliteMinute = Waves.firstEliteMinute;
            bossSpawned = false;
        }

        void Update()
        {
            var gm = GameManager.Instance;
            var enemies = EnemyManager.Instance;
            if (Waves == null || gm == null || enemies == null || !gm.IsPlaying || gm.Player == null) return;

            float minutes = gm.ElapsedTime / 60f;
            float dt = Time.deltaTime;

            // 1. 持续刷怪。
            for (int i = 0; i < Waves.entries.Length; i++)
            {
                WaveEntry entry = Waves.entries[i];
                if (entry.enemy == null || minutes < entry.startMinute || minutes >= entry.endMinute) continue;

                accumulators[i] += entry.spawnsPerSecond * dt;
                while (accumulators[i] >= 1f)
                {
                    accumulators[i] -= 1f;
                    if (enemies.ActiveCount >= Waves.maxAlive)
                    {
                        accumulators[i] = 0f;
                        break;
                    }
                    if (ScreenEdges.RandomOffscreenPoint(Waves.offscreenMargin, out Vector3 p))
                        SpawnNormal(entry.enemy, p, minutes, false);
                }
            }

            // 2. 特殊事件。
            for (int i = 0; i < Waves.events.Length; i++)
            {
                if (eventFired[i] || minutes < Waves.events[i].minute) continue;
                eventFired[i] = true;
                FireEvent(Waves.events[i], gm.Player.position, minutes);
            }

            // 3. 精英（Boss 出来后不再刷）。
            if (!bossSpawned && Waves.eliteEnemy != null && minutes >= nextEliteMinute)
            {
                nextEliteMinute += Mathf.Max(0.1f, Waves.eliteIntervalMinutes);
                if (ScreenEdges.RandomOffscreenPoint(Waves.offscreenMargin, out Vector3 p))
                {
                    SpawnNormal(Waves.eliteEnemy, p, minutes, true);
                    HUD.Toast("精英出现了！打败它会掉宝箱");
                }
            }

            // 4. Boss。
            if (!bossSpawned && Waves.boss != null && minutes >= Waves.bossMinute)
            {
                bossSpawned = true;
                if (!ScreenEdges.PointOnEdge(ScreenEdges.Side.Top, 0.5f, Waves.offscreenMargin, out Vector3 p))
                    p = gm.Player.position + Vector3.forward * 20f;
                EnemyData b = Waves.boss;
                enemies.Spawn(b, p, b.health, b.moveSpeed, b.contactDamage, b.experience);
                HUD.Toast($"{b.displayName} 出现了！打败它就胜利");
            }
        }

        void SpawnNormal(EnemyData data, Vector3 position, float minutes, bool elite)
        {
            float growth = 1f + Waves.healthGrowthPerMinute * minutes;
            float health = data.health * growth * (elite ? Waves.eliteHealthMultiplier : 1f);
            float speed = data.moveSpeed * (elite ? Waves.eliteSpeedMultiplier : 1f);
            float damage = data.contactDamage * (elite ? Waves.eliteDamageMultiplier : 1f);
            int experience = elite ? Waves.eliteExperience : data.experience;
            float scale = elite ? Waves.eliteScale : 1f;
            EnemyManager.Instance.Spawn(data, position, health, speed, damage, experience, elite, scale);
        }

        void FireEvent(WaveEvent e, Vector3 center, float minutes)
        {
            if (e.enemy == null || e.count <= 0) return;
            // 事件可以稍微超出同屏上限，但不会无限堆。
            int room = Mathf.Max(0, Mathf.RoundToInt(Waves.maxAlive * 1.3f) - EnemyManager.Instance.ActiveCount);
            int count = Mathf.Min(e.count, room);

            if (e.kind == WaveEventKind.Ring)
            {
                float radius = ScreenEdges.OffscreenRadius(center, Waves.offscreenMargin);
                for (int i = 0; i < count; i++)
                {
                    float angle = Mathf.PI * 2f * i / count;
                    Vector3 p = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                    SpawnNormal(e.enemy, p, minutes, false);
                }
                HUD.Toast("被包围了！");
            }
            else
            {
                var side = (ScreenEdges.Side)Random.Range(0, 4);
                for (int i = 0; i < count; i++)
                {
                    if (ScreenEdges.PointOnEdge(side, Random.value, Waves.offscreenMargin + Random.Range(0f, 0.15f), out Vector3 p))
                        SpawnNormal(e.enemy, p, minutes, false);
                }
                HUD.Toast("一大群敌人冲过来了！");
            }
        }
    }
}
