using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>敌人的行动方式。</summary>
    public enum EnemyBehavior
    {
        Chaser, // 一直追主角
        Ranged, // 保持距离，停下来射魔法弹
        Boss,   // 追主角，隔一段时间冲锋一次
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

        [Header("冲锋（Boss 才用）")]
        public float dashInterval = 6f;
        public float dashDuration = 0.8f;
        public float dashSpeedMultiplier = 3.5f;
    }
}
