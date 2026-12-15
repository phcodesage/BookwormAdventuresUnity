using System;
using System.Collections.Generic;
using System.Linq;

namespace BookwormAdventures.Core
{
    /// <summary>
    /// High-speed English dictionary backed by the reverse-engineered 167,624-word Bookworm Adventures list.
    /// </summary>
    public class WordDictionary
    {
        private readonly HashSet<string> _words = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _colorWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _metalWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _mammalWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _ancientWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _boneWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _fireWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _bigCatWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _fruitVegWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public int Count => _words.Count;

        public void LoadThemedWordLists(
            IEnumerable<string> colors,
            IEnumerable<string> metals,
            IEnumerable<string> mammals,
            IEnumerable<string> ancient = null,
            IEnumerable<string> bone = null,
            IEnumerable<string> fire = null,
            IEnumerable<string> bigcats = null,
            IEnumerable<string> fruitsandvegs = null)
        {
            FillSet(_colorWords, colors);
            FillSet(_metalWords, metals);
            FillSet(_mammalWords, mammals);
            FillSet(_ancientWords, ancient);
            FillSet(_boneWords, bone);
            FillSet(_fireWords, fire);
            FillSet(_bigCatWords, bigcats);
            FillSet(_fruitVegWords, fruitsandvegs);
        }

        private static void FillSet(HashSet<string> target, IEnumerable<string> source)
        {
            target.Clear();
            if (source == null) return;
            foreach (var w in source)
                if (!string.IsNullOrEmpty(w)) target.Add(w.Trim().ToUpperInvariant());
        }

        public bool IsColorWord(string word) => !string.IsNullOrEmpty(word) && _colorWords.Contains(word.ToUpperInvariant());
        public bool IsMetalWord(string word) => !string.IsNullOrEmpty(word) && _metalWords.Contains(word.ToUpperInvariant());
        public bool IsMammalWord(string word) => !string.IsNullOrEmpty(word) && _mammalWords.Contains(word.ToUpperInvariant());
        public bool IsAncientWord(string word) => !string.IsNullOrEmpty(word) && _ancientWords.Contains(word.ToUpperInvariant());
        public bool IsBoneWord(string word) => !string.IsNullOrEmpty(word) && _boneWords.Contains(word.ToUpperInvariant());
        public bool IsFireWord(string word) => !string.IsNullOrEmpty(word) && _fireWords.Contains(word.ToUpperInvariant());
        public bool IsBigCatWord(string word) => !string.IsNullOrEmpty(word) && _bigCatWords.Contains(word.ToUpperInvariant());
        public bool IsFruitVegWord(string word) => !string.IsNullOrEmpty(word) && _fruitVegWords.Contains(word.ToUpperInvariant());

        public void LoadFromText(string rawText)
        {
            _words.Clear();
            if (string.IsNullOrEmpty(rawText)) return;

            var lines = rawText.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var line in lines)
            {
                var w = line.Trim().ToUpperInvariant();
                if (w.Length >= 3)
                    _words.Add(w);
            }
        }

        /// <summary>Random valid word of an exact length (used by Word Master).</summary>
        public string PickRandom(int length, System.Random rng)
        {
            var pool = _words.Where(w => w.Length == length && w.All(ch => ch >= 'A' && ch <= 'Z')).ToList();
            return pool.Count == 0 ? null : pool[rng.Next(pool.Count)];
        }

        public void AddWord(string word)
        {
            if (!string.IsNullOrWhiteSpace(word))
                _words.Add(word.Trim().ToUpperInvariant());
        }

        /// <summary>
        /// Checks whether a spelled word (with Q already expanded to QU) is valid (>= 3 chars and in dictionary).
        /// </summary>
        public bool IsValidWord(string word)
        {
            if (string.IsNullOrEmpty(word) || word.Length < 3)
                return false;
            return _words.Contains(word.ToUpperInvariant());
        }

        /// <summary>
        /// Finds the longest valid word that can be spelled from the currently selectable tiles on the 4x4 board.
        /// Used for hints and automated testing.
        /// </summary>
        public string FindBestWord(IReadOnlyList<TileState> tiles, int maxLength = 10)
        {
            var available = new int[26];
            int quCount = 0;
            foreach (var t in tiles)
            {
                if (!t.CanSelect) continue;
                if (t.Letter == 'Q') quCount++;
                else if (t.Letter >= 'A' && t.Letter <= 'Z') available[t.Letter - 'A']++;
            }

            string best = null;
            foreach (var w in _words)
            {
                if (w.Length > maxLength) continue;
                if (best != null && w.Length <= best.Length) continue;
                if (CanSpell(w, available, quCount))
                    best = w;
            }
            return best;
        }

        private static bool CanSpell(string word, int[] available, int quCount)
        {
            Span<int> used = stackalloc int[26];
            int usedQu = 0;
            for (int i = 0; i < word.Length; i++)
            {
                char ch = word[i];
                if (ch == 'Q')
                {
                    if (i + 1 >= word.Length || word[i + 1] != 'U') return false;
                    usedQu++;
                    if (usedQu > quCount) return false;
                    i++; // skip U
                }
                else
                {
                    int idx = ch - 'A';
                    if (idx < 0 || idx >= 26) return false;
                    used[idx]++;
                    if (used[idx] > available[idx]) return false;
                }
            }
            return true;
        }
    }
}
