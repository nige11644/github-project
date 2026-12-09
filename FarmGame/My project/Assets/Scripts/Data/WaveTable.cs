using System;
using UnityEngine;

namespace CuteSurvivors
{
    public enum WaveEventKind
    {
        Ring,  // 一圈敌人把主角围住
        Swarm, // 一大群从画面一侧冲过来
    }

    /// <summary>某段时间内持续刷某种敌人。</summary>
    [Serializable]
    public class WaveEntry
    {
        public float startMinute;
        public float endMinute;
        public EnemyData enemy;
        public float spawnsPerSecond = 1f;
    }

    /// <summary>某个时间点触发一次的特殊事件。</summary>
    [Serializable]
    public class WaveEvent
    {
        public float minute;
        public WaveEventKind kind;
        public EnemyData enemy;
        public int count = 20;
    }

    /// <summary>中期 Boss：到点出场，打败掉宝箱，不算通关。</summary>
    [Serializable]
    public class MidBoss
    {
        public float minute;
        public EnemyData enemy;
    }

    /// <summary>
    /// 一局的刷怪时间表：什么时候刷什么、刷多快，精英和 Boss 什么时候出现。
    /// </summary>
    [CreateAssetMenu(menuName = "CuteSurvivors/Wave Table", fileName = "WaveTable")]
    public class WaveTable : ScriptableObject
    {
        public WaveEntry[] entries = Array.Empty<WaveEntry>();
        public WaveEvent[] events = Array.Empty<WaveEvent>();

        [Header("精英（掉宝箱）")]
        public EnemyData eliteEnemy;
        public float firstEliteMinute = 2f;
        public float eliteIntervalMinutes = 2f;
        public float eliteHealthMultiplier = 10f;
        public float eliteDamageMultiplier = 2f;
        public float eliteSpeedMultiplier = 0.8f;
        public float eliteScale = 1.6f;
        public int eliteExperience = 20;

        [Header("中期 Boss（打败掉宝箱）")]
        public MidBoss[] midBosses = Array.Empty<MidBoss>();

        [Header("Boss（打败即胜利）")]
        public EnemyData boss;
        public float bossMinute = 10f;

        [Header("通用")]
        public int maxAlive = 300;
        [Tooltip("每过一分钟，普通怪和精英的生命增加多少比例")]
        public float healthGrowthPerMinute = 0.15f;
        [Tooltip("在画面外多远生成，按画面比例：0.1 表示超出边缘 10%")]
        [Range(0f, 0.5f)] public float offscreenMargin = 0.1f;
    }
}
