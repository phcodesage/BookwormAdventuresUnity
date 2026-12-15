using System;
using System.Collections.Generic;

namespace BookwormAdventures.Core
{
    /// <summary>
    /// Full turn-based combat engine for Bookworm Adventures Deluxe.
    /// Orchestrates player word attacks, potions, scrambles, treasures, enemy AI,
    /// status ailments, tile hazards, XP, leveling, and chapter progression.
    /// </summary>
    public class BattleEngine
    {
        public GameConstantsData Constants { get; }
        public WordDictionary Dictionary { get; }
        public TileGrid Grid { get; }
        public LexState Lex { get; }
        public EnemyState CurrentEnemy { get; private set; }

        private readonly Random _rng;

        public BattleEngine(GameConstantsData constants, WordDictionary dictionary, LexState lex, int? seed = null)
        {
            Constants = constants;
            Dictionary = dictionary;
            Lex = lex;
            _rng = seed.HasValue ? new Random(seed.Value) : new Random();
            Grid = new TileGrid(constants, seed);
        }

        public void StartEncounter(CreatureData creature)
        {
            CurrentEnemy = new EnemyState
            {
                Data = creature,
                MaxHealth = creature.maxHealth,
                CurrentHealth = creature.maxHealth
            };
            Lex.WordsSpelledInBattle = 0;

            // Apply Tablet of the Ages max health bonus if equipped
            float baseMax = Constants.baseLexMaxHealth + Lex.HealthLevel;
            if (Lex.HasTreasure("max_health_bonus", out var tablet))
                baseMax += tablet.value;
            Lex.MaxHealth = baseMax;
            if (Lex.CurrentHealth > Lex.MaxHealth) Lex.CurrentHealth = Lex.MaxHealth;
        }

        public WordEvaluationResult PreviewCurrentWord()
        {
            return DamageCalculator.EvaluateWord(Grid.SelectedTiles, Dictionary, Constants, Lex, CurrentEnemy, null);
        }

        public TurnOutcome SubmitCurrentWord()
        {
            var outcome = new TurnOutcome();
            if (CurrentEnemy == null || CurrentEnemy.IsDead)
            {
                outcome.Message = "No active enemy.";
                return outcome;
            }

            if (Lex.HasEffect(AilmentType.Stun) || Lex.HasEffect(AilmentType.Petrify) || Lex.HasEffect(AilmentType.Freeze))
            {
                outcome.Message = "Lex is incapacitated and skips his turn!";
                Grid.ClearSelection();
                ExecuteEnemyTurn(outcome);
                TickEndOfRound(outcome);
                return outcome;
            }

            var eval = DamageCalculator.EvaluateWord(Grid.SelectedTiles, Dictionary, Constants, Lex, CurrentEnemy, _rng);
            outcome.WordResult = eval;

            if (!eval.IsValid)
            {
                outcome.PlayerActionSucceeded = false;
                outcome.Message = string.IsNullOrEmpty(eval.Word)
                    ? "Select at least 3 letters!"
                    : $"'{eval.Word}' is not in the dictionary.";
                return outcome;
            }

            outcome.PlayerActionSucceeded = true;
            Lex.WordsSpelledInBattle++;

            // Check if any selected tile was Plagued -> poisons Lex
            foreach (var t in Grid.SelectedTiles)
            {
                if (t.Hazard == TileHazard.Plagued)
                    ApplyAilmentToLex(AilmentType.Poison, 0.25f, 3);
            }

            // Deal damage to enemy (respecting Immune trait for 3-letter words!)
            float enemyHpBeforeHit = CurrentEnemy.CurrentHealth;
            if (CurrentEnemy.IsImmuneToShortWords && eval.Word.Length <= 3)
            {
                outcome.EnemyBlockedShortWord = true;
                outcome.DamageDealtToEnemy = 0f;
                outcome.Message = $"{CurrentEnemy.Data.name} is IMMUNE to 3-letter words! Spell 4+ letters!";
            }
            else
            {
                CurrentEnemy.CurrentHealth = Math.Max(0f, CurrentEnemy.CurrentHealth - eval.FinalDamage);
                outcome.DamageDealtToEnemy = eval.FinalDamage;
                if (CurrentEnemy.IsDead && (eval.FinalDamage >= enemyHpBeforeHit + 0.75f || eval.FinalDamage >= 2.0f))
                    outcome.WasOverkill = true;
                outcome.Message = $"Lex spelled {eval.Word} ({eval.WordPowerLabel}) for {eval.FinalDamage:0.##} Hearts!";
            }

            // Bonus Word celebration (6+ letter word or rare Q/X/Z/J word heals Lex +0.25 Hearts; SilverCompass boosts!)
            bool hasRare = eval.Word.IndexOfAny(new[] { 'Q', 'X', 'Z', 'J' }) >= 0;
            if (eval.Word.Length >= 6 || (eval.Word.Length >= 5 && hasRare))
            {
                outcome.WasBonusWord = true;
                float bonusHeal = Lex.HasTreasure("bonus_word_boost", out _) ? 0.50f : 0.25f;
                if (Lex.CurrentHealth < Lex.MaxHealth)
                {
                    float h = Math.Min(bonusHeal, Lex.MaxHealth - Lex.CurrentHealth);
                    Lex.CurrentHealth += h;
                    outcome.LexHealAmount += h;
                }
            }

            // Consume PowerUp potion effect if active (before Garnet grants next-turn surge)
            Lex.StatusEffects.RemoveAll(e => e.Type == AilmentType.PowerUp);

            // Unique Per-Gem Combat Side-Effects (authentic Bookworm Adventures gem powers!)
            var seenGems = new HashSet<GemType>();
            foreach (var t in Grid.SelectedTiles)
            {
                if (t.Gem == GemType.None || !seenGems.Add(t.Gem)) continue;
                switch (t.Gem)
                {
                    case GemType.Amethyst:
                        ApplyAilmentToEnemy(AilmentType.Weaken, 0.75f, 2);
                        outcome.GemEffectsTriggered.Add("Amethyst: Weakened!");
                        break;
                    case GemType.Emerald:
                        {
                            float before = Lex.CurrentHealth;
                            Lex.CurrentHealth = Math.Min(Lex.MaxHealth, Lex.CurrentHealth + 0.50f);
                            float g = Lex.CurrentHealth - before;
                            outcome.LexHealAmount += g;
                            outcome.GemEffectsTriggered.Add(g > 0f ? $"Emerald: +{g:0.##} HP!" : "Emerald: Full HP!");
                        }
                        break;
                    case GemType.Sapphire:
                        ApplyAilmentToEnemy(AilmentType.Freeze, 1f, 1);
                        outcome.GemEffectsTriggered.Add("Sapphire: Frozen!");
                        break;
                    case GemType.Garnet:
                        Lex.StatusEffects.Add(new StatusEffectInstance { Type = AilmentType.PowerUp, Magnitude = 1.25f, TurnsRemaining = 1 });
                        outcome.GemEffectsTriggered.Add("Garnet: Power Surge!");
                        break;
                    case GemType.Ruby:
                        if (!CurrentEnemy.IsFireElemental)
                        {
                            ApplyAilmentToEnemy(AilmentType.Burn, 0.50f, 2);
                            outcome.GemEffectsTriggered.Add("Ruby: Burned!");
                        }
                        else
                        {
                            outcome.GemEffectsTriggered.Add("Ruby: Fire Immune!");
                        }
                        break;
                    case GemType.Crystal:
                        Lex.StatusEffects.RemoveAll(e => e.Type != AilmentType.PowerUp);
                        Grid.PurifyOneHazard();
                        outcome.GemEffectsTriggered.Add("Crystal: Purified!");
                        break;
                    case GemType.Diamond:
                        {
                            float before = Lex.CurrentHealth;
                            Lex.CurrentHealth = Math.Min(Lex.MaxHealth, Lex.CurrentHealth + 1.00f);
                            outcome.LexHealAmount += (Lex.CurrentHealth - before);
                            Lex.StatusEffects.RemoveAll(e => e.Type != AilmentType.PowerUp);
                            ApplyAilmentToEnemy(AilmentType.Stun, 1f, 1);
                            outcome.GemEffectsTriggered.Add("Diamond: Blessing & Stun!");
                        }
                        break;
                }
            }

            // Scimitar of Justice: 5+ letter words inflict Bleed
            if (eval.Word.Length >= 5 && Lex.HasTreasure("bleed_attack", out var scimitar))
            {
                CurrentEnemy.StatusEffects.Add(new StatusEffectInstance
                {
                    Type = AilmentType.Bleed,
                    Magnitude = scimitar.value,
                    TurnsRemaining = 2
                });
            }

            // Immortal Wrappings: heal 0.25 hearts every 2nd word
            if (Lex.WordsSpelledInBattle % 2 == 0 && Lex.HasTreasure("regen_heart", out var wrap))
            {
                float before = Lex.CurrentHealth;
                Lex.CurrentHealth = Math.Min(Lex.MaxHealth, Lex.CurrentHealth + wrap.value);
                outcome.LexHealAmount += (Lex.CurrentHealth - before);
            }

            // Consume tiles & refill with gem spawn
            Grid.ConsumeSelectedTilesAndRefill(eval.SpawnedGem);

            if (CurrentEnemy.IsDead)
            {
                HandleVictory(outcome);
                return outcome;
            }

            // Enemy turn & end-of-round ticks
            ExecuteEnemyTurn(outcome);
            TickEndOfRound(outcome);

            if (CurrentEnemy.IsDead)
                HandleVictory(outcome);
            else if (Lex.CurrentHealth <= 0f)
                outcome.LexDefeated = true;

            return outcome;
        }

        public TurnOutcome ScrambleBoard()
        {
            var outcome = new TurnOutcome { PlayerActionSucceeded = true };
            Grid.Scramble();

            // Icarus Sandals: 50% chance scramble is free!
            if (Lex.HasTreasure("scramble_free", out var sandals) && _rng.NextDouble() < sandals.value)
            {
                outcome.Message = "Board scrambled! (Icarus Sandals saved your turn!)";
                return outcome;
            }

            outcome.Message = "Board scrambled! Enemy takes a turn.";
            ExecuteEnemyTurn(outcome);
            TickEndOfRound(outcome);
            if (Lex.CurrentHealth <= 0f)
                outcome.LexDefeated = true;
            return outcome;
        }

        public TurnOutcome UsePotion(PotionType potion)
        {
            var outcome = new TurnOutcome();
            float genieMult = Lex.HasTreasure("potion_boost", out var lamp) ? (1f + lamp.value) : 1f;

            switch (potion)
            {
                case PotionType.Health:
                    if (Lex.HealthPotions <= 0) { outcome.Message = "No Health Potions left!"; return outcome; }
                    if (Lex.CurrentHealth >= Lex.MaxHealth) { outcome.Message = "Health is already full!"; return outcome; }
                    Lex.HealthPotions--;
                    float heal = DamageCalculator.DecimalCeil(Constants.healthPotionRestoreHearts * genieMult, 0.25f);
                    Lex.CurrentHealth = Math.Min(Lex.MaxHealth, Lex.CurrentHealth + heal);
                    outcome.PlayerActionSucceeded = true;
                    outcome.Message = $"Drank Health Potion (+{heal:0.##} Hearts)!";
                    break;

                case PotionType.Attack:
                    if (Lex.AttackPotions <= 0) { outcome.Message = "No Power Up Potions left!"; return outcome; }
                    if (Lex.HasEffect(AilmentType.PowerUp)) { outcome.Message = "Already powered up!"; return outcome; }
                    Lex.AttackPotions--;
                    float mult = Constants.attackPotionMultiplier * (genieMult > 1f ? 1.25f : 1f);
                    Lex.StatusEffects.Add(new StatusEffectInstance { Type = AilmentType.PowerUp, Magnitude = mult, TurnsRemaining = 1 });
                    outcome.PlayerActionSucceeded = true;
                    outcome.Message = $"Drank Power Up Potion (x{mult:0.##} next word)!";
                    break;

                case PotionType.Purify:
                    if (Lex.PurifyPotions <= 0) { outcome.Message = "No Purify Potions left!"; return outcome; }
                    Lex.PurifyPotions--;
                    Lex.StatusEffects.RemoveAll(e => e.Type != AilmentType.PowerUp);
                    int cleared = Grid.PurifyAllHazards();
                    outcome.PlayerActionSucceeded = true;
                    outcome.Message = $"Purified all ailments and {cleared} tile hazards!";
                    break;
            }
            return outcome;
        }

        private void ExecuteEnemyTurn(TurnOutcome outcome)
        {
            if (CurrentEnemy == null || CurrentEnemy.IsDead) return;
            if (CurrentEnemy.IsFrozenOrStunned)
            {
                outcome.EnemySkippedTurnFrozen = true;
                outcome.Message += $" {CurrentEnemy.Data.name} is stunned/frozen and skips its turn!";
                return;
            }
            var attacks = CurrentEnemy.Data.attacks;
            if (attacks == null || attacks.Length == 0) return;

            var atk = attacks[_rng.Next(attacks.Length)];
            outcome.EnemyAttackName = atk.name;

            // Cloak of Shades / Robe of the Shifting Eye dodge
            if (Lex.HasTreasure("dodge_chance", out var cloak) && _rng.NextDouble() < cloak.value)
            {
                outcome.EnemyDodged = true;
                outcome.Message += $" Lex dodged {atk.name}!";
                return;
            }

            float dmg = atk.damage;
            // Enemy Weakened (e.g. Amethyst gem!) reduces attack damage by 25%
            if (CurrentEnemy.StatusEffects.Exists(e => e.Type == AilmentType.Weaken))
                dmg *= 0.75f;
            // Lex Defense level reduction
            dmg *= Math.Max(0.25f, 1.0f - Lex.DefenseLevel * Constants.defenseReductionPerLevel);

            if (Lex.HasTreasure("defense_bonus", out var defTr))
            {
                if (defTr.id == "AegisOfAthena") dmg *= (1f - defTr.value);
                else if (defTr.id == "TheseusBoots") dmg = Math.Max(0.25f, dmg - defTr.value);
            }

            dmg = dmg > 0f ? Math.Max(0.25f, DamageCalculator.DecimalCeil(dmg, 0.25f)) : 0f;

            // Apply enemy attack effects
            if (atk.effects != null)
            {
                foreach (var eff in atk.effects)
                {
                    outcome.EnemyEffectsTriggered.Add(eff);
                    switch (eff)
                    {
                        case "PoisonAilment":
                            if (Lex.HasTreasure("poison_resist", out _))
                                outcome.ResistedStatusBanner = "Characters/statustext_poisonresisted";
                            ApplyAilmentToLex(AilmentType.Poison, 0.25f, 3);
                            break;
                        case "FireAilment":
                            if (Lex.HasTreasure("fire_resist", out _))
                                outcome.ResistedStatusBanner = "Characters/statustext_burningresisted";
                            ApplyAilmentToLex(AilmentType.Burn, 0.25f, 3);
                            break;
                        case "DamageAilment":
                            ApplyAilmentToLex(AilmentType.Bleed, 0.25f, 2);
                            break;
                        case "StunEffect":
                            if (!Lex.HasTreasure("petrify_resist", out _))
                                ApplyAilmentToLex(AilmentType.Stun, 1f, 1);
                            else
                                outcome.ResistedStatusBanner = "Characters/statustext_stunresisted";
                            break;
                        case "PetrifyEffect":
                            if (!Lex.HasTreasure("petrify_resist", out _))
                                ApplyAilmentToLex(AilmentType.Petrify, 1f, 1);
                            else
                                outcome.ResistedStatusBanner = "Characters/statustext_petrifyresisted";
                            break;
                        case "FreezeEffect":
                            ApplyAilmentToLex(AilmentType.Freeze, 1f, 1);
                            break;
                        case "DamageMultiplierEffect":
                            ApplyAilmentToLex(AilmentType.Weaken, 0.75f, 2);
                            break;
                        case "PoisonTileEffect":
                            Grid.ApplyHazardToRandomTile(TileHazard.Plagued, 4);
                            break;
                        case "FireTileEffect":
                            Grid.ApplyHazardToRandomTile(TileHazard.Fire, 3);
                            break;
                        case "DestroyedTileEffect":
                            Grid.ApplyHazardToRandomTile(TileHazard.Smashed, 99);
                            break;
                        case "LockTileEffect":
                            Grid.ApplyHazardToRandomTile(TileHazard.Locked, 3);
                            break;
                        case "RegenerateHealth":
                            CurrentEnemy.CurrentHealth = Math.Min(CurrentEnemy.MaxHealth, CurrentEnemy.CurrentHealth + 1.5f);
                            outcome.EnemyHealed = true;
                            break;
                        case "StealTileEffect":
                            Grid.StealRandomGem();
                            break;
                        case "VowelToConsonantEffect":
                            Grid.MutateRandomVowelToConsonant();
                            break;
                    }
                }
            }

            if (dmg > 0f)
            {
                Lex.CurrentHealth = Math.Max(0f, Lex.CurrentHealth - dmg);
                outcome.DamageDealtToLex += dmg;
                outcome.Message += $" {CurrentEnemy.Data.name} used {atk.name} (-{dmg:0.##} Hearts).";
            }
        }

        private void ApplyAilmentToEnemy(AilmentType type, float mag, int turns)
        {
            if (CurrentEnemy == null) return;
            var existing = CurrentEnemy.StatusEffects.Find(e => e.Type == type);
            if (existing != null)
            {
                existing.TurnsRemaining = Math.Max(existing.TurnsRemaining, turns);
                existing.Magnitude = Math.Max(existing.Magnitude, mag);
            }
            else
            {
                CurrentEnemy.StatusEffects.Add(new StatusEffectInstance
                {
                    Type = type,
                    Magnitude = mag,
                    TurnsRemaining = turns
                });
            }
        }

        private void ApplyAilmentToLex(AilmentType type, float mag, int turns)
        {
            if (Lex.HasTreasure("ailment_resist", out _))
                turns = Math.Max(1, turns - 1);

            var existing = Lex.StatusEffects.Find(e => e.Type == type);
            if (existing != null)
            {
                existing.TurnsRemaining = Math.Max(existing.TurnsRemaining, turns);
            }
            else
            {
                Lex.StatusEffects.Add(new StatusEffectInstance
                {
                    Type = type,
                    Magnitude = mag,
                    TurnsRemaining = turns
                });
            }
        }

        private void TickEndOfRound(TurnOutcome outcome)
        {
            // Sphinx Lantern auto-purifies 1 hazard tile per turn
            if (Lex.HasTreasure("purify_auto", out _))
                Grid.PurifyOneHazard();

            // Tile hazards (Fire tiles burn Lex)
            float fireDmg = Grid.TickTileHazards();
            if (fireDmg > 0f)
            {
                if (Lex.HasTreasure("fire_resist", out var shield))
                    fireDmg *= (1f - shield.value);
                Lex.CurrentHealth = Math.Max(0f, Lex.CurrentHealth - fireDmg);
                outcome.DamageDealtToLex += fireDmg;
            }

            // Lex status effects
            for (int i = Lex.StatusEffects.Count - 1; i >= 0; i--)
            {
                var eff = Lex.StatusEffects[i];
                if (eff.Type == AilmentType.Poison || eff.Type == AilmentType.Burn || eff.Type == AilmentType.Bleed)
                {
                    float dot = eff.Magnitude;
                    if (eff.Type == AilmentType.Poison && Lex.HasTreasure("poison_resist", out var fleece))
                        dot *= (1f - fleece.value);
                    if (eff.Type == AilmentType.Burn && Lex.HasTreasure("fire_resist", out var shield))
                        dot *= (1f - shield.value);
                    Lex.CurrentHealth = Math.Max(0f, Lex.CurrentHealth - dot);
                    outcome.DamageDealtToLex += dot;
                }
                if (eff.Type != AilmentType.PowerUp)
                {
                    eff.TurnsRemaining--;
                    if (eff.TurnsRemaining <= 0)
                        Lex.StatusEffects.RemoveAt(i);
                }
            }

            // Enemy status effects (Bleed, Burn, Freeze, Stun, Weaken) & Regenerate trait
            if (CurrentEnemy != null && !CurrentEnemy.IsDead)
            {
                for (int i = CurrentEnemy.StatusEffects.Count - 1; i >= 0; i--)
                {
                    var eff = CurrentEnemy.StatusEffects[i];
                    if (eff.Type == AilmentType.Bleed || eff.Type == AilmentType.Burn)
                    {
                        CurrentEnemy.CurrentHealth = Math.Max(0f, CurrentEnemy.CurrentHealth - eff.Magnitude);
                        if (eff.Type == AilmentType.Burn)
                            outcome.EnemyBurnDamageTaken += eff.Magnitude;
                    }
                    eff.TurnsRemaining--;
                    if (eff.TurnsRemaining <= 0)
                        CurrentEnemy.StatusEffects.RemoveAt(i);
                }

                if (!CurrentEnemy.IsDead && CurrentEnemy.HasRegenerateTrait && CurrentEnemy.CurrentHealth < CurrentEnemy.MaxHealth)
                {
                    float before = CurrentEnemy.CurrentHealth;
                    CurrentEnemy.CurrentHealth = Math.Min(CurrentEnemy.MaxHealth, CurrentEnemy.CurrentHealth + 0.50f);
                    outcome.EnemyPassiveRegenAmount = CurrentEnemy.CurrentHealth - before;
                }
            }
        }

        private void HandleVictory(TurnOutcome outcome)
        {
            outcome.EnemyDefeated = true;
            int xp = Math.Max(1, CurrentEnemy.Data.xp);
            if (Lex.HasTreasure("xp_boost", out var map))
                xp = (int)Math.Ceiling(xp * (1f + map.value));

            outcome.XpGained = xp;
            Lex.XP += xp;

            // Check level up (exact Lex.luc level % 3 cycle!)
            while (Lex.Level - 1 < Constants.xpLevels.Length && Lex.XP >= Constants.xpLevels[Lex.Level - 1])
            {
                Lex.Level++;
                outcome.LeveledUp = true;
                int mod = Lex.Level % 3;
                if (mod == 1)
                {
                    Lex.HealthLevel++;
                    Lex.MaxHealth += 1.0f;
                    Lex.CurrentHealth = Lex.MaxHealth;
                    outcome.LevelUpStatIndex = 0;
                    outcome.LevelUpMessage = $"Level {Lex.Level}: Health Increased! (+1 Heart)";
                }
                else if (mod == 2)
                {
                    Lex.OffenseLevel++;
                    outcome.LevelUpStatIndex = 1;
                    outcome.LevelUpMessage = $"Level {Lex.Level}: Attack Increased! (+12.5% Damage)";
                }
                else
                {
                    Lex.DefenseLevel++;
                    outcome.LevelUpStatIndex = 2;
                    outcome.LevelUpMessage = $"Level {Lex.Level}: Defense Increased!";
                }
            }

            // Potion drop chance
            double dropChance = 0.25;
            if (Lex.HasTreasure("potion_drop", out var charm))
                dropChance += charm.value;
            if (_rng.NextDouble() < dropChance)
            {
                var p = (PotionType)_rng.Next(3);
                if (p == PotionType.Health) Lex.HealthPotions++;
                else if (p == PotionType.Attack) Lex.AttackPotions++;
                else Lex.PurifyPotions++;
                outcome.DroppedPotion = p;
            }

            // Boss treasure unlock
            if (!string.IsNullOrEmpty(CurrentEnemy.Data.treasureDrop) &&
                !Lex.UnlockedTreasures.Contains(CurrentEnemy.Data.treasureDrop))
            {
                Lex.UnlockedTreasures.Add(CurrentEnemy.Data.treasureDrop);
                outcome.UnlockedTreasureId = CurrentEnemy.Data.treasureDrop;
            }
        }
    }
}
