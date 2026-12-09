using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CuteSurvivors
{
    /// <summary>
    /// 主菜单（游戏开始和「回到主菜单」时显示）：选角色、局外强化商店、设置。
    /// 键盘：1/2/3 选角色开始，U 强化，S 设置，Esc 返回或退出游戏。
    /// 原型阶段用 IMGUI 直接画。
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        enum Panel { Characters, Shop, Settings }

        Panel panel = Panel.Characters;
        GUIStyle title, subtitle, label, small, cardTitle, cardText, glyph, button, coins, key;
        float openedAt = -1f;
        bool stylesReady;

        void Start()
        {
            var save = SaveManager.Instance;
            if (save == null) return;
            Sfx.SetVolume(save.Data.volume);
            Screen.fullScreen = save.Data.fullscreen;
        }

        void OnEnable() => GameManager.Restarted += ResetPanel;
        void OnDisable() => GameManager.Restarted -= ResetPanel;
        void ResetPanel() => panel = Panel.Characters;

        bool Visible => GameManager.Instance != null && GameManager.Instance.Current == GameManager.State.CharacterSelect;

        void Update()
        {
            if (!Visible) return;
            var k = Keyboard.current;
            if (k == null) return;

            if (panel == Panel.Characters)
            {
                if (k.digit1Key.wasPressedThisFrame || k.numpad1Key.wasPressedThisFrame) Pick(0);
                else if (k.digit2Key.wasPressedThisFrame || k.numpad2Key.wasPressedThisFrame) Pick(1);
                else if (k.digit3Key.wasPressedThisFrame || k.numpad3Key.wasPressedThisFrame) Pick(2);
                else if (k.digit4Key.wasPressedThisFrame || k.numpad4Key.wasPressedThisFrame) Pick(3);
                else if (k.digit5Key.wasPressedThisFrame || k.numpad5Key.wasPressedThisFrame) Pick(4);
                else if (k.uKey.wasPressedThisFrame) panel = Panel.Shop;
                else if (k.sKey.wasPressedThisFrame) panel = Panel.Settings;
                else if (k.escapeKey.wasPressedThisFrame) Quit();
            }
            else if (k.escapeKey.wasPressedThisFrame)
            {
                if (panel == Panel.Settings && SaveManager.Instance != null) SaveManager.Instance.Save();
                panel = Panel.Characters;
            }
        }

        void Pick(int index)
        {
            var um = UpgradeManager.Instance;
            if (um == null || um.Content == null || index < 0 || index >= um.Content.characters.Count) return;
            um.SelectCharacter(um.Content.characters[index]);
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void OnGUI()
        {
            if (!Visible) { openedAt = -1f; return; }
            if (openedAt < 0f) openedAt = Time.unscaledTime;
            EnsureStyles();
            UiKit.Begin();
            GUI.depth = -10; // 画在最上面
            float W = UiKit.W, H = UiKit.H;

            UiKit.Fill(new Rect(0, 0, W, H), new Color(0.05f, 0.03f, 0.08f, 0.82f));
            UiKit.Vignette(new Color(0f, 0f, 0f, 0.75f));
            UiKit.Spooky(1f);

            // 标题：大号描边字，轻轻上下浮动
            float bob = Mathf.Sin(Time.unscaledTime * 1.6f) * 4f;
            UiKit.BeginPop(new Vector2(W / 2f, 80), UiKit.EaseOutBack((Time.unscaledTime - openedAt) / 0.45f));
            // 标题后面一层幽绿的光，两边各一个南瓜灯
            UiKit.Glow(new Rect(W / 2f - 420, -30 + bob, 840, 230), new Color(0.35f, 0.9f, 0.5f, 0.22f));
            UiKit.Text(new Rect(0, 34 + bob, W, 90), "Cute Survivors", title, UiKit.Pumpkin, 5f);
            float flicker = 0.75f + 0.25f * Mathf.PerlinNoise(Time.unscaledTime * 3f, 0f);
            UiKit.PumpkinIcon(new Rect(W / 2f - 420, 30 - bob, 96, 96), flicker);
            UiKit.PumpkinIcon(new Rect(W / 2f + 324, 30 + bob, 96, 96), flicker);
            UiKit.EndPop();
            UiKit.Text(new Rect(0, 124, W, 30), "骷髅墓地 · 坚持 10 分钟，打败骷髅王", subtitle, new Color(1f, 1f, 1f, 0.8f), 2f);

            var save = SaveManager.Instance;
            int coinCount = save != null ? save.Data.coins : 0;
            Rect wallet = new Rect(W - 230, 26, 200, 50);
            UiKit.Panel(wallet, UiKit.Plum, 18f);
            if (!IconStudio.Draw(new Rect(wallet.x - 22, wallet.y - 16, 80, 80), "coin"))
            {
                UiKit.Circle(new Rect(wallet.x - 10, wallet.y - 5, 60, 60), UiKit.Gold);
                UiKit.Text(new Rect(wallet.x - 10, wallet.y - 5, 60, 60), "金", glyph, Color.white, 2f);
            }
            UiKit.Text(new Rect(wallet.x + 50, wallet.y, wallet.width - 64, wallet.height), coinCount.ToString(), coins, UiKit.Gold, 2.5f);

            switch (panel)
            {
                case Panel.Characters: DrawCharacters(save); break;
                case Panel.Shop: DrawShop(save); break;
                case Panel.Settings: DrawSettings(save); break;
            }
        }

        // ---------------- 选角色 ----------------

        void DrawCharacters(SaveManager save)
        {
            var um = UpgradeManager.Instance;
            if (um == null || um.Content == null) return;
            List<CharacterData> characters = um.Content.characters;
            float W = UiKit.W;

            // 角色多了卡片自动变窄，五张也能排进一行
            float gap = characters.Count > 3 ? 24f : 36f;
            float cardW = Mathf.Min(320f, (W - 60f - gap * (characters.Count - 1)) / Mathf.Max(1, characters.Count));
            float cardH = 520;
            float totalW = characters.Count * cardW + Mathf.Max(0, characters.Count - 1) * gap;
            float x0 = (W - totalW) / 2f;
            float y0 = 180;
            float t = Time.unscaledTime - openedAt;

            var rects = new Rect[characters.Count];
            for (int i = 0; i < characters.Count; i++) rects[i] = new Rect(x0 + i * (cardW + gap), y0, cardW, cardH);

            var stage = Ui3DStage.Get();
            if (stage != null)
            {
                var sb = new System.Text.StringBuilder("chars");
                foreach (var c in characters) sb.Append('|').Append(c.id).Append(save == null || save.IsUnlocked(c));
                string stageKey = sb.ToString();
                if (stageKey != specsKey) { specsKey = stageKey; specs = CharacterSpecs(um.Content, characters, save); }
                stage.Draw(stageKey, specs, rects);
                for (int i = 0; i < characters.Count; i++)
                {
                    bool unlocked = save == null || save.IsUnlocked(characters[i]);
                    if (unlocked && stage.Ready(i) && GUI.Button(rects[i], GUIContent.none, GUIStyle.none)) Pick(i);
                }
            }
            else
            {
                DrawCharacterCards2D(um, characters, save, rects, t);
            }

            float by = y0 + cardH + 40;
            float bw = 210, bh = 60;
            float bx = W / 2f - (bw * 3 + 24 * 2) / 2f;
            if (UiKit.Button(new Rect(bx, by, bw, bh), "强化  U", UiKit.Pumpkin, button)) panel = Panel.Shop;
            if (UiKit.Button(new Rect(bx + bw + 24, by, bw, bh), "设置  S", UiKit.Stone, button)) panel = Panel.Settings;
            if (UiKit.Button(new Rect(bx + (bw + 24) * 2, by, bw, bh), "退出  Esc", UiKit.PlumLight, button)) Quit();

            if (save != null)
            {
                int best = Mathf.FloorToInt(save.Data.bestTime);
                UiKit.Text(new Rect(0, by + bh + 24, W, 28),
                    $"最长存活 {best / 60:00}:{best % 60:00}     通关 {save.Data.wins} 次     累计击杀 {save.Data.totalKills}",
                    subtitle, new Color(1f, 1f, 1f, 0.75f), 2f);
            }
        }

        string specsKey;
        List<Ui3DStage.CardSpec> specs;

        static readonly Dictionary<string, string> HeroTriggers = new Dictionary<string, string>
        {
            { "knight", "Spin" }, { "mage", "Nova" }, { "ranger", "ShootUp" },
            { "barbarian", "Leap" }, { "rogue", "Dash" }
        };

        List<Ui3DStage.CardSpec> CharacterSpecs(ContentDatabase content, List<CharacterData> characters, SaveManager save)
        {
            var list = new List<Ui3DStage.CardSpec>();
            for (int i = 0; i < characters.Count; i++)
            {
                CharacterData c = characters[i];
                bool unlocked = save == null || save.IsUnlocked(c);
                string start = c.startingWeapon != null ? c.startingWeapon.displayName : "-";
                const string tag = "<color=#A8692C>";
                list.Add(new Ui3DStage.CardSpec
                {
                    frame = unlocked ? c.color : new Color(0.5f, 0.48f, 0.52f),
                    title = c.displayName,
                    body = c.description,
                    rows = new[]
                    {
                        $"{tag}特点</color>   {c.traitText}",
                        $"{tag}武器</color>   {start}",
                        $"{tag}专属</color>   {ExclusiveNames(content, c)}",
                        $"{tag}技能 Q</color>  {HeroSkills.Skill(c.id).name}",
                        $"{tag}大招 R</color>  {HeroSkills.Ultimate(c.id).name}"
                    },
                    heroId = unlocked ? c.id : null,
                    heroTrigger = HeroTriggers.TryGetValue(c.id, out var trig) ? trig : null,
                    locked = !unlocked,
                    key = unlocked ? (i + 1).ToString() : null,
                    footer = unlocked ? null : $"未解锁 · {save.UnlockProgress(c)}"
                });
            }
            return list;
        }

        /// <summary>3D 舞台不可用时的 2D 卡片。</summary>
        void DrawCharacterCards2D(UpgradeManager um, List<CharacterData> characters, SaveManager save, Rect[] rects, float t)
        {
            for (int i = 0; i < characters.Count; i++)
            {
                CharacterData c = characters[i];
                bool unlocked = save == null || save.IsUnlocked(c);
                Rect card = rects[i];
                float appear = UiKit.EaseOutBack((t - 0.15f - i * 0.08f) / 0.35f);
                if (appear <= 0.01f) continue;
                bool hover = unlocked && card.Contains(Event.current.mousePosition);
                Rect shown = new Rect(card.x, card.y + (hover ? -12f : 0f) + (1f - appear) * 50f, card.width, card.height);
                Color heroColor = unlocked ? c.color : new Color(0.5f, 0.48f, 0.52f);

                UiKit.BeginPop(shown.center, Mathf.Lerp(0.5f, hover ? 1.04f : 1f, appear));
                if (hover) UiKit.Glow(new Rect(shown.x - 70, shown.y - 70, shown.width + 140, shown.height + 140),
                                      new Color(heroColor.r, heroColor.g, heroColor.b, 0.5f));
                UiKit.Panel(shown, hover ? Color.Lerp(heroColor, Color.white, 0.2f) : heroColor, 26f, true, hover ? 16f : 10f);
                Rect inner = new Rect(shown.x + 10, shown.y + 96, shown.width - 20, shown.height - 106);
                UiKit.Inset(inner, unlocked ? UiKit.Parchment : new Color(0.78f, 0.75f, 0.74f), 20f);

                // 头像压在卡片顶部
                Rect portrait = new Rect(shown.center.x - 62, shown.y + 14, 124, 124);
                UiKit.Circle(portrait, heroColor);
                UiKit.Text(portrait, unlocked ? UiKit.Glyph(c.displayName) : "?", title, Color.white, 4f);

                float y = portrait.yMax + 6;
                UiKit.Text(new Rect(inner.x, y, inner.width, 40), c.displayName, cardTitle, UiKit.Brown, 0f);
                y += 44;
                GUI.Label(new Rect(inner.x + 18, y, inner.width - 36, 50), c.description, cardText);
                y += 58;
                string start = c.startingWeapon != null ? c.startingWeapon.displayName : "-";
                y = InfoRow(inner, y, "特点", c.traitText);
                y = InfoRow(inner, y, "武器", start);
                y = InfoRow(inner, y, "专属", ExclusiveNames(um.Content, c));
                y = InfoRow(inner, y, "技能 Q", HeroSkills.Skill(c.id).name);
                InfoRow(inner, y, "大招 R", HeroSkills.Ultimate(c.id).name);

                if (unlocked)
                {
                    UiKit.KeyCap(new Rect(shown.center.x - 18, shown.yMax - 26, 36, 36), (i + 1).ToString(), key);
                }
                else
                {
                    Rect lockRect = new Rect(inner.x + 16, inner.yMax - 52, inner.width - 32, 40);
                    UiKit.Panel(lockRect, UiKit.Plum, 14f, false);
                    UiKit.Text(lockRect, $"未解锁 · {save.UnlockProgress(c)}", small, Color.white, 1.5f);
                }
                UiKit.EndPop();

                if (unlocked && appear > 0.9f && GUI.Button(card, GUIContent.none, GUIStyle.none)) Pick(i);
            }

        }

        float InfoRow(Rect inner, float y, string name, string value)
        {
            Rect tag = new Rect(inner.x + 16, y + 2, 70, 26);
            UiKit.Panel(tag, new Color(0.85f, 0.72f, 0.55f), 10f, true, 3f);
            UiKit.Text(tag, name, small, Color.white, 1.5f);
            GUI.Label(new Rect(tag.xMax + 10, y, inner.xMax - tag.xMax - 26, 30), value, label);
            return y + 34;
        }

        static string ExclusiveNames(ContentDatabase content, CharacterData character)
        {
            var names = new List<string>();
            foreach (var w in content.weapons)
                if (w != null && w.IsExclusive && w.exclusiveTo.Contains(character)) names.Add(w.displayName);
            return names.Count > 0 ? string.Join("、", names) : "无";
        }

        // ---------------- 强化商店 ----------------

        void DrawShop(SaveManager save)
        {
            float W = UiKit.W;
            Rect ribbon = new Rect(W / 2f - 220, 170, 440, 66);
            UiKit.Panel(ribbon, UiKit.Pumpkin, 22f);
            UiKit.Text(ribbon, "局外强化", cardTitle, Color.white, 2.5f);
            UiKit.Text(new Rect(0, ribbon.yMax + 8, W, 26), "永久生效，每局开始时加上", subtitle, new Color(1f, 1f, 1f, 0.75f), 2f);
            if (save == null) return;

            float w = Mathf.Min(760, W - 40), rowH = 72;
            float x = (W - w) / 2f, y = ribbon.yMax + 50;
            foreach (var m in MetaUpgrades.All)
            {
                int level = save.GetMetaLevel(m.id);
                Rect row = new Rect(x, y, w, rowH - 10);
                UiKit.Panel(row, UiKit.Plum, 16f);

                UiKit.Text(new Rect(row.x + 22, row.y + 4, 220, 30), m.displayName, button, Color.white, 2f);
                UiKit.Text(new Rect(row.x + 22, row.y + 32, 260, 24), $"当前：{m.Describe(level)}", small, new Color(1f, 1f, 1f, 0.7f), 0f);

                for (int i = 0; i < m.maxLevel; i++)
                    UiKit.Circle(new Rect(row.x + 270 + i * 26, row.y + 20, 22, 22),
                                 i < level ? UiKit.Gold : new Color(0.3f, 0.25f, 0.36f), false);

                bool maxed = level >= m.maxLevel;
                int cost = m.CostForNext(level);
                string text = maxed ? "已满级" : $"升级 · {cost} 金币";
                if (UiKit.Button(new Rect(row.xMax - 200, row.y + 9, 184, 44), text, UiKit.Green, small,
                                 !maxed && save.Data.coins >= cost) && save.TryBuyMeta(m))
                    Sfx.Chest();
                y += rowH;
            }

            if (UiKit.Button(new Rect(W / 2f - 110, y + 20, 220, 58), "返回  Esc", UiKit.PlumLight, button))
                panel = Panel.Characters;
        }

        // ---------------- 设置 ----------------

        void DrawSettings(SaveManager save)
        {
            float W = UiKit.W;
            Rect box = new Rect(W / 2f - 280, 200, 560, 340);
            UiKit.Panel(box, UiKit.Plum, 28f);
            UiKit.CornerDecor(box, 0, 80f);
            UiKit.CornerDecor(box, 1, 80f);
            UiKit.CornerDecor(box, 2, 70f);
            Rect ribbon = new Rect(box.center.x - 120, box.y - 32, 240, 64);
            UiKit.Panel(ribbon, UiKit.Pumpkin, 22f);
            UiKit.Text(ribbon, "设置", cardTitle, Color.white, 2.5f);
            if (save == null) return;

            float x = box.x + 50, w = box.width - 100, y = box.y + 60;
            UiKit.Text(new Rect(x, y, w, 30), $"音量  {save.Data.volume * 100f:0}%", button, Color.white, 2f);
            float volume = UiKit.Slider(new Rect(x + 10, y + 40, w - 20, 40), save.Data.volume, UiKit.Gold);
            if (!Mathf.Approximately(volume, save.Data.volume))
            {
                save.Data.volume = volume;
                Sfx.SetVolume(volume);
            }

            y += 110;
            string fs = save.Data.fullscreen ? "全屏：开" : "全屏：关";
            if (UiKit.Button(new Rect(x, y, w, 54), fs, save.Data.fullscreen ? UiKit.Green : UiKit.Stone, button))
            {
                save.Data.fullscreen = !save.Data.fullscreen;
                Screen.fullScreen = save.Data.fullscreen;
            }
            UiKit.Text(new Rect(x, y + 60, w, 24), "（打包后的游戏里生效）", small, new Color(1f, 1f, 1f, 0.6f), 0f);

            if (UiKit.Button(new Rect(box.center.x - 130, box.yMax - 30, 260, 60), "保存并返回  Esc", UiKit.Green, button))
            {
                save.Save();
                panel = Panel.Characters;
            }
        }

        // ---------------- 工具 ----------------

        void EnsureStyles()
        {
            if (stylesReady) return;
            stylesReady = true;
            title = UiKit.Style(72, TextAnchor.MiddleCenter, UiKit.Gold);
            subtitle = UiKit.Style(21, TextAnchor.MiddleCenter, Color.white);
            label = UiKit.Style(18, TextAnchor.MiddleLeft, UiKit.Brown);
            small = UiKit.Style(16, TextAnchor.MiddleCenter, Color.white);
            cardTitle = UiKit.Style(32, TextAnchor.MiddleCenter, UiKit.Brown);
            cardText = UiKit.Style(17, TextAnchor.UpperCenter, UiKit.Brown, false, true);
            glyph = UiKit.Style(26, TextAnchor.MiddleCenter, Color.white);
            coins = UiKit.Style(28, TextAnchor.MiddleRight, UiKit.Gold);
            button = UiKit.Style(22, TextAnchor.MiddleCenter, Color.white);
            key = UiKit.Style(18, TextAnchor.MiddleCenter, UiKit.Ink);
        }
    }
}
