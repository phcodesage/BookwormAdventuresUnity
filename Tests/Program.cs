using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using BookwormAdventures.Core;

class Program
{
    static int _passed = 0;
    static int _failed = 0;

    static void Assert(bool cond, string name)
    {
        if (cond) { _passed++; Console.WriteLine($"  [PASS] {name}"); }
        else { _failed++; Console.WriteLine($"  [FAIL] {name}"); }
    }

    static void Main()
    {
        string dataDir = "/Users/macmini/BookwormAdventuresUnity/UnityProject/Assets/Resources/Data";
        var jsonOpts = new JsonSerializerOptions { IncludeFields = true, PropertyNameCaseInsensitive = true };

        Console.WriteLine("=== Bookworm Adventures Unity Core Verification ===");

        // 1. Dictionary
        var dict = new WordDictionary();
        dict.LoadFromText(File.ReadAllText(Path.Combine(dataDir, "dictionary.txt")));
        Assert(dict.Count > 160000, $"Dictionary loaded ({dict.Count} words)");
        Assert(dict.IsValidWord("BOOKWORM"), "Dictionary contains BOOKWORM");
        Assert(dict.IsValidWord("QUARTZ"), "Dictionary contains QUARTZ");
        Assert(!dict.IsValidWord("XQZPLM"), "Dictionary rejects gibberish XQZPLM");

        // 2. JSON Databases
        var books = JsonSerializer.Deserialize<BookDatabase>(File.ReadAllText(Path.Combine(dataDir, "books.json")), jsonOpts);
        var creatures = JsonSerializer.Deserialize<CreatureDatabase>(File.ReadAllText(Path.Combine(dataDir, "creatures.json")), jsonOpts);
        var treasures = JsonSerializer.Deserialize<TreasureDatabase>(File.ReadAllText(Path.Combine(dataDir, "treasures.json")), jsonOpts);
        Assert(books.books.Length == 3, $"Books loaded ({books.books.Length} books)");
        Assert(books.books[0].chapters.Length == 10, "Book 1 has 10 chapters");
        Assert(creatures.creatures.Length == 155, $"Creatures loaded ({creatures.creatures.Length} enemies/bosses)");
        Assert(treasures.treasures.Length == 30, $"Treasures loaded ({treasures.treasures.Length} treasures)");

        // 3. Damage & Gem Formula Verification
        var constants = GameConstantsData.CreateDefault();
        var lex = new LexState();
        var tilesCat = new List<TileState>
        {
            new TileState { Letter = 'C' },
            new TileState { Letter = 'A' },
            new TileState { Letter = 'T' }
        };
        var evalCat = DamageCalculator.EvaluateWord(tilesCat, dict, constants, lex);
        Assert(evalCat.IsValid && evalCat.FinalDamage == 0.5f, $"CAT deals 0.5 Hearts (got {evalCat.FinalDamage})");

        var tilesQuartz = new List<TileState>
        {
            new TileState { Letter = 'Q', Gem = GemType.Diamond },
            new TileState { Letter = 'A' },
            new TileState { Letter = 'R' },
            new TileState { Letter = 'T' },
            new TileState { Letter = 'Z' }
        };
        var evalQuartz = DamageCalculator.EvaluateWord(tilesQuartz, dict, constants, lex);
        Assert(evalQuartz.IsValid && evalQuartz.UsedQu && evalQuartz.FinalDamage > 4.0f,
            $"Diamond QUARTZ deals heavy damage ({evalQuartz.FinalDamage} Hearts, EffLen={evalQuartz.EffectiveLength}, Gem={evalQuartz.SpawnedGem})");
        Assert(evalQuartz.SpawnedGem == GemType.Emerald, "6-letter QUARTZ spawns Emerald gem");

        // 4. Full Combat Simulation
        var campaign = new CampaignManager(books, creatures, treasures, lex);
        campaign.SelectChapter(0, 0);
        var firstEnemy = campaign.GetCurrentWaveEnemy();
        Assert(firstEnemy != null, $"Book 1 Ch 1 Wave 1 enemy loaded: {firstEnemy?.name} ({firstEnemy?.maxHealth} HP)");

        var battle = new BattleEngine(constants, dict, lex, seed: 42);
        battle.StartEncounter(firstEnemy);
        string bestWord = dict.FindBestWord(battle.Grid.GetAllTiles(), 8);
        Assert(!string.IsNullOrEmpty(bestWord), $"Hint engine found valid word on 4x4 board: {bestWord}");

        // Select tiles for bestWord
        for (int i = 0; i < bestWord.Length; i++)
        {
            char target = bestWord[i];
            if (target == 'Q' && i + 1 < bestWord.Length && bestWord[i + 1] == 'U') i++;
            var tile = battle.Grid.GetAllTiles().Find(t => !t.IsSelected && t.Letter == target);
            battle.Grid.SelectTile(tile.Row, tile.Col);
        }
        var outcome = battle.SubmitCurrentWord();
        Assert(outcome.PlayerActionSucceeded && outcome.DamageDealtToEnemy > 0,
            $"Combat turn succeeded: {outcome.Message}");

        // 5. Potions & Scramble
        var atkPot = battle.UsePotion(PotionType.Attack);
        Assert(atkPot.PlayerActionSucceeded && lex.HasEffect(AilmentType.PowerUp), "Power Up potion applies x2 buff");

        var scramble = battle.ScrambleBoard();
        Assert(scramble.PlayerActionSucceeded, "Scramble succeeded");

        Console.WriteLine($"\nRESULTS: {_passed} passed, {_failed} failed.");
        Environment.Exit(_failed > 0 ? 1 : 0);
    }
}
