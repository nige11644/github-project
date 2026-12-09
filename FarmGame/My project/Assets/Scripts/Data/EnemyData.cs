using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>敌人的行动方式。</summary>
    public enum EnemyBehavior
    {
        Chaser, // 一直追主角
        Ranged, // 保持距离，停下来射魔法弹
        Boss,   // 追主角，隔一段时间冲锋一次
        Charger,   // 追主角，隔一段时间原地蓄力（红圈预警）再猛冲
        Exploder,  // 冲向主角，贴近后点燃引信，0.6 秒后自爆
        Summoner,  // 保持距离，隔一段时间从地里召唤一圈小兵
    }

    /// <summary>一种敌人的数据。精英怪在此基础上按 WaveTable 里的倍率加强。</summary>
    [CreateAssetMenu(menuName = "CuteSurvivors/Enemy", fileName = "Enemy")]
    public class EnemyData : ScriptableObject
    {
        public string id;
        public string displayName;
        public EnemyBehavior behavior;

        [Header("数值")]
        public float health = 10f;
        public float moveSpeed = 2f;
        public float contactDamage = 5f;
        public int experience = 1;

        [Header("体型与外观（原型）")]
        [Tooltip("碰撞半径（米）")]
        public float radius = 0.5f;
        public PrimitiveType shape = PrimitiveType.Sphere;
        public Vector3 size = Vector3.one;
        public Color color = new Color(0.9f, 0.35f, 0.35f);

        [Header("远程（Ranged 才用）")]
        [Tooltip("想和主角保持的距离")]
        public float preferredDistance = 7f;
        public float shootInterval = 2.5f;
        public float projectileDamage = 6f;
        public float projectileSpeed = 7f;

        [Header("冲锋（Boss、Charger 用）")]
        public float dashInterval = 6f;
        public float dashDuration = 0.8f;
        public float dashSpeedMultiplier = 3.5f;

        [Header("其他")]
        [Tooltip("模型染色（白色 = 不染），用来区分同一套骨架的不同兵种")]
        public Color tint = Color.white;
        [Range(0f, 1f), Tooltip("击退抗性：0 正常被击退，1 完全不动（盾卫）")]
        public float knockbackResistance;
        [Tooltip("Exploder：自爆半径和伤害倍率（× 接触伤害）")]
        public float explodeRadius = 2.6f;
        public float explodeDamageMultiplier = 2f;
        [Tooltip("Summoner：召唤的小兵和每次数量")]
        public EnemyData summon;
        [Tooltip("最终 Boss：打败它就通关。中期 Boss 打败只掉宝箱和经验")]
        public bool finalBoss;
        public int summonCount = 3;
    }
}
