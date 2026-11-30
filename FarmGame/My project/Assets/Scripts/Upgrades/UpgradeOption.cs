using UnityEngine;

namespace CuteSurvivors
{
    /// <summary>三选一里的一张卡片。</summary>
    public class UpgradeOption
    {
        public enum Kind { NewWeapon, WeaponLevel, NewPassive, PassiveLevel, Heal }

        public Kind kind;
        public WeaponData weapon;
        public PassiveData passive;
        /// <summary>选了以后变成第几级。</summary>
        public int toLevel;
        public float healAmount;

        public bool IsNew => kind == Kind.NewWeapon || kind == Kind.NewPassive;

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
                string text = IsNew ? "新！" : $"Lv {toLevel - 1} → {toLevel}";
                if (weapon != null && weapon.IsExclusive) text += "  专属";
                return text;
            }
        }

        public string Description
        {
            get
            {
                switch (kind)
                {
                    case Kind.NewWeapon: return weapon.description;
                    case Kind.WeaponLevel: return weapon.GetLevel(toLevel).upgradeText;
                    case Kind.NewPassive:
                    case Kind.PassiveLevel: return passive.description;
                    default: return $"回复 {healAmount:0} 生命";
                }
            }
        }

        public Color Color
        {
            get
            {
                if (weapon != null) return weapon.color;
                if (passive != null) return passive.color;
                return new Color(1f, 0.6f, 0.4f);
            }
        }
    }
}
