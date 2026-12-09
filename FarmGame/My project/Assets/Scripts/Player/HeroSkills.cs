using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CuteSurvivors
{
    /// <summary>
    /// 英雄的主动技（Q / 手柄 X）和大招（R / 手柄 Y）。每个英雄一套：
    /// 骑士：旋风斩 / 圣盾冲击；法师：冰霜新星 / 陨石雨；游侠：后跳齐射 / 箭雨；野蛮人：跳砸 / 狂暴；盗贼：穿影步 / 影袭。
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
        Transform effects;
        float buffUntil, nextBuffSpark;
        ArrowRain rain;
        float rageUntil, nextRageSpark;
        readonly Stack<Transform> idleArrows = new Stack<Transform>();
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
            public bool arrow;                  // 箭（奇幻武器包的箭模型）
            public BoltLook look;
            public readonly HashSet<Enemy> hit = new HashSet<Enemy>();
        }

        class ArrowRain
        {
            public Vector3 center;
            public float radius, endsAt, nextTick, nextRing, damage;
            public bool follow;
        }

        // ---------------- 技能说明（主菜单和界面用） ----------------

        public static SkillInfo Skill(string heroId)
        {
            switch (heroId)
            {
                case "knight": return new SkillInfo { name = "旋风斩", description = "原地连转三圈，横扫身边的敌人", cooldown = 7f, color = new Color(1f, 0.85f, 0.45f) };
                case "ranger": return new SkillInfo { name = "后跳齐射", description = "向后跃开，同时向前射出一排穿透箭", cooldown = 6f, color = new Color(0.55f, 1f, 0.5f) };
                case "barbarian": return new SkillInfo { name = "跳砸", description = "跃向前方，落地砸出震波并震晕敌人", cooldown = 7f, color = new Color(1f, 0.55f, 0.25f) };
                case "rogue": return new SkillInfo { name = "穿影步", description = "向前瞬移穿过敌群，沿途斩伤并让敌人中毒", cooldown = 6f, color = new Color(0.65f, 0.6f, 0.9f) };
                default: return new SkillInfo { name = "冰霜新星", description = "冻结爆发，伤害并减速周围的敌人", cooldown = 8f, color = new Color(0.55f, 0.85f, 1f) };
            }
        }

        public static SkillInfo Ultimate(string heroId)
        {
            switch (heroId)
            {
                case "knight": return new SkillInfo { name = "圣盾冲击", description = "跃起砸地震飞一大片，之后 6 秒伤害 +50%", color = new Color(1f, 0.8f, 0.3f) };
                case "ranger": return new SkillInfo { name = "箭雨", description = "在敌人最多的地方降下 4 秒箭雨", color = new Color(0.6f, 1f, 0.45f) };
                case "barbarian": return new SkillInfo { name = "狂暴", description = "8 秒内伤害 +60%，每次击杀回复生命", color = new Color(1f, 0.3f, 0.2f) };
                case "rogue": return new SkillInfo { name = "影袭", description = "在附近的敌人之间连续闪现，斩杀 8 次", color = new Color(0.75f, 0.5f, 1f) };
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
            // 野蛮人狂暴：击杀回血
            if (Time.time < rageUntil) health.Heal(Has("b_rage_heal") ? 3f : 1f);
        }

        void OnRestarted()
        {
            skillCooldownLeft = 0f;
            ultimateCharge = 0;
            buffUntil = 0f;
            stats.TempDamageBonus = 0f;
            pending.Clear();
            rain = null;
            rageUntil = 0f;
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
            UpdateRain();
            UpdateRage();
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
                case "barbarian": LeapSlam(info.color); break;
                case "rogue": ShadowStep(info.color); break;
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
                case "barbarian": StartRage(info.color); break;
                case "rogue": ShadowStrike(info.color); break;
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
                    // 旋转刀光：Cartoon FX 的 360° 刀光（原来那圈代码画的黄色光带太粗糙，只在没导入时兜底）
                    if (!Vfx.Cfx(l => l.cfxSpinPlain, center + Vector3.up * 0.3f, radius * 0.5f))
                        Vfx.Swing(center + Vector3.up * 0.2f, startDir, radius, color, 360f, 6f, perTurn,
                                  whirlwindCounterClockwise);
                    // 再加三道现成刀光（Free Slash VFX），每圈错开 40°，转起来像一圈刀浪
                    Vector3 ground = transform.position;
                    ground.y = 0.6f;
                    for (int k = 0; k < 3; k++)
                        Vfx.SlashPrefab(ground, Quaternion.Euler(0f, spin * 40f + k * 120f, 0f) * startDir, radius * 0.85f, color);
                    int count = DamageArea(transform.position, radius, Power(22f), 6f, source: "旋风斩");
                    if (count > 0) HitStop.Do(0.04f);
                    if (count > 0 && Has("k_lifesteal")) health.Heal(count);
                    if (Has("k_wave"))
                        for (int d = 0; d < 8; d++)
                            FireBolt(center, Quaternion.Euler(0f, d * 45f + spin * 22f, 0f) * Vector3.forward,
                                     Power(14f), 22f, 10f, 2, color, look: BoltLook.Wave);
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
                Vfx.ImpactPrefab(at + Vector3.up * 0.3f, 2.2f, true);
                Vfx.ImpactPrefab(at + Vector3.up * 1f, 1.6f);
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
            // Cartoon FX：脚下一圈旋转冰刃 + 魔法烟雾
            if (!Vfx.Cfx(l => l.cfxIceSpiral, at + Vector3.up * 0.6f, 2.2f)) Vfx.MagicCircle(at, 2.8f, color, 0.9f);
            Vfx.Cfx(l => l.cfxMagicPoof, at + Vector3.up * 0.5f, 1.2f);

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
                    // 每圈冰刺外缘炸开几朵冰花（Cartoon FX）
                    for (int f = 0; f < 4 + wave * 2; f++)
                    {
                        Vector3 d = Quaternion.Euler(0f, f * 360f / (4 + wave * 2) + wave * 20f, 0f) * Vector3.forward;
                        Vfx.Cfx(l => l.cfxIceHit, at + d * r + Vector3.up * 0.4f, 0.8f);
                    }
                    int hit = DamageArea(at, r, Power(30f), 4f, slow: slow, slowSeconds: slowSeconds, exclude: alreadyHit, source: "冰霜新星");
                    if (wave == radii.Length - 1 && Has("m_shards"))
                        for (int d = 0; d < 12; d++)
                            FireBolt(at + Vector3.up * 0.8f, Quaternion.Euler(0f, d * 30f, 0f) * Vector3.forward,
                                     Power(18f), 20f, 12f, 2, ice, look: BoltLook.Shard);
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

            Transform view = GetBoltView(color, BoltLook.Meteor);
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
                idleLooks[BoltLook.Meteor].Push(view);

                Vfx.Flash(target + Vector3.up * 1.2f, color, 9f, 6f, 0.25f);
                // Cartoon FX 火焰爆炸（没有就用烟尘冲击波）
                if (!Vfx.Cfx(l => l.cfxFireExplosion, target + Vector3.up * 0.3f, radius * 0.5f))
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

        void Volley(Color color) => Volley(color, false);

        /// <summary>后跳齐射：向后跃开，同时向前射出一排穿透箭。</summary>
        void Volley(Color color, bool second)
        {
            if (!second && Has("r_double")) Later(0.3f, () => Volley(color, true));
            Vector3 forward = controller.FacingDirection;
            controller.Dash(-forward, 4f, 0.16f, playAnimation: false);
            health.GrantGrace(0.3f);
            visual?.PlaySkill(PlayerVisual.Backstep, 0.35f);
            Later(0.08f, () =>
            {
                int count = Has("r_multi") ? 11 : 7;
                float spread = Has("r_multi") ? 80f : 60f;
                int pierce = Has("r_pierce") ? 6 : 3;
                float range = Has("r_far") ? 17f * 1.6f : 17f;
                float damage = Power(24f) * (Has("r_far") ? 1.25f : 1f);
                Vfx.Muzzle(Center(), forward, color, 2.2f);
                for (int i = 0; i < count; i++)
                {
                    float angle = -spread * 0.5f + spread * i / (count - 1);
                    FireBolt(Center(), Quaternion.Euler(0f, angle, 0f) * forward, damage, 30f, range, pierce, color, true);
                }
            });
        }

        /// <summary>箭雨：在敌人最多的地方（或身边）降下一阵箭雨。</summary>
        void StartArrowRain(Color color)
        {
            visual?.PlaySkill(PlayerVisual.ShootUp, 0.6f);
            bool follow = Has("r_rain_follow");
            Vector3 center = transform.position + controller.FacingDirection * 6f;
            if (!follow && EnemyManager.Instance != null)
            {
                Enemy nearest = EnemyManager.Instance.FindNearest(transform.position, 15f);
                if (nearest != null) center = nearest.transform.position;
            }
            if (follow) center = transform.position;
            center.y = 0f;
            float radius = Has("r_rain_wide") ? 5.5f * 1.5f : 5.5f;
            rain = new ArrowRain
            {
                center = center, radius = radius, follow = follow,
                endsAt = Time.time + (Has("r_rain_long") ? 7f : 4f), damage = Power(16f),
            };
            Vfx.MagicCircle(center, radius, color, 1f);
            rainColor = color;
        }

        Color rainColor;

        void UpdateRain()
        {
            if (rain == null) return;
            float now = Time.time;
            if (now >= rain.endsAt) { rain = null; return; }
            if (rain.follow) { rain.center = transform.position; rain.center.y = 0f; }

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

        // ---------------- 野蛮人 ----------------

        /// <summary>跳砸：跃向前方，落地砸出震波，把附近的敌人震晕（极强的减速）。</summary>
        void LeapSlam(Color color)
        {
            Vector3 forward = controller.FacingDirection;
            float distance = Has("b_far") ? 8f : 5f;
            float radius = Has("b_wide") ? 4.5f * 1.4f : 4.5f;
            health.GrantGrace(0.6f);
            visual?.PlaySkill(PlayerVisual.Leap, 0.5f);
            if (Has("b_takeoff")) DamageArea(transform.position, 3f, Power(20f), 6f, source: "跳砸");
            controller.Dash(forward, distance, 0.32f, playAnimation: false);
            Later(0.34f, () => Slam(color, radius, Power(45f)));
            if (Has("b_double")) Later(0.84f, () => Slam(color, radius, Power(45f) * 0.7f));
        }

        void Slam(Color color, float radius, float damage)
        {
            Vector3 at = transform.position;
            at.y = 0f;
            Vfx.Flash(at + Vector3.up * 1.5f, color, 10f, 5f, 0.25f);
            Vfx.Ring(at, color, 0.4f, radius * 1.3f, 0.4f);
            Vfx.ImpactFlash(at, radius, color, 0.25f);
            Vfx.Debris(at, new Color(0.45f, 0.4f, 0.35f), 16, 5f);
            Vfx.ImpactPrefab(at + Vector3.up * 0.3f, radius * 0.35f, true);
            Vfx.GroundCrack(at, radius * 0.75f, new Color(1f, 0.45f, 0.15f), 1.2f);
            Vfx.Smoke(at, 6, new Color(0.35f, 0.32f, 0.3f, 0.55f), radius * 0.5f);
            Vfx.Scorch(at, radius * 0.7f, new Color(0.1f, 0.07f, 0.04f, 0.6f), 3f);
            int hit = DamageArea(at, radius, damage, 9f, slow: 0.95f, slowSeconds: 1f, source: "跳砸");
            if (hit > 0) HitStop.Do(0.06f);
            CameraFollow.Shake(0.3f, 0.2f);
            Sfx.Boom();
        }

        /// <summary>狂暴：一段时间内伤害大增、击杀回血。</summary>
        void StartRage(Color color)
        {
            rageUntil = Time.time + (Has("b_rage_long") ? 12f : 8f);
            stats.TempDamageBonus = 0.6f;
            visual?.PlaySkill(PlayerVisual.Spin, 0.4f);
            Vfx.Flash(Center() + Vector3.up, color, 12f, 5f, 0.4f);
            Vfx.Ring(Center(), color, 0.5f, 6f, 0.5f);
            CameraFollow.Shake(0.2f, 0.3f);
            if (Has("b_rage_guard"))
            {
                health.GrantGrace(3f);
                DamageArea(transform.position, 5f, Power(15f), 12f, source: "狂暴");
            }
        }

        void UpdateRage()
        {
            if (rageUntil <= 0f) return;
            if (Time.time >= rageUntil)
            {
                rageUntil = 0f;
                if (buffUntil <= 0f) stats.TempDamageBonus = 0f;
                return;
            }
            if (Time.time >= nextRageSpark)
            {
                nextRageSpark = Time.time + 0.12f;
                Vfx.Burst(transform.position + Vector3.up * 0.4f, new Color(1f, 0.25f, 0.15f), 3, 3f, 0.2f, 0.5f, true);
            }
        }

        // ---------------- 盗贼 ----------------

        /// <summary>
        /// 穿影步：朝面前方向瞬移约 7 米，穿过敌群；路径上的敌人各挨一刀并中毒（持续掉血、减速）。
        /// 和法师冰霜新星（原地爆发）、野蛮人跳砸（落点砸地）区分开：这是一条直线的穿刺位移。
        /// </summary>
        void ShadowStep(Color color)
        {
            Vector3 forward = controller.FacingDirection;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
            forward.Normalize();

            Vector3 from = transform.position;
            float distance = 7f;
            Vector3 to = from + forward * distance;
            float half = GameBootstrap.ArenaHalf;
            to.x = Mathf.Clamp(to.x, -half, half);
            to.z = Mathf.Clamp(to.z, -half, half);
            Obstacles.Resolve(ref to, 0.5f);
            distance = Vector3.Distance(new Vector3(from.x, 0f, from.z), new Vector3(to.x, 0f, to.z));

            float width = Has("g_big") ? 1.8f : 1.2f;
            float poisonSeconds = Has("g_long") ? 4f : 2f;
            health.GrantGrace(Has("g_vanish") ? 2f : 0.5f);

            // 0.25 秒高速冲过去（不是瞬移），起点留一团烟，路上每隔一小段留一个残影
            const float dashTime = 0.25f;
            Vfx.Smoke(from, 6, new Color(0.35f, 0.3f, 0.45f, 0.6f), 0.8f);
            controller.Dash(forward, distance, dashTime, playAnimation: false);
            visual?.PlaySkill(PlayerVisual.Dash, 0.35f);
            for (int k = 1; k <= 5; k++)
            {
                float t = k / 5f;
                Later(dashTime * t, () =>
                {
                    Vector3 p = transform.position;
                    Vfx.Smoke(p, 1, new Color(0.45f, 0.35f, 0.6f, 0.45f), 0.3f);
                    Vfx.Burst(p + Vector3.up * 0.8f, color, 2, 1.5f, 0.15f, 0.3f);
                });
            }
            Later(dashTime * 0.5f, () =>
            {
                Vector3 middle = (from + to) * 0.5f + Vector3.up * 0.8f;
                if (!Vfx.HeavySlash(middle, forward, distance * 0.5f, true))
                    Vfx.Swing(middle, forward, distance * 0.5f, color, 60f, 0f, 0.08f);
            });
            Sfx.Boom();

            // 找出路径（线段）附近的敌人
            var victims = new List<Enemy>();
            var enemies = EnemyManager.Instance;
            if (enemies != null)
            {
                var buffer = new List<Enemy>();
                enemies.Query((from + to) * 0.5f, distance * 0.5f + width + 1f, buffer);
                foreach (var e in buffer)
                {
                    if (e == null || !e.IsAlive) continue;
                    Vector3 p = e.transform.position - from;
                    p.y = 0f;
                    float along = Mathf.Clamp(Vector3.Dot(p, forward), 0f, distance);
                    if ((p - forward * along).magnitude <= width + e.Radius) victims.Add(e);
                }
            }

            // 冲到谁身边时谁才挨刀（按它在路线上的位置算时间）
            float damage = Power(35f);
            int scratches = 0;
            foreach (var victim in victims)
            {
                var e = victim;
                Vector3 rel = e.transform.position - from;
                rel.y = 0f;
                float when = dashTime * Mathf.Clamp01(Vector3.Dot(rel, forward) / Mathf.Max(0.1f, distance));
                bool scratch = scratches++ < 6;
                Later(when, () =>
                {
                    if (e == null || !e.IsAlive) return;
                    e.TakeDamage(damage, forward, 2f, "穿影步");
                    if (scratch) Vfx.Scratch(e.transform.position + Vector3.up * 0.8f, color, 1.4f);
                });
            }
            Later(dashTime, () =>
            {
                if (victims.Count > 0) HitStop.Do(0.04f);
                CameraFollow.Shake(0.12f, 0.12f);
            });

            // 中毒：每 0.5 秒掉一次血并减速
            Color poison = new Color(0.5f, 0.9f, 0.35f);
            int ticks = Mathf.RoundToInt(poisonSeconds / 0.5f);
            for (int k = 1; k <= ticks; k++)
                Later(dashTime + k * 0.5f, () =>
                {
                    foreach (var e in victims)
                    {
                        if (e == null || !e.IsAlive) continue;
                        e.TakeDamage(Power(6f), Vector3.zero, 0f, "穿影步");
                        e.Slow(0.4f, 0.6f);
                        Vfx.Burst(e.transform.position + Vector3.up * 0.6f, poison, 2, 1.5f, 0.15f, 0.4f, true);
                    }
                });

            if (Has("g_knives"))
                Later(dashTime, () =>
                {
                    for (int d = 0; d < 10; d++)
                        FireBolt(transform.position + Vector3.up * 0.8f, Quaternion.Euler(0f, d * 36f, 0f) * Vector3.forward,
                                 Power(14f), 24f, 12f, 1, color, look: BoltLook.Knife);
                });
        }

        /// <summary>影袭：在附近的敌人之间连续闪现，一次斩一刀。</summary>
        void ShadowStrike(Color color)
        {
            var enemies = EnemyManager.Instance;
            if (enemies == null) return;
            int strikes = Has("g_more") ? 14 : 8;
            float damage = Power(45f) * (Has("g_deadly") ? 1.5f : 1f);
            health.GrantGrace(strikes * 0.17f + 0.4f);
            var buffer = new List<Enemy>();
            for (int i = 0; i < strikes; i++)
            {
                Later(i * 0.17f, () => // 每刀间隔 0.17 秒，看得清在敌人间来回闪
                {
                    buffer.Clear();
                    enemies.Query(transform.position, 14f, buffer);
                    Enemy target = null;
                    float best = float.MaxValue;
                    foreach (var e in buffer)
                    {
                        if (e == null || !e.IsAlive) continue;
                        float d = (e.transform.position - transform.position).sqrMagnitude;
                        if (d < best) { best = d; target = e; }
                    }
                    if (target == null) return;
                    Vector3 from = transform.position;
                    Vector3 dir = target.transform.position - from;
                    dir.y = 0f;
                    Vector3 to = target.transform.position - dir.normalized * 0.8f;
                    to.y = from.y;
                    Vfx.Streak(from + Vector3.up * 0.8f, to + Vector3.up * 0.8f, color, 0.15f);
                    controller.TeleportTo(to);
                    if (!Vfx.HeavySlash(to + Vector3.up * 0.8f, dir.normalized, 2f, true))
                        Vfx.Swing(to + Vector3.up * 0.6f, dir.normalized, 1.8f, color, 160f, null, 0.08f);
                    Vfx.Scratch(target.transform.position + Vector3.up * 0.8f, color, 1.8f);
                    target.TakeDamage(damage, dir, 3f, "影袭");
                    if (Has("g_drain")) health.Heal(2f);
                    HitStop.Do(0.02f);
                });
            }
        }

        // ---------------- 飞行物 ----------------

        /// <summary>天赋飞行物的样子：剑气（骑士）/ 冰锥（法师）/ 飞刀（盗贼）。</summary>
        enum BoltLook { Wave, Shard, Knife, Meteor }

        void FireBolt(Vector3 from, Vector3 direction, float damage, float speed, float range, int pierce, Color color,
                      bool arrow = false, BoltLook look = BoltLook.Shard)
        {
            direction.y = 0f;
            var bolt = new Bolt
            {
                view = arrow ? GetArrowView(color) : GetBoltView(color, look),
                look = arrow ? BoltLook.Shard : look,   // 箭没有模型时退回冰晶样式，回收也进冰晶的池
                arrow = arrow,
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
                        if (b.look == BoltLook.Wave && !b.boomerang)
                            Vfx.Cfx(l => l.cfxSwordHit, e.transform.position + Vector3.up * 0.8f, 0.6f); // 剑气砍中的十字刀痕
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

        readonly Dictionary<BoltLook, Stack<Transform>> idleLooks = new Dictionary<BoltLook, Stack<Transform>>();

        /// <summary>
        /// 天赋飞行物：剑气 = 平躺的发光月牙；冰锥 = 发光冰晶；飞刀 = 匕首模型。都带一道拖尾。
        /// （原来是一颗纯色小球，看着像粗糙的模型）
        /// </summary>
        Transform GetBoltView(Color color, BoltLook look)
        {
            if (!idleLooks.TryGetValue(look, out var idle)) idleLooks[look] = idle = new Stack<Transform>();
            Transform t;
            if (idle.Count > 0) t = idle.Pop();
            else
            {
                t = new GameObject("SkillBolt_" + look).transform;
                t.SetParent(effects, false);
                bool built = false;
                switch (look)
                {
                    case BoltLook.Wave:
                        built = Vfx.SwordWave(t, color, 1.1f);
                        break;
                    case BoltLook.Knife:
                        var library = ModelLibrary.Load();
                        var knife = library != null ? library.SpawnAligned("fw_dagger", t, 0.8f) : null;
                        built = knife != null;
                        if (built) Vfx.GlowOrb(t, color, 0.18f);
                        break;
                }
                if (look == BoltLook.Meteor)
                {
                    // 陨石：一团火球（Cartoon FX 发光核心 + 柔光），拖一道长火尾
                    Vfx.Attach(VfxLibrary.Load() != null ? VfxLibrary.Load().cfxMissile : null, t, 1.4f);
                    built = Vfx.GlowOrb(t, color, 0.9f);
                }
                if (!built && !Vfx.GlowOrb(t, color, look == BoltLook.Wave ? 0.45f : 0.3f))
                    Prims.Create(PrimitiveType.Sphere, color, Vector3.one * 0.35f, t, "Ball", false);
                float width = look == BoltLook.Wave ? 0.9f : look == BoltLook.Meteor ? 1.1f : 0.25f;
                Vfx.AddTrail(t.gameObject, Color.white, width, look == BoltLook.Meteor ? 0.3f : look == BoltLook.Wave ? 0.12f : 0.18f);
            }
            var trail = t.GetComponent<TrailRenderer>();
            if (trail != null)
            {
                trail.Clear();
                trail.startColor = color;
                trail.endColor = new Color(color.r, color.g, color.b, 0f);
            }
            t.gameObject.SetActive(true);
            return t;
        }

        void ReleaseBolt(Bolt b)
        {
            if (b.view == null) return;
            if (b.boomerang) { ReleaseBoomerangView(b.view); return; }
            if (b.arrow && b.view.name == "ArrowBolt")
            {
                b.view.gameObject.SetActive(false);
                idleArrows.Push(b.view);
                return;
            }
            b.view.gameObject.SetActive(false);
            if (!idleLooks.TryGetValue(b.look, out var idle)) idleLooks[b.look] = idle = new Stack<Transform>();
            idle.Push(b.view);
        }

        /// <summary>箭的模型（奇幻武器包的 arrow_A），带一道细拖尾；没有模型就用小光球。</summary>
        Transform GetArrowView(Color color)
        {
            Transform t;
            if (idleArrows.Count > 0) t = idleArrows.Pop();
            else
            {
                var library = ModelLibrary.Load();
                var go = library != null ? library.SpawnAligned("fw_arrow", effects, 1.1f) : null;
                if (go == null) return GetBoltView(color, BoltLook.Shard);
                go.name = "ArrowBolt";
                Vfx.AddTrail(go, Color.white, 0.12f, 0.15f);
                t = go.transform;
            }
            var trail = t.GetComponent<TrailRenderer>();
            if (trail != null)
            {
                trail.Clear();
                trail.startColor = color;
                trail.endColor = new Color(color.r, color.g, color.b, 0f);
            }
            t.gameObject.SetActive(true);
            return t;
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
