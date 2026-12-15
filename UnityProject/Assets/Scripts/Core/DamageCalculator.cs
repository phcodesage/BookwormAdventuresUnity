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

                // Treasure letter bonuses
                if (lex != null)
                {
                    foreach (var tr in lex.EquippedTreasures)
                    {
                        if (tr.id == "ArchOfApollo" && (t.Letter == 'X' || t.Letter == 'Y' || t.Letter == 'Z'))
                            bonus += tr.value;
                        else if (tr.id == "ArtemisBow" && (t.Letter == 'J' || t.Letter == 'K' || t.Letter == 'Q' || t.Letter == 'V' || t.Letter == 'W'))
                            bonus += tr.value;
                        else if (tr.id == "WoodenParrot" && (t.Letter == 'R' || t.Letter == 'S' || t.Letter == 'T' || t.Letter == 'L' || t.Letter == 'N'))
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

                // Equipped treasure damage multipliers
                foreach (var tr in lex.EquippedTreasures)
                {
                    switch (tr.effectType)
                    {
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

            return result;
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
    }
}
