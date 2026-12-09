using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>三选一里的一张卡片。</summary>
    public class UpgradeOption
    {
        public enum Kind { NewWeapon, WeaponLevel, NewPassive, PassiveLevel, Heal, Talent }

        /// <summary>稀有度：0 普通、1 稀有、2 史诗、3 传说。</summary>
        public enum Rarity { Common, Rare, Epic, Legendary }

        public Kind kind;
        public Rarity rarity;
        /// <summary>选之前是第几级（0 = 还没有）。</summary>
        public int fromLevel;
        public WeaponData weapon;
        public PassiveData passive;
        public HeroTalents.Talent talent;
        /// <summary>选了以后变成第几级。</summary>
        public int toLevel;
        public float healAmount;

        public bool IsNew => kind == Kind.NewWeapon || kind == Kind.NewPassive;

        public static readonly string[] RarityNames = { "普通", "稀有", "史诗", "传说" };
        public static readonly Color[] RarityColors =
        {
            new Color(0.72f, 0.7f, 0.66f),   // 普通：骨白
            new Color(0.3f, 0.85f, 0.6f),    // 稀有：鬼火绿
            new Color(0.68f, 0.35f, 1f),     // 史诗：幽紫
            new Color(1f, 0.55f, 0.12f),     // 传说：南瓜橙
        };

        public static readonly Color TalentColor = new Color(1f, 0.78f, 0.3f);
        public string RarityName => kind == Kind.Talent ? "天赋" : RarityNames[(int)rarity];
        public Color RarityColor => kind == Kind.Talent ? TalentColor : RarityColors[(int)rarity];

        /// <summary>被动和回血的效果倍率。</summary>
        public float Multiplier
        {
            get
            {
                switch (rarity)
                {
                    case Rarity.Rare: return 1.5f;
                    case Rarity.Epic: return 2f;
                    case Rarity.Legendary: return 3f;
                    default: return 1f;
                }
            }
        }

        /// <summary>武器这次一共升几级（普通/稀有 1、史诗 2、传说 3）。</summary>
        public int WeaponLevels => rarity == Rarity.Legendary ? 3 : rarity == Rarity.Epic ? 2 : 1;

        /// <summary>武器额外的永久伤害加成（稀有及以上）。</summary>
        public float WeaponBonus => rarity == Rarity.Legendary ? 0.3f : rarity >= Rarity.Rare ? 0.15f : 0f;

        public string Title
        {
            get
            {
                switch (kind)
                {
                    case Kind.NewWeapon:
                    case Kind.WeaponLevel: return weapon.displayName;
                    case Kind.NewPassive:
                    case Kind.PassiveLevel: return passive.displayName;
                    case Kind.Talent: return talent.name;
                    default: return "鸡腿";
                }
            }
        }

        /// <summary>卡片右上角的小字：「新！」或「Lv 2 → 3」。</summary>
        public string Badge
        {
            get
            {
                if (kind == Kind.Heal) return "";
                if (kind == Kind.Talent) return "天赋";
                string text = IsNew ? (toLevel > 1 ? $"新！直接 Lv {toLevel}" : "新！") : $"Lv {fromLevel} → {toLevel}";
                if (weapon != null && weapon.IsExclusive) text += "  专属";
                return text;
            }
        }

        public string Description
        {
            get
            {
                string text;
                switch (kind)
                {
                    case Kind.NewWeapon: text = weapon.description; break;
                    case Kind.WeaponLevel: text = weapon.GetLevel(toLevel).upgradeText; break;
                    case Kind.NewPassive:
                    case Kind.PassiveLevel: text = passive.description; break;
                    case Kind.Talent: return talent.description;
                    default: return $"回复 {healAmount * Multiplier:0} 生命";
                }
                return text + RarityBonusText;
            }
        }

        /// <summary>稀有度带来的额外效果说明（附在描述后面）。</summary>
        public string RarityBonusText
        {
            get
            {
                if (rarity == Rarity.Common) return "";
                if (weapon != null)
                    return $"\n<color=#{ColorUtility.ToHtmlStringRGB(RarityColor)}>{RarityName}：" +
                           (WeaponLevels > 1 ? $"连升 {WeaponLevels} 级，" : "") + $"伤害 +{WeaponBonus * 100f:0}%</color>";
                if (passive != null)
                    return $"\n<color=#{ColorUtility.ToHtmlStringRGB(RarityColor)}>{RarityName}：效果 ×{Multiplier:0.#}</color>";
                return "";
            }
        }

        public Color Color
        {
            get
            {
                if (weapon != null) return weapon.color;
                if (passive != null) return passive.color;
                if (talent != null) return TalentColor;
                return new Color(1f, 0.6f, 0.4f);
            }
        }
    }
}
