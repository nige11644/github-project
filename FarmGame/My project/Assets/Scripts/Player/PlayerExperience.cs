using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 经验和等级。经验满了就记一次「待升级」，由 UpgradeManager 弹出三选一。
    /// 一次吃到很多经验时可能连升几级，会依次弹出。
    /// </summary>
    public class PlayerExperience : MonoBehaviour
    {
        [Tooltip("升级所需经验 = 基础 + 每级增加 × 当前等级")]
        public int baseRequirement = 5;
        public int requirementPerLevel = 10;

        public int Level { get; private set; } = 1;
        public int Experience { get; private set; }
        public int PendingLevelUps { get; private set; }
        public int ExperienceToNext => baseRequirement + requirementPerLevel * Level;
        public float Progress => Mathf.Clamp01((float)Experience / ExperienceToNext);

        void OnEnable() => GameManager.Restarted += ResetAll;
        void OnDisable() => GameManager.Restarted -= ResetAll;

        public void Add(int amount)
        {
            if (amount <= 0) return;
            Experience += amount;
            while (Experience >= ExperienceToNext)
            {
                Experience -= ExperienceToNext;
                Level++;
                PendingLevelUps++;
            }
        }

        public void ConsumeLevelUp()
        {
            if (PendingLevelUps > 0) PendingLevelUps--;
        }

        void ResetAll()
        {
            Level = 1;
            Experience = 0;
            PendingLevelUps = 0;
        }
    }
}
