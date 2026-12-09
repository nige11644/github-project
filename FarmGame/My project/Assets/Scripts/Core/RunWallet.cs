using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 局内货币「魂火」：怪物掉落，用来在骷髅商人那里买东西、开魂火宝箱。每局清零。
    /// （局外的金币是结算时给的，用来做永久强化，两者分开。）
    /// 也记录这一局的诅咒层数（诅咒雕像），刷怪时据此加强敌人、增加奖励。
    /// </summary>
    public static class RunWallet
    {
        public static int Souls { get; private set; }
        /// <summary>诅咒层数：每层敌人生命和伤害 +25%，经验和魂火 +30%。</summary>
        public static int Curse { get; private set; }

        static bool hooked;

        static void Hook()
        {
            if (hooked) return;
            hooked = true;
            GameManager.Restarted += Reset;
        }

        public static void Reset()
        {
            Souls = 0;
            Curse = 0;
        }

        public static void AddSouls(int amount)
        {
            Hook();
            Souls += Mathf.Max(0, amount);
        }

        public static bool TrySpend(int amount)
        {
            Hook();
            if (Souls < amount) return false;
            Souls -= amount;
            return true;
        }

        public static void AddCurse()
        {
            Hook();
            Curse++;
        }

        public static float EnemyMultiplier => 1f + 0.25f * Curse;
        public static float RewardMultiplier => 1f + 0.3f * Curse;

        /// <summary>离地图中心越远，怪越强（最多 +60%），奖励也越多。</summary>
        public static float DistanceFactor(Vector3 position)
        {
            position.y = 0f;
            return 1f + 0.6f * Mathf.Clamp01((position.magnitude - 20f) / (GameBootstrap.ArenaHalf * 0.75f));
        }
    }
}
