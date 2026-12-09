using System.Collections.Generic;
using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// Boss 导演：管骷髅王的出场演出、招式和二阶段，让 Boss 有压迫感。
    ///
    /// 出场：画面压暗 + 红色名字横幅，镜头大震，身边的杂兵被震飞，Boss 吼一声才开始动。
    /// 平时：慢慢逼近，脚步震屏，身上冒暗红雾气。
    /// 招式（每个都先在地上出红色预警，看得见、躲得开）：
    ///   裂地猛击 — 原地蓄力，大圈范围砸地
    ///   亡者冲锋 — 地上画出一条冲锋路线，然后高速冲过去
    ///   亡灵召唤 — 举手召出一圈骷髅小兵
    ///   陨骨雨（二阶段）— 主角周围落下一片骨刺，每个落点先有预警圈
    /// 二阶段（血量低于一半）：停下来狂吼、变红，移动更快、出招更密。
    /// 死亡：大爆炸 + 震屏。
    /// </summary>
    public static class BossDirector
    {
        enum State { Intro, Walk, SlamWindup, BreathWindup, ChargeWindup, Charging, Summon, BoneRain, Roar }

        /// <summary>每个 Boss 的名字、横幅副标题、预警和雾气颜色。巨龙近身用喷火代替砸地。</summary>
        struct Profile
        {
            public string subtitle, rageSubtitle;
            public Color warn, aura, auraRage, rain;
            public bool breath;
        }

        static Profile ProfileFor(Enemy e)
        {
            switch (e.Data.id)
            {
                case "boss_demon_lord":
                    return new Profile
                    {
                        subtitle = "地狱之门已经打开", rageSubtitle = "地狱火柱从地下喷涌而出",
                        warn = new Color(1f, 0.35f, 0.08f), aura = new Color(0.5f, 0.08f, 0.04f, 0.5f),
                        auraRage = new Color(0.95f, 0.3f, 0.05f, 0.55f), rain = new Color(1f, 0.5f, 0.15f),
                    };
                case "boss_shadow_dragon":
                    return new Profile
                    {
                        subtitle = "黑暗从天而降", rageSubtitle = "暗影火雨倾泻而下",
                        warn = new Color(0.8f, 0.3f, 1f), aura = new Color(0.25f, 0.08f, 0.35f, 0.5f),
                        auraRage = new Color(0.6f, 0.15f, 0.85f, 0.55f), rain = new Color(0.75f, 0.4f, 1f),
                        breath = true,
                    };
                default:
                    return new Profile
                    {
                        subtitle = "亡者之主 · 墓地的最终审判", rageSubtitle = "移动更快，出招更密",
                        warn = new Color(1f, 0.18f, 0.12f), aura = new Color(0.35f, 0.08f, 0.25f, 0.45f),
                        auraRage = new Color(0.75f, 0.1f, 0.08f, 0.5f), rain = new Color(0.9f, 0.88f, 0.8f),
                    };
            }
        }

        /// <summary>每个 Boss 各自的状态（多个 Boss 可以同时在场，各打各的）。</summary>
        class Ctx
        {
            public Enemy e;
            public Profile profile;
            public State state;
            public float stateUntil, nextAttackAt, nextStep, nextAura;
            public bool phase2;
            public int attackCount;
            public Vector3 chargeDir, breathDir;
            public readonly List<Vector3> rainPoints = new List<Vector3>();
            public Color Warn => profile.warn;
        }

        static readonly Dictionary<Enemy, Ctx> active = new Dictionary<Enemy, Ctx>();

        // 下面的招式代码都写成「当前这只 Boss」的字段；Steer / OnSpawn 进来时先把 cur 指向对应的 Boss
        static Ctx cur;
        static Profile profile => cur.profile;
        static Color Warn => cur.Warn;
        static State state { get => cur.state; set => cur.state = value; }
        static float stateUntil { get => cur.stateUntil; set => cur.stateUntil = value; }
        static float nextAttackAt { get => cur.nextAttackAt; set => cur.nextAttackAt = value; }
        static float nextStep { get => cur.nextStep; set => cur.nextStep = value; }
        static float nextAura { get => cur.nextAura; set => cur.nextAura = value; }
        static bool phase2 { get => cur.phase2; set => cur.phase2 = value; }
        static int attackCount { get => cur.attackCount; set => cur.attackCount = value; }
        static Vector3 chargeDir { get => cur.chargeDir; set => cur.chargeDir = value; }
        static Vector3 breathDir { get => cur.breathDir; set => cur.breathDir = value; }
        static List<Vector3> rainPoints => cur.rainPoints;


        const float SlamRadius = 5f;
        const float RainRadius = 1.8f;

        static BossDirector()
        {
            GameManager.Restarted += () => active.Clear();
        }

        public static bool InPhase2(Enemy e) => e != null && active.TryGetValue(e, out var c) && c.phase2;

        // ------------------------------------------------------------------
        // 出场
        // ------------------------------------------------------------------

        public static void OnSpawn(Enemy e)
        {
            cur = new Ctx { e = e };
            active[e] = cur;
            float now = Time.time;
            state = State.Intro;
            stateUntil = now + 2.8f;          // 从地下钻出来 + 吼一声
            nextAttackAt = stateUntil + 1.5f;
            cur.profile = ProfileFor(e);
            e.SetTint(e.Data.tint != Color.white ? e.Data.tint : (Color?)null);

            Vector3 at = e.transform.position;
            HUD.BossIntro(e.Data.displayName, profile.subtitle);
            CameraFollow.Shake(0.7f, 1.4f);
            Vfx.Ring(at, Warn, 1f, 14f, 0.8f);
            Vfx.ImpactPrefab(at + Vector3.up * 0.3f, 3f, true);
            Vfx.Cfx(l => l.cfxSkullHead, at + Vector3.up * 4f, 3f);      // 骷髅头幽影浮现
            Vfx.Cfx(l => l.cfxGroundHit, at + Vector3.up * 0.2f, 3f);
            Sfx.Boom();
            PushAway(at, 14f, 16f);
        }

        public static void OnDeath(Enemy e, Vector3 at)
        {
            active.Remove(e);
            Vfx.ImpactPrefab(at + Vector3.up * 0.5f, 4f, true);
            Vfx.ImpactPrefab(at + Vector3.up * 1.5f, 3f);
            Vfx.Cfx(l => l.cfxExplosion, at + Vector3.up * 1.5f, 4f);
            Vfx.Cfx(l => l.cfxSoulsEscape, at + Vector3.up * 0.5f, 3f);
            Vfx.Flash(at + Vector3.up * 2f, new Color(1f, 0.5f, 0.3f), 20f, 10f, 0.5f);
            Vfx.Ring(at, new Color(1f, 0.6f, 0.3f), 1f, 16f, 0.8f);
            Vfx.Debris(at, new Color(0.85f, 0.82f, 0.75f), 40, 8f);
            CameraFollow.Shake(0.8f, 1f);
            Sfx.Boom();
        }

        // ------------------------------------------------------------------
        // 每帧：返回 Boss 这一帧的移动速度向量
        // ------------------------------------------------------------------

        public static Vector3 Steer(Enemy e, Vector3 pos, Vector3 chase, float distance, float dt, float now)
        {
            // 每只 Boss 各自的状态；没走 OnSpawn 的（比如换了场景）补一次出场
            if (!active.TryGetValue(e, out cur)) OnSpawn(e);
            Aura(e, pos, now);

            // 血量过半进二阶段：停下来狂吼
            if (!phase2 && e.Health < e.MaxHealth * 0.5f && state != State.Intro)
            {
                phase2 = true;
                EndCharge(e);
                state = State.Roar;
                stateUntil = now + 1.6f;
                Color baseTint = e.Data.tint;
                e.SetTint(new Color(baseTint.r, baseTint.g * 0.5f, baseTint.b * 0.45f));
                e.PlayCast();
                HUD.BossIntro(e.Data.displayName + " 狂暴了！", profile.rageSubtitle);
                CameraFollow.Shake(0.6f, 1.2f);
                Vfx.Ring(pos, Warn, 1f, 12f, 0.6f);
                Vfx.Flash(pos + Vector3.up * 2f, Warn, 16f, 8f, 0.4f);
                Vfx.Cfx(l => l.cfxExplosion, pos + Vector3.up * 1.5f, 3f);
                Vfx.Cfx(l => l.cfxSkullHead, pos + Vector3.up * 4f, 2.5f);
                PushAway(pos, 9f, 14f);
                Sfx.Boom();
            }

            float speed = e.MoveSpeed * (phase2 ? 1.35f : 1f);
            switch (state)
            {
                case State.Intro:
                case State.Roar:
                    if (now < stateUntil) return Vector3.zero;
                    state = State.Walk;
                    if (nextAttackAt < now + 1f) nextAttackAt = now + 1f;
                    return Vector3.zero;

                case State.Walk:
                    Footsteps(pos, now);
                    if (now >= nextAttackAt && chase != Vector3.zero) StartAttack(e, pos, chase, distance, now);
                    return state == State.Walk ? chase * speed : Vector3.zero;

                case State.SlamWindup:
                    if (now < stateUntil) return Vector3.zero;
                    Slam(e, pos);
                    return Finish(now);

                case State.BreathWindup:
                    if (now < stateUntil)
                    {
                        if (Mathf.Repeat(now, 0.12f) < dt)
                            Vfx.Burst(pos + breathDir * 1.5f + Vector3.up * 2f, profile.warn, 2, 2f, 0.25f, 0.4f, true);
                        return Vector3.zero;
                    }
                    Breath(e, pos);
                    return Finish(now);

                case State.ChargeWindup:
                    if (now < stateUntil)
                    {
                        if (Mathf.Repeat(now, 0.16f) < dt) e.Blink();
                        return Vector3.zero;
                    }
                    state = State.Charging;
                    stateUntil = now + 1f;
                    e.SetDashing(true);
                    CameraFollow.Shake(0.25f, 0.3f);
                    return chargeDir * speed * 4f;

                case State.Charging:
                    if (now < stateUntil)
                    {
                        if (Mathf.Repeat(now, 0.1f) < dt) Vfx.Debris(pos, new Color(0.45f, 0.4f, 0.35f), 4, 3f);
                        return chargeDir * speed * 4f;
                    }
                    EndCharge(e);
                    return Finish(now);

                case State.Summon:
                    if (now < stateUntil) return Vector3.zero;
                    SummonMinions(e, pos);
                    return Finish(now);

                case State.BoneRain:
                    // 骨刺落下前 Boss 还会慢慢逼近，逼着主角一边躲预警圈一边拉开距离
                    if (now < stateUntil) return chase * speed * 0.5f;
                    RainImpact();
                    return Finish(now);
            }
            return chase * speed;
        }

        // ------------------------------------------------------------------
        // 招式
        // ------------------------------------------------------------------

        static void StartAttack(Enemy e, Vector3 pos, Vector3 chase, float distance, float now)
        {
            attackCount++;
            // 每第 4 招召唤一次；二阶段每第 3 招下一次陨骨雨；其余按距离选猛击或冲锋
            if (attackCount % 4 == 0 && e.Data.summon != null)
            {
                state = State.Summon;
                stateUntil = now + 1.1f;
                e.PlayCast();
                Vfx.MagicCircle(pos, 4f, new Color(0.6f, 0.3f, 0.9f), 1.1f);
                return;
            }
            if (phase2 && attackCount % 3 == 0)
            {
                StartBoneRain(now);
                e.PlayCast();
                return;
            }
            if (profile.breath && distance < 9f)
            {
                // 巨龙：扇形喷火，先在地上铺满三排预警圈
                state = State.BreathWindup;
                stateUntil = now + (phase2 ? 0.8f : 1f);
                breathDir = chase;
                for (int row = 1; row <= 3; row++)
                    for (int k = -row; k <= row; k++)
                        Vfx.Telegraph(pos + Quaternion.Euler(0f, k * 13f, 0f) * chase * (row * 2.7f), 1.3f, Warn, stateUntil - now);
                e.PlayCast();
                return;
            }
            if (distance < 7f)
            {
                state = State.SlamWindup;
                stateUntil = now + (phase2 ? 0.75f : 0.95f);
                Vfx.Telegraph(pos, SlamRadius, Warn, stateUntil - now);
                e.PlaySmash();
                return;
            }
            state = State.ChargeWindup;
            stateUntil = now + (phase2 ? 0.6f : 0.85f);
            chargeDir = chase;
            // 冲锋路线：一串预警圈
            for (int i = 1; i <= 5; i++)
                Vfx.Telegraph(pos + chase * (i * 2.8f), 1.7f, Warn, stateUntil - now + 0.25f);
        }

        static void Slam(Enemy e, Vector3 pos)
        {
            Vector3 at = new Vector3(pos.x, 0f, pos.z);
            Vfx.ImpactPrefab(at + Vector3.up * 0.3f, 2.4f, true);
            Vfx.Cfx(l => l.cfxGroundHit, at + Vector3.up * 0.2f, SlamRadius * 0.6f);
            Vfx.Cfx(l => l.cfxExplosion, at + Vector3.up * 0.8f, 2f);
            Vfx.GroundCrack(at, SlamRadius * 0.8f, Warn, 1.2f);
            Vfx.Debris(at, new Color(0.45f, 0.4f, 0.35f), 24, 6f);
            Vfx.Scorch(at, SlamRadius * 0.8f, new Color(0.1f, 0.05f, 0.04f, 0.7f), 4f);
            CameraFollow.Shake(0.55f, 0.45f);
            Sfx.Boom();
            HitPlayerIfWithin(at, SlamRadius, (phase2 ? 32f : 25f));
        }

        static void Breath(Enemy e, Vector3 pos)
        {
            Color fire = profile.rain;
            // Cartoon FX 火焰吐息：从嘴边朝前喷（再叠一层自己的火花和小爆炸）
            Vfx.CfxDir(l => l.cfxFireBreath, pos + breathDir * 1.5f + Vector3.up * 1.8f, breathDir, 2.5f);
            for (int row = 1; row <= 3; row++)
                for (int k = -row; k <= row; k++)
                {
                    Vector3 p = pos + Quaternion.Euler(0f, k * 13f, 0f) * breathDir * (row * 2.7f);
                    Vfx.Burst(p + Vector3.up * 0.8f, fire, 6, 5f, 0.35f, 0.5f, true);
                    if ((row + k) % 2 == 0) Vfx.ImpactPrefab(p + Vector3.up * 0.3f, 0.9f);
                }
            Vfx.Flash(pos + breathDir * 4f + Vector3.up * 2f, fire, 16f, 8f, 0.35f);
            Vfx.Scorch(pos + breathDir * 5f, 4f, new Color(0.08f, 0.03f, 0.08f, 0.7f), 4f);
            CameraFollow.Shake(0.4f, 0.4f);
            Sfx.Boom();

            var player = GameManager.Instance != null ? GameManager.Instance.Player : null;
            if (player == null) return;
            Vector3 d = player.position - pos;
            d.y = 0f;
            if (d.magnitude < 9.5f && Vector3.Angle(breathDir, d) < 42f)
            {
                var health = player.GetComponent<PlayerHealth>();
                if (health != null) health.TakeDamage(phase2 ? 28f : 22f);
            }
        }

        static void EndCharge(Enemy e)
        {
            if (state == State.Charging || state == State.ChargeWindup) e.SetDashing(false);
        }

        static void SummonMinions(Enemy e, Vector3 pos)
        {
            var manager = EnemyManager.Instance;
            EnemyData minion = e.Data.summon;
            if (manager == null || minion == null) return;
            int count = phase2 ? e.Data.summonCount + 3 : e.Data.summonCount;
            for (int i = 0; i < count; i++)
            {
                Vector3 p = pos + Quaternion.Euler(0f, i * 360f / count, 0f) * Vector3.forward * 3.5f;
                manager.Spawn(minion, p, minion.health * 2f, minion.moveSpeed, minion.contactDamage, minion.experience);
            }
            Vfx.Ring(pos, new Color(0.6f, 0.3f, 0.9f), 1f, 6f, 0.5f);
            Vfx.Cfx(l => l.cfxSoulsEscape, pos + Vector3.up * 0.5f, 2.5f);   // 亡魂升起
            CameraFollow.Shake(0.2f, 0.3f);
        }

        static void StartBoneRain(float now)
        {
            var player = GameManager.Instance != null ? GameManager.Instance.Player : null;
            if (player == null) return;
            state = State.BoneRain;
            stateUntil = now + 1.15f;
            rainPoints.Clear();
            Vector3 center = player.position;
            center.y = 0f;
            rainPoints.Add(center); // 一个正砸在主角脚下，逼他走位
            for (int i = 0; i < 7; i++)
            {
                Vector2 o = Random.insideUnitCircle * 6f;
                rainPoints.Add(center + new Vector3(o.x, 0f, o.y));
            }
            foreach (var p in rainPoints) Vfx.Telegraph(p, RainRadius, Warn, stateUntil - now);
        }

        static void RainImpact()
        {
            foreach (var p in rainPoints)
            {
                Vfx.Streak(p + new Vector3(-1f, 9f, -0.6f), p, profile.rain, 0.18f);
                if (!Vfx.Cfx(l => l.cfxExplosion, p + Vector3.up * 0.4f, 0.9f)) Vfx.ImpactPrefab(p + Vector3.up * 0.2f, 1f);
                Vfx.Debris(p, new Color(0.85f, 0.82f, 0.75f), 6, 4f);
            }
            CameraFollow.Shake(0.35f, 0.35f);
            Sfx.Boom();
            foreach (var p in rainPoints)
                if (HitPlayerIfWithin(p, RainRadius, 18f)) break; // 同一阵雨最多挨一下
        }

        static Vector3 Finish(float now)
        {
            state = State.Walk;
            nextAttackAt = now + (phase2 ? Random.Range(1.6f, 2.3f) : Random.Range(2.6f, 3.5f));
            return Vector3.zero;
        }

        // ------------------------------------------------------------------
        // 氛围
        // ------------------------------------------------------------------

        static void Footsteps(Vector3 pos, float now)
        {
            if (now < nextStep) return;
            nextStep = now + (phase2 ? 0.45f : 0.6f);
            var player = GameManager.Instance != null ? GameManager.Instance.Player : null;
            if (player == null) return;
            float d = Vector3.Distance(player.position, pos);
            if (d < 22f) CameraFollow.Shake(0.08f * (1f - d / 22f) + 0.02f, 0.12f);
            Vfx.Smoke(pos, 2, new Color(0.4f, 0.36f, 0.32f, 0.45f), 0.8f);
        }

        static void Aura(Enemy e, Vector3 pos, float now)
        {
            if (now < nextAura) return;
            nextAura = now + 0.22f;
            Color c = phase2 ? profile.auraRage : profile.aura;
            Vfx.Smoke(pos + Vector3.up * 0.2f, 2, c, e.Radius * 1.2f);
        }

        static void PushAway(Vector3 at, float radius, float force)
        {
            var manager = EnemyManager.Instance;
            if (manager == null) return;
            var list = new List<Enemy>();
            manager.Query(at, radius, list);
            foreach (var other in list)
            {
                if (other == null || other.IsBoss || !other.IsAlive) continue;
                Vector3 dir = other.transform.position - at;
                dir.y = 0f;
                other.Push(dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward, force);
            }
        }

        static bool HitPlayerIfWithin(Vector3 at, float radius, float damage)
        {
            var player = GameManager.Instance != null ? GameManager.Instance.Player : null;
            if (player == null) return false;
            Vector3 d = player.position - at;
            d.y = 0f;
            if (d.magnitude > radius + 0.4f) return false;
            var health = player.GetComponent<PlayerHealth>();
            if (health == null) return false;
            health.TakeDamage(damage);
            return true;
        }
    }
}
