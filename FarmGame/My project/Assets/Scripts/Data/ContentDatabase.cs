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
        [Tooltip("可选角色，按顺序显示在选角界面")]
        public List<CharacterData> characters = new List<CharacterData>();
        [Tooltip("角色没设初始武器时用这个")]
        public WeaponData startingWeapon;
        public List<WeaponData> weapons = new List<WeaponData>();
        public List<PassiveData> passives = new List<PassiveData>();
        [Tooltip("进化后的武器，不会出现在三选一里")]
        public List<WeaponData> evolutions = new List<WeaponData>();

        [Header("敌人")]
        public WaveTable waves;
        public List<EnemyData> enemies = new List<EnemyData>();

        [Header("规则")]
        public int maxWeapons = 6;
        public int maxPassives = 6;
        public int rerollsPerRun = 2;
        [Tooltip("没有可升级的东西时，三选一给的回血量")]
        public float fallbackHeal = 30f;
    }
}
