using UnityEngine;

namespace GameOff.Game.Audio
{
    /// <summary>Clip table for <see cref="SfxId"/>. Clips are synthesized by Tools/gen_sfx.py.</summary>
    [CreateAssetMenu(menuName = "GameOff/Audio Library", fileName = "AudioLibrary")]
    public sealed class AudioLibrary : ScriptableObject
    {
        public AudioClip shoot;
        public AudioClip hit;
        public AudioClip enemyDie;
        public AudioClip playerHurt;
        public AudioClip formUp;
        public AudioClip formDown;
        public AudioClip uiClick;
        public AudioClip win;
        public AudioClip lose;
        public AudioClip symbol;
        public AudioClip swing;
        public AudioClip zap;
        public AudioClip coin;
        public AudioClip steal;
        public AudioClip dash;
        public AudioClip summon;
        public AudioClip burst;
        public AudioClip powerUp;
        public AudioClip bomb;
        public AudioClip shieldBreak;
        public AudioClip buy;
        public AudioClip deny;
        public AudioClip crit;
        public AudioClip explode;
        public AudioClip ricochet;
        public AudioClip ignite;
        public AudioClip freeze;
        public AudioClip shatter;
        public AudioClip shock;
        public AudioClip poison;
        public AudioClip dodge;
        // Combos
        public AudioClip combo;
        public AudioClip firestorm;
        public AudioClip thunder;
        public AudioClip bulletHell;
        public AudioClip horizon;
        public AudioClip rapture;
        public AudioClip plague;
        public AudioClip morse;
        public AudioClip midas;
        public AudioClip capsForever;
        public AudioClip absoluteZero;
        public AudioClip thornShell;
        public AudioClip tesla;
        public AudioClip heatWave;
        public AudioClip cash;
        public AudioClip pinball;
        public AudioClip wreck;
        // Enemy affixes
        public AudioClip clank;
        public AudioClip hexCrack;
        public AudioClip fuse;
        public AudioClip regen;
        public AudioClip drink;
        public AudioClip hatch;
        public AudioClip frostHit;
        public AudioClip affixAlert;
        // The boss Σ
        public AudioClip bossIntro;
        public AudioClip bossRoar;
        public AudioClip bossBeam;
        public AudioClip bossCharge;
        public AudioClip bossDeath;
        public AudioClip bossSum;
        public AudioClip bossPulse;
        // Milestone 10
        public AudioClip heavyCharge;
        public AudioClip heavyFire;
        public AudioClip heavySoak;
        public AudioClip sigmaShot;
        public AudioClip spaceDash;
        public AudioClip wordWrap;
        public AudioClip cursorZap;
        public AudioClip toggleCase;
        public AudioClip deadKey;
        public AudioClip scrollLock;
        public AudioClip paste;
        public AudioClip cutPaste;
        public AudioClip liveWire;
        public AudioClip redacted;
        public AudioClip infiniteScroll;
        // Milestone 22: the T's turrets
        public AudioClip turretDrop;
        public AudioClip turretFold;
        public AudioClip ambientBed;
        [UnityEngine.Tooltip("The title and letter-select loop (and the fallback when there are no level loops).")]
        public AudioClip music;
        [UnityEngine.Tooltip("One loop per level, in order (boss waves take none); endless goes round them again.")]
        public AudioClip[] waveMusic;
        [UnityEngine.Tooltip("A level's lead-in: plays once as the level starts, then its loop comes in on the sample it ends. Same order as waveMusic; entries may be empty.")]
        public AudioClip[] waveMusicIntro;
        [UnityEngine.Tooltip("One piece for every death (stored muffled; the game slows it). Empty = the muffled copy of whatever was playing.")]
        public AudioClip deathMusic;
        [UnityEngine.Tooltip("The mini-boss's own loop, its lead-in and its muffled copy. Empty = the boss music.")]
        public AudioClip miniBossMusic;
        public AudioClip miniBossMusicHead;
        public AudioClip miniBossMusicDead;
        [UnityEngine.Tooltip("The same loops, muffled: what plays (slowed) after your letter is deleted. Same order as waveMusic.")]
        public AudioClip[] waveMusicDead;
        [UnityEngine.Tooltip("Between waves (cards, shop): a level's own shop part, same order as waveMusic. An empty entry uses shopMusic.")]
        public AudioClip[] waveShopMusic;
        [UnityEngine.Tooltip("Between waves when the level has no shop part of its own. Empty = the level's loop, turned down.")]
        public AudioClip shopMusic;
        [UnityEngine.Tooltip("Plays once the moment a boss is deleted, as its loop fades. Optional.")]
        public AudioClip bossMusicEnd;
        [UnityEngine.Tooltip("The boss loop, muffled: the death music when a boss deletes you.")]
        public AudioClip bossMusicDead;
        [UnityEngine.Tooltip("The boss fight's loop (crossfaded in for Σ and the mini-boss).")]
        public AudioClip bossMusic;
        [UnityEngine.Tooltip("The boss track's opening: plays once, then bossMusic loops from the sample it ends on. Optional.")]
        public AudioClip bossMusicHead;

        public AudioClip Get(SfxId id) => id switch
        {
            SfxId.Shoot => shoot,
            SfxId.Hit => hit,
            SfxId.EnemyDie => enemyDie,
            SfxId.PlayerHurt => playerHurt,
            SfxId.FormUp => formUp,
            SfxId.FormDown => formDown,
            SfxId.UiClick => uiClick,
            SfxId.Win => win,
            SfxId.Lose => lose,
            SfxId.Symbol => symbol,
            SfxId.Swing => swing,
            SfxId.Zap => zap,
            SfxId.Coin => coin,
            SfxId.Steal => steal,
            SfxId.Dash => dash,
            SfxId.Summon => summon,
            SfxId.Burst => burst,
            SfxId.PowerUp => powerUp,
            SfxId.Bomb => bomb,
            SfxId.ShieldBreak => shieldBreak,
            SfxId.Buy => buy,
            SfxId.Deny => deny,
            SfxId.Crit => crit,
            SfxId.Explode => explode,
            SfxId.Ricochet => ricochet,
            SfxId.Ignite => ignite,
            SfxId.Freeze => freeze,
            SfxId.Shatter => shatter,
            SfxId.Shock => shock,
            SfxId.Poison => poison,
            SfxId.Dodge => dodge,
            SfxId.Combo => combo,
            SfxId.Firestorm => firestorm,
            SfxId.Thunder => thunder,
            SfxId.BulletHell => bulletHell,
            SfxId.Horizon => horizon,
            SfxId.Rapture => rapture,
            SfxId.Plague => plague,
            SfxId.Morse => morse,
            SfxId.Midas => midas,
            SfxId.CapsForever => capsForever,
            SfxId.AbsoluteZero => absoluteZero,
            SfxId.ThornShell => thornShell,
            SfxId.Tesla => tesla,
            SfxId.HeatWave => heatWave,
            SfxId.Cash => cash,
            SfxId.Pinball => pinball,
            SfxId.Wreck => wreck,
            SfxId.Clank => clank,
            SfxId.HexCrack => hexCrack,
            SfxId.Fuse => fuse,
            SfxId.Regen => regen,
            SfxId.Drink => drink,
            SfxId.Hatch => hatch,
            SfxId.FrostHit => frostHit,
            SfxId.AffixAlert => affixAlert,
            SfxId.BossIntro => bossIntro,
            SfxId.BossRoar => bossRoar,
            SfxId.BossBeam => bossBeam,
            SfxId.BossCharge => bossCharge,
            SfxId.BossDeath => bossDeath,
            SfxId.BossSum => bossSum,
            SfxId.BossPulse => bossPulse,
            SfxId.HeavyCharge => heavyCharge,
            SfxId.HeavyFire => heavyFire,
            SfxId.HeavySoak => heavySoak,
            SfxId.SigmaShot => sigmaShot,
            SfxId.SpaceDash => spaceDash,
            SfxId.WordWrap => wordWrap,
            SfxId.CursorZap => cursorZap,
            SfxId.ToggleCase => toggleCase,
            SfxId.DeadKey => deadKey,
            SfxId.ScrollLock => scrollLock,
            SfxId.Paste => paste,
            SfxId.CutPaste => cutPaste,
            SfxId.LiveWire => liveWire,
            SfxId.Redacted => redacted,
            SfxId.InfiniteScroll => infiniteScroll,
            SfxId.TurretDrop => turretDrop,
            SfxId.TurretFold => turretFold,
            _ => null,
        };
    }
}
