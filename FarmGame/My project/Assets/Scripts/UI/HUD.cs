using System.Collections.Generic;
using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 局内界面（IMGUI 画，风格见 UiKit：粗描边、糖果色、描边文字，配合 KayKit 卡通模型）。
    /// 布局参考同类热门游戏（Vampire Survivors / Megabonk / Ravenswatch / Halls of Torment）：
    ///   顶部：等级徽章 + 经验条，中间计时，Boss 血条
    ///   左上：武器、被动、道具图标格
    ///   右上：小地图（PoiManager 画）+ 击杀 / 魂火 / 诅咒
    ///   左下：头像 + 大血条（掉血有残影）+ 暴击/幸运
    ///   下方中间：冲刺 / 技能 / 大招，转圈冷却
    ///   升级三选一卡片、暂停、结算
    /// </summary>
    public class HUD : MonoBehaviour
    {
        GUIStyle tiny, small, smallCenter, smallRight, normal, normalCenter, normalRight, big, huge, timer,
                 cardTitle, cardText, cardBadge, glyph, glyphBig, button, key, toastStyle;
        bool stylesReady;

        static string toastText;
        static float toastUntil, toastStart;
        const float ToastSeconds = 2.5f;

        static float hurtUntil;
        const float HurtFlashSeconds = 0.25f;

        float hpGhost = 1f;                 // 血条残影
        GameManager.State lastState;
        float stateSince;                   // 进入当前界面状态的时间（弹出动画用）
        string tooltip;                     // 鼠标悬停的图标说明

        /// <summary>在屏幕上方中间短暂显示一句提示，如「宝箱：挥砍 Lv 2 → 3」。</summary>
        public static void Toast(string message)
        {
            toastText = message;
            toastStart = Time.unscaledTime;
            toastUntil = Time.unscaledTime + ToastSeconds;
        }

        static string introTitle, introSubtitle;
        static float introStart, introUntil;
        const float IntroSeconds = 2.4f;
        GUIStyle introTitleStyle, introSubStyle;

        /// <summary>
        /// Boss 出场 / 狂暴：屏幕上方一条半透明暗红横幅写着名字，四周轻微压暗。
        /// 战斗不暂停，所以不压暗整个画面、不挡住屏幕中间的主角和怪。
        /// </summary>
        public static void BossIntro(string title, string subtitle, float seconds = IntroSeconds)
        {
            introTitle = title;
            introSubtitle = subtitle;
            introStart = Time.unscaledTime;
            introUntil = Time.unscaledTime + seconds;
        }

        /// <summary>主角受伤时屏幕四周闪一下红。</summary>
        public static void FlashHurt() => hurtUntil = Time.unscaledTime + HurtFlashSeconds;

        void OnEnable() => GameManager.Restarted += ClearToast;
        void OnDisable() => GameManager.Restarted -= ClearToast;

        static void ClearToast()
        {
            toastUntil = 0f;
            hurtUntil = 0f;
            introUntil = 0f;
        }

        void OnGUI()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            EnsureStyles();
            UiKit.Begin();

            if (gm.Current != lastState)
            {
                lastState = gm.Current;
                stateSince = Time.unscaledTime;
            }

            if (gm.Current == GameManager.State.CharacterSelect)
            {
                GUI.depth = -20; // 主菜单上也要能看到「解锁新角色」之类的提示
                DrawToast();
                return;
            }

            tooltip = null;
            DrawHurtFlash();
            DrawTopBar(gm);
            DrawBossBar();
            DrawInventory();
            DrawCounters();
            DrawPlayerPanel(gm);
            DrawSkillBar(gm);
            DrawToast();
            DrawBossIntro();
            DrawTooltip();

            if (gm.Current == GameManager.State.LevelUp) DrawLevelUp();
            else if (gm.Current == GameManager.State.Paused) DrawPause(gm);
            else if (gm.Current == GameManager.State.GameOver) DrawResult(gm, false);
            else if (gm.Current == GameManager.State.Victory) DrawResult(gm, true);
        }

        float W => UiKit.W;
        float H => UiKit.H;

        // ==================================================================
        // 顶部：等级 + 经验条 + 计时 + Boss
        // ==================================================================

        /// <summary>
        /// 顶部正中：石板计时牌，下面吊一盏灯笼（入夜换成南瓜灯）写着离入夜 / 天亮还有多久。
        /// 经验条挪到屏幕最底下一根细条，右端立一块小墓碑写等级（参考萌物求生：界面越少越好）。
        /// </summary>
        void DrawTopBar(GameManager gm)
        {
            var exp = gm.Player != null ? gm.Player.GetComponent<PlayerExperience>() : null;
            float progress = exp != null ? exp.Progress : 0f;
            int level = exp != null ? exp.Level : 1;

            // ---- 计时：石板牌 ----
            int minutes = (int)(gm.ElapsedTime / 60f);
            int seconds = (int)(gm.ElapsedTime % 60f);
            Rect pill = new Rect(W / 2f - 100, 12, 200, 62);
            Color stone = Color.Lerp(UiKit.Stone, UiKit.Ink, 0.45f);
            UiKit.Panel(pill, Color.Lerp(stone, new Color(0.35f, 0.08f, 0.1f), DayNight.NightAmount * 0.6f), 14f, true, 6f);
            UiKit.Text(pill, $"{minutes:00}:{seconds:00}", timer, new Color(1f, 0.9f, 0.75f), 3f);

            // 吊着的灯笼（夜里换南瓜灯）+ 白天 / 夜晚还剩多久
            int left = Mathf.CeilToInt(DayNight.PhaseLeft);
            float swing = Mathf.Sin(Time.unscaledTime * 1.6f) * 3f;
            Rect lamp = new Rect(W / 2f - 96 + swing, pill.yMax - 6, 58, 58);
            IconStudio.Draw(lamp, DayNight.IsNight ? "pumpkin_jack" : "lantern");
            UiKit.Text(new Rect(W / 2f - 40, pill.yMax + 4, 150, 30),
                       DayNight.IsNight ? $"天亮 {left / 60}:{left % 60:00}" : $"入夜 {left / 60}:{left % 60:00}",
                       smallCenter, DayNight.IsNight ? new Color(1f, 0.65f, 0.55f) : new Color(1f, 0.9f, 0.7f), 2f);

            // 经验条在左下角头像面板里、血条下面（DrawPlayerPanel）

            // 等级：右下角一块小墓碑，碑面写等级
            Rect stoneRect = new Rect(W - 92, H - 96, 84, 84);
            IconStudio.Draw(stoneRect, "gravestone");
            UiKit.Text(new Rect(stoneRect.x, stoneRect.y + 40, stoneRect.width, 30), $"Lv {level}", normalCenter, UiKit.Gold, 3f);
        }

        void DrawBossBar()
        {
            var manager = EnemyManager.Instance;
            if (manager == null) return;
            // 同时在场的 Boss 血条往下依次排
            int row = 0;
            for (int i = 0; i < manager.Bosses.Count; i++)
            {
                var boss = manager.Bosses[i];
                if (boss == null || !boss.IsAlive) continue;
                DrawOneBossBar(boss, row++);
            }
        }

        void DrawOneBossBar(Enemy boss, int row)
        {
            float width = Mathf.Min(680f, W * 0.45f);
            Rect bar = new Rect((W - width) / 2f, 118 + row * 54, width, 34);
            // 二阶段血条变红
            UiKit.Bar(bar, Mathf.Clamp01(boss.Health / boss.MaxHealth),
                      BossDirector.InPhase2(boss) ? new Color(0.95f, 0.22f, 0.18f) : new Color(0.78f, 0.32f, 0.95f));
            // 两端各压一个骷髅头（真模型）
            if (!IconStudio.Draw(new Rect(bar.x - 46, bar.y - 22, 70, 70), "skull"))
                UiKit.Circle(new Rect(bar.x - 26, bar.y - 9, 52, 52), new Color(0.85f, 0.82f, 0.78f));
            IconStudio.Draw(new Rect(bar.xMax - 24, bar.y - 22, 70, 70), "skull");
            UiKit.Text(new Rect(bar.x, bar.y, bar.width, bar.height), boss.Data.displayName, normalCenter, Color.white, 2f);
        }

        // ==================================================================
        // 左上：武器 / 被动 / 道具 图标格
        // ==================================================================

        /// <summary>
        /// 左侧竖排图标（参考萌物求生）：武器一列、被动一列、道具一列、天赋一列，
        /// 一列放不下就往右再开一列；下面给头像血条面板留出位置。
        /// </summary>
        void DrawInventory()
        {
            var um = UpgradeManager.Instance;
            if (um == null) return;

            const float top = 96f;
            float bottom = H - 160f;
            float colX = 14f;
            float x = colX, y = top, colWidth = 0f;

            void Begin()
            {
                if (colWidth > 0f) colX += colWidth + 8f;
                x = colX;
                y = top;
                colWidth = 0f;
            }

            Rect Next(float size)
            {
                if (y + size > bottom) { colX += colWidth + 6f; x = colX; y = top; colWidth = 0f; }
                var r = new Rect(x, y, size, size);
                y += size + 6f;
                colWidth = Mathf.Max(colWidth, size);
                return r;
            }

            // 武器：大格子
            Begin();
            foreach (var w in um.Weapons)
            {
                if (w == null || w.Data == null) continue;
                Slot(Next(54f), w.Data.id, w.Data.color, w.Data.displayName, $"{w.Level}",
                     $"{w.Data.displayName}  Lv {w.Level}/{w.Data.MaxLevel}", w.Level >= w.Data.MaxLevel);
            }

            // 被动：小一号
            if (um.Stats != null && um.Stats.Passives.Count > 0)
            {
                Begin();
                foreach (var p in um.Stats.Passives)
                {
                    int lv = um.Stats.GetLevel(p);
                    Slot(Next(44f), p.id, p.color, p.displayName, $"{lv}",
                         $"{p.displayName}  Lv {lv}/{p.maxLevel}\n{p.description}", lv >= p.maxLevel);
                }
            }

            // 道具：右下角写层数
            var items = PlayerItems.Current;
            if (items != null && items.Owned.Count > 0)
            {
                Begin();
                foreach (var item in items.Owned)
                {
                    Rect r = Next(40f);
                    StoneFrame(r, item.color, false);
                    if (!IconStudio.Draw(new Rect(r.x - 2, r.y - 4, r.width + 4, r.width + 4), IconStudio.IdForItem(item)))
                    {
                        UiKit.Circle(r, item.color);
                        UiKit.Text(r, UiKit.Glyph(item.name), glyph, Color.white, 1.5f);
                    }
                    UiKit.Text(new Rect(r.x + 18, r.y + 24, 26, 18), $"×{items.Stacks(item)}", tiny, UiKit.Gold, 1.5f);
                    if (r.Contains(Event.current.mousePosition))
                        tooltip = $"{item.name}  ×{items.Stacks(item)}\n每层：{item.perStack}";
                }
            }

            // 天赋：金边小格
            var skills = GameManager.Instance != null && GameManager.Instance.Player != null
                ? GameManager.Instance.Player.GetComponent<HeroSkills>() : null;
            if (skills != null && skills.Talents.Count > 0)
            {
                Begin();
                foreach (var t in skills.Talents)
                {
                    Rect r = Next(40f);
                    StoneFrame(r, UpgradeOption.TalentColor, true);
                    if (!IconStudio.Draw(new Rect(r.x - 2, r.y - 4, 44, 44), t.iconId))
                        UiKit.Text(r, UiKit.Glyph(t.name), glyph, UiKit.Ink, 0f);
                    if (r.Contains(Event.current.mousePosition)) tooltip = $"天赋：{t.name}\n{t.description}";
                }
            }
        }

        /// <summary>石框：外圈风化石边（满级 / 天赋是金边），里面深色凹槽，底下一点物品颜色的微光。</summary>
        void StoneFrame(Rect r, Color glow, bool gold)
        {
            Color rim = gold ? UiKit.Gold : Color.Lerp(UiKit.Stone, UiKit.Parchment, 0.12f);
            UiKit.Panel(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), rim, 9f, true, 3f);
            UiKit.Panel(r, Color.Lerp(UiKit.Stone, UiKit.Ink, 0.3f), 7f, false);
            UiKit.Glow(new Rect(r.x - 4, r.y - 2, r.width + 8, r.height + 8), new Color(glow.r, glow.g, glow.b, 0.3f));
        }

        /// <summary>方形图标格：深色底 + 彩色圆形图标 + 名字首字 + 右下角等级。满级金边。</summary>
        void Slot(Rect r, string iconId, Color color, string name, string level, string tip, bool maxed)
        {
            // 石框 + 物品颜色的微光，上面是转动的 3D 小模型
            StoneFrame(r, color, maxed);
            Rect icon = new Rect(r.x + 2, r.y + 1, r.width - 4, r.height - 4);
            if (!IconStudio.Draw(icon, iconId))
            {
                Rect circle = new Rect(r.x + 6, r.y + 6, r.width - 12, r.height - 12);
                UiKit.Circle(circle, color, false);
                UiKit.Text(circle, UiKit.Glyph(name), r.width > 50 ? glyphBig : glyph, Color.white, 2f);
            }
            Rect lv = new Rect(r.xMax - 22, r.yMax - 20, 26, 22);
            UiKit.Panel(lv, maxed ? UiKit.Gold : UiKit.Ink, 8f, false);
            UiKit.Text(lv, maxed ? "满" : level, tiny, maxed ? UiKit.Ink : Color.white, 0f);
            if (r.Contains(Event.current.mousePosition)) tooltip = tip;
        }

        void DrawTooltip()
        {
            if (string.IsNullOrEmpty(tooltip)) return;
            Vector2 m = Event.current.mousePosition;
            var size = small.CalcSize(new GUIContent(tooltip));
            float w = Mathf.Min(360f, size.x + 28f);
            float h = small.CalcHeight(new GUIContent(tooltip), w - 28f) + 20f;
            Rect r = new Rect(m.x + 18, m.y + 14, w, h);
            if (r.xMax > W - 8) r.x = m.x - w - 10;
            if (r.yMax > H - 8) r.y = H - 8 - h;
            UiKit.Panel(r, UiKit.Plum, 12f);
            var old = small.wordWrap;
            small.wordWrap = true;
            UiKit.Text(new Rect(r.x + 14, r.y + 10, r.width - 28, r.height - 20), tooltip, small, Color.white, 1.5f);
            small.wordWrap = old;
        }

        // ==================================================================
        // 右上（小地图下面）：击杀 / 魂火 / 诅咒
        // ==================================================================

        void DrawCounters()
        {
            int kills = EnemyManager.Instance != null ? EnemyManager.Instance.Kills : 0;
            float w = 190f, x = W - w - 14f, y = PoiManager.MinimapBottom + 10f;
            Counter(new Rect(x, y, w, 38), new Color(0.92f, 0.9f, 0.85f), "骷", "击杀", kills.ToString());
            Counter(new Rect(x, y + 44, w, 38), UiKit.Soul, "魂", "魂火", RunWallet.Souls.ToString());
            if (RunWallet.Curse > 0)
                Counter(new Rect(x, y + 88, w, 38), UiKit.Curse, "咒", "诅咒", $"×{RunWallet.Curse}");
        }

        void Counter(Rect r, Color color, string icon, string name, string value)
        {
            UiKit.Panel(r, Color.Lerp(UiKit.Stone, UiKit.Ink, 0.45f), 10f, true, 4f);
            Rect ic = new Rect(r.x - 6, r.y - 4, 46, 46);
            // 击杀用头骨模型，其余用彩色圆 + 字
            if (icon != "骷" || !IconStudio.Draw(new Rect(ic.x - 8, ic.y - 10, 62, 62), "skull"))
            {
                UiKit.Circle(ic, color);
                UiKit.Text(ic, icon, glyph, UiKit.Ink, 0f);
            }
            UiKit.Text(new Rect(r.x + 46, r.y, 70, r.height), name, small, new Color(1f, 1f, 1f, 0.7f), 0f);
            UiKit.Text(new Rect(r.x, r.y, r.width - 14, r.height), $"<b>{value}</b>",
                       normalRight, color, 2f);
        }

        // ==================================================================
        // 左下：头像 + 血条
        // ==================================================================

        void DrawPlayerPanel(GameManager gm)
        {
            var hp = gm.PlayerHealth;
            float current = hp != null ? hp.Current : 0f;
            float max = hp != null && hp.maxHealth > 0f ? hp.maxHealth : 1f;
            float ratio = Mathf.Clamp01(current / max);
            // 残影：先停一下，再慢慢追上
            hpGhost = ratio > hpGhost ? ratio : Mathf.MoveTowards(hpGhost, ratio, Time.unscaledDeltaTime * 0.6f);

            var stats = PlayerStats.Current;
            var character = stats != null ? stats.Character : null;
            Color heroColor = character != null ? character.color : new Color(0.4f, 0.6f, 1f);
            string heroName = character != null ? character.displayName : "英雄";

            float y = H - 132f;
            Rect plate = new Rect(70, y + 22, 400, 92);
            UiKit.Panel(plate, UiKit.Plum, 20f);

            // 血条
            bool low = ratio < 0.3f;
            Color hpColor = low ? Color.Lerp(UiKit.Hp, Color.white, 0.25f + 0.25f * Mathf.Sin(Time.unscaledTime * 10f)) : UiKit.Hp;
            Rect bar = new Rect(plate.x + 66, plate.y + 10, plate.width - 82, 30);
            UiKit.Bar(bar, ratio, hpColor, hpGhost);
            UiKit.Text(bar, $"{current:0} / {max:0}", normalCenter, Color.white, 2f);

            // 经验条：血条正下方一根细的幽绿色条
            var exp = gm.Player != null ? gm.Player.GetComponent<PlayerExperience>() : null;
            float progress = exp != null ? exp.Progress : 0f;
            Rect xp = new Rect(bar.x + 4, bar.yMax + 6, bar.width - 8, 12);
            UiKit.Panel(new Rect(xp.x - 2, xp.y - 2, xp.width + 4, xp.height + 4), UiKit.Ink, 6f, false);
            if (progress > 0.001f)
            {
                UiKit.Panel(new Rect(xp.x, xp.y, Mathf.Max(10f, xp.width * progress), xp.height), UiKit.Xp, 5f, false);
                UiKit.Fill(new Rect(xp.x + 3, xp.y + 2, Mathf.Max(4f, xp.width * progress - 6), 3), new Color(0.9f, 1f, 0.92f, 0.7f));
            }

            // 暴击 / 幸运 小字
            if (stats != null)
            {
                UiKit.Text(new Rect(plate.x + 70, plate.y + 62, 320, 26),
                    $"<color=#FFC84A>暴击 {stats.CritChance * 100f:0}%</color>  ×{stats.CritMultiplier:0.#}     " +
                    $"<color=#7CE07A>幸运 {stats.Luck * 100f:0}%</color>", small, Color.white, 1.5f);
            }

            // 头像压在面板左边
            Rect portrait = new Rect(16, y, 116, 116);
            // 头像：深色圆底 + 英雄真模型的脑袋特写（脑袋可以稍微探出圆框）
            UiKit.Circle(portrait, Color.Lerp(heroColor, UiKit.Plum, 0.55f));
            UiKit.Glow(new Rect(portrait.x + 8, portrait.y + 8, portrait.width - 16, portrait.height - 16),
                       new Color(heroColor.r, heroColor.g, heroColor.b, 0.6f));
            if (!IconStudio.DrawPortrait(new Rect(portrait.x - 6, portrait.y - 14, portrait.width + 12, portrait.height + 12),
                                         character != null ? character.id : null))
                UiKit.Text(portrait, UiKit.Glyph(heroName), huge, Color.white, 3f);
            if (hp != null && ratio <= 0.001f)
                UiKit.Circle(portrait, new Color(0f, 0f, 0f, 0.6f), false);
        }

        // ==================================================================
        // 下方中间：技能栏
        // ==================================================================

        void DrawSkillBar(GameManager gm)
        {
            if (gm.Player == null) return;
            var controller = gm.Player.GetComponent<PlayerController>();
            var skills = gm.Player.GetComponent<HeroSkills>();
            if (controller == null || skills == null) return;

            var skill = HeroSkills.Skill(skills.HeroId);
            var ult = HeroSkills.Ultimate(skills.HeroId);
            var (qIcon, rIcon) = SkillIcons(skills.HeroId);

            // 三个一样大的方格一字排开，间距相同（萌物求生、Soulstone Survivors 都是这种排法）
            const float size = 64f, gap = 14f;
            float cx = W / 2f, bottom = H - 30f, step = size + gap;
            SkillSlot(new Vector2(cx - step, bottom), size, "空格", "冲刺", "dash", new Color(0.62f, 0.86f, 1f),
                      controller.DashCooldown01, controller.DashCooldown01 * controller.dashCooldown, false);
            SkillSlot(new Vector2(cx, bottom), size, "Q", skill.name, qIcon, skill.color,
                      skills.SkillCooldown01, skills.SkillCooldownSeconds, false);
            SkillSlot(new Vector2(cx + step, bottom), size, "R", ult.name, rIcon, ult.color,
                      1f - skills.UltimateCharge01, 0f, true);
        }

        /// <summary>每个英雄 Q / R 用哪个 3D 图标（都是图标库里现成的 KayKit 模型）。</summary>
        static (string q, string r) SkillIcons(string heroId)
        {
            switch (heroId)
            {
                case "knight": return ("orbit_axes", "small_shield");
                case "mage": return ("lightning", "arcane_barrage");
                case "ranger": return ("fw_bow", "fw_arrow");
                case "barbarian": return ("fw_hammer", "item_edge");
                case "rogue": return ("fw_dagger", "throwing_knives");
                default: return ("slash", "skull");
            }
        }

        /// <summary>
        /// 技能格：石框方格 + 3D 图标，名字写在格子下面，键帽压在右下角。
        /// 冷却 / 充能时一层暗色遮罩从上往下退去（不用 GL，编辑器缩放下也不会画错位置）；好了就发技能颜色的光。
        /// </summary>
        void SkillSlot(Vector2 bottomCenter, float size, string keyName, string name, string iconId, Color color,
                       float remaining, float seconds, bool isCharge)
        {
            bool ready = remaining <= 0.001f;
            Rect r = new Rect(bottomCenter.x - size / 2f, bottomCenter.y - size - 14f, size, size);

            if (ready)
            {
                float pulse = 0.35f + 0.2f * Mathf.Sin(Time.unscaledTime * 5f);
                UiKit.Glow(new Rect(r.x - size * 0.18f, r.y - size * 0.18f, size * 1.36f, size * 1.36f),
                           new Color(color.r, color.g, color.b, pulse * (isCharge ? 1f : 0.7f)));
            }

            // 石框：外圈风化石，就绪时换成技能颜色描边
            Color rim = ready ? Color.Lerp(color, Color.white, 0.2f) : Color.Lerp(UiKit.Stone, UiKit.Parchment, 0.12f);
            UiKit.Panel(new Rect(r.x - 4, r.y - 4, r.width + 8, r.height + 8), rim, 12f, true, 4f);
            UiKit.Panel(r, Color.Lerp(Color.Lerp(UiKit.Stone, UiKit.Ink, 0.35f), color, 0.18f), 10f, false);
            var dashTex = iconId == "dash" ? VfxLibrary.Load()?.dashIcon : null;
            if (dashTex != null)
            {
                // 冲刺：一团旋风（Kenney 粒子贴图），染成技能色
                var old = GUI.color;
                GUI.color = Color.Lerp(color, Color.white, 0.35f);
                GUI.DrawTexture(new Rect(r.x + 6, r.y + 6, r.width - 12, r.height - 12), dashTex, ScaleMode.ScaleToFit, true);
                GUI.color = old;
            }
            else if (!IconStudio.Draw(new Rect(r.x - 4, r.y - 6, r.width + 8, r.height + 8), iconId))
                UiKit.Text(r, UiKit.Glyph(name), glyphBig, Color.white, 2f);

            // 冷却遮罩：只盖住上面 remaining 这一截，像暗影慢慢退去
            if (!ready)
            {
                GUI.BeginGroup(new Rect(r.x, r.y, r.width, r.height * Mathf.Clamp01(remaining)));
                UiKit.Panel(new Rect(0, 0, r.width, r.height), new Color(0.04f, 0.02f, 0.06f, 0.72f), 10f, false);
                GUI.EndGroup();
                string text = isCharge ? $"{Mathf.RoundToInt((1f - remaining) * 100f)}%" : seconds > 0.05f ? $"{seconds:0.0}" : "";
                UiKit.Text(r, text, normalCenter, Color.white, 2.5f);
            }

            // 键帽居中压在格子下沿；技能名放到鼠标悬停提示里，画面更干净
            float kw = Mathf.Max(30f, key.CalcSize(new GUIContent(keyName)).x + 14f);
            UiKit.KeyCap(new Rect(r.center.x - kw / 2f, r.yMax - 10f, kw, 24), keyName, key);
            if (r.Contains(Event.current.mousePosition)) tooltip = $"{name}（{keyName}）";
        }

        // ==================================================================
        // 提示 / 受伤
        // ==================================================================

        void DrawToast()
        {
            if (string.IsNullOrEmpty(toastText) || Time.unscaledTime >= toastUntil) return;
            float alpha = Mathf.Clamp01((toastUntil - Time.unscaledTime) / 0.4f);
            float pop = UiKit.EaseOutBack((Time.unscaledTime - toastStart) / 0.25f);
            float width = Mathf.Min(W - 80f, toastStyle.CalcSize(new GUIContent(toastText)).x + 70f);
            Rect r = new Rect(W / 2f - width / 2f, H * 0.2f, width, 58);

            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            UiKit.BeginPop(r.center, Mathf.Lerp(0.6f, 1f, pop));
            UiKit.Panel(r, UiKit.Plum, 24f);
            UiKit.Text(r, toastText, toastStyle, 2.5f);
            UiKit.EndPop();
            GUI.color = old;
        }

        void DrawBossIntro()
        {
            float now = Time.unscaledTime;
            if (now >= introUntil || string.IsNullOrEmpty(introTitle)) return;
            float t = now - introStart;
            // 进 0.25 秒、停、最后 0.6 秒淡出
            float alpha = Mathf.Clamp01(t / 0.25f) * Mathf.Clamp01((introUntil - now) / 0.6f);
            // 只压暗屏幕四周一点点，中间战场保持清楚
            UiKit.Vignette(new Color(0f, 0f, 0f, 0.3f * alpha));

            // 横幅从中间往两边拉开，放在屏幕上方，不挡主角
            float open = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.35f));
            float bandH = 104f;
            Rect band = new Rect(W * 0.5f * (1f - open), H * 0.13f, W * open, bandH);
            UiKit.Fill(band, new Color(0.32f, 0.03f, 0.05f, 0.6f * alpha));
            UiKit.Fill(new Rect(band.x, band.y, band.width, 4f), new Color(1f, 0.35f, 0.2f, alpha));
            UiKit.Fill(new Rect(band.x, band.yMax - 4f, band.width, 4f), new Color(1f, 0.35f, 0.2f, alpha));

            if (introTitleStyle == null)
            {
                introTitleStyle = UiKit.Style(56, TextAnchor.MiddleCenter, Color.white);
                introSubStyle = UiKit.Style(22, TextAnchor.MiddleCenter, Color.white);
            }
            // 名字轻微放大落下
            float punch = 1f + 0.25f * (1f - Mathf.Clamp01((t - 0.15f) / 0.3f));
            introTitleStyle.fontSize = Mathf.RoundToInt(56 * punch);
            UiKit.Text(new Rect(0, band.y + 6f, W, 66f), introTitle, introTitleStyle,
                       new Color(1f, 0.85f, 0.75f, alpha), 4f);
            UiKit.Text(new Rect(0, band.y + 68f, W, 32f), introSubtitle, introSubStyle,
                       new Color(1f, 0.6f, 0.5f, alpha), 2f);
        }

        void DrawHurtFlash()
        {
            float left = hurtUntil - Time.unscaledTime;
            if (left <= 0f) return;
            float k = left / HurtFlashSeconds;
            UiKit.Vignette(new Color(0.85f, 0.05f, 0.08f, 0.55f * k * k));
        }

        // ==================================================================
        // 升级三选一
        // ==================================================================

        void DrawLevelUp()
        {
            var um = UpgradeManager.Instance;
            if (um == null) return;
            float t = Time.unscaledTime - stateSince;

            UiKit.Fill(new Rect(0, 0, W, H), new Color(0.05f, 0.02f, 0.08f, 0.62f * UiKit.EaseOut(t / 0.2f)));
            UiKit.Vignette(new Color(0f, 0f, 0f, 0.6f));
            UiKit.Spooky(0.8f);

            // 标题彩带
            var exp = GameManager.Instance.Player != null ? GameManager.Instance.Player.GetComponent<PlayerExperience>() : null;
            float titlePop = UiKit.EaseOutBack(t / 0.3f);
            Rect ribbon = new Rect(W / 2f - 230, H * 0.12f, 460, 76);
            UiKit.BeginPop(ribbon.center, titlePop);
            UiKit.Panel(ribbon, UiKit.Plum, 26f);
            UiKit.CornerDecor(ribbon, 1, 72f);
            bool talent = um.Choices.Count > 0 && um.Choices[0].kind == UpgradeOption.Kind.Talent;
            UiKit.Text(new Rect(ribbon.x, ribbon.y - 2, ribbon.width, ribbon.height), talent ? "选择天赋！" : "等级提升！", huge,
                       talent ? UpgradeOption.TalentColor : UiKit.Pumpkin, 3f);
            UiKit.PumpkinIcon(new Rect(ribbon.x - 46, ribbon.y - 8, 84, 84), 0.8f);
            UiKit.PumpkinIcon(new Rect(ribbon.xMax - 38, ribbon.y - 8, 84, 84), 0.8f);
            UiKit.EndPop();
            if (exp != null)
                UiKit.Text(new Rect(0, ribbon.yMax + 10, W, 30),
                           talent ? $"Lv {exp.Level}   天赋会改变技能和大招的打法" : $"Lv {exp.Level}   选择一项强化", normalCenter,
                           new Color(1f, 1f, 1f, 0.85f), 2f);

            var choices = um.Choices;
            float cardW = 300f, cardH = 430f, gap = 34f;
            float totalW = choices.Count * cardW + (choices.Count - 1) * gap;
            float x = (W - totalW) / 2f;
            float y = ribbon.yMax + 60f;

            var rects = new Rect[choices.Count];
            for (int i = 0; i < choices.Count; i++) rects[i] = new Rect(x + i * (cardW + gap), y, cardW, cardH);

            var stage = Ui3DStage.Get();
            if (stage != null)
            {
                // 真 3D 卡片：史诗/传说背后的光还是用 2D 画在下面
                for (int i = 0; i < choices.Count; i++)
                {
                    int tier = (int)choices[i].rarity;
                    if (tier < 2 || !stage.Ready(i)) continue;
                    Color rc = choices[i].RarityColor;
                    float pulse = tier == 3 ? 0.6f + 0.3f * Mathf.Sin(Time.unscaledTime * 4f) : 0.4f;
                    UiKit.Glow(new Rect(rects[i].x - 100, rects[i].y - 100, rects[i].width + 200, rects[i].height + 200),
                               new Color(rc.r, rc.g, rc.b, pulse));
                }
                stage.Draw(LevelUpKey(choices), LevelUpSpecs(choices), rects);
                for (int i = 0; i < choices.Count; i++)
                {
                    if (stage.Ready(i) && GUI.Button(rects[i], GUIContent.none, GUIStyle.none))
                    {
                        um.Choose(i);
                        break;
                    }
                }
            }
            else
            {
                for (int i = 0; i < choices.Count; i++)
                {
                    Rect card = rects[i];
                    float appear = UiKit.EaseOutBack((t - 0.1f - i * 0.07f) / 0.32f);
                    if (appear <= 0.01f) continue;
                    bool hover = card.Contains(Event.current.mousePosition);
                    Rect shown = new Rect(card.x, card.y + (hover ? -12f : 0f) + (1f - appear) * 60f, card.width, card.height);
                    UiKit.BeginPop(shown.center, Mathf.Lerp(0.5f, hover ? 1.04f : 1f, appear));
                    DrawCard(shown, choices[i], i, hover);
                    UiKit.EndPop();
                    if (appear > 0.9f && GUI.Button(card, GUIContent.none, GUIStyle.none))
                    {
                        um.Choose(i);
                        break;
                    }
                }
            }

            Rect reroll = new Rect(W / 2f - 140, y + cardH + 34, 280, 56);
            if (UiKit.Button(reroll, $"重抽  R   剩余 {um.RerollsLeft}", UiKit.Stone, button, um.RerollsLeft > 0))
                um.Reroll();
        }

        string levelUpKey;
        List<Ui3DStage.CardSpec> levelUpSpecs;

        string LevelUpKey(IReadOnlyList<UpgradeOption> choices)
        {
            var sb = new System.Text.StringBuilder("levelup");
            foreach (var o in choices) sb.Append('|').Append(o.Title).Append(o.rarity).Append(o.Badge);
            return sb.ToString();
        }

        List<Ui3DStage.CardSpec> LevelUpSpecs(IReadOnlyList<UpgradeOption> choices)
        {
            string key = LevelUpKey(choices);
            if (key == levelUpKey && levelUpSpecs != null) return levelUpSpecs;
            levelUpKey = key;
            levelUpSpecs = new List<Ui3DStage.CardSpec>();
            for (int i = 0; i < choices.Count; i++)
            {
                var o = choices[i];
                levelUpSpecs.Add(new Ui3DStage.CardSpec
                {
                    frame = o.RarityColor,
                    header = o.RarityName,
                    coin = o.Color,
                    glyph = UiKit.Glyph(o.Title),
                    iconId = IconStudio.IdFor(o),
                    badge = o.Badge,
                    badgeColor = o.IsNew ? UiKit.Green : UiKit.Gold,
                    title = o.Title,
                    body = o.Description,
                    key = (i + 1).ToString(),
                    shiny = o.rarity == UpgradeOption.Rarity.Legendary || o.kind == UpgradeOption.Kind.Talent
                });
            }
            return levelUpSpecs;
        }

        void DrawCard(Rect card, UpgradeOption option, int index, bool hover)
        {
            Color rarity = option.RarityColor;
            int tier = (int)option.rarity;

            // 史诗和传说背后有光
            if (tier >= 2)
            {
                float pulse = tier == 3 ? 0.65f + 0.3f * Mathf.Sin(Time.unscaledTime * 4f) : 0.45f;
                UiKit.Glow(new Rect(card.x - 90, card.y - 90, card.width + 180, card.height + 180),
                           new Color(rarity.r, rarity.g, rarity.b, pulse));
            }

            // 外框是稀有度颜色，里面是羊皮纸
            UiKit.Panel(card, hover ? Color.Lerp(rarity, Color.white, 0.25f) : rarity, 24f, true, hover ? 16f : 10f);
            Rect inner = new Rect(card.x + 10, card.y + 46, card.width - 20, card.height - 56);
            UiKit.Inset(inner, UiKit.Parchment, 18f);

            // 顶部稀有度名
            UiKit.Text(new Rect(card.x, card.y + 6, card.width, 36), option.RarityName, normalCenter, Color.white, 2f);
            if (tier == 3) Sparkles(card, rarity);

            // 图标
            Rect icon = new Rect(card.center.x - 52, inner.y + 18, 104, 104);
            UiKit.Circle(icon, new Color(0.2f, 0.17f, 0.22f));
            if (!IconStudio.Draw(new Rect(icon.x - 10, icon.y - 14, icon.width + 20, icon.height + 20), IconStudio.IdFor(option)))
            {
                UiKit.Circle(icon, option.Color);
                UiKit.Text(icon, UiKit.Glyph(option.Title), huge, Color.white, 3f);
            }

            // 「新！」或等级变化
            string badge = option.Badge;
            if (!string.IsNullOrEmpty(badge))
            {
                float bw = cardBadge.CalcSize(new GUIContent(badge)).x + 26f;
                Rect chip = new Rect(card.center.x - bw / 2f, icon.yMax - 10, bw, 30);
                UiKit.Panel(chip, option.IsNew ? UiKit.Green : UiKit.Gold, 12f, true, 4f);
                UiKit.Text(chip, badge, cardBadge, Color.white, 1.5f);
            }

            UiKit.Text(new Rect(inner.x + 12, icon.yMax + 26, inner.width - 24, 40), option.Title, cardTitle, UiKit.Brown, 0f);
            GUI.Label(new Rect(inner.x + 20, icon.yMax + 70, inner.width - 40, 140), option.Description, cardText);

            // 底部按键提示
            UiKit.KeyCap(new Rect(card.center.x - 18, card.yMax - 26, 36, 34), (index + 1).ToString(), key);
        }

        void Sparkles(Rect card, Color color)
        {
            for (int i = 0; i < 6; i++)
            {
                float t = Time.unscaledTime * 0.6f + i * 0.37f;
                float f = t - Mathf.Floor(t);
                float px = card.x + Mathf.Repeat(i * 97.3f, card.width);
                float py = card.yMax - f * (card.height + 40f);
                float s = 18f * Mathf.Sin(f * Mathf.PI);
                UiKit.Glow(new Rect(px - s, py - s, s * 2f, s * 2f), new Color(1f, 1f, 0.85f, 0.9f));
            }
        }

        // ==================================================================
        // 暂停
        // ==================================================================

        void DrawPause(GameManager gm)
        {
            float t = Time.unscaledTime - stateSince;
            UiKit.Fill(new Rect(0, 0, W, H), new Color(0.05f, 0.02f, 0.08f, 0.6f));
            UiKit.Spooky(0.6f);

            Rect panel = new Rect(W / 2f - 240, H / 2f - 210, 480, 400);
            UiKit.BeginPop(panel.center, UiKit.EaseOutBack(t / 0.25f));
            UiKit.Panel(panel, UiKit.Plum, 28f);
            Rect ribbon = new Rect(panel.center.x - 130, panel.y - 32, 260, 66);
            UiKit.CornerDecor(panel, 0, 80f);
            UiKit.CornerDecor(panel, 1, 80f);
            UiKit.CornerDecor(panel, 2, 70f);
            UiKit.Panel(ribbon, UiKit.Pumpkin, 22f);
            UiKit.Text(ribbon, "暂停", huge, Color.white, 3f);

            float bx = panel.x + 60, bw = panel.width - 120;
            if (UiKit.Button(new Rect(bx, panel.y + 70, bw, 60), "继续  Esc", UiKit.Green, button)) gm.Resume();
            if (UiKit.Button(new Rect(bx, panel.y + 150, bw, 60), "回到主菜单（不结算）", UiKit.Hp, button))
                gm.Restart(true);

            var save = SaveManager.Instance;
            if (save != null)
            {
                UiKit.Text(new Rect(bx, panel.y + 240, bw, 30), $"音量  {save.Data.volume * 100f:0}%", normal, Color.white, 2f);
                float volume = UiKit.Slider(new Rect(bx + 10, panel.y + 280, bw - 20, 40), save.Data.volume, UiKit.Gold);
                if (!Mathf.Approximately(volume, save.Data.volume))
                {
                    save.Data.volume = volume;
                    Sfx.SetVolume(volume);
                }
            }
            UiKit.EndPop();
        }

        // ==================================================================
        // 结算
        // ==================================================================

        void DrawResult(GameManager gm, bool victory)
        {
            float t = Time.unscaledTime - stateSince;
            UiKit.Fill(new Rect(0, 0, W, H), new Color(0.05f, 0.02f, 0.08f, 0.7f * UiKit.EaseOut(t / 0.4f)));
            UiKit.Spooky(0.7f);

            var exp = gm.Player != null ? gm.Player.GetComponent<PlayerExperience>() : null;
            int kills = EnemyManager.Instance != null ? EnemyManager.Instance.Kills : 0;
            int minutes = (int)(gm.ElapsedTime / 60f);
            int seconds = (int)(gm.ElapsedTime % 60f);
            int earned = SaveManager.Instance != null ? SaveManager.Instance.LastRunCoins : 0;
            var top = DamageStats.Top(6);

            float pw = 660f, ph = 250f + top.Count * 34f + 90f;
            Rect panel = new Rect(W / 2f - pw / 2f, Mathf.Max(90f, H / 2f - ph / 2f), pw, ph);
            UiKit.BeginPop(panel.center, UiKit.EaseOutBack(t / 0.35f));
            UiKit.Panel(panel, UiKit.Plum, 28f);
            UiKit.CornerDecor(panel, 0, 80f);
            UiKit.CornerDecor(panel, 1, 80f);
            UiKit.CornerDecor(panel, 3, 70f);

            Rect ribbon = new Rect(panel.center.x - 170, panel.y - 38, 340, 76);
            UiKit.Panel(ribbon, victory ? UiKit.Pumpkin : UiKit.Hp, 26f);
            UiKit.PumpkinIcon(new Rect(ribbon.x - 50, ribbon.y - 10, 90, 90), victory ? 1f : 0.2f);
            UiKit.Text(ribbon, victory ? "胜利！" : "你倒下了", huge, Color.white, 3f);

            // 四个数据块
            string[] names = { "存活", "击杀", "等级", "金币" };
            string[] values = { $"{minutes:00}:{seconds:00}", kills.ToString(), (exp != null ? exp.Level : 1).ToString(), $"+{earned}" };
            Color[] colors = { UiKit.Xp, new Color(0.92f, 0.9f, 0.85f), UiKit.Green, UiKit.Gold };
            float tw = (pw - 60f - 3 * 14f) / 4f;
            for (int i = 0; i < 4; i++)
            {
                Rect tile = new Rect(panel.x + 30 + i * (tw + 14f), panel.y + 56, tw, 96);
                UiKit.Inset(tile, UiKit.PlumLight, 16f);
                UiKit.Text(new Rect(tile.x, tile.y + 10, tile.width, 24), names[i], smallCenter, new Color(1f, 1f, 1f, 0.7f), 0f);
                UiKit.Text(new Rect(tile.x, tile.y + 38, tile.width, 46), values[i], big, colors[i], 2.5f);
            }

            // 伤害统计
            float ty = panel.y + 172;
            if (top.Count > 0 && DamageStats.Total > 0f)
            {
                UiKit.Text(new Rect(panel.x + 30, ty, pw - 60, 30),
                    $"伤害统计   总计 {DamageStats.Format(DamageStats.Total)}", normal, Color.white, 2f);
                ty += 40;
                foreach (var e in top)
                {
                    float share = e.damage / DamageStats.Total;
                    Rect row = new Rect(panel.x + 30, ty, pw - 60, 28);
                    UiKit.Bar(row, share, new Color(1f, 0.68f, 0.3f));
                    UiKit.Text(new Rect(row.x + 16, row.y, row.width - 32, row.height), e.source, small, Color.white, 1.5f);
                    UiKit.Text(new Rect(row.x + 16, row.y, row.width - 32, row.height),
                        $"{DamageStats.Format(e.damage)}  {share * 100f:0}%",
                        smallRight, Color.white, 1.5f);
                    ty += 34;
                }
            }

            float bw = 250f, by = panel.yMax - 84f;
            if (UiKit.Button(new Rect(panel.center.x - bw - 12, by, bw, 60), "再来一局  R", UiKit.Green, button)) gm.Restart(false);
            if (UiKit.Button(new Rect(panel.center.x + 12, by, bw, 60), "主菜单  C", UiKit.Stone, button)) gm.Restart(true);
            UiKit.EndPop();
        }

        // ==================================================================

        void EnsureStyles()
        {
            if (stylesReady) return;
            stylesReady = true;
            tiny = UiKit.Style(14, TextAnchor.MiddleCenter, Color.white);
            small = UiKit.Style(17, TextAnchor.MiddleLeft, Color.white);
            smallCenter = UiKit.Style(17, TextAnchor.MiddleCenter, Color.white);
            smallRight = UiKit.Style(17, TextAnchor.MiddleRight, Color.white);
            normal = UiKit.Style(21, TextAnchor.MiddleLeft, Color.white);
            normalRight = UiKit.Style(24, TextAnchor.MiddleRight, Color.white);
            normalCenter = UiKit.Style(21, TextAnchor.MiddleCenter, Color.white);
            big = UiKit.Style(32, TextAnchor.MiddleCenter, Color.white);
            huge = UiKit.Style(42, TextAnchor.MiddleCenter, Color.white);
            timer = UiKit.Style(40, TextAnchor.MiddleCenter, Color.white);
            glyph = UiKit.Style(20, TextAnchor.MiddleCenter, Color.white);
            glyphBig = UiKit.Style(26, TextAnchor.MiddleCenter, Color.white);
            cardTitle = UiKit.Style(36, TextAnchor.MiddleCenter, UiKit.Brown);
            cardText = UiKit.Style(23, TextAnchor.UpperCenter, UiKit.Brown, true, true);
            cardBadge = UiKit.Style(17, TextAnchor.MiddleCenter, Color.white);
            button = UiKit.Style(24, TextAnchor.MiddleCenter, Color.white);
            key = UiKit.Style(18, TextAnchor.MiddleCenter, UiKit.Ink);
            toastStyle = UiKit.Style(28, TextAnchor.MiddleCenter, new Color(1f, 0.92f, 0.55f));
        }
    }
}
