using System;
using System.Collections.Generic;

namespace BookwormAdventures.Core
{
    public enum GemType
    {
        None = 0,
        Amethyst = 1,   // +15% (5+ letter word)
        Emerald = 2,    // +20% (6+ letter word)
        Sapphire = 3,   // +25% (7+ letter word)
        Garnet = 4,     // +30% (8+ letter word)
        Ruby = 5,       // +35% (9+ letter word)
        Crystal = 6,    // +50% (10+ letter word)
        Diamond = 7,    // +100% (11+ letter word)
        Topaz = 8       // Special bonus tile
    }

    public enum TileHazard
    {
        None = 0,
        Fire = 1,       // Burns Lex if unused
        Plagued = 2,    // Poisons Lex when used or left
        Smashed = 3,    // Unusable until purified/replaced
        Locked = 4      // Locked for N turns
    }

    public enum AilmentType
    {
        Poison,
        Burn,
        Bleed,
        Stun,
        Petrify,
        Freeze,
        Weaken,
        PowerUp
    }

    public enum PotionType
    {
        Health = 0,
        Attack = 1,
        Purify = 2
    }

    [Serializable]
    public class GameConstantsData
    {
        public int gridWidth = 4;
        public int gridHeight = 4;
        public float baseLexMaxHealth = 3.0f;
        public float offenseBoostPerLevel = 0.125f;
        public float defenseReductionPerLevel = 0.1f;
        public float healthPotionRestoreHearts = 2.0f;
        public float attackPotionMultiplier = 2.0f;
        public float[] damageByWordLength;
        public string[] wordPowerText;
        public int[] xpLevels;
        public string[] rankNames;

        // Populated at load time from JSON or defaults
        public Dictionary<char, int> letterPips = new Dictionary<char, int>();
        public Dictionary<char, float> letterBonuses = new Dictionary<char, float>();
        public Dictionary<GemType, float> gemBonusPct = new Dictionary<GemType, float>();
        public Dictionary<GemType, int> gemMinWordLength = new Dictionary<GemType, int>();

        public static GameConstantsData CreateDefault()
        {
            var c = new GameConstantsData
            {
                gridWidth = 4,
                gridHeight = 4,
                baseLexMaxHealth = 3.0f,
                offenseBoostPerLevel = 0.125f,
                defenseReductionPerLevel = 0.1f,
                healthPotionRestoreHearts = 2.0f,
                attackPotionMultiplier = 2.0f,
                damageByWordLength = new[]
                {
                    0.25f, 0.25f, 0.5f, 0.75f, 1.0f, 1.5f, 2.0f, 2.75f,
                    3.5f, 4.5f, 5.5f, 6.75f, 8.0f, 9.5f, 11.0f, 13.0f
                },
                wordPowerText = new[]
                {
                    "GOOD!", "WOW!", "NICE!", "VERY GOOD!",
                    "AWESOME!", "EXCELLENT!", "FANTASTIC!", "ASTONISHING!"
                },
                xpLevels = new[]
                {
                    25, 60, 100, 175, 275, 400, 600, 850, 1175, 1625,
                    2225, 3025, 4075, 5475, 7325, 9825, 13150, 17575, 23475, 31325,
                    41725, 55525, 73875, 98275, 130725, 173875, 231275, 307575, 409075, 544075,
                    723575, 963575, 1288575, 1700000, 2250000, 3000000, 4000000, 5250000, 7000000, 9250000, 14376230
                },
                rankNames = new[]
                {
                    "Book Burner", "Encyclopedia Salesman", "Trainee", "Scribbler", "Pencil Pusher",
                    "Ink Slinger", "Clerk", "Scribe", "Bookkeeper", "Bookbinder",
                    "Proofreader", "Stenographer", "Assistant Librarian", "Librarian", "Senior Librarian",
                    "Archivist", "Grand Archivist", "Poet", "Poet Laureate", "Novelist",
                    "Best Seller", "Literary Craftsman", "Literary Savant", "Litterateur", "Editor",
                    "Editor in Chief", "Publisher", "Publisher Emeritus", "Glossographer", "Wordsmith",
                    "Wordstalker", "Wordhoarder", "Wordmaster", "Vocabulist", "Thesaurian",
                    "Thesaurus Rex", "Lexographer", "Lexographer 1st Class", "Dictionarian", "Super Dictionarian",
                    "Mega Bookworm", "Ultra Bookworm", "Bookworm Supreme", "Overlord Bookworm!"
                }
            };

            string letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
            int[] pips = { 1,2,2,1,1,2,1,2,1,3,3,1,2,1,1,2,3,1,1,1,1,2,2,3,2,3 };
            float[] bonuses = {
                0f, 0.25f, 0.25f, 0f, 0f, 0.25f, 0f, 0.25f, 0f, 0.75f, 0.75f, 0f, 0.25f,
                0f, 0f, 0.25f, 1.75f, 0f, 0f, 0f, 0f, 0.5f, 0.25f, 1.0f, 0.25f, 1.0f
            };
            for (int i = 0; i < 26; i++)
            {
                c.letterPips[letters[i]] = pips[i];
                c.letterBonuses[letters[i]] = bonuses[i];
            }

            c.gemBonusPct[GemType.None] = 0f;
            c.gemBonusPct[GemType.Amethyst] = 0.15f;
            c.gemBonusPct[GemType.Emerald] = 0.20f;
            c.gemBonusPct[GemType.Sapphire] = 0.25f;
            c.gemBonusPct[GemType.Garnet] = 0.30f;
            c.gemBonusPct[GemType.Ruby] = 0.35f;
            c.gemBonusPct[GemType.Crystal] = 0.50f;
            c.gemBonusPct[GemType.Diamond] = 1.00f;
            c.gemBonusPct[GemType.Topaz] = 0.00f;

            c.gemMinWordLength[GemType.Amethyst] = 5;
            c.gemMinWordLength[GemType.Emerald] = 6;
            c.gemMinWordLength[GemType.Sapphire] = 7;
            c.gemMinWordLength[GemType.Garnet] = 8;
            c.gemMinWordLength[GemType.Ruby] = 9;
            c.gemMinWordLength[GemType.Crystal] = 10;
            c.gemMinWordLength[GemType.Diamond] = 11;

            return c;
        }
    }

    [Serializable]
    public class EnemyAttackData
    {
        public string anim;
        public string name;
        public string description;
        public float damage;
        public string[] effects;
    }

    [Serializable]
    public class CreatureData
    {
        public string id;
        public int book;
        public string name;
        public float maxHealth;
        public int xp;
        public bool isBoss;
        public string treasureDrop;
        public string pamPath;
        public EnemyAttackData[] attacks;
        public string[] traits;
    }

    [Serializable]
    public class CreatureDatabase
    {
        public CreatureData[] creatures;
    }

    [Serializable]
    public class ChapterData
    {
        public int chapterNumber;
        public string title;
        public string description;
        public string[] enemies;
        public int mapX;
        public int mapY;
    }

    [Serializable]
    public class BookData
    {
        public int bookNumber;
        public string title;
        public string description;
        public ChapterData[] chapters;
    }

    [Serializable]
    public class BookDatabase
    {
        public BookData[] books;
    }

    [Serializable]
    public class TreasureData
    {
        public string id;
        public string name;
        public string effectType;
        public string description;
        public float value;
    }

    [Serializable]
    public class TreasureDatabase
    {
        public TreasureData[] treasures;
    }

    [Serializable]
    public class TileState
    {
        public int Row;
        public int Col;
        public char Letter; // 'Q' displays as "Qu"
        public int Pips;
        public GemType Gem = GemType.None;
        public TileHazard Hazard = TileHazard.None;
        public int HazardTurnsRemaining = 0;
        public bool IsSelected = false;

        public string DisplayText => Letter == 'Q' ? "Qu" : Letter.ToString();
        public bool CanSelect => Hazard != TileHazard.Smashed && Hazard != TileHazard.Locked;
    }

    [Serializable]
    public class StatusEffectInstance
    {
        public AilmentType Type;
        public float Magnitude;
        public int TurnsRemaining;
    }

    [Serializable]
    public class LexState
    {
        public float MaxHealth = 3.0f;
        public float CurrentHealth = 3.0f;
        public int Level = 1;
        public int XP = 0;
        public int HealthLevel = 0;
        public int OffenseLevel = 0;
        public int DefenseLevel = 0;
        public int HealthPotions = 2;
        public int AttackPotions = 1;
        public int PurifyPotions = 1;
        public int WordsSpelledInBattle = 0;

        public List<string> UnlockedTreasures = new List<string>();
        public List<TreasureData> EquippedTreasures = new List<TreasureData>();
        public List<StatusEffectInstance> StatusEffects = new List<StatusEffectInstance>();

        public float OffenseMultiplier(GameConstantsData c) => 1.0f + OffenseLevel * c.offenseBoostPerLevel;
        public bool HasEffect(AilmentType t) => StatusEffects.Exists(e => e.Type == t);
        public bool HasTreasure(string effectType, out TreasureData found)
        {
            found = EquippedTreasures.Find(t => t.effectType == effectType);
            return found != null;
        }
    }

    [Serializable]
    public class EnemyState
    {
        public CreatureData Data;
        public float MaxHealth;
        public float CurrentHealth;
        public List<StatusEffectInstance> StatusEffects = new List<StatusEffectInstance>();

        public bool IsDead => CurrentHealth <= 0f;
        public bool HasTrait(string trait) => Data != null && Data.traits != null && Array.Exists(Data.traits, t => t == trait);
        public bool IsArmored => HasTrait("Armored");
        public bool IsImmuneToShortWords => HasTrait("Immune");
        public bool HasRegenerateTrait => HasTrait("Regenerate");
        public bool IsFireElemental => HasTrait("Fire");
        public bool IsPoisonElemental => HasTrait("Poison");
        public bool IsFrozenOrStunned => StatusEffects.Exists(e => e.Type == AilmentType.Freeze || e.Type == AilmentType.Stun);
    }

    public class WordEvaluationResult
    {
        public string Word;
        public bool IsValid;
        public int EffectiveLength;
        public float BaseDamage;
        public float FinalDamage;
        public string WordPowerLabel;
        public GemType SpawnedGem;
        public bool WasCritical;
        public bool UsedQu;
        public string LexAttackClip;
    }

    public class TurnOutcome
    {
        public bool PlayerActionSucceeded;
        public string Message;
        public WordEvaluationResult WordResult;
        public float DamageDealtToEnemy;
        public float DamageDealtToLex;
        public string EnemyAttackName;
        public string EnemyAttackAnim;
        public bool EnemyDefeated;
        public bool LexDefeated;
        public bool LeveledUp;
        public string LevelUpMessage;
        public int LevelUpStatIndex; // 0 = HP, 1 = ATK, 2 = DEF
        public int XpGained;
        public PotionType? DroppedPotion;
        public string UnlockedTreasureId;

        // Extended gameplay effect telemetry for authentic PopCap VFX/SFX
        public List<string> EnemyEffectsTriggered = new List<string>();
        public List<string> GemEffectsTriggered = new List<string>();
        public bool EnemyDodged;
        public bool EnemyHealed;
        public bool EnemyBlockedShortWord;
        public bool EnemySkippedTurnFrozen;
        public float EnemyPassiveRegenAmount;
        public float EnemyBurnDamageTaken;
        public bool WasOverkill;
        public bool WasBonusWord;
        public string ResistedStatusBanner;
        public float LexHealAmount;
    }

    [Serializable]
    public class StoryDialogLine
    {
        public string portrait;
        public string side; // "left" or "right"
        public string text;
    }

    [Serializable]
    public class StoryDialogSequence
    {
        public string id;
        public string title;
        public StoryDialogLine[] lines;
    }

    [Serializable]
    public class StoryDialogDatabase
    {
        public StoryDialogSequence[] dialogs;
    }
}
