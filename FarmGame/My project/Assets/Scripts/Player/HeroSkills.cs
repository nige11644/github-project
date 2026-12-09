using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CuteSurvivors
{
    /// <summary>
    /// 英雄的主动技（Q / 手柄 X）和大招（R / 手柄 Y）。每个英雄一套：
    /// 骑士：旋风斩 / 圣盾冲击；法师：冰霜新星 / 陨石雨；游侠：回旋连环 / 千刃回旋。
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
        BladeStorm storm;
        readonly List<HeroTalents.Talent> talents = new List<HeroTalents.Talent>();

        /// <summary>已经学会的天赋（HUD 显示用）。</summary>
        public IReadOnlyList<HeroTalents.Talent> Talents => talents;

        public bool Has(string talentId)
        {
            foreach (var t in talents) if (t.id == talentId) return true;
            return false;
        }

        public void AddTalent(HeroTalents.Talent talent)
        {
            if (talent == null || Has(talent.id)) return;
            talents.Add(talent);
            HUD.Toast($"学会天赋：{talent.name}");
        }
        readonly Stack<Transform> idleBoomerangs = new Stack<Transform>();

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
            public bool boomerang, returning;   // 回旋镖：飞到头后掉头飞回主角
            public readonly HashSet<Enemy> hit = new HashSet<Enemy>();
        }

        /// <summary>千刃回旋：几把大回旋镖绕主角转。</summary>
        class BladeStorm
        {
            public float startedAt, endsAt, angle, damage, maxRadius;
            public Transform[] blades;
            public float[] nextHit;
        }

        // ---------------- 技能说明（主菜单和界面用） ----------------

        public static SkillInfo Skill(string heroId)
        {
            switch (heroId)
            {
                case "knight": return new SkillInfo { name = "旋风斩", description = "原地连转三圈，横扫身边的敌人", cooldown = 7f, color = new Color(1f, 0.85f, 0.45f) };
                case "ranger": return new SkillInfo { name = "回旋连环", description = "向后跃开，同时扇形扔出 6 把回旋镖，飞出去再飞回来，来回都能砍中", cooldown = 6f, color = new Color(1f, 0.72f, 0.3f) };
                default: return new SkillInfo { name = "冰霜新星", description = "冻结爆发，伤害并减速周围的敌人", cooldown = 8f, color = new Color(0.55f, 0.85f, 1f) };
            }
        }

        public static SkillInfo Ultimate(string heroId)
        {
            switch (heroId)
            {
                case "knight": return new SkillInfo { name = "圣盾冲击", description = "跃起砸地震飞一大片，之后 6 秒伤害 +50%", color = new Color(1f, 0.8f, 0.3f) };
                case "ranger": return new SkillInfo { name = "千刃回旋", description = "4 把巨型回旋镖绕身狂转 5 秒，越转越远，碰到就砍", color = new Color(1f, 0.6f, 0.2f) };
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
            EndStorm();
            talents.Clear();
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
            UpdateStorm();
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
            if (Has("k_cd") || Has("m_cd") || Has("r_cd")) cooldown *= 0.7f;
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
                case "ranger": StartBladeStorm(info.color); break;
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
            int turns = Has("k_spin4") ? 4 : 3;
            const float perTurn = 0.18f;
            float radius = Has("k_wide") ? 3.8f * 1.35f : 3.8f;
            health.GrantGrace(turns * perTurn + 0.1f);
            if (Has("k_vortex"))
            {
                // 漩涡：把周围的敌人往身边拽（负的击退）
                DamageArea(transform.position, 8f, Power(5f), -9f, source: "旋风斩");
                Vfx.Ring(Center(), color, 8f, 1f, 0.3f);
            }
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
                    Vfx.Swing(center + Vector3.up * 0.2f, startDir, radius, color, 360f, 6f, perTurn,
                              whirlwindCounterClockwise);
                    int count = DamageArea(transform.position, radius, Power(22f), 6f, source: "旋风斩");
                    if (count > 0) HitStop.Do(0.04f);
                    if (count > 0 && Has("k_lifesteal")) health.Heal(count);
                    if (Has("k_wave"))
                        for (int d = 0; d < 8; d++)
                            FireBolt(center, Quaternion.Euler(0f, d * 45f + spin * 22f, 0f) * Vector3.forward,
                                     Power(14f), 22f, 10f, 2, color);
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
                buffUntil = Time.time + (Has("k_holy") ? 12f : 6f);
                stats.TempDamageBonus = 0.5f;
                if (Has("k_holy")) health.GrantGrace(2f);
                if (Has("k_aftershock"))
                {
                    Later(0.8f, () =>
                    {
                        Vfx.Ring(at, color, 0.5f, 9f, 0.45f);
                        Vfx.Debris(at, new Color(0.45f, 0.4f, 0.35f), 12, 5f);
                        DamageArea(at, 9f, Power(72f), 10f, source: "圣盾冲击");
                        CameraFollow.Shake(0.35f, 0.25f);
                        Sfx.Boom();
                    });
                }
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
            float[] radii = Has("m_wave4") ? new[] { 2.2f, 4.1f, 6f, 8f } : new[] { 2.2f, 4.1f, 6f };
            float slow = Has("m_deepfreeze") ? 0.8f : 0.45f, slowSeconds = Has("m_deepfreeze") ? 5f : 3f;
            if (Has("m_barrier")) health.GrantGrace(2f);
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
                    int hit = DamageArea(at, r, Power(30f), 4f, slow: slow, slowSeconds: slowSeconds, exclude: alreadyHit, source: "冰霜新星");
                    if (wave == radii.Length - 1 && Has("m_shards"))
                        for (int d = 0; d < 12; d++)
                            FireBolt(at + Vector3.up * 0.8f, Quaternion.Euler(0f, d * 30f, 0f) * Vector3.forward,
                                     Power(18f), 20f, 12f, 2, ice);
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
            int meteors = Has("m_more") ? 22 : 14;
            for (int i = 0; i < meteors; i++)
            {
                float delay = 0.1f + i * (2.8f / meteors);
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
            float radius = Has("m_big") ? 3.4f * 1.4f : 3.4f;
            float damage = Power(85f) * (Has("m_big") ? 1.3f : 1f);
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
                DamageArea(target, radius, damage, 9f, source: "陨石雨");
                if (Has("m_embers"))
                    for (int k = 1; k <= 6; k++)
                        Later(k * 0.5f, () =>
                        {
                            Vfx.Burst(target + Vector3.up * 0.2f, new Color(1f, 0.45f, 0.1f), 6, 2.5f, 0.25f, 0.5f, true);
                            DamageArea(target, radius * 0.8f, Power(8f), 0f, source: "陨石雨");
                        });
                CameraFollow.Shake(0.22f, 0.15f);
                HitStop.Do(0.03f);
                Sfx.Boom();
            }
            Later(0f, Step);
        }

        // ---------------- 游侠 ----------------

        /// <summary>回旋连环：后跳，扇形扔出一圈回旋镖，飞到头再飞回来。</summary>
        void Volley(Color color) => Volley(color, false);

        void Volley(Color color, bool second)
        {
            if (!second && Has("r_double")) Later(0.3f, () => Volley(color, true));
            Vector3 forward = controller.FacingDirection;
            controller.Dash(-forward, 4f, 0.16f, playAnimation: false);
            health.GrantGrace(0.3f);
            visual?.PlaySkill(PlayerVisual.Backstep, 0.35f);
            visual?.PlayAttack(PlayerVisual.Throw);
            Later(0.08f, () =>
            {
                bool ring = Has("r_ring");
                int count = ring ? 10 : 6;
                float range = Has("r_far") ? 9f * 1.6f : 9f;
                float damage = Power(20f) * (Has("r_heavy") ? 1.5f : 1f);
                float size = Has("r_heavy") ? 1.6f : 1.1f;
                for (int i = 0; i < count; i++)
                {
                    float angle = ring ? i * 360f / count : -55f + 110f * i / (count - 1);
                    FireBoomerang(Center(), Quaternion.Euler(0f, angle, 0f) * forward, damage, 18f, range, color, size);
                }
            });
        }

        /// <summary>千刃回旋：4 把大回旋镖绕身转 5 秒，半径从 2 米涨到 6 米。</summary>
        void StartBladeStorm(Color color)
        {
            EndStorm();
            visual?.PlaySkill(PlayerVisual.Spin, 0.5f);
            Vfx.Ring(Center(), color, 1f, 6.5f, 0.5f);
            CameraFollow.Shake(0.15f, 0.12f);
            int count = Has("r_more") ? 7 : 4;
            storm = new BladeStorm
            {
                startedAt = Time.time,
                endsAt = Time.time + (Has("r_long") ? 8f : 5f),
                maxRadius = Has("r_wide") ? 9f : 6f,
                damage = Power(22f),
                blades = new Transform[count],
                nextHit = new float[count],
            };
            for (int i = 0; i < count; i++) storm.blades[i] = GetBoomerangView(color, 2.4f);
        }

        void UpdateStorm()
        {
            if (storm == null) return;
            float now = Time.time;
            if (now >= storm.endsAt) { EndStorm(); return; }

            float age = now - storm.startedAt;
            float radius = Mathf.Lerp(2f, storm.maxRadius, Mathf.Clamp01(age / 1.5f)) + Mathf.Sin(age * 3f) * 0.4f;
            storm.angle += 320f * Time.deltaTime;
            Vector3 center = Center();
            for (int i = 0; i < storm.blades.Length; i++)
            {
                float a = (storm.angle + i * 360f / storm.blades.Length) * Mathf.Deg2Rad;
                Vector3 pos = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                Transform blade = storm.blades[i];
                blade.position = pos;
                blade.Rotate(0f, 1100f * Time.deltaTime, 0f, Space.World);
                if (now >= storm.nextHit[i])
                {
                    storm.nextHit[i] = now + 0.22f;
                    DamageArea(pos, 1.5f, storm.damage, 3f, source: "千刃回旋");
                }
            }
        }

        void EndStorm()
        {
            if (storm == null) return;
            foreach (var blade in storm.blades) ReleaseBoomerangView(blade);
            storm = null;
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

        void FireBoomerang(Vector3 from, Vector3 direction, float damage, float speed, float range, Color color, float size = 1.1f)
        {
            direction.y = 0f;
            var bolt = new Bolt
            {
                view = GetBoomerangView(color, size),
                position = from,
                direction = direction.normalized,
                speed = speed,
                range = range,
                damage = damage,
                pierceLeft = 999,
                source = Skill(HeroId).name,
                boomerang = true,
            };
            bolt.view.position = from;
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
                bool done;
                if (b.boomerang)
                {
                    // 去程直线飞，到头后掉头追着主角飞回来；回程可以再砍一次同一只敌人
                    if (!b.returning && b.travelled >= b.range) { b.returning = true; b.hit.Clear(); }
                    if (b.returning)
                    {
                        Vector3 home = Center() - b.position;
                        home.y = 0f;
                        b.direction = home.sqrMagnitude > 0.001f ? home.normalized : b.direction;
                    }
                    b.position += b.direction * step;
                    b.travelled += step;
                    b.view.position = b.position;
                    b.view.Rotate(0f, 1300f * dt, 0f, Space.World);
                    Vector3 toPlayer = Center() - b.position;
                    toPlayer.y = 0f;
                    done = (b.returning && toPlayer.magnitude < 1f) || b.travelled > b.range * 4f;
                }
                else
                {
                    b.position += b.direction * step;
                    b.travelled += step;
                    b.view.position = b.position;
                    done = b.travelled >= b.range;
                }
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
            if (b.boomerang) { ReleaseBoomerangView(b.view); return; }
            b.view.gameObject.SetActive(false);
            idleBolts.Push(b.view);
        }

        /// <summary>回旋镖模型（和武器回旋镖同一个），带一道拖尾。</summary>
        Transform GetBoomerangView(Color color, float size)
        {
            Transform t;
            if (idleBoomerangs.Count > 0)
            {
                t = idleBoomerangs.Pop();
            }
            else
            {
                t = new GameObject("SkillBoomerang").transform;
                t.SetParent(effects, false);
                BoomerangModel.Create(t, BoomerangModel.Wood, "Model");
                Vfx.AddTrail(t.gameObject, Color.white, 0.5f, 0.18f);
            }
            t.localScale = Vector3.one * size;
            t.rotation = Quaternion.identity;
            var trail = t.GetComponent<TrailRenderer>();
            if (trail != null)
            {
                trail.Clear();
                trail.startColor = color;
                trail.endColor = new Color(color.r, color.g, color.b, 0f);
                trail.widthMultiplier = size * 0.6f;
            }
            t.gameObject.SetActive(true);
            return t;
        }

        void ReleaseBoomerangView(Transform t)
        {
            if (t == null) return;
            t.gameObject.SetActive(false);
            idleBoomerangs.Push(t);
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
