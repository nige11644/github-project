using System.Collections.Generic;
using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>
    /// 一局里可能出现的全部武器和被动，以及背包上限等规则。
    /// GameBootstrap 上没指定时，会用 DefaultContent 里写好的默认数据。
    /// </summary>
    [CreateAssetMenu(menuName = "CuteSurvivors/Content Database", fileName = "ContentDatabase")]
    public class ContentDatabase : ScriptableObject
    {
        public WeaponData startingWeapon;
        public List<WeaponData> weapons = new List<WeaponData>();
        public List<PassiveData> passives = new List<PassiveData>();

        [Header("规则")]
        public int maxWeapons = 6;
        public int maxPassives = 6;
        public int rerollsPerRun = 2;
        [Tooltip("没有可升级的东西时，三选一给的回血量")]
        public float fallbackHeal = 30f;
    }
}
