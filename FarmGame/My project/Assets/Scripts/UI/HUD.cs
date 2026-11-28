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
        GUIStyle label, labelCenter, small, title, cardTitle, cardBadge, cardText, big;
        bool stylesReady;

        void OnGUI()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            EnsureStyles();

            DrawTopBar(gm);
            DrawStatus(gm);
            DrawInventory();

            if (gm.Current == GameManager.State.LevelUp) DrawLevelUp();
            else if (gm.Current == GameManager.State.GameOver) DrawGameOver(gm);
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
            GUI.Label(new Rect(0, 26, Screen.width, 36), $"{minutes:00}:{seconds:00}", title);
        }

        void DrawStatus(GameManager gm)
        {
            var hp = gm.PlayerHealth;
            float current = hp != null ? hp.Current : 0f;
            float max = hp != null ? hp.maxHealth : 1f;

            Rect back = new Rect(20, 34, 220, 18);
            Fill(back, new Color(0f, 0f, 0f, 0.6f));
            Fill(new Rect(back.x, back.y, back.width * Mathf.Clamp01(current / max), back.height), new Color(0.9f, 0.3f, 0.3f));
            GUI.Label(new Rect(back.x + 6, back.y - 2, back.width, 22), $"{current:0} / {max:0}", small);

            int kills = EnemyManager.Instance != null ? EnemyManager.Instance.Kills : 0;
            GUI.Label(new Rect(Screen.width - 240, 30, 220, 30), $"击杀 {kills}", label);
        }

        void DrawInventory()
        {
            var um = UpgradeManager.Instance;
            if (um == null) return;

            float y = 64;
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

                if (GUI.Button(card, GUIContent.none))
                {
                    um.Choose(i);
                    break; // 选项列表已经变了，这一帧不再往下画
                }
                Fill(new Rect(card.x, card.y, card.width, 8), option.Color);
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

        void DrawGameOver(GameManager gm)
        {
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.55f));
            var exp = gm.Player != null ? gm.Player.GetComponent<PlayerExperience>() : null;
            int kills = EnemyManager.Instance != null ? EnemyManager.Instance.Kills : 0;
            int minutes = (int)(gm.ElapsedTime / 60f);
            int seconds = (int)(gm.ElapsedTime % 60f);

            float y = Screen.height / 2f - 90;
            GUI.Label(new Rect(0, y, Screen.width, 50), "你倒下了！", big);
            GUI.Label(new Rect(0, y + 60, Screen.width, 30),
                $"存活 {minutes:00}:{seconds:00}    击杀 {kills}    等级 {(exp != null ? exp.Level : 1)}", labelCenter);
            GUI.Label(new Rect(0, y + 110, Screen.width, 30), "按 R 重新开始", labelCenter);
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
            title = Make(26, TextAnchor.MiddleCenter, FontStyle.Bold);
            big = Make(40, TextAnchor.MiddleCenter, FontStyle.Bold);
            cardTitle = Make(24, TextAnchor.MiddleLeft, FontStyle.Bold);
            cardBadge = Make(16, TextAnchor.MiddleLeft, FontStyle.Bold);
            cardBadge.normal.textColor = new Color(1f, 0.85f, 0.35f);
            cardText = Make(17, TextAnchor.UpperLeft, FontStyle.Normal);
            cardText.wordWrap = true;
        }

        static GUIStyle Make(int size, TextAnchor anchor, FontStyle fontStyle)
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = size, alignment = anchor, fontStyle = fontStyle };
            style.normal.textColor = Color.white;
            return style;
        }
    }
}
