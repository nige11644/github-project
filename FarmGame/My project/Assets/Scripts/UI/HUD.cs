using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 原型阶段的界面（用 Unity 的 IMGUI 直接画，不用搭 Canvas）：
    /// 顶部经验条和等级、计时、生命、击杀、武器和被动列表、升级三选一面板、失败面板。
    /// 阶段 4 会换成正式的 UGUI 界面。
    /// </summary>
    public class HUD : MonoBehaviour
    {
        GUIStyle label, labelCenter, small, title, cardTitle, cardBadge, cardText, big, toast, rightSmall, smallRight;
        bool stylesReady;

        static string toastText;
        static float toastUntil;
        const float ToastSeconds = 2.5f;

        /// <summary>在屏幕上方中间短暂显示一句提示，如「宝箱：挥砍 Lv 2 → 3」。</summary>
        public static void Toast(string message)
        {
            toastText = message;
            toastUntil = Time.unscaledTime + ToastSeconds;
        }

        void OnEnable() => GameManager.Restarted += ClearToast;
        void OnDisable() => GameManager.Restarted -= ClearToast;
        static void ClearToast()
        {
            toastUntil = 0f;
            hurtUntil = 0f;
        }

        void OnGUI()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            EnsureStyles();
            DrawToastOnly(gm);
            if (gm.Current == GameManager.State.CharacterSelect) return; // 主菜单由 MainMenu 画

            DrawTopBar(gm);
            DrawBossBar();
            DrawStatus(gm);
            DrawInventory();
            DrawSkillBar(gm);
            DrawToast();
            DrawHurtFlash();

            if (gm.Current == GameManager.State.LevelUp) DrawLevelUp();
            else if (gm.Current == GameManager.State.Paused) DrawPause(gm);
            else if (gm.Current == GameManager.State.GameOver) DrawResult(gm, "你倒下了！");
            else if (gm.Current == GameManager.State.Victory) DrawResult(gm, "胜利！");
        }

        void DrawTopBar(GameManager gm)
        {
            var exp = gm.Player != null ? gm.Player.GetComponent<PlayerExperience>() : null;
            float progress = exp != null ? exp.Progress : 0f;
            int level = exp != null ? exp.Level : 1;

            Rect bar = new Rect(0, 0, Screen.width, 22);
            Fill(bar, new Color(0f, 0f, 0f, 0.6f));
            Fill(new Rect(0, 0, Screen.width * progress, 22), new Color(0.35f, 0.75f, 1f));
            GUI.Label(new Rect(Screen.width - 120, 0, 110, 22), $"Lv {level}", label);

            int minutes = (int)(gm.ElapsedTime / 60f);
            int seconds = (int)(gm.ElapsedTime % 60f);
            GUI.Label(new Rect(0, 24, Screen.width, 32), $"{minutes:00}:{seconds:00}", title);
        }

        void DrawBossBar()
        {
            var boss = EnemyManager.Instance != null ? EnemyManager.Instance.Boss : null;
            if (boss == null || !boss.IsAlive) return;

            float width = Screen.width * 0.4f;
            Rect back = new Rect((Screen.width - width) / 2f, 58, width, 20);
            Fill(back, new Color(0f, 0f, 0f, 0.7f));
            Fill(new Rect(back.x, back.y, back.width * Mathf.Clamp01(boss.Health / boss.MaxHealth), back.height),
                 new Color(0.7f, 0.25f, 0.85f));
            GUI.Label(new Rect(back.x, back.y - 1, back.width, 22), boss.Data.displayName, labelCenter);
        }

        static float hurtUntil;
        const float HurtFlashSeconds = 0.25f;

        /// <summary>主角受伤时屏幕四周闪一下红。</summary>
        public static void FlashHurt() => hurtUntil = Time.unscaledTime + HurtFlashSeconds;

        void DrawHurtFlash()
        {
            float left = hurtUntil - Time.unscaledTime;
            if (left <= 0f) return;
            if (Event.current.type != EventType.Repaint) return;
            float k = left / HurtFlashSeconds;
            Color old = GUI.color;
            GUI.color = new Color(0.85f, 0.05f, 0.08f, 0.55f * k * k);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), HurtVignette, ScaleMode.StretchToFill, true);
            GUI.color = old;
        }

        static Texture2D hurtVignette;

        /// <summary>中间透明、四周渐变发红的软边贴图，受伤时整屏铺一张。</summary>
        static Texture2D HurtVignette
        {
            get
            {
                if (hurtVignette != null) return hurtVignette;
                const int size = 64;
                hurtVignette = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.HideAndDontSave
                };
                var pixels = new Color[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float v = (y + 0.5f) / size * 2f - 1f;
                    // 方圆之间的距离，让四角和四边都能红起来
                    float d = Mathf.Pow(Mathf.Pow(Mathf.Abs(u), 4f) + Mathf.Pow(Mathf.Abs(v), 4f), 0.25f);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.05f, d));
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
                hurtVignette.SetPixels(pixels);
                hurtVignette.Apply();
                return hurtVignette;
            }
        }

        void DrawToast()
        {
            if (string.IsNullOrEmpty(toastText) || Time.unscaledTime >= toastUntil) return;
            float alpha = Mathf.Clamp01((toastUntil - Time.unscaledTime) / 0.5f);
            Rect rect = new Rect(0, Screen.height * 0.22f, Screen.width, 40);
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.Label(new Rect(rect.x + 2, rect.y + 2, rect.width, rect.height), $"<color=black>{toastText}</color>", toast);
            GUI.Label(rect, toastText, toast);
            GUI.color = old;
        }

        void DrawStatus(GameManager gm)
        {
            var hp = gm.PlayerHealth;
            float current = hp != null ? hp.Current : 0f;
            float max = hp != null ? hp.maxHealth : 1f;

            // 左侧一列：生命条、击杀，下面是武器和被动（窗口很窄时也不和中间的计时重叠）。
            Rect back = new Rect(20, 62, 220, 18);
            Fill(back, new Color(0f, 0f, 0f, 0.6f));
            Fill(new Rect(back.x, back.y, back.width * Mathf.Clamp01(current / max), back.height), new Color(0.9f, 0.3f, 0.3f));
            GUI.Label(new Rect(back.x + 6, back.y - 2, back.width, 22), $"{current:0} / {max:0}", small);

            int kills = EnemyManager.Instance != null ? EnemyManager.Instance.Kills : 0;
            string curse = RunWallet.Curse > 0 ? $"   <color=#C070FF>诅咒 ×{RunWallet.Curse}</color>" : "";
            GUI.Label(new Rect(20, 84, 320, 24), $"击杀 {kills}   <color=#70F0FF>魂火 {RunWallet.Souls}</color>{curse}", small);
        }

        void DrawInventory()
        {
            var um = UpgradeManager.Instance;
            if (um == null) return;

            float y = 112;
            foreach (var w in um.Weapons)
            {
                if (w == null || w.Data == null) continue;
                Swatch(new Rect(20, y + 4, 12, 12), w.Data.color);
                GUI.Label(new Rect(38, y, 260, 22), $"{w.Data.displayName}  Lv {w.Level}", small);
                y += 22;
            }

            if (um.Stats == null) return;
            y += 6;
            foreach (var p in um.Stats.Passives)
            {
                Swatch(new Rect(20, y + 4, 12, 12), p.color);
                GUI.Label(new Rect(38, y, 260, 22), $"{p.displayName}  Lv {um.Stats.GetLevel(p)}", small);
                y += 22;
            }

            // 道具（宝箱里拿到，可无限叠加）
            var items = PlayerItems.Current;
            if (items != null && items.Owned.Count > 0)
            {
                y += 6;
                foreach (var item in items.Owned)
                {
                    Swatch(new Rect(20, y + 4, 12, 12), item.color);
                    GUI.Label(new Rect(38, y, 260, 22), $"{item.name}  ×{items.Stacks(item)}", small);
                    y += 22;
                }
            }

            y += 6;
            GUI.Label(new Rect(20, y, 300, 22),
                $"暴击 {um.Stats.CritChance * 100f:0}%  ×{um.Stats.CritMultiplier:0.#}   幸运 {um.Stats.Luck * 100f:0}%", small);
        }

        void DrawLevelUp()
        {
            var um = UpgradeManager.Instance;
            if (um == null) return;

            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.55f));
            GUI.Label(new Rect(0, Screen.height * 0.18f, Screen.width, 50), "升级！选择一项强化", big);

            var choices = um.Choices;
            float cardW = 240, cardH = 260, gap = 24;
            float totalW = choices.Count * cardW + (choices.Count - 1) * gap;
            float x = (Screen.width - totalW) / 2f;
            float y = Screen.height * 0.18f + 70;

            for (int i = 0; i < choices.Count; i++)
            {
                var option = choices[i];
                Rect card = new Rect(x + i * (cardW + gap), y, cardW, cardH);

                // 稀有度边框：越稀有边框越粗、越亮，传说还会呼吸闪烁
                int thick = 2 + (int)option.rarity * 2;
                Color frame = option.RarityColor;
                if (option.rarity == UpgradeOption.Rarity.Legendary)
                    frame = Color.Lerp(frame, Color.white, 0.35f + 0.35f * Mathf.Sin(Time.unscaledTime * 6f));
                Fill(new Rect(card.x - thick, card.y - thick, card.width + thick * 2, card.height + thick * 2), frame);

                if (GUI.Button(card, GUIContent.none))
                {
                    um.Choose(i);
                    break; // 选项列表已经变了，这一帧不再往下画
                }
                Fill(new Rect(card.x, card.y, card.width, 8), option.Color);
                Color oldColor = cardBadge.normal.textColor;
                cardBadge.normal.textColor = option.RarityColor;
                GUI.Label(new Rect(card.x + 16, card.y + 4, card.width - 32, 22), option.RarityName, cardBadge);
                cardBadge.normal.textColor = oldColor;
                Swatch(new Rect(card.x + 16, card.y + 26, 36, 36), option.Color);
                GUI.Label(new Rect(card.x + 62, card.y + 24, card.width - 70, 40), option.Title, cardTitle);
                GUI.Label(new Rect(card.x + 16, card.y + 70, card.width - 32, 24), option.Badge, cardBadge);
                GUI.Label(new Rect(card.x + 16, card.y + 100, card.width - 32, 120), option.Description, cardText);
                GUI.Label(new Rect(card.x, card.y + cardH - 32, card.width, 24), $"按 {i + 1}", labelCenter);
            }

            Rect reroll = new Rect(Screen.width / 2f - 110, y + cardH + 24, 220, 40);
            GUI.enabled = um.RerollsLeft > 0;
            if (GUI.Button(reroll, $"重抽（R）  剩余 {um.RerollsLeft} 次")) um.Reroll();
            GUI.enabled = true;
        }

        void DrawResult(GameManager gm, string headline)
        {
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.55f));
            var exp = gm.Player != null ? gm.Player.GetComponent<PlayerExperience>() : null;
            int kills = EnemyManager.Instance != null ? EnemyManager.Instance.Kills : 0;
            int minutes = (int)(gm.ElapsedTime / 60f);
            int seconds = (int)(gm.ElapsedTime % 60f);

            float y = Screen.height / 2f - 90;
            GUI.Label(new Rect(0, y, Screen.width, 50), headline, big);
            GUI.Label(new Rect(0, y + 60, Screen.width, 30),
                $"存活 {minutes:00}:{seconds:00}    击杀 {kills}    等级 {(exp != null ? exp.Level : 1)}", labelCenter);
            int earned = SaveManager.Instance != null ? SaveManager.Instance.LastRunCoins : 0;
            GUI.Label(new Rect(0, y + 100, Screen.width, 30), $"获得金币 +{earned}", toast);

            // 伤害统计：每个武器/技能/道具打了多少、占多少比例
            float ty = y + 140;
            var top = DamageStats.Top(6);
            if (top.Count > 0 && DamageStats.Total > 0f)
            {
                float tw = 420, tx = Screen.width / 2f - tw / 2f;
                GUI.Label(new Rect(tx, ty, tw, 24), $"伤害统计   总计 {DamageStats.Format(DamageStats.Total)}", small);
                ty += 26;
                foreach (var e in top)
                {
                    float share = e.damage / DamageStats.Total;
                    Fill(new Rect(tx, ty + 3, tw, 18), new Color(0f, 0f, 0f, 0.4f));
                    Fill(new Rect(tx, ty + 3, tw * share, 18), new Color(1f, 0.75f, 0.3f, 0.55f));
                    GUI.Label(new Rect(tx + 6, ty, tw - 12, 24), e.source, small);
                    GUI.Label(new Rect(tx + 6, ty, tw - 12, 24), $"{DamageStats.Format(e.damage)}  {share * 100f:0}%", smallRight);
                    ty += 24;
                }
            }

            float bw = 200, bh = 40, bx = Screen.width / 2f - bw - 10, by = Mathf.Max(y + 150, ty + 12);
            if (GUI.Button(new Rect(bx, by, bw, bh), "再来一局（R）")) gm.Restart(false);
            if (GUI.Button(new Rect(bx + bw + 20, by, bw, bh), "回到主菜单（C）")) gm.Restart(true);
        }

        void DrawPause(GameManager gm)
        {
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.55f));
            float y = Screen.height / 2f - 90;
            GUI.Label(new Rect(0, y, Screen.width, 50), "暂停", big);

            float bw = 220, bh = 40, bx = Screen.width / 2f - bw / 2f;
            if (GUI.Button(new Rect(bx, y + 70, bw, bh), "继续（Esc）")) gm.Resume();
            if (GUI.Button(new Rect(bx, y + 120, bw, bh), "回到主菜单（这一局不结算）")) gm.Restart(true);

            var save = SaveManager.Instance;
            if (save == null) return;
            GUI.Label(new Rect(bx - 40, y + 180, 70, 24), "音量", labelCenter);
            float volume = GUI.HorizontalSlider(new Rect(bx + 40, y + 188, bw - 40, 20), save.Data.volume, 0f, 1f);
            if (!Mathf.Approximately(volume, save.Data.volume))
            {
                save.Data.volume = volume;
                Sfx.SetVolume(volume);
            }
        }

        /// <summary>主菜单上也要能看到「解锁新角色」之类的提示。</summary>
        void DrawToastOnly(GameManager gm)
        {
            if (gm.Current == GameManager.State.CharacterSelect)
            {
                GUI.depth = -20;
                DrawToast();
            }
        }

        /// <summary>屏幕下方中间：冲刺、技能、大招三个格子，带冷却/充能进度。</summary>
        void DrawSkillBar(GameManager gm)
        {
            if (gm.Player == null) return;
            var controller = gm.Player.GetComponent<PlayerController>();
            var skills = gm.Player.GetComponent<HeroSkills>();
            if (controller == null || skills == null) return;

            var skill = HeroSkills.Skill(skills.HeroId);
            var ult = HeroSkills.Ultimate(skills.HeroId);

            const float w = 120f, h = 64f, gap = 12f;
            float x = Screen.width / 2f - (w * 3 + gap * 2) / 2f;
            float y = Screen.height - h - 18f;

            SkillSlot(new Rect(x, y, w, h), "空格", "冲刺", new Color(0.75f, 0.9f, 1f), controller.DashCooldown01, false);
            SkillSlot(new Rect(x + w + gap, y, w, h), "Q", skill.name, skill.color, skills.SkillCooldown01, false);
            SkillSlot(new Rect(x + (w + gap) * 2, y, w, h), "R", ult.name, ult.color, 1f - skills.UltimateCharge01, true);
        }

        void SkillSlot(Rect rect, string key, string name, Color color, float remaining, bool isCharge)
        {
            bool ready = remaining <= 0.001f;
            Fill(new Rect(rect.x - 2, rect.y - 2, rect.width + 4, rect.height + 4),
                 ready ? new Color(color.r, color.g, color.b, 0.9f) : new Color(0f, 0f, 0f, 0.8f));
            Fill(rect, new Color(0.08f, 0.07f, 0.1f, 0.85f));

            // 冷却/充能：从下往上填满
            float filled = 1f - remaining;
            Fill(new Rect(rect.x, rect.yMax - rect.height * filled, rect.width, rect.height * filled),
                 new Color(color.r, color.g, color.b, ready ? 0.45f : 0.22f));

            GUI.Label(new Rect(rect.x + 8, rect.y + 4, rect.width - 16, 22), key, cardBadge);
            GUI.Label(new Rect(rect.x + 8, rect.y + 28, rect.width - 16, 30), name, label);
            if (isCharge && !ready)
                GUI.Label(new Rect(rect.x, rect.y + 4, rect.width - 8, 22), $"{Mathf.RoundToInt(filled * 100f)}%", rightSmall);
        }

        static void Fill(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        static void Swatch(Rect rect, Color color)
        {
            Fill(new Rect(rect.x - 1, rect.y - 1, rect.width + 2, rect.height + 2), new Color(0f, 0f, 0f, 0.8f));
            Fill(rect, color);
        }

        void EnsureStyles()
        {
            if (stylesReady) return;
            stylesReady = true;

            label = Make(20, TextAnchor.MiddleLeft, FontStyle.Bold);
            labelCenter = Make(18, TextAnchor.MiddleCenter, FontStyle.Normal);
            small = Make(16, TextAnchor.MiddleLeft, FontStyle.Normal);
            small.richText = true;
            title = Make(26, TextAnchor.MiddleCenter, FontStyle.Bold);
            big = Make(40, TextAnchor.MiddleCenter, FontStyle.Bold);
            cardTitle = Make(24, TextAnchor.MiddleLeft, FontStyle.Bold);
            cardBadge = Make(16, TextAnchor.MiddleLeft, FontStyle.Bold);
            cardBadge.normal.textColor = new Color(1f, 0.85f, 0.35f);
            cardText = Make(17, TextAnchor.UpperLeft, FontStyle.Normal);
            cardText.wordWrap = true;
            cardText.richText = true;
            rightSmall = Make(15, TextAnchor.MiddleRight, FontStyle.Bold);
            smallRight = Make(16, TextAnchor.MiddleRight, FontStyle.Normal);
            toast = Make(26, TextAnchor.MiddleCenter, FontStyle.Bold);
            toast.richText = true;
            toast.normal.textColor = new Color(1f, 0.92f, 0.5f);
        }

        static GUIStyle Make(int size, TextAnchor anchor, FontStyle fontStyle)
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = size, alignment = anchor, fontStyle = fontStyle };
            style.normal.textColor = Color.white;
            return style;
        }
    }
}
