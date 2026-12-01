using UnityEngine;

namespace GameOff.Game.Core
{
    /// <summary>What kind of hit something is, so resistances know which one applies.</summary>
    public enum DamageKind
    {
        Other,
        /// <summary>A number's touch (and the %'s ring, the ^'s dash).</summary>
        Contact,
        /// <summary>A shot (the *'s pellets, the $'s cents; your own shots on numbers).</summary>
        Shot,
        /// <summary>Beams: the !'s blade, the brackets' links.</summary>
        Beam,
        /// <summary>Explosions and shockwaves.</summary>
        Blast,
        /// <summary>Damage over time and lightning from the elements.</summary>
        Element,
    }

    /// <summary>
    /// Resistances, armour and dodge (pure, EditMode-tested). A resistance takes a fraction off a hit, rounded
    /// stochastically, so 40% off a 1-damage touch lands 60% of the time ("RESIST" otherwise); armour takes points off and
    /// can glance a small hit off (<see cref="ArmorHit"/>); a dodge avoids the hit completely. All are capped so nothing
    /// makes you untouchable.
    /// </summary>
    public static class DefenseRules
    {
        public const float MaxResist = 0.8f;
        public const float MaxDodge = 0.6f;
        /// <summary>Seconds nothing lands after a dodge (so a touch doesn't re-roll every physics step).</summary>
        public const float DodgeGrace = 0.35f;
        /// <summary>A shield blocks one hit, then nothing can hurt you for this long (2026-11-30: said on the SHIELD tile).</summary>
        public const float ShieldGraceSeconds = 1f;

        /// <summary>Reprint: a shield grows back after this long at level 1, this much sooner a level, never under the floor.</summary>
        public const float ShieldRegenFirst = 20f, ShieldRegenStep = 4f, ShieldRegenFloor = 8f;
        public static float ShieldRegenFor(int level) => level <= 0 ? 0f : Mathf.Max(ShieldRegenFloor, ShieldRegenFirst - ShieldRegenStep * (level - 1));
        /// <summary>The grace after a shield breaks with the run's cards.</summary>
        public static float ShieldGrace(PlayerStats s) => ShieldGraceSeconds + Mathf.Max(0f, s?.ShieldGraceAdd ?? 0f);

        /// <summary>
        /// 2026-12-01 (playtest: "big hits while on low health never kill completely in one go"): a hit that would delete you
        /// from above <see cref="MercyHp"/> HP leaves you on 1 to <see cref="MercyHp"/> HP instead, and nothing lands for
        /// <see cref="MercySeconds"/>. Never said on screen. From <see cref="MercyHp"/> HP or less a hit deletes you as before.
        /// (Hits of <see cref="MercyMaxHit"/> or more are not softened: nothing in the game hits that hard; debug kills do.)
        /// </summary>
        public const int MercyHp = 10, MercyMaxHit = 500;
        public const float MercySeconds = 1.4f;

        /// <summary>The damage a would-be lethal hit really does (<paramref name="roll01"/> in [0, 1) picks the HP left).</summary>
        public static int MercyHit(int hp, int amount, float roll01)
        {
            if (amount < hp || hp <= MercyHp || amount >= MercyMaxHit) return amount;
            int left = 1 + Mathf.Clamp(Mathf.FloorToInt(roll01 * MercyHp), 0, MercyHp - 1);
            return hp - left;
        }

        public static float Clamp(float resist) => Mathf.Clamp(resist, 0f, MaxResist);

        /// <summary>
        /// A hit of <paramref name="damage"/> after <paramref name="resist"/>: the exact value's fraction is kept with a chance
        /// equal to it (<paramref name="roll01"/> in [0, 1)). Can be 0 (fully resisted).
        /// </summary>
        public static int Resist(int damage, float resist, float roll01)
        {
            if (damage <= 0) return 0;
            float r = Clamp(resist);
            if (r <= 0f) return damage;
            float exact = damage * (1f - r);
            int whole = Mathf.FloorToInt(exact + 1e-4f);
            float frac = exact - whole;
            return whole + (frac > 1e-4f && roll01 < frac ? 1 : 0);
        }

        /// <summary>The run's resistance against <paramref name="kind"/> (0 for kinds nothing resists).</summary>
        public static float ResistFor(PlayerStats s, DamageKind kind)
        {
            if (s == null) return 0f;
            return kind switch
            {
                DamageKind.Contact => Clamp(s.ContactResist),
                DamageKind.Shot => Clamp(s.ShotResist),
                DamageKind.Beam => Clamp(s.BeamResist),
                _ => 0f,
            };
        }

        public static float DodgeChance(PlayerStats s) => s == null ? 0f : Mathf.Clamp(s.Dodge, 0f, MaxDodge);

        /// <summary>Armour's chance to turn aside a hit it can't blunt any further, per point it has to spare.</summary>
        public const float GlancePerPoint = 0.25f;
        /// <summary>Armour never turns aside more than this share of the hits it can't blunt.</summary>
        public const float MaxGlance = 0.5f;

        /// <summary>
        /// A hit of <paramref name="damage"/> against <paramref name="armor"/> points (yours, or an armoured number's): each
        /// point takes 1 off, and a hit never drops below 1 that way. The armour it has to spare (it could have taken more)
        /// gives the hit a chance to glance off completely: <see cref="GlancePerPoint"/> a point, at most
        /// <see cref="MaxGlance"/> (<paramref name="roll01"/> in [0, 1)). So armour 1 turns aside a quarter of the 1-damage
        /// hits (most hits early on) and blunts the big ones by a point: it always does something you can see. 0 = glanced.
        /// </summary>
        public static int ArmorHit(int damage, int armor, float roll01)
        {
            if (damage <= 0) return 0;
            if (armor <= 0) return damage;
            int left = damage - armor;
            if (left >= 1) return left;
            return roll01 < GlanceChance(damage, armor) ? 0 : 1;
        }

        /// <summary>
        /// Your armour on the 100-point scale (milestone 11): each point takes <see cref="PlayerHp.ArmorPoint"/> off a hit (never
        /// below 1 that way); a hit it could have blunted to nothing glances off with <see cref="GlancePerPoint"/> a spare point
        /// (whole points of <see cref="PlayerHp.ArmorPoint"/> HP it had left over, the first included), at most
        /// <see cref="MaxGlance"/>. The numbers' armour keeps <see cref="ArmorHit"/> (their hits are 1-3).
        /// </summary>
        public static int PlayerArmorHit(int damage, int armor, float roll01)
        {
            if (damage <= 0) return 0;
            if (armor <= 0) return damage;
            int off = armor * PlayerHp.ArmorPoint;
            int left = damage - off;
            if (left >= 1) return left;
            return roll01 < PlayerGlanceChance(damage, armor) ? 0 : 1;
        }

        /// <summary>The chance <see cref="PlayerArmorHit"/> turns a hit aside (0 for a hit bigger than the armour).</summary>
        public static float PlayerGlanceChance(int damage, int armor)
        {
            if (damage <= 0 || armor <= 0) return 0f;
            int spareHp = armor * PlayerHp.ArmorPoint - damage;
            if (spareHp < 0) return 0f;
            int spare = 1 + spareHp / PlayerHp.ArmorPoint;
            return Mathf.Min(MaxGlance, GlancePerPoint * spare);
        }

        /// <summary>The chance <see cref="ArmorHit"/> turns a hit of <paramref name="damage"/> aside completely.</summary>
        public static float GlanceChance(int damage, int armor)
        {
            if (damage <= 0 || armor <= 0) return 0f;
            int spare = armor - damage + 1;
            return spare <= 0 ? 0f : Mathf.Min(MaxGlance, GlancePerPoint * spare);
        }

        /// <summary>A pull (the @) after pull resistance.</summary>
        public static float PullScale(PlayerStats s) => 1f - (s == null ? 0f : Clamp(s.PullResist));

        /// <summary>Money a theft takes after steal resistance (stochastic, can be 0).</summary>
        public static int Steal(int amount, PlayerStats s, float roll01) => Resist(amount, s != null ? s.StealResist : 0f, roll01);
    }
}
