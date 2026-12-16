using System;
using System.Collections.Generic;
using System.Text;

namespace BookwormAdventures.Core
{
    /// <summary>
    /// Authentic 4x4 Bookworm Adventures letter grid with weighted English letter distribution,
    /// guaranteed vowel balance, gem spawning, tile hazards, and gravity refill.
    /// </summary>
    public class TileGrid
    {
        public const int Rows = 4;
        public const int Cols = 4;

        private readonly GameConstantsData _constants;
        private readonly Random _rng;
        private readonly TileState[,] _grid = new TileState[Rows, Cols];
        private readonly List<TileState> _selectedTiles = new List<TileState>();

        private static readonly char[] Vowels = { 'A', 'E', 'I', 'O', 'U' };
        private static readonly int[] VowelWeights = { 22, 30, 18, 20, 10 };

        private static readonly char[] Consonants =
        {
            'B','C','D','F','G','H','J','K','L','M','N','P','Q','R','S','T','V','W','X','Y','Z'
        };
        private static readonly int[] ConsonantWeights =
        {
            5, 7, 11, 6, 6, 11, 2, 3, 12, 7, 16, 6, 2, 16, 16, 18, 3, 5, 2, 5, 2
        };

        public IReadOnlyList<TileState> SelectedTiles => _selectedTiles;

        public TileGrid(GameConstantsData constants, int? seed = null)
        {
            _constants = constants;
            _rng = seed.HasValue ? new Random(seed.Value) : new Random();
            FillFreshBoard();
        }

        public TileState GetTile(int row, int col) => _grid[row, col];

        public List<TileState> GetAllTiles()
        {
            var list = new List<TileState>(Rows * Cols);
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                    list.Add(_grid[r, c]);
            return list;
        }

        public void FillFreshBoard()
        {
            _selectedTiles.Clear();
            // Guarantee 5-6 vowels on a fresh 16-tile board (authentic Bookworm balance)
            int targetVowels = _rng.Next(5, 7);
            var letters = new List<char>(Rows * Cols);
            for (int i = 0; i < targetVowels; i++)
                letters.Add(PickWeighted(Vowels, VowelWeights));
            while (letters.Count < Rows * Cols)
                letters.Add(PickWeighted(Consonants, ConsonantWeights));

            // Fisher-Yates shuffle
            for (int i = letters.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                (letters[i], letters[j]) = (letters[j], letters[i]);
            }

            int idx = 0;
            for (int r = 0; r < Rows; r++)
            {
                for (int c = 0; c < Cols; c++)
                {
                    char ch = letters[idx++];
                    _grid[r, c] = CreateTile(r, c, ch);
                }
            }
        }

        public void SetExactLetters(string letters16)
        {
            if (string.IsNullOrEmpty(letters16) || letters16.Length < Rows * Cols) return;
            _selectedTiles.Clear();
            int idx = 0;
            for (int r = 0; r < Rows; r++)
            {
                for (int c = 0; c < Cols; c++)
                {
                    char ch = char.ToUpperInvariant(letters16[idx++]);
                    _grid[r, c] = CreateTile(r, c, ch);
                }
            }
        }

        public bool SelectTile(int row, int col)
        {
            if (row < 0 || row >= Rows || col < 0 || col >= Cols) return false;
            var tile = _grid[row, col];
            if (!tile.CanSelect) return false;

            if (tile.IsSelected)
            {
                tile.IsSelected = false;
                _selectedTiles.Remove(tile);
                return true;
            }

            tile.IsSelected = true;
            _selectedTiles.Add(tile);
            return true;
        }

        public bool UndoLastTile()
        {
            if (_selectedTiles.Count == 0) return false;
            var last = _selectedTiles[_selectedTiles.Count - 1];
            last.IsSelected = false;
            _selectedTiles.RemoveAt(_selectedTiles.Count - 1);
            return true;
        }

        public TileState DeselectAt(int selectedIndex)
        {
            if (selectedIndex < 0 || selectedIndex >= _selectedTiles.Count) return null;
            var tile = _selectedTiles[selectedIndex];
            tile.IsSelected = false;
            _selectedTiles.RemoveAt(selectedIndex);
            return tile;
        }

        /// <summary>
        /// Authentic PopCap Bookworm Adventures tile-bar click: removes the tapped tile AND every tile
        /// to its right (clearing back toward the left so the player can immediately replace the ending!).
        /// </summary>
        public List<TileState> DeselectFrom(int selectedIndex)
        {
            var removed = new List<TileState>();
            if (selectedIndex < 0 || selectedIndex >= _selectedTiles.Count) return removed;
            for (int i = selectedIndex; i < _selectedTiles.Count; i++)
            {
                var tile = _selectedTiles[i];
                tile.IsSelected = false;
                removed.Add(tile);
            }
            _selectedTiles.RemoveRange(selectedIndex, _selectedTiles.Count - selectedIndex);
            return removed;
        }

        public void ClearSelection()
        {
            foreach (var t in _selectedTiles)
                t.IsSelected = false;
            _selectedTiles.Clear();
        }

        public string GetCurrentWord()
        {
            var sb = new StringBuilder();
            foreach (var t in _selectedTiles)
            {
                if (t.Letter == 'Q') sb.Append("QU");
                else sb.Append(t.Letter);
            }
            return sb.ToString();
        }

        /// <summary>
        /// Replaces selected tiles with gravity drop + new tiles from top, optionally spawning a gem tile.
        /// </summary>
        public void ConsumeSelectedTilesAndRefill(GemType gemToSpawn)
        {
            var consumedPositions = new HashSet<(int, int)>();
            foreach (var t in _selectedTiles)
                consumedPositions.Add((t.Row, t.Col));
            _selectedTiles.Clear();

            var newlySpawned = new List<TileState>();

            // Column-by-column gravity (row 0 = top, row 3 = bottom)
            for (int c = 0; c < Cols; c++)
            {
                int writeRow = Rows - 1;
                for (int r = Rows - 1; r >= 0; r--)
                {
                    if (!consumedPositions.Contains((r, c)))
                    {
                        var surviving = _grid[r, c];
                        surviving.Row = writeRow;
                        surviving.Col = c;
                        _grid[writeRow, c] = surviving;
                        writeRow--;
                    }
                }
                while (writeRow >= 0)
                {
                    char nextLetter = PickBalancedLetter();
                    var newTile = CreateTile(writeRow, c, nextLetter);
                    _grid[writeRow, c] = newTile;
                    newlySpawned.Add(newTile);
                    writeRow--;
                }
            }

            // Spawn gem on one of the newly created tiles
            if (gemToSpawn != GemType.None && newlySpawned.Count > 0)
            {
                var target = newlySpawned[_rng.Next(newlySpawned.Count)];
                target.Gem = gemToSpawn;
            }
        }

        public void Scramble()
        {
            ClearSelection();
            // Preserve gems on board, replace non-smashed letters with a fresh balanced set
            var savedGems = new List<GemType>();
            foreach (var t in GetAllTiles())
            {
                if (t.Gem != GemType.None) savedGems.Add(t.Gem);
            }
            FillFreshBoard();
            var all = GetAllTiles();
            foreach (var g in savedGems)
            {
                var candidate = all.Find(t => t.Gem == GemType.None);
                if (candidate != null) candidate.Gem = g;
            }
        }

        public int PurifyAllHazards()
        {
            int count = 0;
            for (int r = 0; r < Rows; r++)
            {
                for (int c = 0; c < Cols; c++)
                {
                    var t = _grid[r, c];
                    if (t.Hazard != TileHazard.None)
                    {
                        t.Hazard = TileHazard.None;
                        t.HazardTurnsRemaining = 0;
                        count++;
                    }
                }
            }
            return count;
        }

        public bool PurifyOneHazard()
        {
            for (int r = 0; r < Rows; r++)
            {
                for (int c = 0; c < Cols; c++)
                {
                    var t = _grid[r, c];
                    if (t.Hazard != TileHazard.None)
                    {
                        t.Hazard = TileHazard.None;
                        t.HazardTurnsRemaining = 0;
                        return true;
                    }
                }
            }
            return false;
        }

        public bool ApplyHazardToRandomTile(TileHazard hazard, int turns = 3)
        {
            var candidates = GetAllTiles().FindAll(t => t.Hazard == TileHazard.None);
            if (candidates.Count == 0) return false;
            var chosen = candidates[_rng.Next(candidates.Count)];
            chosen.Hazard = hazard;
            chosen.HazardTurnsRemaining = turns;
            return true;
        }

        /// <summary>
        /// StealTileEffect (e.g. Deckswabber / Dread Pirate / Dracula): strips a Gem from a random gem tile.
        /// Returns true if a gem was stolen.
        /// </summary>
        public bool StealRandomGem()
        {
            var gemTiles = GetAllTiles().FindAll(t => t.Gem != GemType.None);
            if (gemTiles.Count == 0) return false;
            var victim = gemTiles[_rng.Next(gemTiles.Count)];
            victim.Gem = GemType.None;
            return true;
        }

        /// <summary>
        /// VowelToConsonantEffect (e.g. Hypnotist / Dracula): curses a random vowel tile into a consonant.
        /// Returns true if a vowel tile was mutated.
        /// </summary>
        public bool MutateRandomVowelToConsonant()
        {
            var vowels = GetAllTiles().FindAll(t => !t.IsSelected && t.CanSelect && IsVowel(t.Letter));
            if (vowels.Count == 0) return false;
            var victim = vowels[_rng.Next(vowels.Count)];
            char nextC = PickWeighted(Consonants, ConsonantWeights);
            victim.Letter = nextC;
            victim.Pips = _constants.letterPips.TryGetValue(nextC, out int p) ? p : 1;
            return true;
        }

        public float TickTileHazards()
        {
            float fireDamage = 0f;
            for (int r = 0; r < Rows; r++)
            {
                for (int c = 0; c < Cols; c++)
                {
                    var t = _grid[r, c];
                    if (t.Hazard == TileHazard.Fire)
                    {
                        fireDamage += 0.25f;
                    }
                    if (t.Hazard == TileHazard.Locked || t.Hazard == TileHazard.Fire)
                    {
                        t.HazardTurnsRemaining--;
                        if (t.HazardTurnsRemaining <= 0)
                            t.Hazard = TileHazard.None;
                    }
                }
            }
            return fireDamage;
        }

        private TileState CreateTile(int row, int col, char letter)
        {
            int pips = _constants.letterPips.TryGetValue(letter, out int p) ? p : 1;
            return new TileState
            {
                Row = row,
                Col = col,
                Letter = letter,
                Pips = pips,
                Gem = GemType.None,
                Hazard = TileHazard.None
            };
        }

        private char PickBalancedLetter()
        {
            int vowelCount = 0;
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                    if (_grid[r, c] != null && IsVowel(_grid[r, c].Letter))
                        vowelCount++;

            bool wantVowel = vowelCount < 5 || (vowelCount < 7 && _rng.NextDouble() < 0.36);
            return wantVowel ? PickWeighted(Vowels, VowelWeights) : PickWeighted(Consonants, ConsonantWeights);
        }

        private char PickWeighted(char[] items, int[] weights)
        {
            int total = 0;
            for (int i = 0; i < weights.Length; i++) total += weights[i];
            int roll = _rng.Next(total);
            int acc = 0;
            for (int i = 0; i < items.Length; i++)
            {
                acc += weights[i];
                if (roll < acc) return items[i];
            }
            return items[items.Length - 1];
        }

        public static bool IsVowel(char c) => c == 'A' || c == 'E' || c == 'I' || c == 'O' || c == 'U';
    }
}
