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
        Assert(creatures.creatures.Length >= 155, $"Creatures loaded ({creatures.creatures.Length} enemies/bosses)");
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

        // 6. Story Dialogs Database Integrity
        var stories = JsonSerializer.Deserialize<StoryDialogDatabase>(File.ReadAllText(Path.Combine(dataDir, "story_dialogs.json")), jsonOpts);
        Assert(stories != null && stories.dialogs != null && stories.dialogs.Length >= 34, $"Story dialogs loaded ({stories?.dialogs?.Length ?? 0} sequences)");
        Assert(Array.Exists(stories.dialogs, d => d.id == "B0_MAP_INTRO"), "Story contains B0_MAP_INTRO");
        Assert(Array.Exists(stories.dialogs, d => d.id == "LEX_DEFEATED"), "Story contains LEX_DEFEATED");

        // 7. Immune Trait (3-letter words deal 0 damage!)
        var lion = Array.Find(creatures.creatures, c => c.id == "NemeanLion");
        Assert(lion != null && Array.Exists(lion.traits, t => t == "Immune"), "Nemean Lion has Immune trait");
        var lex2 = new LexState();
        var b2 = new BattleEngine(constants, dict, lex2, seed: 100);
        b2.StartEncounter(lion);
        // Put C-A-T on top row
        b2.Grid.GetTile(0, 0).Letter = 'C'; b2.Grid.GetTile(0, 1).Letter = 'A'; b2.Grid.GetTile(0, 2).Letter = 'T';
        b2.Grid.SelectTile(0, 0); b2.Grid.SelectTile(0, 1); b2.Grid.SelectTile(0, 2);
        var immuneOutcome = b2.SubmitCurrentWord();
        Assert(immuneOutcome.PlayerActionSucceeded && immuneOutcome.EnemyBlockedShortWord && immuneOutcome.DamageDealtToEnemy == 0f,
            $"Immune trait blocks 3-letter word CAT (blocked={immuneOutcome.EnemyBlockedShortWord}, dmg={immuneOutcome.DamageDealtToEnemy})");

        // 8. Unique Per-Gem Side Effects (Sapphire Freezes Enemy, Emerald Heals Lex, Ruby Burns Enemy)
        var trojan = Array.Find(creatures.creatures, c => c.id == "TrojanWarrior");
        var lex3 = new LexState { CurrentHealth = 2.0f };
        var b3 = new BattleEngine(constants, dict, lex3, seed: 200);
        b3.StartEncounter(trojan);
        b3.CurrentEnemy.CurrentHealth = 20f;
        b3.Grid.GetTile(0, 0).Letter = 'C'; b3.Grid.GetTile(0, 0).Gem = GemType.Sapphire;
        b3.Grid.GetTile(0, 1).Letter = 'A'; b3.Grid.GetTile(0, 1).Gem = GemType.Emerald;
        b3.Grid.GetTile(0, 2).Letter = 'R'; b3.Grid.GetTile(0, 2).Gem = GemType.Ruby;
        b3.Grid.GetTile(0, 3).Letter = 'T'; b3.Grid.GetTile(0, 3).Gem = GemType.Amethyst;
        for (int c = 0; c < 4; c++) b3.Grid.SelectTile(0, c);
        var gemOut = b3.SubmitCurrentWord();
        Assert(gemOut.EnemySkippedTurnFrozen && gemOut.DamageDealtToLex == 0f, "Sapphire gem froze enemy and skipped enemy attack");
        Assert(lex3.CurrentHealth == 2.5f, $"Emerald gem healed Lex +0.5 HP (HP={lex3.CurrentHealth})");
        Assert(gemOut.EnemyBurnDamageTaken == 0.5f, $"Ruby gem burned enemy for 0.5 HP (burn={gemOut.EnemyBurnDamageTaken})");
        Assert(b3.CurrentEnemy.StatusEffects.Exists(e => e.Type == AilmentType.Weaken), "Amethyst gem weakened enemy");

        // 9. Regenerate Passive Trait
        var circe = Array.Find(creatures.creatures, c => c.id == "Circe");
        var b4 = new BattleEngine(constants, dict, new LexState(), seed: 300);
        b4.StartEncounter(circe);
        float totalRegen = 0f;
        for (int turn = 0; turn < 8 && totalRegen <= 0f; turn++)
        {
            b4.Lex.CurrentHealth = b4.Lex.MaxHealth;
            b4.Grid.ClearSelection();
            b4.Grid.GetTile(0, 0).Letter = 'C'; b4.Grid.GetTile(0, 1).Letter = 'A'; b4.Grid.GetTile(0, 2).Letter = 'T';
            b4.Grid.SelectTile(0, 0); b4.Grid.SelectTile(0, 1); b4.Grid.SelectTile(0, 2);
            var regenOut = b4.SubmitCurrentWord();
            totalRegen += regenOut.EnemyPassiveRegenAmount;
        }
        Assert(totalRegen > 0f, $"Circe Regenerate trait healed +{totalRegen:0.##} HP");

        // 10. StealTileEffect & VowelToConsonantEffect
        var grid5 = new TileGrid(constants, seed: 400);
        grid5.GetTile(0, 0).Gem = GemType.Diamond;
        bool stolen = grid5.StealRandomGem();
        Assert(stolen && grid5.GetTile(0, 0).Gem == GemType.None, "StealRandomGem stripped Diamond from board");
        int vowelsBefore = grid5.GetAllTiles().FindAll(t => TileGrid.IsVowel(t.Letter)).Count;
        bool mutated = grid5.MutateRandomVowelToConsonant();
        int vowelsAfter = grid5.GetAllTiles().FindAll(t => TileGrid.IsVowel(t.Letter)).Count;
        Assert(mutated && vowelsAfter == vowelsBefore - 1, $"VowelToConsonantEffect mutated vowel ({vowelsBefore} -> {vowelsAfter})");

        // 11. Authentic PopCap Episode, Book & Treasure Unlock Progression Rules (Book.lua)
        var completed = new HashSet<string>();
        Assert(campaign.IsBookUnlocked(0, completed), "Book 1 unlocked at start");
        Assert(!campaign.IsBookUnlocked(1, completed), "Book 2 locked before beating Book 1 Ch 10");
        Assert(!campaign.IsBookUnlocked(2, completed), "Book 3 locked before beating Book 2 Ch 10");
        Assert(campaign.IsChapterPlayable(0, 0, completed), "Book 1 Ch 1 playable at start");
        Assert(!campaign.IsChapterUnlocked(0, 1, completed), "Book 1 Ch 2 locked until Ch 1 is completed");
        Assert(!campaign.IsChapterPlayable(0, 1, completed), "Book 1 Ch 2 cannot be played early");
        Assert(!campaign.EquipTreasure(treasures.treasures[0].id), "Locked treasure cannot be equipped before unlocking");

        // Completing Book 1 Ch 1 unlocks Ch 2 and locks Ch 1 against replay (PopCap Book:MouseUp rule)
        completed.Add("0-0");
        Assert(!campaign.IsChapterPlayable(0, 0, completed), "Completed Ch 1 marked done & non-replayable in Adventure");
        Assert(campaign.IsChapterPlayable(0, 1, completed), "Completing Ch 1 unlocks Ch 2");
        Assert(!campaign.IsChapterUnlocked(0, 2, completed), "Ch 3 remains locked until Ch 2 is completed");
        campaign.GetAdventureFrontier(completed, out int fb, out int fc);
        Assert(fb == 0 && fc == 1, $"Adventure frontier advances cleanly to Book 1 Ch 2 (got {fb}-{fc})");

        // Completing Book 1 Ch 10 unlocks Book 2 Ch 1
        for (int c = 1; c < 10; c++) completed.Add($"0-{c}");
        Assert(campaign.IsBookUnlocked(1, completed), "Completing Book 1 Ch 10 unlocks Book 2");
        Assert(campaign.IsChapterPlayable(1, 0, completed), "Book 2 Ch 1 playable after beating Book 1");
        Assert(!campaign.IsBookUnlocked(2, completed), "Book 3 still locked until Book 2 Ch 10 completed");
        campaign.GetAdventureFrontier(completed, out fb, out fc);
        Assert(fb == 1 && fc == 0, $"Adventure frontier advances to Book 2 Ch 1 (got {fb}-{fc})");

        // Unlocked treasure CAN be equipped
        lex.UnlockedTreasures.Add(treasures.treasures[0].id);
        Assert(campaign.EquipTreasure(treasures.treasures[0].id), "Unlocked treasure can be equipped");

        // Authentic PopCap 30-Treasure exact Book/Chapter order & sprite correspondence!
        Assert(treasures.treasures[0].id == "ArtemisBow" && treasures.treasures[0].name == "Bow of Zyx", "Book 1 Ch 1 treasure is Bow of Zyx (treasure_1-1)");
        Assert(treasures.treasures[1].id == "GoldenFleece", "Book 1 Ch 2 treasure is Golden Fleece (treasure_1-2)");
        Assert(treasures.treasures[2].id == "PoseidonsShield", "Book 1 Ch 3 treasure is Poseidon's Shield (treasure_1-3)");
        Assert(treasures.treasures[3].id == "IcarusSandals", "Book 1 Ch 4 treasure is Icarus Sandals (treasure_1-4)");
        Assert(treasures.treasures[4].id == "HephaestusHammer", "Book 1 Ch 5 treasure is Heph's Hammer (treasure_1-5)");
        Assert(treasures.treasures[10].id == "CloakOfShades", "Book 2 Ch 1 treasure is Cloak of Shades (treasure_2-1)");
        Assert(treasures.treasures[29].id == "MagicPen", "Book 3 Ch 10 treasure is The Magic Pen (treasure_3-10)");

        // Themed wordlists (all 8 PopCap lists!) & real PopCap treasure/creature mechanics!
        var wlDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dataDir, "wordlists.json"))).RootElement;
        List<string> ReadList(string k)
        {
            var r = new List<string>();
            foreach (var e in wlDoc.GetProperty(k).EnumerateArray()) r.Add(e.GetString());
            return r;
        }
        var colors = ReadList("colors");
        var metals = ReadList("metals");
        var mammals = ReadList("mammals");
        var ancient = ReadList("ancient");
        var bone = ReadList("bone");
        var fire = ReadList("fire");
        var bigcats = ReadList("bigcats");
        var fruitsandvegs = ReadList("fruitsandvegs");
        dict.LoadThemedWordLists(colors, metals, mammals, ancient, bone, fire, bigcats, fruitsandvegs);
        Assert(dict.IsColorWord("RED") && dict.IsMetalWord("GOLD") && dict.IsMammalWord("LION") && dict.IsBoneWord("SKULL"),
            $"All 8 PopCap wordlists loaded (colors={colors.Count}, metals={metals.Count}, mammals={mammals.Count}, bone={bone.Count}, ancient={ancient.Count})");

        var trLex = new LexState();
        var hammer = treasures.treasures[4]; // Heph's Hammer (+0.5 flat damage)
        trLex.EquippedTreasures.Add(hammer);
        var catTiles2 = new List<TileState>
        {
            new TileState { Letter = 'C', Pips = 1 },
            new TileState { Letter = 'A', Pips = 1 },
            new TileState { Letter = 'T', Pips = 1 }
        };
        var catWithHammer = DamageCalculator.EvaluateWord(catTiles2, dict, constants, trLex);
        Assert(catWithHammer.FinalDamage >= 1.0f, $"Heph's Hammer boosts CAT damage from 0.5 to >= 1.0 (got {catWithHammer.FinalDamage})");

        // 12. Exact 30-Chapter PopCap Enemy & Boss Rosters across Books 1, 2, 3!
        var creatureMap = new Dictionary<string, CreatureData>(StringComparer.OrdinalIgnoreCase);
        foreach (var cr in creatures.creatures) creatureMap[cr.id] = cr;
        string[][] expectedBosses =
        {
            new[] { "Polydamas", "Polyphemus", "Charybdis", "Circe", "Cerberus", "Minotaur", "HydraHead7", "NemeanLion", "Nessus", "Medusa" },
            new[] { "MysteriousAssassin", "Thief12_13_14", "PharoahOfOld", "SphinxRiddle5", "DreadPirateAlRobarts", "MamaRoc", "MirageLex", "CrazyMurray", "Shaitan", "TwistedVizier" },
            new[] { "AngryMob", "EternalWanderer", "Frankenstein", "WolfMan", "TheCreature", "Grim", "FallenWizardHero", "TheMummy", "Dracula", "Codex" }
        };
        int allValidWaves = 0;
        bool allBossesMatch = true;
        for (int b = 0; b < 3; b++)
        {
            for (int c = 0; c < 10; c++)
            {
                var ch = books.books[b].chapters[c];
                Assert(ch.enemies != null && ch.enemies.Length >= 4, $"B{b+1} Ch{c+1} has >=4 waves ({ch.enemies?.Length ?? 0})");
                foreach (var eid in ch.enemies)
                {
                    if (creatureMap.ContainsKey(eid)) allValidWaves++;
                    else allBossesMatch = false;
                }
                string lastId = ch.enemies[ch.enemies.Length - 1];
                creatureMap.TryGetValue(lastId, out var bossData);
                if (lastId != expectedBosses[b][c] || bossData == null || !bossData.isBoss)
                {
                    allBossesMatch = false;
                    Console.WriteLine($"  Mismatch B{b+1} Ch{c+1}: got {lastId} (isBoss={bossData?.isBoss}), expected {expectedBosses[b][c]}");
                }
            }
        }
        Assert(allBossesMatch && allValidWaves >= 165, $"All 30 chapters match exact PopCap bosses & {allValidWaves} valid waves!");

        // 13. Authentic PopCap Sphinx 5-Riddle 10x Instant-Solve Mechanics!
        creatureMap.TryGetValue("SphinxPuzzle", out var sphinx1);
        Assert(sphinx1 != null && sphinx1.pamPath == "images/pam/sphinx1.pam", $"SphinxPuzzle uses authentic sphinx1.pam (got {sphinx1?.pamPath})");
        var skyTiles = new List<TileState>
        {
            new TileState { Letter = 'S', Pips = 1 },
            new TileState { Letter = 'K', Pips = 1 },
            new TileState { Letter = 'Y', Pips = 1 }
        };
        var sphinxEval = DamageCalculator.EvaluateWord(skyTiles, dict, constants, new LexState(), new EnemyState { Data = sphinx1, MaxHealth = 9f, CurrentHealth = 9f });
        Assert(sphinxEval.FinalDamage >= 5.0f && sphinxEval.WasCritical, $"Sphinx Riddle 1 answer 'SKY' deals 10x critical damage (got {sphinxEval.FinalDamage})");

        // 14. Authentic PopCap LexDefaultAttack.luc tiered attack1..attack7 & Enemy multi-attack anim selection!
        Assert(DamageCalculator.SelectLexAttackClip(3, new Random(1)) is "attack1" or "attack2", "3-letter word selects attack1/attack2");
        Assert(DamageCalculator.SelectLexAttackClip(6, new Random(1)) is "attack4" or "attack5", "6-letter word selects attack4/attack5 (Torpedo)");
        Assert(DamageCalculator.SelectLexAttackClip(8, new Random(1)) is "attack5" or "attack6", "8-letter word selects attack5 (Torpedo) / attack6 (Big Bite)");
        Assert(DamageCalculator.SelectLexAttackClip(11, new Random(1)) == "attack7", "11-letter word always selects attack7 (Orbital Meteor Slam!)");
        var medusaC = creatureMap["Medusa"];
        Assert(medusaC.attacks.Length == 4 && medusaC.attacks[2].anim == "attack3", "Medusa attack3 (Petrifying Gaze) carries exact PAM clip anim");

        // 15. Authentic PopCap tile-bar click clears tapped letter & all tiles rightward (back toward left)
        var clearGrid = new TileGrid(constants, 7);
        clearGrid.SetExactLetters("BEDSSFUNRJDYTLIS");
        clearGrid.SelectTile(0, 0); // B
        clearGrid.SelectTile(0, 1); // E
        clearGrid.SelectTile(0, 2); // D
        clearGrid.SelectTile(0, 3); // S
        var removedTail = clearGrid.DeselectFrom(1); // Tap 'E' -> removes E, D, S leaving 'B'
        Assert(removedTail.Count == 3 && clearGrid.GetCurrentWord() == "B", $"DeselectFrom(1) on BEDS cleared E,D,S leaving '{clearGrid.GetCurrentWord()}'");
        var removedAll = clearGrid.DeselectFrom(0); // Tap 'B' -> clears everything
        Assert(removedAll.Count == 1 && clearGrid.SelectedTiles.Count == 0, "DeselectFrom(0) cleared remaining tile");

        Console.WriteLine($"\nRESULTS: {_passed} passed, {_failed} failed.");
        Environment.Exit(_failed > 0 ? 1 : 0);
    }
}
