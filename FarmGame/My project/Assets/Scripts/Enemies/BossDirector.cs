using System.Collections.Generic;
using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// Boss 导演：管三个 Boss 的出场演出、招式和二阶段，让 Boss 有压迫感。
    /// 每个招式都先在地上出预警，预警画多远、多大，实际就打多远、多大。
    ///
    /// 骷髅王（亡者之主）：裂地猛击 / 亡者冲锋（冲到预警线尽头为止）/ 召唤骷髅 / 二阶段陨骨雨
    /// 恶魔领主（地狱之门）：熔岩践踏 / 地狱火柱（一路朝主角依次喷发）/ 召唤小恶魔 / 二阶段地狱火雨
    /// 暗影巨龙（从天而降）：暗影吐息 / 暗影俯冲（落在预警圈中心）/ 召唤幽灵 / 二阶段暗影火雨
    /// 二阶段（血量低于一半）：停下来狂吼、变色，移动更快、出招更密。
    /// </summary>
    public static class BossDirector
    {
        enum State { Intro, Walk, SlamWindup, BreathWindup, ChargeWindup, Charging, Summon, BoneRain, Hellfire, Roar }
        enum Kind { SkeletonKing, DemonLord, ShadowDragon }

        /// <summary>每个 Boss 的名字、横幅副标题、预警和雾气颜色。巨龙近身用喷火代替砸地。</summary>
        struct Profile
        {
            public string subtitle, rageSubtitle;
            public Kind kind;
            public Color warn, aura, auraRage, rain, debris;
        }

        static Profile ProfileFor(Enemy e)
        {
            switch (e.Data.id)
            {
                case "boss_demon_lord":
                    return new Profile
                    {
                        kind = Kind.DemonLord, debris = new Color(0.25f, 0.12f, 0.08f),
                        subtitle = "地狱之门已经打开", rageSubtitle = "地狱火柱从地下喷涌而出",
                        warn = new Color(1f, 0.35f, 0.08f), aura = new Color(0.5f, 0.08f, 0.04f, 0.5f),
                        auraRage = new Color(0.95f, 0.3f, 0.05f, 0.55f), rain = new Color(1f, 0.5f, 0.15f),
                    };
                case "boss_shadow_dragon":
                    return new Profile
                    {
                        kind = Kind.ShadowDragon, debris = new Color(0.22f, 0.12f, 0.28f),
                        subtitle = "黑暗从天而降", rageSubtitle = "暗影火雨倾泻而下",
                        warn = new Color(0.8f, 0.3f, 1f), aura = new Color(0.25f, 0.08f, 0.35f, 0.5f),
                        auraRage = new Color(0.6f, 0.15f, 0.85f, 0.55f), rain = new Color(0.75f, 0.4f, 1f),
                    };
                default:
                    return new Profile
                    {
                        kind = Kind.SkeletonKing, debris = new Color(0.85f, 0.82f, 0.75f),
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
            public Vector3 chargeDir, breathDir, chargeEnd;
            public float chargeSpeed, pillarStart;
            public int pillarIdx;
            public bool dive, chargeHit, pillarHit;
            public readonly List<Vector3> rainPoints = new List<Vector3>();
            public Color Warn => profile.warn;
            public Light glow;   // 照亮 Boss 的点光，夜里更亮，免得只看到一团黑影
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
        const float ChargeLength = 14f;    // 冲锋预警 5 个圈 × 2.8 米，冲锋就冲这么远
        const float ChargeLaneRadius = 1.7f;
        const float DiveRadius = 3.2f;
        const float DiveMaxRange = 16f;
        const int PillarCount = 6;
        const float PillarSpacing = 2.4f;
        const float PillarRadius = 1.6f;
        const float PillarStagger = 0.13f;

        static BossDirector()
        {
            GameManager.Restarted += () =>
            {
                foreach (var c in active.Values) if (c.glow != null) Object.Destroy(c.glow.gameObject);
                active.Clear();
            };
        }

        /// <summary>Boss 这一帧该朝哪看：蓄力冲锋、冲锋、俯冲、吐息时朝出招方向，其余时候看着主角。</summary>
        public static Vector3 Facing(Enemy e, Vector3 chase)
        {
            if (e == null || !active.TryGetValue(e, out var c)) return chase;
            switch (c.state)
            {
                case State.ChargeWindup:
                case State.Charging:
                    return c.chargeDir;
                case State.BreathWindup:
                    return c.breathDir;
            }
            return chase;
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
            var lightGo = new GameObject("BossGlow");
            lightGo.transform.SetParent(e.transform, false);
            lightGo.transform.localPosition = Vector3.up * Mathf.Max(3f, e.Radius * 2.5f);
            cur.glow = lightGo.AddComponent<Light>();
            cur.glow.type = LightType.Point;
            cur.glow.shadows = LightShadows.None;
            cur.glow.range = Mathf.Max(10f, e.Radius * 7f);
            cur.glow.color = Color.Lerp(profile.warn, Color.white, 0.55f);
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
            if (active.TryGetValue(e, out var dead) && dead.glow != null) Object.Destroy(dead.glow.gameObject);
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
                {
                    state = State.Charging;
                    Vector3 left = cur.chargeEnd - pos;
                    left.y = 0f;
                    // 俯冲 0.55 秒落到圈里；冲锋固定速度。超时兜底：被墓碑挡住也不会一直冲
                    cur.chargeSpeed = cur.dive ? Mathf.Max(12f, left.magnitude / 0.55f) : (phase2 ? 18f : 15f);
                    stateUntil = now + left.magnitude / cur.chargeSpeed + 0.5f;
                    e.SetDashing(true, cur.dive ? 1.6f : 2.2f);
                    CameraFollow.Shake(0.25f, 0.3f);
                    return Vector3.zero;
                }

                case State.Charging:
                {
                    Vector3 left = cur.chargeEnd - pos;
                    left.y = 0f;
                    bool arrived = left.magnitude < 0.35f || Vector3.Dot(left, chargeDir) <= 0f || now >= stateUntil;
                    if (!arrived)
                    {
                        if (Mathf.Repeat(now, 0.1f) < dt)
                        {
                            if (cur.dive) Vfx.Smoke(pos, 2, profile.aura, 1.2f);
                            else Vfx.Debris(pos, new Color(0.45f, 0.4f, 0.35f), 4, 3f);
                        }
                        if (!cur.dive) ChargeHit(e, pos);
                        // 最后一帧不冲过头：正好停在预警线尽头
                        float step = Mathf.Min(cur.chargeSpeed, left.magnitude / Mathf.Max(dt, 0.0001f));
                        return left.normalized * step;
                    }
                    EndCharge(e);
                    if (cur.dive) DiveLand(e, pos);
                    return Finish(now);
                }

                case State.Summon:
                    if (now < stateUntil) return Vector3.zero;
                    SummonMinions(e, pos);
                    return Finish(now);

                case State.BoneRain:
                    // 骨刺落下前 Boss 还会慢慢逼近，逼着主角一边躲预警圈一边拉开距离
                    if (now < stateUntil) return chase * speed * 0.5f;
                    RainImpact();
                    return Finish(now);

                case State.Hellfire:
                    // 火柱从 Boss 脚边一路朝主角依次喷出，每根都落在自己的预警圈上
                    while (cur.pillarIdx < rainPoints.Count && now >= cur.pillarStart + cur.pillarIdx * PillarStagger)
                        EruptPillar(rainPoints[cur.pillarIdx++]);
                    if (cur.pillarIdx < rainPoints.Count) return Vector3.zero;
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
                Vfx.MagicCircle(pos, 4f, Warn, 1.1f);
                return;
            }
            if (phase2 && attackCount % 3 == 0)
            {
                StartBoneRain(now);
                e.PlayCast();
                return;
            }
            switch (profile.kind)
            {
                case Kind.ShadowDragon:
                    if (distance < 9f) StartBreath(e, pos, chase, now);
                    else StartDive(e, pos, now);
                    return;
                case Kind.DemonLord:
                    if (distance < 7f) StartSlam(e, pos, now);
                    else StartHellfire(e, pos, chase, now);
                    return;
                default:
                    if (distance < 7f) StartSlam(e, pos, now);
                    else StartCharge(e, pos, chase, now);
                    return;
            }
        }

        static void StartSlam(Enemy e, Vector3 pos, float now)
        {
            state = State.SlamWindup;
            stateUntil = now + (phase2 ? 0.75f : 0.95f);
            Vfx.Telegraph(pos, SlamRadius, Warn, stateUntil - now);
            e.PlaySmash();
        }

        /// <summary>骷髅王：亡者冲锋。预警画到哪，就冲到哪。</summary>
        static void StartCharge(Enemy e, Vector3 pos, Vector3 chase, float now)
        {
            state = State.ChargeWindup;
            stateUntil = now + (phase2 ? 0.6f : 0.85f);
            chargeDir = chase;
            cur.dive = false;
            cur.chargeHit = false;
            cur.chargeEnd = new Vector3(pos.x, 0f, pos.z) + chase * ChargeLength;
            float hold = stateUntil - now + ChargeLength / (phase2 ? 18f : 15f);
            for (int i = 1; i <= 5; i++)
                Vfx.Telegraph(pos + chase * (i * ChargeLength / 5f), ChargeLaneRadius, Warn, hold);
        }

        /// <summary>巨龙：扇形吐息，先在地上铺满三排预警圈。</summary>
        static void StartBreath(Enemy e, Vector3 pos, Vector3 chase, float now)
        {
            state = State.BreathWindup;
            stateUntil = now + (phase2 ? 0.8f : 1f);
            breathDir = chase;
            for (int row = 1; row <= 3; row++)
                for (int k = -row; k <= row; k++)
                    Vfx.Telegraph(pos + Quaternion.Euler(0f, k * 13f, 0f) * chase * (row * 2.7f), 1.3f, Warn, stateUntil - now);
            e.PlayCast();
        }

        /// <summary>巨龙：锁定主角脚下画一个大圈，蓄力后直扑过去，落地正好砸在圈中心。</summary>
        static void StartDive(Enemy e, Vector3 pos, float now)
        {
            var player = GameManager.Instance != null ? GameManager.Instance.Player : null;
            if (player == null) return;
            Vector3 from = new Vector3(pos.x, 0f, pos.z);
            Vector3 to = player.position - from;
            to.y = 0f;
            if (to.magnitude > DiveMaxRange) to = to.normalized * DiveMaxRange;
            if (to.sqrMagnitude < 0.01f) return;
            state = State.ChargeWindup;
            stateUntil = now + (phase2 ? 0.75f : 0.95f);
            chargeDir = to.normalized;
            cur.dive = true;
            cur.chargeEnd = from + to;
            float hold = stateUntil - now + 0.55f;
            Vfx.Telegraph(cur.chargeEnd, DiveRadius, Warn, hold);
            e.PlayCast();
            Vfx.Smoke(pos, 6, profile.aura, 2.5f);
        }

        /// <summary>恶魔领主：从脚边朝主角一路画出火柱预警，然后一根接一根喷发。</summary>
        static void StartHellfire(Enemy e, Vector3 pos, Vector3 chase, float now)
        {
            state = State.Hellfire;
            cur.pillarStart = now + (phase2 ? 0.65f : 0.85f);
            cur.pillarIdx = 0;
            cur.pillarHit = false;
            rainPoints.Clear();
            Vector3 from = new Vector3(pos.x, 0f, pos.z);
            for (int i = 1; i <= PillarCount; i++)
            {
                Vector3 p = from + chase * (i * PillarSpacing);
                rainPoints.Add(p);
                Vfx.Telegraph(p, PillarRadius, Warn, cur.pillarStart - now + (i - 1) * PillarStagger);
            }
            e.PlayCast();
            Vfx.Cfx(l => l.cfxFireExplosion, pos + Vector3.up * 0.3f, 1.2f);
        }

        static void EruptPillar(Vector3 p)
        {
            if (!Vfx.Cfx(l => l.cfxFireExplosion, p + Vector3.up * 0.3f, 1.4f)) Vfx.ImpactPrefab(p + Vector3.up * 0.3f, 1.2f);
            Vfx.Burst(p + Vector3.up * 1.2f, profile.rain, 8, 7f, 0.4f, 0.5f, true);
            Vfx.Scorch(p, PillarRadius, new Color(0.12f, 0.04f, 0.02f, 0.7f), 3f);
            Vfx.Flash(p + Vector3.up * 1.5f, profile.rain, 8f, 5f, 0.25f);
            CameraFollow.Shake(0.15f, 0.15f);
            Sfx.Boom();
            if (!cur.pillarHit && HitPlayerIfWithin(p, PillarRadius, phase2 ? 24f : 18f)) cur.pillarHit = true;
        }

        static void ChargeHit(Enemy e, Vector3 pos)
        {
            if (cur.chargeHit) return;
            if (HitPlayerIfWithin(pos, Mathf.Max(ChargeLaneRadius, e.Radius + 0.6f), phase2 ? 30f : 24f)) cur.chargeHit = true;
        }

        static void DiveLand(Enemy e, Vector3 pos)
        {
            Vector3 at = new Vector3(pos.x, 0f, pos.z);
            e.PlaySmash();
            Vfx.Cfx(l => l.cfxExplosion, at + Vector3.up * 0.6f, 2.5f);
            Vfx.Cfx(l => l.cfxGroundHit, at + Vector3.up * 0.2f, DiveRadius * 0.6f);
            Vfx.GroundCrack(at, DiveRadius, Warn, 1.2f);
            Vfx.Scorch(at, DiveRadius, new Color(0.08f, 0.03f, 0.1f, 0.7f), 4f);
            Vfx.Debris(at, profile.debris, 18, 6f);
            Vfx.Flash(at + Vector3.up * 2f, profile.rain, 14f, 7f, 0.35f);
            CameraFollow.Shake(0.5f, 0.45f);
            Sfx.Boom();
            PushAway(at, DiveRadius + 2f, 10f);
            HitPlayerIfWithin(at, DiveRadius, phase2 ? 32f : 26f);
        }

        static void Slam(Enemy e, Vector3 pos)
        {
            Vector3 at = new Vector3(pos.x, 0f, pos.z);
            Vfx.ImpactPrefab(at + Vector3.up * 0.3f, 2.4f, true);
            Vfx.Cfx(l => l.cfxGroundHit, at + Vector3.up * 0.2f, SlamRadius * 0.6f);
            if (profile.kind == Kind.DemonLord)
            {
                // 熔岩践踏：裂缝里喷火
                Vfx.Cfx(l => l.cfxFireExplosion, at + Vector3.up * 0.5f, 2.2f);
                for (int i = 0; i < 5; i++)
                    Vfx.Cfx(l => l.cfxFireExplosion, at + Quaternion.Euler(0f, i * 72f, 0f) * Vector3.forward * SlamRadius * 0.65f, 0.9f);
                Vfx.Flash(at + Vector3.up * 2f, profile.rain, 14f, 7f, 0.35f);
            }
            else Vfx.Cfx(l => l.cfxExplosion, at + Vector3.up * 0.8f, 2f);
            Vfx.GroundCrack(at, SlamRadius * 0.8f, Warn, 1.2f);
            Vfx.Debris(at, profile.debris, 24, 6f);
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
            if (profile.kind == Kind.DemonLord) Vfx.Cfx(l => l.cfxFireExplosion, pos + Vector3.up * 0.3f, 1.5f); // 地狱之门喷出小恶魔
            else Vfx.Cfx(l => l.cfxSoulsEscape, pos + Vector3.up * 0.5f, 2.5f);   // 亡魂升起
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
                bool shown;
                switch (profile.kind)
                {
                    case Kind.DemonLord: shown = Vfx.Cfx(l => l.cfxFireExplosion, p + Vector3.up * 0.3f, 1f); break;   // 地狱火雨
                    case Kind.ShadowDragon: shown = Vfx.Cfx(l => l.cfxExplosion, p + Vector3.up * 0.4f, 0.9f); break; // 暗影火雨
                    default: shown = Vfx.Cfx(l => l.cfxGroundHit, p + Vector3.up * 0.2f, 1f); break;                  // 骨刺扎地
                }
                if (!shown) Vfx.ImpactPrefab(p + Vector3.up * 0.2f, 1f);
                Vfx.Debris(p, profile.debris, 6, 4f);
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
            if (cur.glow != null) cur.glow.intensity = Mathf.Lerp(1.2f, 4f, DayNight.NightAmount) * (phase2 ? 1.3f : 1f);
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
