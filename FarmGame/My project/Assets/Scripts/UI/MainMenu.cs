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
        GUIStyle title, subtitle, label, small, cardTitle, cardText, cardTextDim, button, coins;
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
            if (!Visible) return;
            EnsureStyles();
            GUI.depth = -10; // 画在最上面

            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0.05f, 0.04f, 0.08f, 0.82f));
            GUI.Label(new Rect(0, 30, Screen.width, 60), "Cute Survivors", title);
            GUI.Label(new Rect(0, 86, Screen.width, 28), "骷髅地牢 · 坚持 10 分钟，打败骷髅王", subtitle);

            var save = SaveManager.Instance;
            int coinCount = save != null ? save.Data.coins : 0;
            GUI.Label(new Rect(Screen.width - 240, 20, 220, 32), $"金币 {coinCount}", coins);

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

            float cardW = 250, cardH = 370, gap = 24;
            float totalW = characters.Count * cardW + Mathf.Max(0, characters.Count - 1) * gap;
            float x0 = (Screen.width - totalW) / 2f;
            float y0 = 140;

            for (int i = 0; i < characters.Count; i++)
            {
                CharacterData c = characters[i];
                bool unlocked = save == null || save.IsUnlocked(c);
                Rect card = new Rect(x0 + i * (cardW + gap), y0, cardW, cardH);

                GUI.enabled = unlocked;
                if (GUI.Button(card, GUIContent.none)) Pick(i);
                GUI.enabled = true;

                Fill(new Rect(card.x, card.y, card.width, 8), unlocked ? c.color : Color.gray);
                Swatch(new Rect(card.x + 16, card.y + 26, 40, 40), unlocked ? c.color : Color.gray);
                GUI.Label(new Rect(card.x + 66, card.y + 26, card.width - 74, 40), c.displayName, cardTitle);

                var style = unlocked ? cardText : cardTextDim;
                float y = card.y + 80;
                GUI.Label(new Rect(card.x + 16, y, card.width - 32, 44), c.description, style);
                y += 52;
                GUI.Label(new Rect(card.x + 16, y, card.width - 32, 22), $"特点：{c.traitText}", style);
                y += 26;
                string start = c.startingWeapon != null ? c.startingWeapon.displayName : "-";
                GUI.Label(new Rect(card.x + 16, y, card.width - 32, 22), $"初始武器：{start}", style);
                y += 26;
                GUI.Label(new Rect(card.x + 16, y, card.width - 32, 44), $"专属：{ExclusiveNames(um.Content, c)}", style);
                y += 48;
                GUI.Label(new Rect(card.x + 16, y, card.width - 32, 22), $"技能 Q：{HeroSkills.Skill(c.id).name}", style);
                y += 24;
                GUI.Label(new Rect(card.x + 16, y, card.width - 32, 22), $"大招 R：{HeroSkills.Ultimate(c.id).name}", style);

                string footer = unlocked ? $"按 {i + 1} 开始" : $"未解锁 · {save.UnlockProgress(c)}";
                GUI.Label(new Rect(card.x, card.y + cardH - 34, card.width, 24), footer, unlocked ? label : cardTextDim);
            }

            float by = y0 + cardH + 30;
            float bw = 160, bh = 40;
            float bx = Screen.width / 2f - (bw * 3 + 20 * 2) / 2f;
            if (GUI.Button(new Rect(bx, by, bw, bh), "强化（U）", button)) panel = Panel.Shop;
            if (GUI.Button(new Rect(bx + bw + 20, by, bw, bh), "设置（S）", button)) panel = Panel.Settings;
            if (GUI.Button(new Rect(bx + (bw + 20) * 2, by, bw, bh), "退出（Esc）", button)) Quit();

            if (save != null)
            {
                int best = Mathf.FloorToInt(save.Data.bestTime);
                GUI.Label(new Rect(0, by + bh + 16, Screen.width, 24),
                    $"最长存活 {best / 60:00}:{best % 60:00}    通关 {save.Data.wins} 次    累计击杀 {save.Data.totalKills}", subtitle);
            }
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
            GUI.Label(new Rect(0, 130, Screen.width, 32), "局外强化（永久生效，每局开始时加上）", subtitle);
            if (save == null) return;

            float w = Mathf.Min(620, Screen.width - 40), rowH = 56;
            float x = (Screen.width - w) / 2f, y = 175;
            foreach (var m in MetaUpgrades.All)
            {
                int level = save.GetMetaLevel(m.id);
                Rect row = new Rect(x, y, w, rowH - 8);
                Fill(row, new Color(1f, 1f, 1f, 0.06f));

                GUI.Label(new Rect(row.x + 14, row.y + 2, 160, 24), m.displayName, label);
                GUI.Label(new Rect(row.x + 14, row.y + 24, 200, 22), $"当前：{m.Describe(level)}", small);

                // 等级小方块
                for (int i = 0; i < m.maxLevel; i++)
                    Fill(new Rect(row.x + 220 + i * 22, row.y + 16, 16, 16),
                         i < level ? new Color(1f, 0.8f, 0.3f) : new Color(1f, 1f, 1f, 0.15f));

                bool maxed = level >= m.maxLevel;
                int cost = m.CostForNext(level);
                GUI.enabled = !maxed && save.Data.coins >= cost;
                string text = maxed ? "已满级" : $"升级  {cost} 金币";
                if (GUI.Button(new Rect(row.xMax - 170, row.y + 6, 156, 34), text, button) && save.TryBuyMeta(m))
                    Sfx.Chest();
                GUI.enabled = true;
                y += rowH;
            }

            if (GUI.Button(new Rect(Screen.width / 2f - 80, y + 16, 160, 40), "返回（Esc）", button))
                panel = Panel.Characters;
        }

        // ---------------- 设置 ----------------

        void DrawSettings(SaveManager save)
        {
            GUI.Label(new Rect(0, 130, Screen.width, 32), "设置", subtitle);
            if (save == null) return;

            float w = 420, x = (Screen.width - w) / 2f, y = 190;
            GUI.Label(new Rect(x, y, 120, 30), "音量", label);
            float volume = GUI.HorizontalSlider(new Rect(x + 120, y + 10, 220, 20), save.Data.volume, 0f, 1f);
            GUI.Label(new Rect(x + 350, y, 70, 30), $"{volume * 100f:0}%", label);
            if (!Mathf.Approximately(volume, save.Data.volume))
            {
                save.Data.volume = volume;
                Sfx.SetVolume(volume);
            }

            y += 50;
            bool fullscreen = GUI.Toggle(new Rect(x, y, 300, 30), save.Data.fullscreen, "  全屏（打包后的游戏里生效）");
            if (fullscreen != save.Data.fullscreen)
            {
                save.Data.fullscreen = fullscreen;
                Screen.fullScreen = fullscreen;
            }

            y += 60;
            if (GUI.Button(new Rect(Screen.width / 2f - 80, y, 160, 40), "保存并返回（Esc）", button))
            {
                save.Save();
                panel = Panel.Characters;
            }
        }

        // ---------------- 工具 ----------------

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
            title = Make(48, TextAnchor.MiddleCenter, FontStyle.Bold, new Color(1f, 0.9f, 0.55f));
            subtitle = Make(18, TextAnchor.MiddleCenter, FontStyle.Normal, new Color(1f, 1f, 1f, 0.8f));
            label = Make(18, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
            small = Make(15, TextAnchor.MiddleLeft, FontStyle.Normal, new Color(1f, 1f, 1f, 0.75f));
            cardTitle = Make(26, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white);
            cardText = Make(15, TextAnchor.UpperLeft, FontStyle.Normal, Color.white);
            cardText.wordWrap = true;
            cardTextDim = Make(15, TextAnchor.UpperLeft, FontStyle.Normal, new Color(1f, 1f, 1f, 0.45f));
            cardTextDim.wordWrap = true;
            coins = Make(22, TextAnchor.MiddleRight, FontStyle.Bold, new Color(1f, 0.85f, 0.3f));
            button = new GUIStyle(GUI.skin.button) { fontSize = 17 };
        }

        static GUIStyle Make(int size, TextAnchor anchor, FontStyle fontStyle, Color color)
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = size, alignment = anchor, fontStyle = fontStyle };
            style.normal.textColor = color;
            return style;
        }
    }
}
