using System;
using System.Collections.Generic;

namespace BookwormAdventures.Core
{
    /// <summary>
    /// Exact reverse-engineered Bookworm Adventures damage & gem spawn calculator
    /// (ported directly from TileEngine.luc:GetFullWordValue and BattleEngine.luc).
    /// </summary>
    public static class DamageCalculator
    {
        public static float DecimalCeil(float value, float step = 0.25f)
        {
            return (float)(Math.Ceiling(value / step - 1e-5) * step);
        }

        public static WordEvaluationResult EvaluateWord(
            IReadOnlyList<TileState> tiles,
            WordDictionary dictionary,
            GameConstantsData constants,
            LexState lex,
            EnemyState enemy = null,
            Random rng = null)
        {
            var result = new WordEvaluationResult();
            if (tiles == null || tiles.Count == 0)
            {
                result.Word = string.Empty;
                result.IsValid = false;
                return result;
            }

            string word = "";
            float rawLength = 0f;
            int vowelCount = 0;
            bool usedQu = false;

            foreach (var t in tiles)
            {
                if (t.Letter == 'Q')
                {
                    word += "QU";
                    usedQu = true;
                }
                else
                {
                    word += t.Letter;
                }

                if (TileGrid.IsVowel(t.Letter)) vowelCount++;

                float bonus = constants.letterBonuses.TryGetValue(t.Letter, out float b) ? b : 0f;

                // Treasure letter bonuses (100% authentic PopCap scripts/treasures/*.luc rules!)
                if (lex != null)
                {
                    foreach (var tr in lex.EquippedTreasures)
                    {
                        if (tr.effectType == "letter_xyz" && (t.Letter == 'X' || t.Letter == 'Y' || t.Letter == 'Z'))
                            bonus += tr.value;
                        else if (tr.effectType == "letter_r_boost" && t.Letter == 'R')
                            bonus += tr.value;
                    }
                }

                rawLength += 1.0f + bonus;
            }

            result.Word = word;
            result.UsedQu = usedQu;
            result.IsValid = dictionary.IsValidWord(word);

            int effLen = Math.Max(1, Math.Min(16, (int)Math.Round(rawLength)));
            result.EffectiveLength = effLen;

            float baseDmg = constants.damageByWordLength[effLen - 1];
            result.BaseDamage = baseDmg;

            // Gem bonuses (additive percentage of base damage, boosted by HephaestusHammer)
            float gemBoostMult = 1.0f;
            if (lex != null && lex.HasTreasure("gem_power_boost", out var hammer))
                gemBoostMult += hammer.value;

            float additiveGemDmg = 0f;
            foreach (var t in tiles)
            {
                if (t.Gem != GemType.None && constants.gemBonusPct.TryGetValue(t.Gem, out float pct))
                    additiveGemDmg += baseDmg * pct * gemBoostMult;
            }

            float totalDmg = baseDmg + additiveGemDmg;

            // Lex offense level bonus & active effects
            if (lex != null)
            {
                totalDmg *= lex.OffenseMultiplier(constants);

                foreach (var eff in lex.StatusEffects)
                {
                    if (eff.Type == AilmentType.PowerUp)
                        totalDmg *= eff.Magnitude;
                    else if (eff.Type == AilmentType.Weaken)
                        totalDmg *= eff.Magnitude;
                }

                // Equipped treasure damage bonuses (authentic PopCap 30-Treasure mechanics + themed wordlists!)
                foreach (var tr in lex.EquippedTreasures)
                {
                    switch (tr.effectType)
                    {
                        case "flat_attack":
                            totalDmg += tr.value;
                            break;
                        case "metal_bonus":
                            totalDmg += tr.value;
                            if (dictionary != null && dictionary.IsMetalWord(word)) totalDmg *= 1.50f;
                            break;
                        case "color_bonus":
                        case "color_heal_bonus":
                            if (dictionary != null && (dictionary.IsColorWord(word) || dictionary.IsAncientWord(word))) totalDmg += tr.value + 0.50f;
                            break;
                        case "max_health_bonus":
                            if (dictionary != null && dictionary.IsAncientWord(word)) totalDmg += 0.75f;
                            break;
                        case "mammal_bonus":
                        case "mammal_bleed_bonus":
                            if (dictionary != null && dictionary.IsMammalWord(word)) totalDmg += tr.value + 0.50f;
                            break;
                        case "qua_bonus":
                            if (word.IndexOf("QUA", StringComparison.OrdinalIgnoreCase) >= 0) totalDmg += tr.value + 0.75f;
                            break;
                        case "attack_bonus":
                            totalDmg *= (1f + tr.value);
                            break;
                        case "long_word_bonus":
                            if (word.Length >= 6) totalDmg *= (1f + tr.value);
                            break;
                        case "qu_bonus":
                            if (usedQu) totalDmg *= (1f + tr.value);
                            break;
                        case "vowel_boost":
                            if (vowelCount >= 3) totalDmg *= (1f + tr.value);
                            break;
                        case "boss_slayer":
                            if (enemy != null && enemy.Data.isBoss) totalDmg *= (1f + tr.value);
                            break;
                        case "bonus_word_boost":
                            if (word.Length >= 6 || (word.Length >= 5 && word.IndexOfAny(new[] { 'Q', 'X', 'Z', 'J' }) >= 0))
                                totalDmg *= (1f + tr.value * 0.5f);
                            break;
                        case "crit_chance":
                            if (rng != null && rng.NextDouble() < tr.value)
                            {
                                totalDmg *= 1.5f;
                                result.WasCritical = true;
                            }
                            break;
                    }
                }
            }

            // Enemy armor resistance (25% reduction)
            if (enemy != null && enemy.IsArmored)
                totalDmg *= 0.75f;

            // Authentic PopCap Creature Weaknesses (Bone words vs Undead/Mummies, Sphinx 5 Riddles 10x instant solve!)
            if (enemy != null && enemy.Data != null && dictionary != null)
            {
                string eid = enemy.Data.id ?? "";
                if (dictionary.IsBoneWord(word) && (eid == "PharoahOfOld" || eid == "TheMummy" || eid == "MummifiedServant" ||
                    eid == "MonstrousScorpion" || eid == "UndeadHound" || eid.StartsWith("Unliving", StringComparison.OrdinalIgnoreCase)))
                {
                    totalDmg *= 1.50f;
                }
                else if (IsSphinxRiddleAnswer(eid, word))
                {
                    totalDmg *= 10.0f;
                    result.WasCritical = true;
                }
            }

            // Enemy Immune trait (e.g. Nemean Lion): 3-letter words deal 0 damage!
            if (enemy != null && enemy.IsImmuneToShortWords && word.Length <= 3)
                result.FinalDamage = 0f;
            else
                result.FinalDamage = Math.Max(0.25f, DecimalCeil(totalDmg, 0.25f));

            // Word Power label (GOOD! .. ASTONISHING!)
            int wpIdx = Math.Max(0, Math.Min(constants.wordPowerText.Length - 1, effLen - 3));
            result.WordPowerLabel = result.IsValid ? constants.wordPowerText[wpIdx] : "";

            // Gem spawning based on word length (+ EndlessGemPouch / JeweledKey)
            result.SpawnedGem = DetermineSpawnedGem(word.Length, lex);

            // Exact PopCap LexDefaultAttack.luc:SetupPreAttack tiered attack1..attack7 selection!
            result.LexAttackClip = SelectLexAttackClip(effLen, rng);

            return result;
        }

        /// <summary>
        /// Exact PopCap LexDefaultAttack.luc:SetupPreAttack word-value -> attack1..attack7 selector:
        ///  effLen <= 3:  50% attack1 (Headbutt) / 50% attack2 (Tail-Kick)
        ///  effLen == 4:  50% attack2 / 50% attack3 (Leap Chomp)
        ///  effLen == 5:  50% attack3 / 50% attack4 (Somersault Slam)
        ///  effLen == 6:  50% attack4 / 50% attack5 (TORPEDO SPECIAL!)
        ///  effLen 7..8:  50% attack5 (TORPEDO!) / 50% attack6 (BIG BITE FRENZY SPECIAL!)
        ///  effLen 9..10: 50% attack6 (BIG BITE!) / 50% attack7 (ORBITAL METEOR SLAM!)
        ///  effLen >= 11: 100% attack7 (ORBITAL METEOR SLAM ULTIMATE SPECIAL!)
        /// </summary>
        public static string SelectLexAttackClip(int effectiveLength, Random rng)
        {
            bool high = rng != null ? (rng.Next(100) >= 50) : true;
            if (effectiveLength <= 3) return high ? "attack2" : "attack1";
            if (effectiveLength == 4) return high ? "attack3" : "attack2";
            if (effectiveLength == 5) return high ? "attack4" : "attack3";
            if (effectiveLength == 6) return high ? "attack5" : "attack4";
            if (effectiveLength <= 8) return high ? "attack6" : "attack5";
            if (effectiveLength <= 10) return high ? "attack7" : "attack6";
            return "attack7";
        }

        public static GemType DetermineSpawnedGem(int wordLength, LexState lex)
        {
            int effectiveLen = wordLength;
            if (lex != null && lex.HasTreasure("gem_spawn_boost", out var tr))
            {
                if (tr.id == "EndlessGemPouch" && wordLength >= 4)
                    effectiveLen = Math.Max(effectiveLen, 5);
            }

            GemType gem = GemType.None;
            if (effectiveLen >= 11) gem = GemType.Diamond;
            else if (effectiveLen >= 10) gem = GemType.Crystal;
            else if (effectiveLen >= 9) gem = GemType.Ruby;
            else if (effectiveLen >= 8) gem = GemType.Garnet;
            else if (effectiveLen >= 7) gem = GemType.Sapphire;
            else if (effectiveLen >= 6) gem = GemType.Emerald;
            else if (effectiveLen >= 5) gem = GemType.Amethyst;

            if (gem != GemType.None && gem < GemType.Diamond && lex != null && lex.EquippedTreasures.Exists(t => t.id == "JeweledKey"))
                gem = (GemType)((int)gem + 1);

            return gem;
        }

        /// <summary>
        /// Authentic PopCap SphinxPuzzle.luc 5 Riddle Answers (10x instant-solve damage):
        /// Riddle 1: SKY/SKIES, Riddle 2: WALL/WALLS, Riddle 3: FIST/FISTS, Riddle 4: TRUTH/TRUTHS, Riddle 5: WATER/WATERS.
        /// </summary>
        public static bool IsSphinxRiddleAnswer(string enemyId, string word)
        {
            if (string.IsNullOrEmpty(enemyId) || string.IsNullOrEmpty(word)) return false;
            string w = word.ToUpperInvariant();
            switch (enemyId)
            {
                case "SphinxPuzzle":  return w == "SKY"   || w == "SKIES";
                case "SphinxRiddle2": return w == "WALL"  || w == "WALLS";
                case "SphinxRiddle3": return w == "FIST"  || w == "FISTS";
                case "SphinxRiddle4": return w == "TRUTH" || w == "TRUTHS";
                case "SphinxRiddle5": return w == "WATER" || w == "WATERS";
                default: return false;
            }
        }
    }
}
