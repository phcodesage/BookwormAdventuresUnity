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
            if (!Lex.UnlockedTreasures.Contains(treasureId)) return false;
            if (!TreasuresById.TryGetValue(treasureId, out var tr)) return false;
            if (Lex.EquippedTreasures.Exists(t => t.id == treasureId)) return false;
            Lex.EquippedTreasures.Add(tr);
            return true;
        }

        public bool UnequipTreasure(string treasureId)
        {
            return Lex.EquippedTreasures.RemoveAll(t => t.id == treasureId) > 0;
        }

        // ==================== AUTHENTIC POPCAP PROGRESSION & EPISODE UNLOCK RULES ====================
        // Reverse-engineered from scripts/books/Book.lua (Book:MouseUp, Book:NumChaptersOpen) & Book1/2/3.lua:
        // - Book 1 Chapter 1 is unlocked at start; each Chapter N requires Chapter N-1 completed.
        // - Book 2 unlocks only after completing Book 1 Chapter 10; Book 3 unlocks after Book 2 Chapter 10.
        // - Completed chapters display a checkmark and cannot be re-entered in Adventure Mode;
        //   only the current unlocked frontier chapter is playable.

        public static string ChapterKey(int bookIndex, int chapterIndex) => $"{bookIndex}-{chapterIndex}";

        public bool IsChapterCompleted(int bookIndex, int chapterIndex, ICollection<string> completedChapters)
        {
            return completedChapters != null && completedChapters.Contains(ChapterKey(bookIndex, chapterIndex));
        }

        public bool IsBookUnlocked(int bookIndex, ICollection<string> completedChapters)
        {
            if (Books?.books == null || bookIndex < 0 || bookIndex >= Books.books.Length)
                return false;
            if (bookIndex == 0) return true;
            var prevBook = Books.books[bookIndex - 1];
            int lastPrevChapter = (prevBook.chapters != null && prevBook.chapters.Length > 0)
                ? prevBook.chapters.Length - 1 : 9;
            return IsChapterCompleted(bookIndex - 1, lastPrevChapter, completedChapters);
        }

        public bool IsChapterUnlocked(int bookIndex, int chapterIndex, ICollection<string> completedChapters)
        {
            if (!IsBookUnlocked(bookIndex, completedChapters)) return false;
            var book = Books.books[bookIndex];
            if (book.chapters == null || chapterIndex < 0 || chapterIndex >= book.chapters.Length)
                return false;
            if (chapterIndex == 0) return true;
            return IsChapterCompleted(bookIndex, chapterIndex - 1, completedChapters);
        }

        public bool IsChapterPlayable(int bookIndex, int chapterIndex, ICollection<string> completedChapters)
        {
            return IsChapterUnlocked(bookIndex, chapterIndex, completedChapters)
                && !IsChapterCompleted(bookIndex, chapterIndex, completedChapters);
        }

        public int GetFrontierChapter(int bookIndex, ICollection<string> completedChapters)
        {
            if (Books?.books == null || bookIndex < 0 || bookIndex >= Books.books.Length)
                return 0;
            var chapters = Books.books[bookIndex].chapters;
            if (chapters == null || chapters.Length == 0) return 0;
            for (int i = 0; i < chapters.Length; i++)
            {
                if (!IsChapterCompleted(bookIndex, i, completedChapters))
                    return i;
            }
            return chapters.Length - 1;
        }

        public void GetAdventureFrontier(ICollection<string> completedChapters, out int frontierBook, out int frontierChapter)
        {
            frontierBook = 0;
            frontierChapter = 0;
            if (Books?.books == null || Books.books.Length == 0) return;

            for (int b = 0; b < Books.books.Length; b++)
            {
                if (!IsBookUnlocked(b, completedChapters)) break;
                var chapters = Books.books[b].chapters;
                if (chapters == null) continue;
                for (int c = 0; c < chapters.Length; c++)
                {
                    if (!IsChapterCompleted(b, c, completedChapters))
                    {
                        frontierBook = b;
                        frontierChapter = c;
                        return;
                    }
                }
            }
            // All 30 chapters completed — rest on final chapter of final book
            frontierBook = Books.books.Length - 1;
            var lastChs = Books.books[frontierBook].chapters;
            frontierChapter = (lastChs != null && lastChs.Length > 0) ? lastChs.Length - 1 : 0;
        }

        public bool IsAdventureCompleted(ICollection<string> completedChapters)
        {
            if (Books?.books == null || Books.books.Length == 0) return false;
            int lastBook = Books.books.Length - 1;
            var lastChs = Books.books[lastBook].chapters;
            int lastCh = (lastChs != null && lastChs.Length > 0) ? lastChs.Length - 1 : 9;
            return IsChapterCompleted(lastBook, lastCh, completedChapters);
        }
    }
}
