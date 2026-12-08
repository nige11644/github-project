using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CuteSurvivors
{
    /// <summary>
    /// 英雄的主动技（Q / 手柄 X）和大招（R / 手柄 Y）。每个英雄一套：
    /// 骑士：旋风斩 / 圣盾冲击；法师：冰霜新星 / 陨石雨；游侠：后跳齐射 / 箭雨。
    /// 大招靠击杀充能。伤害随主角伤害加成和等级成长。
    /// </summary>
    public class HeroSkills : MonoBehaviour
    {
        public struct SkillInfo
        {
            public string name;
            public string description;
            public float cooldown;
            public Color color;
        }

        [Tooltip("旋风斩刀光的旋转方向（从上往下看）。和骑士转圈动作方向不一致时，勾选/取消这一项")]
        public bool whirlwindCounterClockwise = true;

        [Tooltip("大招需要的击杀数")]
        public int ultimateKills = 70;

        public float SkillCooldown01 => skillCooldownTotal > 0f ? Mathf.Clamp01(skillCooldownLeft / skillCooldownTotal) : 0f;
        public float SkillCooldownSeconds => Mathf.Max(0f, skillCooldownLeft);
        public float UltimateCharge01 => Mathf.Clamp01((float)ultimateCharge / Mathf.Max(1, ultimateKills));
        public string HeroId => stats != null && stats.Character != null ? stats.Character.id : "mage";

        PlayerStats stats;
        PlayerController controller;
        PlayerHealth health;
        PlayerExperience experience;
        PlayerVisual visual;

        float skillCooldownLeft, skillCooldownTotal;
        int ultimateCharge;

        // 进行中的效果
        readonly List<Enemy> hits = new List<Enemy>();
        readonly List<Pending> pending = new List<Pending>();
        readonly List<Action> due = new List<Action>();
        readonly List<Bolt> bolts = new List<Bolt>();
        readonly Stack<Transform> idleBolts = new Stack<Transform>();
        Transform effects;
        float buffUntil, nextBuffSpark;
        ArrowRain rain;

        delegate void Action();

        struct Pending
        {
            public float at;
            public Action action;
        }

        class Bolt
        {
            public Transform view;
            public Vector3 position, direction;
            public float speed, travelled, range, damage;
            public int pierceLeft;
            public string source;
            public readonly HashSet<Enemy> hit = new HashSet<Enemy>();
        }

        class ArrowRain
        {
            public Vector3 center;
            public float radius, endsAt, nextTick, nextRing, damage;
        }

        // ---------------- 技能说明（主菜单和界面用） ----------------

        public static SkillInfo Skill(string heroId)
        {
            switch (heroId)
            {
                case "knight": return new SkillInfo { name = "旋风斩", description = "原地连转三圈，横扫身边的敌人", cooldown = 7f, color = new Color(1f, 0.85f, 0.45f) };
                case "ranger": return new SkillInfo { name = "后跳齐射", description = "向后跃开，同时向前射出一排穿透箭", cooldown = 6f, color = new Color(0.55f, 1f, 0.5f) };
                default: return new SkillInfo { name = "冰霜新星", description = "冻结爆发，伤害并减速周围的敌人", cooldown = 8f, color = new Color(0.55f, 0.85f, 1f) };
            }
        }

        public static SkillInfo Ultimate(string heroId)
        {
            switch (heroId)
            {
                case "knight": return new SkillInfo { name = "圣盾冲击", description = "跃起砸地震飞一大片，之后 6 秒伤害 +50%", color = new Color(1f, 0.8f, 0.3f) };
                case "ranger": return new SkillInfo { name = "箭雨", description = "在敌人最多的地方降下 4 秒箭雨", color = new Color(0.6f, 1f, 0.45f) };
                default: return new SkillInfo { name = "陨石雨", description = "3 秒内砸下十几颗陨石", color = new Color(1f, 0.5f, 0.2f) };
            }
        }

        // ---------------- 生命周期 ----------------

        void Awake()
        {
            stats = GetComponent<PlayerStats>();
            controller = GetComponent<PlayerController>();
            health = GetComponent<PlayerHealth>();
            experience = GetComponent<PlayerExperience>();
            visual = GetComponent<PlayerVisual>();
            effects = new GameObject("HeroSkillEffects").transform;
        }

        void OnEnable()
        {
            GameManager.Restarted += OnRestarted;
            EnemyManager.EnemyKilled += OnEnemyKilled;
        }

        void OnDisable()
        {
            GameManager.Restarted -= OnRestarted;
            EnemyManager.EnemyKilled -= OnEnemyKilled;
        }

        void OnEnemyKilled(Enemy enemy)
        {
            if (ultimateCharge < ultimateKills) ultimateCharge++;
        }

        void OnRestarted()
        {
            skillCooldownLeft = 0f;
            ultimateCharge = 0;
            buffUntil = 0f;
            stats.TempDamageBonus = 0f;
            pending.Clear();
            rain = null;
            foreach (var b in bolts) ReleaseBolt(b);
            bolts.Clear();
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.IsPlaying) return;

            if (skillCooldownLeft > 0f) skillCooldownLeft -= Time.deltaTime;

            if (SkillPressed() && skillCooldownLeft <= 0f) CastSkill();
            if (UltimatePressed() && ultimateCharge >= ultimateKills) CastUltimate();

            RunPending();
            UpdateBolts();
            UpdateRain();
            UpdateBuff();
        }

        static bool SkillPressed()
        {
            var k = Keyboard.current;
            var g = Gamepad.current;
            return (k != null && k.qKey.wasPressedThisFrame) || (g != null && g.buttonWest.wasPressedThisFrame);
        }

        static bool UltimatePressed()
        {
            var k = Keyboard.current;
            var g = Gamepad.current;
            return (k != null && k.rKey.wasPressedThisFrame) || (g != null && g.buttonNorth.wasPressedThisFrame);
        }

        /// <summary>技能伤害 = 基础值 × 主角伤害加成 × 等级成长（每级 +8%）。</summary>
        float Power(float baseDamage)
        {
            int level = experience != null ? experience.Level : 1;
            float multiplier = stats != null ? stats.DamageMultiplier : 1f;
            return baseDamage * multiplier * (1f + 0.08f * (level - 1));
        }

        // ---------------- 释放 ----------------

        // 当前正在结算的技能名（伤害统计用）。技能的延迟效果在释放时记下自己的名字。
        string currentSource;

        void CastSkill()
        {
            SkillInfo info = Skill(HeroId);
            currentSource = info.name;
            float cooldown = info.cooldown * (stats != null ? stats.CooldownMultiplier : 1f);
            skillCooldownLeft = skillCooldownTotal = cooldown;
            Sfx.Skill();

            switch (HeroId)
            {
                case "knight": Whirlwind(info.color); break;
                case "ranger": Volley(info.color); break;
                default: FrostNova(info.color); break;
            }
        }

        void CastUltimate()
        {
            ultimateCharge = 0;
            SkillInfo info = Ultimate(HeroId);
            currentSource = info.name;
            Sfx.Ultimate();
            HUD.Toast($"<size=34>{info.name}！</size>");

            switch (HeroId)
            {
                case "knight": ShieldSlam(info.color); break;
                case "ranger": StartArrowRain(info.color); break;
                default: MeteorShower(info.color); break;
            }
        }

        // ---------------- 骑士 ----------------

        /// <summary>
        /// 旋风斩：角色身体由代码带着转 3 圈（每圈 0.18 秒），刀光轨迹同方向、同速度地跟着转，
        /// 刀头始终在剑的位置，不会出现「人往左转、光往右转」的别扭感。
        /// </summary>
        void Whirlwind(Color color)
        {
            const int turns = 3;
            const float perTurn = 0.18f;
            health.GrantGrace(turns * perTurn + 0.1f);
            visual?.ForceAttack(PlayerVisual.Slash);
            visual?.SpinModel(turns, turns * perTurn, whirlwindCounterClockwise);

            // 刀光从「身后」起扫一整圈，刀头正好从角色面朝的方向开始
            Vector3 startDir = -controller.FacingDirection;
            for (int i = 0; i < turns; i++)
            {
                int spin = i;
                Later(i * perTurn, () =>
                {
                    Vector3 center = Center();
                    Vfx.Swing(center + Vector3.up * 0.2f, startDir, 3.8f, color, 360f, 6f, perTurn,
                              whirlwindCounterClockwise);
                    int count = DamageArea(transform.position, 3.8f, Power(22f), 6f, source: "旋风斩");
                    if (count > 0) HitStop.Do(0.04f);
                    CameraFollow.Shake(0.12f, 0.1f);
                });
            }
        }

        void ShieldSlam(Color color)
        {
            health.GrantGrace(1.2f);
            visual?.PlaySkill(PlayerVisual.Leap, 0.7f);
            Vfx.MagicCircle(transform.position, 4f, color, 0.6f);
            Later(0.25f, () =>
            {
                Vector3 at = transform.position;
                at.y = 0f;
                Vfx.Flash(at + Vector3.up * 2f, color, 14f, 7f, 0.35f);
                Vfx.Scorch(at, 4.5f, new Color(0.1f, 0.07f, 0.04f, 0.65f), 5f);
                Vfx.Debris(at, new Color(0.45f, 0.4f, 0.35f), 22, 6f);
                Vfx.ImpactFlash(at, 5f, color, 0.3f);
                Vfx.Smoke(at, 10, new Color(0.35f, 0.32f, 0.3f, 0.55f), 2.5f);
                for (int i = 0; i < 12; i++)
                {
                    Vector3 dir = Quaternion.Euler(0f, i * 30f + Random.Range(-8f, 8f), 0f) * Vector3.forward;
                    Vfx.Spike(at + dir * Random.Range(2.2f, 3f), dir, 28f, Random.Range(1.2f, 1.9f), 0.4f,
                              new Color(1f, 0.82f, 0.35f), 1.3f);
                }
                Vfx.Ring(at, color, 0.5f, 9f, 0.5f);
                Vfx.Ring(at, Color.white, 0.3f, 5f, 0.3f);
                Vfx.Burst(at + Vector3.up * 0.5f, color, 80, 10f, 0.35f, 0.8f, true);
                DamageArea(at, 9f, Power(120f), 14f, source: "圣盾冲击");
                CameraFollow.Shake(0.5f, 0.35f);
                HitStop.Do(0.12f);
                Sfx.Boom();
                buffUntil = Time.time + 6f;
                stats.TempDamageBonus = 0.5f;
            });
        }

        void UpdateBuff()
        {
            if (buffUntil <= 0f) return;
            if (Time.time >= buffUntil)
            {
                buffUntil = 0f;
                stats.TempDamageBonus = 0f;
                return;
            }
            if (Time.time >= nextBuffSpark)
            {
                nextBuffSpark = Time.time + 0.15f;
                Vfx.Burst(transform.position + Vector3.up * 0.3f, new Color(1f, 0.8f, 0.3f), 3, 3f, 0.18f, 0.6f, true);
            }
        }

        // ---------------- 法师 ----------------

        /// <summary>
        /// 冰霜新星：三波冰刺由内向外依次冒出，每波都更靠外、更倾斜（学自 z4gon 冰霜攻击）。
        /// 每一波只伤害它扫到的敌人，同一只怪不会被重复伤害，画面和伤害完全同步。
        /// </summary>
        void FrostNova(Color color)
        {
            visual?.PlaySkill(PlayerVisual.Nova, 0.45f);
            Vector3 at = transform.position;
            at.y = 0f;
            var alreadyHit = new HashSet<Enemy>();
            float[] radii = { 2.2f, 4.1f, 6f };
            Color ice = new Color(0.72f, 0.9f, 1f);
            Vfx.Flash(at + Vector3.up * 1.5f, color, 9f, 3f, 0.25f);
            Vfx.MagicCircle(at, 2.8f, color, 0.9f);

            for (int k = 0; k < radii.Length; k++)
            {
                int wave = k;
                Later(wave * 0.12f, () =>
                {
                    float r = radii[wave];
                    float inner = wave == 0 ? 0.6f : radii[wave - 1];
                    int count = 7 + wave * 5;
                    for (int i = 0; i < count; i++)
                    {
                        float angle = (i + Random.value * 0.6f) / count * 360f + wave * 17f;
                        Vector3 dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                        Vector3 pos = at + dir * Random.Range(inner + 0.3f, r);
                        float height = (1.5f - 0.25f * wave) * Random.Range(0.75f, 1.2f);
                        Vfx.Spike(pos, dir, 10f + wave * 14f + Random.Range(-5f, 5f), height,
                                  Random.Range(0.28f, 0.42f), ice, 1.2f - wave * 0.15f);
                    }
                    Vfx.Ring(at, color, inner, r + 0.3f, 0.3f);
                    Vfx.Burst(at + Vector3.up * 0.4f, color, 14 + wave * 8, 4f + wave * 2f, 0.22f, 0.5f);
                    int hit = DamageArea(at, r, Power(30f), 4f, slow: 0.45f, slowSeconds: 3f, exclude: alreadyHit, source: "冰霜新星");
                    if (hit > 0 && wave == 0) HitStop.Do(0.05f);
                    CameraFollow.Shake(0.08f + wave * 0.05f, 0.1f);
                });
            }
        }

        void MeteorShower(Color color)
        {
            visual?.PlaySkill(PlayerVisual.Summon, 1f);
            Vfx.MagicCircle(transform.position, 2.5f, color, 3f);
            var targets = new List<Enemy>();
            for (int i = 0; i < 14; i++)
            {
                float delay = 0.1f + i * 0.2f;
                Later(delay, () =>
                {
                    Vector3 target = PickMeteorTarget(targets);
                    LaunchMeteor(target, color);
                });
            }
        }

        Vector3 PickMeteorTarget(List<Enemy> buffer)
        {
            Vector3 me = transform.position;
            if (EnemyManager.Instance != null && Random.value < 0.7f)
            {
                buffer.Clear();
                EnemyManager.Instance.Query(me, 13f, buffer);
                if (buffer.Count > 0)
                {
                    Vector3 p = buffer[Random.Range(0, buffer.Count)].transform.position;
                    p.y = 0f;
                    return p;
                }
            }
            Vector2 offset = Random.insideUnitCircle * 10f;
            return new Vector3(me.x + offset.x, 0f, me.z + offset.y);
        }

        /// <summary>
        /// 一颗陨石的完整演出（学自 Unity 官方 VFX Graph 陨石示例的分层）：
        /// 预警圈（填满即落地）→ 斜着砸下、沿途掉火星 → 撞击闪光 + 冲击环 + 震屏 + 伤害 → 碎石飞溅、地面焦痕慢慢淡去。
        /// </summary>
        void LaunchMeteor(Vector3 target, Color color)
        {
            const float fall = 0.6f;
            const float radius = 3.4f;
            Vfx.Telegraph(target, radius, new Color(1f, 0.35f, 0.15f), fall);

            Transform view = GetBoltView(color, 1.1f);
            Vector3 from = target + new Vector3(-4f, 14f, -3f);
            view.position = from;
            float start = Time.time;

            void Step()
            {
                float t = (Time.time - start) / fall;
                if (t < 1f)
                {
                    view.position = Vector3.Lerp(from, target, t * t);
                    if (Random.value < 0.6f)
                        Vfx.Burst(view.position, color, 1, 1.5f, 0.3f, 0.45f);
                    Later(0f, Step);
                    return;
                }
                view.gameObject.SetActive(false);
                idleBolts.Push(view);

                Vfx.Flash(target + Vector3.up * 1.2f, color, 9f, 6f, 0.25f);
                Vfx.Ring(target, Color.white, 0.3f, radius * 0.6f, 0.15f);
                Vfx.Ring(target, color, 0.5f, radius, 0.35f);
                Vfx.Burst(target + Vector3.up * 0.3f, color, 30, 8f, 0.3f, 0.6f, true);
                Vfx.Debris(target, new Color(0.36f, 0.3f, 0.27f), 10, 4f);
                Vfx.ImpactFlash(target, radius, color);
                Vfx.Smoke(target, 5, new Color(0.25f, 0.22f, 0.22f, 0.6f), 1.2f);
                Vfx.Scorch(target, radius * 0.85f, new Color(0.08f, 0.05f, 0.04f, 0.7f), 4f);
                DamageArea(target, radius, Power(85f), 9f, source: "陨石雨");
                CameraFollow.Shake(0.22f, 0.15f);
                HitStop.Do(0.03f);
                Sfx.Boom();
            }
            Later(0f, Step);
        }

        // ---------------- 游侠 ----------------

        void Volley(Color color)
        {
            Vector3 forward = controller.FacingDirection;
            controller.Dash(-forward, 4f, 0.16f, playAnimation: false);
            health.GrantGrace(0.3f);
            visual?.PlaySkill(PlayerVisual.Backstep, 0.35f);
            Later(0.08f, () =>
            {
                const int count = 7;
                for (int i = 0; i < count; i++)
                {
                    float angle = -30f + 60f * i / (count - 1);
                    FireBolt(Center(), Quaternion.Euler(0f, angle, 0f) * forward, Power(24f), 30f, 17f, 3, color);
                }
            });
        }

        void StartArrowRain(Color color)
        {
            visual?.PlaySkill(PlayerVisual.ShootUp, 0.6f);
            Vector3 center = transform.position + controller.FacingDirection * 6f;
            if (EnemyManager.Instance != null)
            {
                Enemy nearest = EnemyManager.Instance.FindNearest(transform.position, 15f);
                if (nearest != null) center = nearest.transform.position;
            }
            center.y = 0f;
            rain = new ArrowRain { center = center, radius = 5.5f, endsAt = Time.time + 4f, damage = Power(16f) };
            Vfx.MagicCircle(center, 5.5f, color, 4f);
            rainColor = color;
        }

        Color rainColor;

        void UpdateRain()
        {
            if (rain == null) return;
            float now = Time.time;
            if (now >= rain.endsAt) { rain = null; return; }

            if (now >= rain.nextRing)
            {
                rain.nextRing = now + 0.5f;
                Vfx.Ring(rain.center, rainColor, rain.radius, rain.radius + 0.3f, 0.5f);
            }
            if (now >= rain.nextTick)
            {
                rain.nextTick = now + 0.2f;
                for (int i = 0; i < 6; i++)
                {
                    Vector2 o = Random.insideUnitCircle * rain.radius;
                    Vector3 ground = rain.center + new Vector3(o.x, 0.05f, o.y);
                    Vfx.Streak(ground + new Vector3(-0.8f, 7f, -0.5f), ground, rainColor, 0.12f);
                }
                DamageArea(rain.center, rain.radius, rain.damage, 1.5f, source: "箭雨");
            }
        }

        // ---------------- 飞行物 ----------------

        void FireBolt(Vector3 from, Vector3 direction, float damage, float speed, float range, int pierce, Color color)
        {
            direction.y = 0f;
            var bolt = new Bolt
            {
                view = GetBoltView(color, 0.35f),
                position = from,
                direction = direction.normalized,
                speed = speed,
                range = range,
                damage = damage,
                pierceLeft = pierce,
                source = Skill(HeroId).name,
            };
            bolt.view.position = from;
            bolt.view.rotation = Quaternion.LookRotation(bolt.direction);
            bolts.Add(bolt);
        }

        void UpdateBolts()
        {
            if (bolts.Count == 0) return;
            float dt = Time.deltaTime;
            for (int i = bolts.Count - 1; i >= 0; i--)
            {
                Bolt b = bolts[i];
                float step = b.speed * dt;
                b.position += b.direction * step;
                b.travelled += step;
                b.view.position = b.position;

                bool done = b.travelled >= b.range;
                if (!done && EnemyManager.Instance != null)
                {
                    hits.Clear();
                    EnemyManager.Instance.Query(b.position, 1.5f, hits);
                    foreach (var e in hits)
                    {
                        if (e == null || !e.IsAlive || b.hit.Contains(e)) continue;
                        Vector3 d = e.transform.position - b.position;
                        d.y = 0f;
                        if (d.magnitude > e.Radius + 0.4f) continue;
                        b.hit.Add(e);
                        e.TakeDamage(b.damage, b.direction, 4f, b.source);
                        if (--b.pierceLeft < 0) { done = true; break; }
                    }
                }
                if (done)
                {
                    ReleaseBolt(b);
                    bolts.RemoveAt(i);
                }
            }
        }

        Transform GetBoltView(Color color, float size)
        {
            Transform t;
            if (idleBolts.Count > 0)
            {
                t = idleBolts.Pop();
            }
            else
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = "SkillBolt";
                Destroy(go.GetComponent<Collider>());
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = Vfx.SolidMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.transform.SetParent(effects, false);
                Vfx.AddTrail(go, Color.white, 0.4f, 0.2f);
                t = go.transform;
            }
            t.localScale = Vector3.one * size;
            var renderer = t.GetComponent<Renderer>();
            Vfx.Tint(renderer, color);
            var trail = t.GetComponent<TrailRenderer>();
            if (trail != null)
            {
                trail.Clear();
                trail.startColor = color;
                trail.endColor = new Color(color.r, color.g, color.b, 0f);
                trail.widthMultiplier = size;
            }
            t.gameObject.SetActive(true);
            return t;
        }

        void ReleaseBolt(Bolt b)
        {
            if (b.view == null) return;
            b.view.gameObject.SetActive(false);
            idleBolts.Push(b.view);
        }

        // ---------------- 工具 ----------------

        Vector3 Center()
        {
            Vector3 p = transform.position;
            p.y = 0.8f;
            return p;
        }

        /// <summary>对圆形范围内的敌人造成伤害，返回命中数。可附带减速。</summary>
        int DamageArea(Vector3 center, float radius, float damage, float push, float slow = 0f, float slowSeconds = 0f,
                       HashSet<Enemy> exclude = null, string source = null)
        {
            if (EnemyManager.Instance == null) return 0;
            hits.Clear();
            EnemyManager.Instance.Query(center, radius, hits);
            int count = 0;
            foreach (var e in hits)
            {
                if (e == null || !e.IsAlive) continue;
                Vector3 d = e.transform.position - center;
                d.y = 0f;
                if (d.magnitude > radius + e.Radius) continue;
                if (exclude != null && !exclude.Add(e)) continue;
                if (slow > 0f) e.Slow(slow, slowSeconds);
                e.TakeDamage(damage, d, push, source ?? currentSource);
                count++;
            }
            return count;
        }

        void Later(float delay, Action action) =>
            pending.Add(new Pending { at = Time.time + delay, action = action });

        void RunPending()
        {
            if (pending.Count == 0) return;
            float now = Time.time;
            // 先取出到期的再执行，执行时可能会加入新的待办。
            due.Clear();
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                if (pending[i].at > now) continue;
                due.Add(pending[i].action);
                pending.RemoveAt(i);
            }
            for (int i = due.Count - 1; i >= 0; i--) due[i]();
        }
    }
}
