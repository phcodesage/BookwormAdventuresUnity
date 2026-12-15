using System;
using System.Collections.Generic;

namespace BookwormAdventures.Core
{
    /// <summary>
    /// Manages campaign progression across all 3 Books (Oedipus Lex, Arabian Knight, Lexonomicon),
    /// 30 Chapters, 155 Enemies/Bosses, and 30 Treasures.
    /// </summary>
    public class CampaignManager
    {
        public BookDatabase Books { get; }
        public Dictionary<string, CreatureData> CreaturesById { get; } = new Dictionary<string, CreatureData>();
        public Dictionary<string, TreasureData> TreasuresById { get; } = new Dictionary<string, TreasureData>();
        public LexState Lex { get; }

        public int CurrentBookIndex { get; private set; } = 0;      // 0..2
        public int CurrentChapterIndex { get; private set; } = 0;   // 0..9
        public int CurrentWaveIndex { get; private set; } = 0;

        public CampaignManager(BookDatabase books, CreatureDatabase creatures, TreasureDatabase treasures, LexState lex)
        {
            Books = books;
            Lex = lex;
            if (creatures?.creatures != null)
            {
                foreach (var c in creatures.creatures)
                    CreaturesById[c.id] = c;
            }
            if (treasures?.treasures != null)
            {
                foreach (var t in treasures.treasures)
                    TreasuresById[t.id] = t;
            }
        }

        public BookData CurrentBook => Books.books[CurrentBookIndex];
        public ChapterData CurrentChapter => CurrentBook.chapters[CurrentChapterIndex];

        public void SelectChapter(int bookIndex, int chapterIndex)
        {
            CurrentBookIndex = Math.Max(0, Math.Min(Books.books.Length - 1, bookIndex));
            CurrentChapterIndex = Math.Max(0, Math.Min(CurrentBook.chapters.Length - 1, chapterIndex));
            CurrentWaveIndex = 0;
            Lex.CurrentHealth = Lex.MaxHealth;
            Lex.StatusEffects.Clear();
        }

        public CreatureData GetCurrentWaveEnemy()
        {
            var enemies = CurrentChapter.enemies;
            if (enemies == null || enemies.Length == 0 || CurrentWaveIndex >= enemies.Length)
                return null;
            return CreaturesById.TryGetValue(enemies[CurrentWaveIndex], out var c) ? c : null;
        }

        public bool AdvanceWave()
        {
            CurrentWaveIndex++;
            if (CurrentChapter.enemies == null || CurrentWaveIndex >= CurrentChapter.enemies.Length)
                return false; // Chapter complete!
            return true;
        }

        public bool EquipTreasure(string treasureId)
        {
            if (Lex.EquippedTreasures.Count >= 3) return false;
            if (!TreasuresById.TryGetValue(treasureId, out var tr)) return false;
            if (Lex.EquippedTreasures.Exists(t => t.id == treasureId)) return false;
            Lex.EquippedTreasures.Add(tr);
            return true;
        }

        public bool UnequipTreasure(string treasureId)
        {
            return Lex.EquippedTreasures.RemoveAll(t => t.id == treasureId) > 0;
        }
    }
}
