using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 局外存档：金币、强化等级、已解锁角色、累计统计和设置。
    /// 存成 JSON 放在 Application.persistentDataPath/save.json（Windows 上在 AppData\LocalLow 下）。
    /// 一局中途退出不保存这一局的进度。
    /// </summary>
    public class SaveManager : MonoBehaviour
    {
        public static SaveManager Instance { get; private set; }

        /// <summary>
        /// 开发期开关：true 时所有角色直接可选，不看解锁条件。
        /// 正式发布前改回 false，就恢复「击杀 1000 解锁法师、通关解锁游侠」。
        /// </summary>
        public static readonly bool UnlockAllCharacters = true;

        [Serializable]
        public class SaveData
        {
            public int coins;
            public List<string> metaIds = new List<string>();
            public List<int> metaLevels = new List<int>();
            public List<string> unlockedCharacters = new List<string>();
            public int totalKills;
            public int wins;
            public float bestTime;
            public float volume = 0.5f;
            public bool fullscreen = true;
        }

        public SaveData Data { get; private set; } = new SaveData();
        /// <summary>上一局结算拿到的金币，结算页显示用。</summary>
        public int LastRunCoins { get; private set; }

        string FilePath => Path.Combine(Application.persistentDataPath, "save.json");

        void Awake()
        {
            Instance = this;
            Load();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnEnable() => GameManager.RunEnded += OnRunEnded;
        void OnDisable() => GameManager.RunEnded -= OnRunEnded;

        // ---------------- 读写 ----------------

        public void Load()
        {
            try
            {
                if (File.Exists(FilePath))
                    Data = JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath)) ?? new SaveData();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"读取存档失败，使用新存档：{e.Message}");
                Data = new SaveData();
            }
        }

        public void Save()
        {
            try
            {
                File.WriteAllText(FilePath, JsonUtility.ToJson(Data, true));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"保存存档失败：{e.Message}");
            }
        }

        // ---------------- 强化 ----------------

        public int GetMetaLevel(string id)
        {
            int i = Data.metaIds.IndexOf(id);
            return i >= 0 && i < Data.metaLevels.Count ? Data.metaLevels[i] : 0;
        }

        /// <summary>花金币把某项强化升一级，成功返回 true。</summary>
        public bool TryBuyMeta(MetaUpgrade upgrade)
        {
            int level = GetMetaLevel(upgrade.id);
            if (level >= upgrade.maxLevel) return false;
            int cost = upgrade.CostForNext(level);
            if (Data.coins < cost) return false;

            Data.coins -= cost;
            int i = Data.metaIds.IndexOf(upgrade.id);
            if (i < 0)
            {
                Data.metaIds.Add(upgrade.id);
                Data.metaLevels.Add(level + 1);
            }
            else
            {
                Data.metaLevels[i] = level + 1;
            }
            Save();
            return true;
        }

        // ---------------- 角色解锁 ----------------

        public bool IsUnlocked(CharacterData character)
        {
            if (character == null) return false;
            if (UnlockAllCharacters) return true;
            bool needsUnlock = character.unlockKills > 0 || character.unlockByWin;
            return !needsUnlock || Data.unlockedCharacters.Contains(character.id);
        }

        /// <summary>解锁进度说明，如「击杀 350 / 1000」。</summary>
        public string UnlockProgress(CharacterData character)
        {
            if (character.unlockKills > 0) return $"累计击杀 {Mathf.Min(Data.totalKills, character.unlockKills)} / {character.unlockKills}";
            if (character.unlockByWin) return "打败骷髅王一次";
            return "";
        }

        // ---------------- 一局结束 ----------------

        void OnRunEnded(bool victory)
        {
            var gm = GameManager.Instance;
            int kills = EnemyManager.Instance != null ? EnemyManager.Instance.Kills : 0;
            float minutes = gm != null ? gm.ElapsedTime / 60f : 0f;

            float baseCoins = kills / 10f + minutes * 10f + (victory ? 100f : 0f);
            float itemBonus = PlayerItems.Current != null ? PlayerItems.Current.CoinBonus : 0f; // 金币袋
            float earlyBoss = victory ? EnemySpawner.EarlyBossBonus : 0f; // 提前召唤骷髅王并获胜
            LastRunCoins = Mathf.FloorToInt(baseCoins * (1f + MetaUpgrades.Bonus(MetaStat.Gold) + itemBonus + earlyBoss));
            Data.coins += LastRunCoins;
            Data.totalKills += kills;
            if (victory) Data.wins++;
            if (gm != null) Data.bestTime = Mathf.Max(Data.bestTime, gm.ElapsedTime);

            CheckUnlocks();
            Save();
        }

        void CheckUnlocks()
        {
            var um = UpgradeManager.Instance;
            if (um == null || um.Content == null) return;
            foreach (var c in um.Content.characters)
            {
                if (c == null || IsUnlocked(c)) continue;
                bool earned = (c.unlockKills > 0 && Data.totalKills >= c.unlockKills) || (c.unlockByWin && Data.wins > 0);
                if (!earned) continue;
                Data.unlockedCharacters.Add(c.id);
                HUD.Toast($"解锁新角色：{c.displayName}！");
            }
        }
    }
}
