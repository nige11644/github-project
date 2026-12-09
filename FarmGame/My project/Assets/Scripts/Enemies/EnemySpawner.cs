using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 按 WaveTable 刷怪：持续刷的普通怪、定时触发的特殊事件（包围圈、冲锋群）、
    /// 每隔几分钟一只精英（掉宝箱）、第 4 / 7 分钟中期 Boss、第 10 分钟骷髅王；三个 Boss 全打败才胜利。所有怪都在画面外生成。
    /// </summary>
    public class EnemySpawner : MonoBehaviour
    {
        [Tooltip("普通刷怪里，有多大比例直接在主角身边从地里钻出来（其余仍在屏幕外刷出）")]
        [Range(0f, 1f)] public float emergeInViewChance = 0.3f;

        public WaveTable Waves { get; private set; }

        float[] accumulators = new float[0];
        bool[] eventFired = new bool[0];
        float nextEliteMinute;
        bool bossSpawned;
        int nextMidBoss;

        void OnEnable() => GameManager.Restarted += ResetState;
        void OnDisable() => GameManager.Restarted -= ResetState;

        public void Setup(WaveTable waves)
        {
            Waves = waves;
            int need = Waves.boss != null ? 1 : 0;
            if (Waves.midBosses != null)
                foreach (var m in Waves.midBosses) if (m != null && m.enemy != null) need++;
            EnemyManager.RequiredBosses = Mathf.Max(1, need);
            ResetState();
        }

        void ResetState()
        {
            if (Waves == null) return;
            accumulators = new float[Waves.entries.Length];
            eventFired = new bool[Waves.events.Length];
            nextEliteMinute = Waves.firstEliteMinute;
            bossSpawned = false;
            nextMidBoss = 0;
            EarlyBossBonus = 0f;
        }

        /// <summary>Boss 是否已经出场（被召唤或到点强制出现）。</summary>
        public bool BossSpawned => bossSpawned;

        /// <summary>离 Boss 强制出现还有几秒。</summary>
        public float SecondsUntilBoss
        {
            get
            {
                var gm = GameManager.Instance;
                if (Waves == null || gm == null) return 0f;
                return Mathf.Max(0f, Waves.bossMinute * 60f - gm.ElapsedTime);
            }
        }

        /// <summary>在祭坛提前召唤 Boss 带来的胜利金币加成（0 ~ 1.5，越早越高）。</summary>
        public static float EarlyBossBonus { get; private set; }

        /// <summary>
        /// 召唤 Boss（骷髅王祭坛用）。在 at 附近从地下钻出来。越早召唤，胜利时金币加成越高。
        /// 已经出场过就返回 false。
        /// </summary>
        public bool SummonBoss(Vector3 at)
        {
            var gm = GameManager.Instance;
            if (bossSpawned || Waves == null || Waves.boss == null || gm == null) return false;
            float early = Mathf.Clamp01(SecondsUntilBoss / (Waves.bossMinute * 60f));
            EarlyBossBonus = early * 1.5f;
            SpawnBoss(at);
            return true;
        }

        void SpawnBoss(Vector3 p)
        {
            bossSpawned = true;
            float half = GameBootstrap.ArenaHalf - 5f;
            p.x = Mathf.Clamp(p.x, -half, half);
            p.z = Mathf.Clamp(p.z, -half, half);
            EnemyData b = Waves.boss;
            EnemyManager.Instance.Spawn(b, p, b.health, b.moveSpeed, b.contactDamage, b.experience);
            // 还没出场的中期 Boss 跟着一起出来：三个都打败才算胜利
            var mids = Waves.midBosses;
            int extra = 0;
            while (mids != null && nextMidBoss < mids.Length)
            {
                extra++;
                SpawnMidBoss(mids[nextMidBoss++], p + Quaternion.Euler(0f, 120f * extra, 0f) * Vector3.forward * 8f);
            }
            int left = EnemyManager.RequiredBosses - EnemyManager.BossesBeaten;
            HUD.Toast(left > 1 ? $"{b.displayName} 出现了！还剩 {left} 个 Boss，全部打败才胜利" : $"{b.displayName} 出现了！打败它就胜利");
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

                accumulators[i] += entry.spawnsPerSecond * dt * DayNight.SpawnMultiplier; // 夜里刷得更快
                while (accumulators[i] >= 1f)
                {
                    accumulators[i] -= 1f;
                    if (enemies.ActiveCount >= Waves.maxAlive)
                    {
                        accumulators[i] = 0f;
                        break;
                    }
                    if (Random.value < emergeInViewChance && NearPlayerPoint(gm.Player.position, 7f, 13f, out Vector3 near))
                        SpawnNormal(entry.enemy, near, minutes, false);
                    else if (ScreenEdges.RandomOffscreenPoint(Waves.offscreenMargin, out Vector3 p))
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
                // 精英在主角附近破土而出，看得见、有压迫感
                if (NearPlayerPoint(gm.Player.position, 9f, 12f, out Vector3 p) ||
                    ScreenEdges.RandomOffscreenPoint(Waves.offscreenMargin, out p))
                {
                    SpawnNormal(Waves.eliteEnemy, p, minutes, true);
                    HUD.Toast("精英出现了！打败它会掉宝箱");
                }
            }

            // 4. 中期 Boss：到点就出场，不管场上是不是已经有 Boss
            var mids = Waves.midBosses;
            if (mids != null && nextMidBoss < mids.Length && (mids[nextMidBoss] == null || minutes >= mids[nextMidBoss].minute))
                SpawnMidBoss(mids[nextMidBoss++], gm.Player.position + Vector3.forward * 11f);

            // 5. 最终 Boss。
            if (!bossSpawned && Waves.boss != null && minutes >= Waves.bossMinute)
            {
                // 时间到了还没召唤：Boss 在主角前方不远处强制钻出来
                SpawnBoss(gm.Player.position + Vector3.forward * 11f);
            }
        }

        bool SpawnMidBoss(MidBoss mid, Vector3 at)
        {
            var gm = GameManager.Instance;
            if (mid == null || mid.enemy == null || gm == null || EnemyManager.Instance == null) return false;
            EnemyData mb = mid.enemy;
            float half = GameBootstrap.ArenaHalf - 5f;
            at.x = Mathf.Clamp(at.x, -half, half);
            at.z = Mathf.Clamp(at.z, -half, half);
            float grow = 1f + Waves.healthGrowthPerMinute * (gm.ElapsedTime / 60f) * 0.5f;
            EnemyManager.Instance.Spawn(mb, at, mb.health * grow, mb.moveSpeed, mb.contactDamage, mb.experience);
            return true;
        }

        /// <summary>主角周围 min~max 米的一个点（在场地内）。</summary>
        static bool NearPlayerPoint(Vector3 player, float min, float max, out Vector3 point)
        {
            for (int i = 0; i < 6; i++)
            {
                Vector2 d = Random.insideUnitCircle.normalized * Random.Range(min, max);
                point = player + new Vector3(d.x, 0f, d.y);
                if (Mathf.Abs(point.x) < GameBootstrap.ArenaHalf - 5f && Mathf.Abs(point.z) < GameBootstrap.ArenaHalf - 5f) return true;
            }
            point = Vector3.zero;
            return false;
        }

        /// <summary>给地图地点（精英营地等）用：按当前时间和难度生成一只怪，返回它。</summary>
        public Enemy SpawnAt(EnemyData data, Vector3 position, bool elite)
        {
            var gm = GameManager.Instance;
            float minutes = gm != null ? gm.ElapsedTime / 60f : 0f;
            return SpawnNormal(data, position, minutes, elite);
        }

        Enemy SpawnNormal(EnemyData data, Vector3 position, float minutes, bool elite)
        {
            float growth = 1f + Waves.healthGrowthPerMinute * minutes;
            // 离中心越远、诅咒越多，怪越强
            float harder = RunWallet.DistanceFactor(position) * RunWallet.EnemyMultiplier;
            float health = data.health * growth * harder * (elite ? Waves.eliteHealthMultiplier : 1f);
            float speed = data.moveSpeed * (elite ? Waves.eliteSpeedMultiplier : 1f);
            float damage = data.contactDamage * RunWallet.EnemyMultiplier * (elite ? Waves.eliteDamageMultiplier : 1f);
            int experience = elite ? Waves.eliteExperience : data.experience;
            float scale = elite ? Waves.eliteScale : 1f;
            return EnemyManager.Instance.Spawn(data, position, health, speed, damage, experience, elite, scale);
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
