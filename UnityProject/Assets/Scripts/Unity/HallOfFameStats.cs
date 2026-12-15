using System;
using System.Collections.Generic;
using UnityEngine;

namespace BookwormAdventures.Unity
{
    public struct WordScoreRecord
    {
        public string Word;
        public float Damage;
    }

    /// <summary>
    /// Persistent PlayerPrefs-backed records for Hall of Fame & Tome of Knowledge:
    /// Top 10 highest-damage words, longest word, lifetime kills/words, defeated bestiary IDs,
    /// Arena Mode high scores & fastest clears, and Mini-Game high scores.
    /// </summary>
    public class HallOfFameStats
    {
        public int TotalWordsSpelled { get; private set; }
        public int TotalEnemiesDefeated { get; private set; }
        public string LongestWord { get; private set; } = "";
        public List<WordScoreRecord> TopWords { get; } = new List<WordScoreRecord>();
        public HashSet<string> DefeatedCreatureIds { get; } = new HashSet<string>();

        // Arena Mode records
        public int ArenaBestScore { get; private set; }
        public int ArenaBestKills { get; private set; }
        public float ArenaBestTimeSec { get; private set; }
        public int ArenaClears { get; private set; }

        // Mini-Game high scores
        public int BestWordMaster { get; private set; }
        public int BestLetterRip { get; private set; }
        public int BestLinkNSpell { get; private set; }

        public void Load()
        {
            TotalWordsSpelled = PlayerPrefs.GetInt("BWA_HOF_Words", 0);
            TotalEnemiesDefeated = PlayerPrefs.GetInt("BWA_HOF_Kills", 0);
            LongestWord = PlayerPrefs.GetString("BWA_HOF_Longest", "");
            ArenaBestScore = PlayerPrefs.GetInt("BWA_HOF_ArenaScore", 0);
            ArenaBestKills = PlayerPrefs.GetInt("BWA_HOF_ArenaKills", 0);
            ArenaBestTimeSec = PlayerPrefs.GetFloat("BWA_HOF_ArenaTime", 0f);
            ArenaClears = PlayerPrefs.GetInt("BWA_HOF_ArenaClears", 0);
            BestWordMaster = PlayerPrefs.GetInt("BWA_HOF_WM", 0);
            BestLetterRip = PlayerPrefs.GetInt("BWA_HOF_LR", 0);
            BestLinkNSpell = PlayerPrefs.GetInt("BWA_HOF_LS", 0);

            TopWords.Clear();
            string raw = PlayerPrefs.GetString("BWA_HOF_Top10", "");
            if (!string.IsNullOrEmpty(raw))
            {
                foreach (var entry in raw.Split(';'))
                {
                    var parts = entry.Split(':');
                    if (parts.Length == 2 && float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float dmg))
                        TopWords.Add(new WordScoreRecord { Word = parts[0], Damage = dmg });
                }
            }

            DefeatedCreatureIds.Clear();
            string seen = PlayerPrefs.GetString("BWA_HOF_Bestiary", "");
            if (!string.IsNullOrEmpty(seen))
            {
                foreach (var id in seen.Split(','))
                    if (!string.IsNullOrEmpty(id)) DefeatedCreatureIds.Add(id);
            }
        }

        public void Save()
        {
            PlayerPrefs.SetInt("BWA_HOF_Words", TotalWordsSpelled);
            PlayerPrefs.SetInt("BWA_HOF_Kills", TotalEnemiesDefeated);
            PlayerPrefs.SetString("BWA_HOF_Longest", LongestWord ?? "");
            PlayerPrefs.SetInt("BWA_HOF_ArenaScore", ArenaBestScore);
            PlayerPrefs.SetInt("BWA_HOF_ArenaKills", ArenaBestKills);
            PlayerPrefs.SetFloat("BWA_HOF_ArenaTime", ArenaBestTimeSec);
            PlayerPrefs.SetInt("BWA_HOF_ArenaClears", ArenaClears);
            PlayerPrefs.SetInt("BWA_HOF_WM", BestWordMaster);
            PlayerPrefs.SetInt("BWA_HOF_LR", BestLetterRip);
            PlayerPrefs.SetInt("BWA_HOF_LS", BestLinkNSpell);

            var list = new List<string>();
            foreach (var r in TopWords)
                list.Add($"{r.Word}:{r.Damage.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)}");
            PlayerPrefs.SetString("BWA_HOF_Top10", string.Join(";", list));
            PlayerPrefs.SetString("BWA_HOF_Bestiary", string.Join(",", DefeatedCreatureIds));
            PlayerPrefs.Save();
        }

        public void RecordWord(string word, float damage)
        {
            if (string.IsNullOrEmpty(word)) return;
            TotalWordsSpelled++;
            if (word.Length > (LongestWord?.Length ?? 0))
                LongestWord = word;

            int existing = TopWords.FindIndex(w => w.Word == word);
            if (existing >= 0)
            {
                if (damage > TopWords[existing].Damage)
                    TopWords[existing] = new WordScoreRecord { Word = word, Damage = damage };
            }
            else
            {
                TopWords.Add(new WordScoreRecord { Word = word, Damage = damage });
            }
            TopWords.Sort((a, b) =>
            {
                int cmp = b.Damage.CompareTo(a.Damage);
                return cmp != 0 ? cmp : b.Word.Length.CompareTo(a.Word.Length);
            });
            if (TopWords.Count > 10)
                TopWords.RemoveRange(10, TopWords.Count - 10);
            Save();
        }

        public void RecordEnemyDefeated(string creatureId)
        {
            TotalEnemiesDefeated++;
            if (!string.IsNullOrEmpty(creatureId))
                DefeatedCreatureIds.Add(creatureId);
            Save();
        }

        public void RecordArenaRun(int score, int kills, float elapsedSec, bool clearedAll)
        {
            if (score > ArenaBestScore) ArenaBestScore = score;
            if (kills > ArenaBestKills) ArenaBestKills = kills;
            if (clearedAll)
            {
                ArenaClears++;
                if (ArenaBestTimeSec <= 0f || elapsedSec < ArenaBestTimeSec)
                    ArenaBestTimeSec = elapsedSec;
            }
            Save();
        }

        public void RecordMiniGameScore(string modeName, int score)
        {
            if (modeName == "WordMaster" && score > BestWordMaster) BestWordMaster = score;
            else if (modeName == "LetterRip" && score > BestLetterRip) BestLetterRip = score;
            else if (modeName == "LinkNSpell" && score > BestLinkNSpell) BestLinkNSpell = score;
            Save();
        }
    }
}
