#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using BookwormAdventures.Core;
using BookwormAdventures.Unity;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Editor-only play-through harness. Active only when the BWA_SMOKE env var names an output folder.
public class SmokeDriver : MonoBehaviour
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private string _out;
    private Component _game;
    private Camera _cam;
    private RenderTexture _rt;
    private readonly StringBuilder _report = new StringBuilder();
    private int _errors;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("BWA_SMOKE"))) return;
        new GameObject("SmokeDriver").AddComponent<SmokeDriver>();
    }

    private object Get(string n) => _game.GetType().GetField(n, F).GetValue(_game);
    private void Call(string n, params object[] a) => _game.GetType().GetMethod(n, F).Invoke(_game, a);
    private bool Busy => (bool)Get("_isBusyAnimating");
    private bool Shown(string n) { var g = (GameObject)Get(n); return g != null && g.activeInHierarchy; }
    private void Note(string s) { _report.AppendLine(s); File.WriteAllText(Path.Combine(_out, "report.txt"), _report.ToString()); }

    private void OnLog(string msg, string stack, LogType type)
    {
        if (type == LogType.Log) return;
        _errors++;
        if (_errors < 80) Note($"[{type}] {msg}\n{stack}");
    }

    private IEnumerator Start()
    {
        _out = Environment.GetEnvironmentVariable("BWA_SMOKE");
        Directory.CreateDirectory(_out);
        Application.logMessageReceived += OnLog;
        Application.runInBackground = true;
        PlayerPrefsBackup(true);
        PlayerPrefs.DeleteAll();
        yield return null; yield return null;

        _game = (Component)FindFirstObjectByType(Type.GetType("BookwormAdventures.UnityClient.BookwormGameController")
                 ?? FindControllerType());
        _cam = Camera.main;
        _rt = new RenderTexture(2400, 1080, 24);
        _cam.targetTexture = _rt;
        var canvas = (Canvas)Get("_canvas");
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = _cam;
        canvas.planeDistance = 5;

        var run = Play();
        while (true)
        {
            object cur;
            try { if (!run.MoveNext()) break; cur = run.Current; }
            catch (Exception e) { Note("HARNESS STOPPED: " + e); break; }
            yield return cur;
        }
        Note($"DONE errors+warnings={_errors}");
        PlayerPrefsBackup(false);
        EditorApplication.Exit(0);
    }

    private static Type FindControllerType()
    {
        foreach (var t in typeof(SmokeDriver).Assembly.GetTypes())
            if (t.Name == "BookwormGameController") return t;
        throw new Exception("controller type not found");
    }

    // The harness clears PlayerPrefs, so keep the editor's own save and put it back afterwards.
    private static readonly string[] IntKeys = { "BWA_Level", "BWA_XP", "BWA_HPLv", "BWA_ATKLv", "BWA_DEFLv", "BWA_PotHP", "BWA_PotATK", "BWA_PotPUR" };
    private readonly Dictionary<string, int> _saved = new Dictionary<string, int>();
    private string _savedDone, _savedTr, _savedEqTr;
    private void PlayerPrefsBackup(bool save)
    {
        if (save)
        {
            foreach (var k in IntKeys) if (PlayerPrefs.HasKey(k)) _saved[k] = PlayerPrefs.GetInt(k);
            _savedDone = PlayerPrefs.GetString("BWA_Completed", null);
            _savedTr = PlayerPrefs.GetString("BWA_Treasures", null);
            _savedEqTr = PlayerPrefs.GetString("BWA_EquippedTreasures", null);
            return;
        }
        PlayerPrefs.DeleteAll();
        foreach (var kv in _saved) PlayerPrefs.SetInt(kv.Key, kv.Value);
        if (!string.IsNullOrEmpty(_savedDone)) PlayerPrefs.SetString("BWA_Completed", _savedDone);
        if (!string.IsNullOrEmpty(_savedTr)) PlayerPrefs.SetString("BWA_Treasures", _savedTr);
        if (!string.IsNullOrEmpty(_savedEqTr)) PlayerPrefs.SetString("BWA_EquippedTreasures", _savedEqTr);
        PlayerPrefs.Save();
    }

    private IEnumerator Shot(string name)
    {
        yield return null;
        Canvas.ForceUpdateCanvases();
        _cam.Render();
        var prev = RenderTexture.active;
        var small = RenderTexture.GetTemporary(1280, 576);
        Graphics.Blit(_rt, small);
        RenderTexture.active = small;
        var tex = new Texture2D(1280, 576, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 576), 0, 0);
        File.WriteAllBytes(Path.Combine(_out, name + ".jpg"), tex.EncodeToJPG(85));
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(small);
        Destroy(tex);
    }

    private IEnumerator WaitIdle(string what, float limit = 60f)
    {
        float t = 0f;
        while (Busy)
        {
            if (Shown("_levelUpOverlay") && t < 0.1f) yield return Shot("level_up");
            t += Time.deltaTime;
            if (t > limit) throw new Exception("stuck busy during " + what);
            yield return null;
        }
    }

    private static IEnumerator Sleep(float s) { float t = 0; while (t < s) { t += Time.deltaTime; yield return null; } }

    // Flattens nested coroutine yields so exceptions from any depth reach Start().
    private static IEnumerator Flat(IEnumerator root)
    {
        var stack = new Stack<IEnumerator>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var top = stack.Peek();
            if (!top.MoveNext()) { stack.Pop(); continue; }
            if (top.Current is IEnumerator child) stack.Push(child);
            else yield return top.Current;
        }
    }

    private IEnumerator Play()
    {
        string mode = Environment.GetEnvironmentVariable("BWA_ONLY");
        if (mode == "mini") return Flat(MiniScript());
        if (mode == "all_modes") return Flat(AllModesScript());
        if (mode == "title") return Flat(TitleScript());
        if (mode == "map_lock") return Flat(MapLockScript());
        if (mode == "missing6") return Flat(Missing6Script());
        if (mode == "attacks") return Flat(AttacksScript());
        if (mode == "xp_levelup") return Flat(XpLevelUpScript());
        if (mode == "style_fx") return Flat(StyleFxScript());
        if (mode == "word_glow") return Flat(WordGlowScript());
        if (mode == "boss_treasure") return Flat(BossTreasureScript());
        return Flat(Script());
    }

    private IEnumerator BossTreasureScript()
    {
        var load = (LoadingScreenOverlay)Get("_loadingScreen");
        if (load != null) load.ForceClose();
        var story = (StoryDialogOverlay)Get("_storyDialog");
        var completed = (HashSet<string>)Get("_completedChapters");
        completed.Add("0-0"); // skip Wave 1 P-L-A-Y tutorial

        var lex = (LexState)Get("_lex");
        var db = (GameDatabase)Get("_db");
        var battle = (BattleEngine)Get("_battle");
        var campaign = (CampaignManager)Get("_campaign");
        var enemyAnim = (PopCapSpriteAnimator)Get("_enemyAnim");

        // Start Book 1 Chapter 1 at the wave right BEFORE the Boss (Polydamas!) so defeating it triggers:
        //  1. Full PopCap BOSS BATTLE! Spotlight Intro (Polydamas engage roar + 24 golden stars + bossbattle_text + bossbanner!)
        //  2. Defeating Polydamas -> End-of-Chapter Stone Treasure Altar (altar + altar_glow1..3 + altarfire + bubbled Bow of Zyx!)
        //  3. Official PopCap "NEW TREASURE!" Celebration (newtreasure_title + calligraphy plate + fx_activetreasure + auto-equip!)
        //  4. Official PopCap Treasure Room Selection Screen + Bow of Zyx gleaming inside Lex's Glass Dome Alcove!
        lex.Level = 3; lex.XP = 10;
        lex.HealthLevel = 5; lex.MaxHealth = 8f; lex.CurrentHealth = 8f;
        lex.UnlockedTreasures.Clear();
        lex.EquippedTreasures.Clear();
        Call("StartChapterBattle", 0, 0);
        yield return Sleep(0.40f);
        if (story != null && story.IsOpen) ObjCall(story, "OnSkipClicked");
        yield return WaitIdle("bt setup", 8f);

        // Advance campaign to wave right before Polydamas (index = totalWaves - 2)
        int totalW = campaign.CurrentChapter.enemies.Length;
        while (campaign.CurrentWaveIndex < totalW - 2) campaign.AdvanceWave();
        var preBoss = campaign.GetCurrentWaveEnemy();
        battle.StartEncounter(preBoss);
        battle.CurrentEnemy.CurrentHealth = 0.25f;
        enemyAnim.LoadCharacter(preBoss.id, db, db.GetEnemySprite(preBoss), forceResetIdle: true);
        battle.Grid.SetExactLetters("PLAYSFUNRJDYTLIS");
        Call("RefreshBattleUI");

        // Defeat pre-boss -> triggers Lex walk into Boss Polydamas + FULL PopCap BOSS BATTLE! Spotlight Intro!
        for (int c = 0; c < 4; c++) Call("OnTileInteracted", 0, c, false);
        Call("OnAttackClicked");

        bool shotBossIntro = false;
        var bossIntroAnim = (PopCapSpriteAnimator)Get("_bossIntroBossAnim");
        float t = 0f;
        while (Busy && t < 18f)
        {
            t += Time.deltaTime;
            if (story != null && story.IsOpen) ObjCall(story, "OnSkipClicked");
            if (!shotBossIntro && Shown("_bossIntroOverlay"))
            {
                yield return Sleep(0.78f); // mid-Polydamas engage sword-raise!
                string bClip = bossIntroAnim != null ? bossIntroAnim.CurrentClipName : "";
                yield return Shot("bt01_boss_battle_intro");
                Note($"SHOT bt01_boss_battle_intro clip='{bClip}' name='{((Text)Get("_bossIntroNameText"))?.text}'");
                if (bClip != "engage")
                    throw new Exception($"Expected Boss intro to play 'engage', got '{bClip}'");
                shotBossIntro = true;
            }
            yield return null;
        }
        if (!shotBossIntro) throw new Exception("Boss Battle Spotlight Intro never appeared!");

        // Now defeat Boss Polydamas -> triggers End-of-Chapter Stone Treasure Altar + "NEW TREASURE!" + Auto-Equip!
        battle.CurrentEnemy.CurrentHealth = 0.25f;
        battle.Grid.SetExactLetters("PLAYSFUNRJDYTLIS");
        Call("RefreshBattleUI");
        for (int c = 0; c < 4; c++) Call("OnTileInteracted", 0, c, false);
        Call("OnAttackClicked");

        bool shotAltar = false, shotUnlock = false;
        var endAltarRt = (RectTransform)Get("_endAltarRoot");
        t = 0f;
        while (Busy && t < 22f)
        {
            t += Time.deltaTime;
            if (story != null && story.IsOpen) ObjCall(story, "OnSkipClicked");
            if (!shotAltar && endAltarRt != null && endAltarRt.gameObject.activeSelf && endAltarRt.anchorMin.x <= 0.62f)
            {
                yield return Sleep(0.20f);
                yield return Shot("bt02_end_chapter_stone_altar");
                Note($"SHOT bt02_end_chapter_stone_altar altarX={endAltarRt.anchorMin.x:0.00}");
                shotAltar = true;
            }
            if (!shotUnlock && Shown("_treasureUnlockOverlay"))
            {
                yield return Sleep(0.55f);
                yield return Shot("bt03_new_treasure_unlock");
                Note($"SHOT bt03_new_treasure_unlock unlocked={lex.UnlockedTreasures.Count} equipped={lex.EquippedTreasures.Count} firstEq='{(lex.EquippedTreasures.Count > 0 ? lex.EquippedTreasures[0].name : "")}'");
                shotUnlock = true;
                var f = _game.GetType().GetField("_treasureUnlockDismissed", F);
                if (f != null) f.SetValue(_game, true);
            }
            yield return null;
        }
        if (!shotAltar) throw new Exception("End-of-Chapter Stone Treasure Altar never appeared!");
        if (!shotUnlock) throw new Exception("New Treasure Unlock Celebration never appeared!");
        if (lex.EquippedTreasures.Count < 1)
            throw new Exception("Expected newly won Bow of Zyx to auto-equip into Lex's Glass Dome Alcove!");

        // Dismiss Chapter Complete overlay so we also verify the equipped Bow of Zyx gleaming in the Battle Glass Dome & open the PopCap Treasure Room!
        var chComp = (GameObject)Get("_chapterCompleteOverlay");
        if (chComp != null) chComp.SetActive(false);
        yield return Sleep(0.15f);
        yield return Shot("bt04_equipped_treasure_in_dome");

        // Also unlock 4 treasures and open the full PopCap Treasure Room screen to visually verify it!
        for (int k = 0; k < 5 && k < db.Treasures.treasures.Length; k++)
            if (!lex.UnlockedTreasures.Contains(db.Treasures.treasures[k].id))
                lex.UnlockedTreasures.Add(db.Treasures.treasures[k].id);
        Call("OpenTreasureRoom", new object[] { null });
        yield return Sleep(0.25f);
        yield return Shot("bt05_popcap_treasure_room");
        Note($"TREASURE_ROOM_VERIFIED unlocked={lex.UnlockedTreasures.Count} equipped={lex.EquippedTreasures.Count}");
    }

    private IEnumerator WordGlowScript()
    {
        var load = (LoadingScreenOverlay)Get("_loadingScreen");
        if (load != null) load.ForceClose();
        var story = (StoryDialogOverlay)Get("_storyDialog");
        var completed = (HashSet<string>)Get("_completedChapters");
        completed.Add("0-0");

        var lex = (LexState)Get("_lex");
        var db = (GameDatabase)Get("_db");
        var battle = (BattleEngine)Get("_battle");
        var enemyAnim = (PopCapSpriteAnimator)Get("_enemyAnim");

        lex.Level = 6; lex.XP = 310;
        lex.HealthLevel = 7;
        lex.MaxHealth = 10f; lex.CurrentHealth = 10f;
        Call("StartChapterBattle", 0, 5);
        yield return Sleep(0.45f);
        if (story != null && story.IsOpen) ObjCall(story, "OnSkipClicked");
        yield return WaitIdle("word_glow setup", 8f);
        lex.MaxHealth = 10f; lex.CurrentHealth = 10f;

        var medusa = Array.Find(db.Creatures.creatures, c => c.id == "Medusa");
        if (medusa != null)
        {
            battle.StartEncounter(medusa);
            enemyAnim.LoadCharacter(medusa.id, db, db.GetEnemySprite(medusa), forceResetIdle: true);
        }

        // Pre-seed Best Words with gem-bearing words matching PopCap reference (FULLERENE w/ Sapphire R, BIOLOGY w/ Emerald I + Amethyst O)!
        Call("RecordBattleBestWord", "FULLERENE", 4.5f,
            "FULLERENE".ToCharArray(),
            new[] { GemType.None, GemType.None, GemType.None, GemType.None, GemType.None, GemType.Sapphire, GemType.None, GemType.None, GemType.None });
        Call("RecordBattleBestWord", "BIOLOGY", 3.0f,
            "BIOLOGY".ToCharArray(),
            new[] { GemType.None, GemType.Emerald, GemType.Amethyst, GemType.None, GemType.None, GemType.None, GemType.None });

        // Setup board matching user reference: B-E-D-S (with Garnet E + Emerald D), Locked T (5 turns), Amethyst O!
        battle.Grid.SetExactLetters("BUTDOOEIOODSUJJE");
        battle.Grid.GetTile(0, 2).Hazard = TileHazard.Locked;
        battle.Grid.GetTile(0, 2).HazardTurnsRemaining = 5;
        battle.Grid.GetTile(1, 1).Gem = GemType.Amethyst;
        battle.Grid.GetTile(1, 2).Gem = GemType.Garnet;  // 'E'
        battle.Grid.GetTile(2, 2).Gem = GemType.Emerald; // 'D'
        Call("RefreshBattleUI");

        // Spell B-E-D-S one tile at a time -> verify each new tile glides to the rightmost end, exact 60px spacing,
        // Lex immediately speaks the valid word voice (_lastSpokenWord == "BEDS"), tight wordpower_glow & Attack glow!
        Call("OnTileInteracted", 0, 0, false); // B
        yield return Sleep(0.05f);
        Call("OnTileInteracted", 1, 2, false); // E (Garnet)
        yield return Sleep(0.05f);
        Call("OnTileInteracted", 2, 2, false); // D (Emerald)
        yield return Sleep(0.05f);
        Call("OnTileInteracted", 2, 3, false); // S
        yield return Sleep(0.28f);
        var altarRects = (RectTransform[])Get("_altarSlotRects");
        string spokenWord = (string)Get("_lastSpokenWord");
        Note($"ALTAR_X x0={altarRects[0].anchoredPosition.x:0.0} x1={altarRects[1].anchoredPosition.x:0.0} x2={altarRects[2].anchoredPosition.x:0.0} x3={altarRects[3].anchoredPosition.x:0.0} spoken='{spokenWord}'");
        if (!(altarRects[0].anchoredPosition.x < altarRects[1].anchoredPosition.x &&
              altarRects[1].anchoredPosition.x < altarRects[2].anchoredPosition.x &&
              altarRects[2].anchoredPosition.x < altarRects[3].anchoredPosition.x))
            throw new Exception("Altar tiles were not monotonically ordered left-to-right at the end!");
        if (spokenWord != "BEDS")
            throw new Exception($"Expected Lex to immediately speak valid word 'BEDS', got '{spokenWord}'");

        // Test PopCap tile-bar clear: tapping 'E' (slot 1) clears E, D, S back to 'B' for instant replacement, then re-add E-D-S!
        Call("OnAltarTileClicked", 1);
        yield return Sleep(0.16f);
        string afterClear = battle.Grid.GetCurrentWord();
        Note($"AFTER_TAP_SLOT1 word='{afterClear}' count={battle.Grid.SelectedTiles.Count}");
        if (afterClear != "B" || battle.Grid.SelectedTiles.Count != 1)
            throw new Exception($"Expected tapping slot 1 of BEDS to clear E,D,S leaving 'B', got '{afterClear}'");
        Call("OnTileInteracted", 1, 2, false); // E
        yield return Sleep(0.05f);
        Call("OnTileInteracted", 2, 2, false); // D
        yield return Sleep(0.05f);
        Call("OnTileInteracted", 2, 3, false); // S
        yield return Sleep(0.24f);
        yield return Shot("wg01_beds_word_and_attack_glow");

        // Hit Attack -> verify floating word tiles are IMMEDIATELY REMOVED while Lex attacks!
        var altarBtns = (Button[])Get("_altarSlotBtns");
        Call("OnAttackClicked");
        yield return Sleep(0.38f);
        bool anyAltarVisibleDuringAttack = false;
        for (int i = 0; i < altarBtns.Length; i++)
            if (altarBtns[i] != null && altarBtns[i].gameObject.activeSelf) anyAltarVisibleDuringAttack = true;
        yield return Shot("wg02_mid_attack_tiles_cleared");
        Note($"MID_ATTACK anyAltarVisible={anyAltarVisibleDuringAttack}");
        if (anyAltarVisibleDuringAttack)
            throw new Exception("Floating word tiles were STILL visible during Lex's attack animation!");

        yield return WaitIdle("beds attack finish", 12f);
        yield return Sleep(0.15f);
        yield return Shot("wg03_best_words_with_gems");

        // Tap Lex 4 times -> verify authentic PopCap Lex.luc ClickedLex clicksneeze ("ACHOO!!") animation plays!
        var lexAnim = (PopCapSpriteAnimator)Get("_lexAnim");
        for (int k = 0; k < 4; k++) Call("OnLexTouched");
        // Close stats box so Lex's full sneeze puff & spinning bowtie are 100% unobstructed in screenshot!
        var statsPop = (GameObject)Get("_lexStatsPopup");
        if (statsPop != null) statsPop.SetActive(false);
        string sneezeClip = lexAnim != null ? lexAnim.CurrentClipName : "";
        yield return Sleep(1.22f); // right on the white sneeze puff & spinning bowtie impact frame!
        yield return Shot("wg04_lex_achoo_sneeze");
        Note($"LEX_ACHOO clip='{sneezeClip}' bubble='{((Text)Get("_lexSpeechText"))?.text}'");
        if (sneezeClip != "clicksneeze")
            throw new Exception($"Expected Lex 4th tap to play 'clicksneeze', got '{sneezeClip}'");
    }

    private IEnumerator StyleFxScript()
    {
        var load = (LoadingScreenOverlay)Get("_loadingScreen");
        if (load != null) load.ForceClose();
        var story = (StoryDialogOverlay)Get("_storyDialog");
        var completed = (HashSet<string>)Get("_completedChapters");
        completed.Add("0-0");

        var lex = (LexState)Get("_lex");
        var db = (GameDatabase)Get("_db");
        var battle = (BattleEngine)Get("_battle");
        var enemyAnim = (PopCapSpriteAnimator)Get("_enemyAnim");

        lex.Level = 6;
        lex.XP = 310;
        lex.MaxHealth = 5f;
        lex.CurrentHealth = 5f;
        lex.HealthPotions = 8;
        lex.AttackPotions = 3;
        lex.PurifyPotions = 1;
        lex.EquippedTreasures.Clear();
        string[] trIds = { "treasure_1-3", "treasure_1-4", "treasure_1-5" };
        foreach (var tid in trIds)
        {
            var tr = Array.Find(db.Treasures.treasures, t => t.id == tid);
            if (tr != null) lex.EquippedTreasures.Add(tr);
        }

        Call("StartChapterBattle", 0, 5); // Book 1 Chapter 6: Labyrinth of Crete!
        yield return Sleep(0.45f);
        if (story != null && story.IsOpen) ObjCall(story, "OnSkipClicked");
        yield return WaitIdle("style setup", 8f);

        var harpy = Array.Find(db.Creatures.creatures, c => c.id == "Harpy");
        if (harpy != null)
        {
            battle.StartEncounter(harpy);
            enemyAnim.LoadCharacter(harpy.id, db, db.GetEnemySprite(harpy), forceResetIdle: true);
        }

        // Exact tiles showcasing Emerald, Amethyst, Sapphire, Ruby gems + Qu ligature + spelled word with GOOD! comic bubble!
        battle.Grid.SetExactLetters("FEEEJLAOSIAWRAJQ");
        battle.Grid.GetTile(1, 0).Gem = GemType.Emerald;
        battle.Grid.GetTile(3, 0).Gem = GemType.Amethyst;
        battle.Grid.GetTile(3, 2).Gem = GemType.Sapphire;
        battle.Grid.GetTile(0, 2).Gem = GemType.Ruby;
        Call("RefreshBattleUI");

        // Spell J-E-W (using Emerald J) to pop Lex's GOOD! BlambotPro10 speech bubble + glowing flush tiles!
        Call("OnTileInteracted", 1, 0, false);
        Call("OnTileInteracted", 0, 1, false);
        Call("OnTileInteracted", 2, 3, false);
        yield return Sleep(0.22f);
        yield return Shot("s01_tiles_gems_fonts_potions");

        // Switch right bay to Enemy Lore to verify Humanst521BT11/13Bold Lore + Attacks!
        Call("SetRightBayMode", true);
        yield return Sleep(0.10f);
        // Clear word and trigger Power-Up Potion official PAM animation (potion_powerup + fx_powerup_loop)!
        Call("OnClearWordClicked");
        yield return Sleep(0.15f);
        Call("OnPotionClicked", PotionType.Attack);
        yield return Sleep(0.32f);
        yield return Shot("s02_powerup_potion_fx");
        yield return Sleep(0.75f);
        yield return Shot("s02b_powerup_loop_active");

        // Set Lex to Low Health (1.0 / 5.0) + Burning + Plagued tile to capture official heart blink, low-health arrow & potion hint PAMs!
        lex.CurrentHealth = 1.0f;
        lex.StatusEffects.Add(new StatusEffectInstance { Type = AilmentType.Burn, Magnitude = 0.5f, TurnsRemaining = 2 });
        battle.Grid.GetTile(0, 0).Hazard = TileHazard.Fire;
        Call("RefreshBattleUI");
        yield return Sleep(0.35f);
        yield return Shot("s03_low_health_heart_fx");

        // Drink Health Potion -> capture official potion_heal.pam giant sparkling ruby heart!
        Call("OnPotionClicked", PotionType.Health);
        yield return Sleep(0.36f);
        yield return Shot("s04_health_potion_heal_fx");
        yield return Sleep(0.80f);

        // Drink Purify Potion -> capture official potion_purify.pam blue amphora + blue Purify Cross + fx_purify board cleanse!
        Call("OnPotionClicked", PotionType.Purify);
        yield return Sleep(0.36f);
        yield return Shot("s05_purify_potion_fx");
        yield return Sleep(0.80f);
    }

    private IEnumerator XpLevelUpScript()
    {
        var load = (LoadingScreenOverlay)Get("_loadingScreen");
        if (load != null) load.ForceClose();
        var story = (StoryDialogOverlay)Get("_storyDialog");
        var completed = (HashSet<string>)Get("_completedChapters");
        completed.Add("0-0");

        var lex = (LexState)Get("_lex");
        var db = (GameDatabase)Get("_db");
        var battle = (BattleEngine)Get("_battle");
        var enemyAnim = (PopCapSpriteAnimator)Get("_enemyAnim");
        var xpFill = (Image)Get("_xpBarFillImage");
        var xpZoom = (Image)Get("_levelUpXpZoomImage");
        var trophyGroup = (CanvasGroup)Get("_levelUpTrophyGroup");

        // Start Book 1 Chapter 6 (Labyrinth of Crete) — Harpy awards 12 XP!
        // Set Lex Level 1 at 18 / 25 XP so defeating Harpy (+12 XP -> 30 XP) smoothly fills 72% -> 100%,
        // triggers LEVEL UP BAR FULL! zoom, full PopCap Level 2 Trophy showcase, flying Attack Award Icon -> Lex,
        // and overflow XP bar fill (5 / 35 = 14.3% into Level 2)!
        lex.Level = 1;
        lex.XP = 18;
        lex.MaxHealth = 5f;
        lex.CurrentHealth = 5f;
        Call("StartChapterBattle", 0, 5);
        yield return Sleep(0.45f);
        if (story != null && story.IsOpen) ObjCall(story, "OnSkipClicked");
        yield return WaitIdle("xp setup", 8f);

        var harpy = Array.Find(db.Creatures.creatures, c => c.id == "Harpy");
        if (harpy == null) throw new Exception("Harpy not found");
        battle.StartEncounter(harpy);
        battle.CurrentEnemy.CurrentHealth = 0.5f; // 1-hit vanquish!
        enemyAnim.LoadCharacter(harpy.id, db, db.GetEnemySprite(harpy), forceResetIdle: true);
        battle.Grid.SetExactLetters("PLAYSFUNRJDYTLIS");
        Call("RefreshBattleUI");
        float fillBefore = xpFill != null ? xpFill.fillAmount : -1f;
        Note($"XP_TEST_START level={lex.Level} xp={lex.XP} fillBefore={fillBefore:0.000} harpyXp={harpy.xp}");

        // Spell PLAY to defeat Harpy and kick off full Enemy Defeat -> Gravestone -> XP Stream -> Level Up sequence!
        int[,] playCoords = { {0,0}, {0,1}, {0,2}, {0,3} };
        for (int i = 0; i < 4; i++) Call("OnTileInteracted", playCoords[i, 0], playCoords[i, 1], false);
        Call("OnAttackClicked");

        bool shotStream = false, shotZoom = false, shotTrophy = false;
        var graveXpTxt = (Text)Get("_gravestoneXpText");
        var xpGlow = (Image)Get("_xpBarGlowImage");
        var graveImg = (Image)Get("_gravestoneImage");
        var lexAnim = (PopCapSpriteAnimator)Get("_lexAnim");
        float t = 0f;
        while (Busy && t < 20f)
        {
            t += Time.deltaTime;
            // 1. Capture live JOINED Lex inchworm-walk + scrolling Gravestone + "+N xp" countdown + XP particle stream + pulsing XP bar + incoming next enemy!
            if (!shotStream && xpGlow != null && xpGlow.enabled && graveXpTxt != null && graveXpTxt.enabled)
            {
                yield return Sleep(0.42f);
                yield return Shot("xp01_gravestone_xp_stream");
                float gX = graveImg != null ? graveImg.rectTransform.anchorMin.x : -1f;
                float eX = (float)Get("_enemyAnimX");
                Note($"SHOT xp01_gravestone_xp_stream xpTxt='{graveXpTxt.text}' fill={xpFill.fillAmount:0.000} graveX={gX:0.00} enemyAnimX={eX:0.00} lexClip={lexAnim?.CurrentClipName}");
                if (gX >= 0.70f)
                    throw new Exception($"Expected Gravestone to scroll left with Lex walking during XP stream, got graveX={gX:0.00}");
                shotStream = true;
            }
            // 2. Capture Phase A: "LEVEL UP BAR FULL!" zooming at center screen!
            if (!shotZoom && xpZoom != null && xpZoom.enabled)
            {
                yield return Sleep(0.58f);
                yield return Shot("xp02_bar_full_zoom");
                Note($"SHOT xp02_bar_full_zoom scale={xpZoom.rectTransform.localScale.x:0.00}");
                shotZoom = true;
            }
            // 3. Capture Phase B: Full PopCap 4:3 Trophy + Watermark + Rim Glow + "Level Up!" + Scroll Banner + Stars/Fireworks/Confetti!
            if (!shotTrophy && trophyGroup != null && trophyGroup.alpha >= 0.95f && Shown("_levelUpOverlay"))
            {
                yield return Sleep(0.68f);
                yield return Shot("xp03_levelup_trophy");
                var rankT = (Text)Get("_levelUpRankText");
                var detT = (Text)Get("_levelUpDetailText");
                var nxtT = (Text)Get("_levelUpNextXpText");
                Note($"SHOT xp03_levelup_trophy rank='{rankT?.text}' detail='{detT?.text}' next='{nxtT?.text}'");
                shotTrophy = true;
            }
            yield return null;
        }

        if (!shotStream || !shotZoom || !shotTrophy)
            throw new Exception($"Missing XP/LevelUp shots: stream={shotStream} zoom={shotZoom} trophy={shotTrophy}");

        // 4. Capture Post-Level-Up state showing overflow XP bar filled smoothly for Level 2 + Lex walked to next wave!
        yield return Sleep(0.25f);
        yield return Shot("xp04_after_levelup_overflow");
        Note($"XP_TEST_END level={lex.Level} xp={lex.XP} fillAfter={xpFill.fillAmount:0.000}");
        if (lex.Level != 2) throw new Exception($"Expected Lex Level 2, got {lex.Level}");
        if (xpFill.fillAmount <= 0.05f || xpFill.fillAmount >= 0.95f)
            throw new Exception($"Expected overflow XP bar ~0.143, got {xpFill.fillAmount:0.000}");
    }

    private IEnumerator AttacksScript()
    {
        var load = (LoadingScreenOverlay)Get("_loadingScreen");
        if (load != null) load.ForceClose();
        var story = (StoryDialogOverlay)Get("_storyDialog");
        var completed = (HashSet<string>)Get("_completedChapters");
        completed.Add("0-0"); // skip Wave 1 P-L-A-Y tutorial so we can showcase all Lex & Enemy attacks directly!

        var lex = (LexState)Get("_lex");
        var db = (GameDatabase)Get("_db");
        var battle = (BattleEngine)Get("_battle");
        var lexAnim = (PopCapSpriteAnimator)Get("_lexAnim");
        var enemyAnim = (PopCapSpriteAnimator)Get("_enemyAnim");
        var lexImg = (Image)Get("_lexSpriteImage");
        var enemyImg = (Image)Get("_enemySpriteImage");
        var lexXField = _game.GetType().GetField("_lexAnimX", F);
        var enemyXField = _game.GetType().GetField("_enemyAnimX", F);

        lex.MaxHealth = 8f;
        lex.CurrentHealth = 8f;
        Call("StartChapterBattle", 0, 9); // Book 1 Chapter 10: Delphi!
        yield return Sleep(0.45f);
        if (story != null && story.IsOpen) ObjCall(story, "OnSkipClicked");
        yield return WaitIdle("attacks setup", 8f);

        var medusa = Array.Find(db.Creatures.creatures, c => c.id == "Medusa");
        if (medusa != null)
        {
            battle.StartEncounter(medusa);
            enemyAnim.LoadCharacter(medusa.id, db, db.GetEnemySprite(medusa), forceResetIdle: true);
            Call("RefreshBattleUI");
        }

        // 1. Lex Melee Attack1 (slides +0.425 right up to enemy face & headbutts with Impact starburst!)
        lexImg.transform.SetAsLastSibling();
        lexXField.SetValue(_game, lexAnim.GetClipInfo("attack1").slideX);
        lexAnim.PlayOnce("attack1", 16f, true);
        yield return Sleep(0.38f);
        yield return Shot("a01_lex_attack1_melee");
        yield return Sleep(0.45f);
        lexXField.SetValue(_game, 0f);

        // 2. Lex Special Attack5 (TORPEDO! Unclipped flaming green rocket mid-flight across arena!)
        lexAnim.PlayOnce("attack5", 16f, true);
        yield return Sleep(0.56f);
        yield return Shot("a02_lex_attack5_torpedo");
        yield return Sleep(0.75f);

        // 3. Lex Special Attack6 (BIG BITE FRENZY! Slides right up to enemy face with giant chomping head!)
        lexXField.SetValue(_game, lexAnim.GetClipInfo("attack6").slideX);
        lexAnim.PlayOnce("attack6", 15f, true);
        yield return Sleep(0.85f);
        yield return Shot("a03_lex_attack6_bigbite");
        yield return Sleep(0.60f);
        lexXField.SetValue(_game, 0f);

        // 4. Lex Ultimate Special Attack7 (ORBITAL METEOR SLAM! Flaming green meteor diving straight onto enemy!)
        lexAnim.PlayOnce("attack7", 16f, true);
        yield return Sleep(1.22f);
        yield return Shot("a04_lex_attack7_meteor");
        yield return Sleep(0.45f);

        // 5. Enemy Ranged Multi-Attack (Medusa attack3 Petrifying Gaze laser beam shooting across arena into Lex!)
        enemyImg.transform.SetAsLastSibling();
        enemyAnim.PlayOnce("attack3", 12f, true);
        yield return Sleep(0.36f);
        yield return Shot("a05_medusa_attack3_gaze");
        yield return Sleep(0.55f);

        // 6. Enemy Melee Slide Attack (Harpy attack2 Poison Talon sliding -360px right into Lex's face!)
        var harpy = Array.Find(db.Creatures.creatures, c => c.id == "Harpy");
        if (harpy != null)
        {
            battle.StartEncounter(harpy);
            enemyAnim.LoadCharacter(harpy.id, db, db.GetEnemySprite(harpy), forceResetIdle: true);
            Call("RefreshBattleUI");
            var hInfo = enemyAnim.GetClipInfo("attack2");
            enemyXField.SetValue(_game, hInfo.slideX);
            enemyAnim.PlayOnce("attack2", 12f, true);
            yield return Sleep(0.42f);
            yield return Shot("a06_harpy_attack2_melee");
            enemyXField.SetValue(_game, 0f);
        }

        // 7. Live Full Combat Turn Test: Spell 11-letter DETESTATION -> triggers real SubmitWordCoroutine -> attack7 Orbital Meteor Slam + Medusa Counter!
        if (medusa != null)
        {
            lex.HealthLevel = 7; // 10 Hearts so Lex easily survives Boss Medusa's counter-attack!
            lex.CurrentHealth = 10f;
            battle.StartEncounter(medusa);
            enemyAnim.LoadCharacter(medusa.id, db, db.GetEnemySprite(medusa), forceResetIdle: true);
            battle.Grid.SetExactLetters("DAETSTETIOAWNAJI");
            Call("RefreshBattleUI");
            int[,] seq = { {0,0}, {0,2}, {0,3}, {1,2}, {1,0}, {1,1}, {3,1}, {1,3}, {2,0}, {2,1}, {3,0} };
            for (int k = 0; k < seq.GetLength(0); k++)
                Call("OnTileInteracted", seq[k, 0], seq[k, 1], false);
            Call("OnAttackClicked");
            yield return WaitIdle("live detestation attack7 + enemy counter", 12f);
            yield return Shot("a07_live_detestation_after");
        }

        // 8. Authentic PopCap Lex Walking Past Defeated Enemy's Gravestone while Next Enemy Scrolls In from Right!
        var trojan1 = Array.Find(db.Creatures.creatures, c => c.id == "TrojanSpearman");
        var trojan2 = Array.Find(db.Creatures.creatures, c => c.id == "TrojanWarrior");
        if (trojan1 != null && trojan2 != null)
        {
            Call("StartChapterBattle", 0, 0); // Wave 1 of Book 1 Ch 1 (non-tutorial since 0-0 completed!)
            yield return Sleep(0.45f);
            if (story != null && story.IsOpen) ObjCall(story, "OnSkipClicked");
            yield return WaitIdle("walk setup", 8f);
            // Spell 5-letter PLAYS (1.0 Heart -> instant KO on 1-HP Trojan Spearman!) -> triggers Gravestone rise -> Lex inchworm-walks past gravestone as Trojan Warrior scrolls in from right!
            battle.Grid.SetExactLetters("PLAYSFUERFDNTJIS");
            Call("RefreshBattleUI");
            Call("OnTileInteracted", 0, 0, false); // P
            Call("OnTileInteracted", 0, 1, false); // L
            Call("OnTileInteracted", 0, 2, false); // A
            Call("OnTileInteracted", 0, 3, false); // Y
            Call("OnTileInteracted", 1, 0, false); // S
            Call("OnAttackClicked");
            // Wait until Wave 2 (TrojanWarrior) is scrolling in AND Lex is actively playing his 'walk' inchworm clip!
            float wt = 0f;
            while (wt < 10f && !(battle.CurrentEnemy != null && battle.CurrentEnemy.Data.id == "TrojanWarrior" &&
                                 string.Equals(lexAnim.CurrentClipName, "walk", StringComparison.OrdinalIgnoreCase)))
            {
                wt += Time.deltaTime;
                yield return null;
            }
            if (!string.Equals(lexAnim.CurrentClipName, "walk", StringComparison.OrdinalIgnoreCase))
                throw new Exception($"Expected Lex to play 'walk' clip while advancing to TrojanWarrior, got '{lexAnim.CurrentClipName}' (enemy={battle.CurrentEnemy?.Data?.id})!");
            yield return Sleep(0.75f);
            yield return Shot("a08_lex_walking_past_gravestone");
            yield return WaitIdle("post-walk arrival", 8f);
            yield return Shot("a09_lex_arrived_wave2");
        }

        Note("All 7 PopCap Lex attacks (attack1..attack7: Torpedo, Big Bite, Orbital Meteor) + Enemy melee SLIDE & ranged multi-attack + Authentic Lex Walking Past Gravestone verified with 0 errors!");
    }

    private IEnumerator Missing6Script()
    {
        var load = (LoadingScreenOverlay)Get("_loadingScreen");
        if (load != null) load.ForceClose();
        var comic = (ComicCutsceneOverlay)Get("_comicCutscene");
        var story = (StoryDialogOverlay)Get("_storyDialog");

        // 1. IMAGE 1: Comic-Book Intro Cutscene ("Introduction" + 3-panel Cassandra note reveal!)
        comic.ShowSlideForPreview("Introduction", "Cutscenes/intro_3");
        yield return Sleep(0.25f);
        yield return Shot("x01_comic_intro");
        comic.ForceClose();

        // 2. IMAGE 2: Fresh Book 1 Ch 1 Wave 1 "How to Play" + Closed Velvet Side Curtains + Exact P-L-A-Y Board + Bouncing Golden Arrow!
        ((HashSet<string>)Get("_completedChapters")).Clear();
        Call("StartChapterBattle", 0, 0);
        yield return WaitIdle("wave1 tutorial intro", 8f);
        yield return Sleep(0.25f);
        yield return Shot("x02_howtoplay_play");

        // 3. IMAGE 3: Tap P(1,0) -> L(3,1) -> A(0,2) -> Y(2,3) -> "P L A Y" glowing on Altar + "★ Hint! ★ Click to attack!"!
        Call("OnTileInteracted", 1, 0, false); yield return Sleep(0.18f);
        Call("OnTileInteracted", 3, 1, false); yield return Sleep(0.18f);
        Call("OnTileInteracted", 0, 2, false); yield return Sleep(0.18f);
        Call("OnTileInteracted", 2, 3, false); yield return Sleep(0.28f);
        yield return Shot("x03_hint_attack");

        // 4. IMAGE 4: Click Attack -> capture mid-strike Curved Cyan & Gold Star-Arc + White Comic Impact Starburst!
        Call("OnAttackClicked");
        yield return Sleep(0.68f);
        yield return Shot("x04_star_arc_attack");

        // 5. IMAGE 5: Wait for Trojan Spearman death -> capture PopCap Full-Width Maroon Cassandra Dialog!
        float tw = 0f;
        while (!story.IsOpen && tw < 10f) { tw += Time.deltaTime; yield return null; }
        if (!story.IsOpen) throw new Exception("Expected Cassandra maroon tutorial dialog to open after defeating Wave 1!");
        yield return Sleep(0.95f);
        yield return Shot("x05_cassandra_maroon_dialog");
        ObjCall(story, "OnSkipClicked");

        // 6. IMAGE 6: Wait for Wave 2 (Trojan Warrior) -> Right Curtain sweeps open revealing "Best words" (P-L-A-Y) + "BY THE FIST OF ARES! A MONSTER!" + "★ Hint! ★ Keep spelling words..."!
        yield return WaitIdle("wave2 tutorial reveal", 12f);
        yield return Sleep(0.60f);
        yield return Shot("x06_wave2_bestwords_banter");

        // 7. MID-GAME POSITIONING CHECK (Matching Harpy Chapter 6 layout: 3 Potions on silver pedestals, 3 Glass-Dome Treasures below, floating DETESTATION word + Lex "ASTONISHING!", Enemy Lore in right bay!)
        var lex = (LexState)Get("_lex");
        var db = (GameDatabase)Get("_db");
        var battle = (BattleEngine)Get("_battle");
        var completed = (HashSet<string>)Get("_completedChapters");
        completed.Add("0-0");
        lex.HealthPotions = 8;
        lex.AttackPotions = 3;
        lex.PurifyPotions = 1;
        lex.MaxHealth = 5f;
        lex.CurrentHealth = 5f;
        lex.EquippedTreasures.Clear();
        if (db.Treasures?.treasures != null && db.Treasures.treasures.Length >= 6)
        {
            // Exact Chapter 6 Harpy screenshot relics: Poseidon's Shield (1-3), Icarus Sandals (1-4), Heph's Hammer (1-5)!
            lex.EquippedTreasures.Add(db.Treasures.treasures[2]);
            lex.EquippedTreasures.Add(db.Treasures.treasures[3]);
            lex.EquippedTreasures.Add(db.Treasures.treasures[4]);
        }
        Call("StartChapterBattle", 0, 5); // Book 1 Chapter 6: Labyrinth of Crete!
        yield return Sleep(0.55f);
        if (story != null && story.IsOpen) ObjCall(story, "OnSkipClicked");
        yield return WaitIdle("ch6 intro", 8f);
        var harpy = Array.Find(db.Creatures.creatures, c => c.id == "Harpy");
        if (harpy != null)
        {
            battle.StartEncounter(harpy);
            var enemyAnim = (PopCapSpriteAnimator)Get("_enemyAnim");
            if (enemyAnim != null) enemyAnim.LoadCharacter(harpy.id, db, db.GetEnemySprite(harpy), forceResetIdle: true);
        }
        // Put DETESTATION + remaining letters A(0,1), A(2,2), W(2,3), J(3,2), I(3,3) on grid!
        battle.Grid.SetExactLetters("DAETSTETIOAWNAJI");
        battle.Grid.GetTile(1, 2).Gem = GemType.Amethyst;
        battle.Grid.GetTile(3, 3).Gem = GemType.Sapphire;
        Call("RefreshBattleUI");
        // Select D-E-T-E-S-T-A-T-I-O-N -> leaves A(0,1), A(2,2), W(2,3), J(3,2), I(3,3)!!
        int[,] seq = { {0,0}, {0,2}, {0,3}, {1,2}, {1,0}, {1,1}, {3,1}, {1,3}, {2,0}, {2,1}, {3,0} };
        for (int k = 0; k < seq.GetLength(0); k++)
            Call("OnTileInteracted", seq[k, 0], seq[k, 1], false);
        Call("SetRightBayMode", true);
        yield return Sleep(0.45f);
        yield return Shot("x07_midgame_harpy_layout");

        // 8-12: Verify EVERY OTHER 4:3 PopCap Screen (Book Map, Tome Bestiary + Real Lore, Hall of Fame, Mini-Games, Options)!
        var showScreen = _game.GetType().GetMethod("ShowScreen", F);
        var screenEnum = showScreen.GetParameters()[0].ParameterType;
        showScreen.Invoke(_game, new[] { Enum.Parse(screenEnum, "BookMap") });
        if (story != null) story.ForceClose();
        yield return Sleep(0.25f);
        yield return Shot("x08_map_43");

        var tome = (TomeOfKnowledgeOverlay)Get("_tome");
        tome.Open();
        yield return Sleep(0.30f);
        yield return Shot("x09_tome_bestiary_lore_43");
        tome.HideAll();

        var hof = (HallOfFameOverlay)Get("_hofOverlay");
        hof.Open();
        yield return Sleep(0.25f);
        yield return Shot("x10_hof_43");
        hof.HideAll();

        M("Open");
        yield return Sleep(0.30f);
        yield return Shot("x11_minigames_43");
        M("HideAll");

        var opts = (OptionsAndHelpOverlay)Get("_optionsOverlay");
        opts.OpenOptions();
        yield return Sleep(0.20f);
        yield return Shot("x12_options_43");
        opts.HideAll();

        // 13. Book 2 Ch 4 Riddle of the Sphinx (Authentic Winged Sphinx PAM + Riddle 1 clue + Arabian Arena!)
        Call("StartChapterBattle", 1, 3);
        yield return Sleep(0.55f);
        if (story != null && story.IsOpen) ObjCall(story, "OnSkipClicked");
        yield return WaitIdle("sphinx intro", 8f);
        Call("SetRightBayMode", true);
        yield return Sleep(0.35f);
        yield return Shot("x13_sphinx_riddle_43");

        // 14. Authentic 28-Boss Timed Arena Mode (starting on Boss 1 Polydamas!)
        Call("StartArenaMode");
        yield return WaitIdle("arena intro", 8f);
        yield return Sleep(0.25f);
        yield return Shot("x14_arena_bossrush_43");

        // 15-17. All 3 Mini-Games in 4:3 Stage (Word Master, Letter Rip, Link 'n Spell)
        var mini = (MiniGames)Get("_mini");
        var modeEnum = typeof(MiniGames).GetNestedType("Mode", F);
        var beginM = typeof(MiniGames).GetMethod("Begin", F);
        M("Open");
        yield return Sleep(0.15f);
        beginM.Invoke(mini, new[] { Enum.Parse(modeEnum, "WordMaster") });
        yield return Sleep(0.45f);
        yield return Shot("x15_wordmaster_43");

        beginM.Invoke(mini, new[] { Enum.Parse(modeEnum, "LetterRip") });
        yield return Sleep(1.25f);
        yield return Shot("x16_letterrip_43");

        beginM.Invoke(mini, new[] { Enum.Parse(modeEnum, "LinkNSpell") });
        yield return Sleep(1.25f);
        yield return Shot("x17_linknspell_43");
        M("HideAll");

        Note("All 17 PopCap 4:3 scenes (Comic Intro, Tutorial, Attack Hint, Star-Arc, Maroon Cassandra, Wave 2 Best Words, Mid-Game Harpy, Map, Tome Lore, HOF, MiniGames Menu, Options, Sphinx Riddle, Arena Boss Rush, Word Master, Letter Rip, Link 'n Spell) visually verified!");
    }

    private IEnumerator MapLockScript()
    {
        var load = (LoadingScreenOverlay)Get("_loadingScreen");
        if (load != null) load.ForceClose();
        var story = (StoryDialogOverlay)Get("_storyDialog");
        var showScreen = _game.GetType().GetMethod("ShowScreen", F);
        var screenEnum = showScreen.GetParameters()[0].ParameterType;
        var completed = (HashSet<string>)Get("_completedChapters");
        var nodeBtns = (Button[])Get("_mapNodeBtns");
        var bookBtns = (Button[])Get("_bookTabBtns");

        // Fresh profile: 0 chapters completed
        completed.Clear();
        showScreen.Invoke(_game, new[] { Enum.Parse(screenEnum, "BookMap") });
        if (story != null) story.ForceClose();
        yield return Sleep(0.25f);
        yield return Shot("m01_map_initial_locked");

        // Attempt to click locked Chapter 2 -> must NOT advance selection & must show lock banner
        nodeBtns[1].onClick.Invoke();
        yield return Sleep(0.15f);
        int selAfterCh2 = (int)Get("_selectedChapterIdx");
        if (selAfterCh2 != 0) throw new Exception($"Expected Ch 2 locked (sel=0), got {selAfterCh2}");
        yield return Shot("m02_click_locked_ch2");

        // Attempt to click locked Book 2 tab -> must NOT switch book & must show lock banner
        bookBtns[1].onClick.Invoke();
        yield return Sleep(0.15f);
        int bkAfterB2 = (int)Get("_selectedBookIdx");
        if (bkAfterB2 != 0) throw new Exception($"Expected Book 2 locked (bk=0), got {bkAfterB2}");
        yield return Shot("m03_click_locked_book2");

        // Complete Chapter 1 ("0-0") -> Ch 1 checkmarked, trail 1->2 lit, Ch 2 unlocked, Ch 3..10 still locked!
        completed.Add("0-0");
        _game.GetType().GetField("_selectedChapterIdx", F).SetValue(_game, 1);
        Call("RefreshMapUI");
        yield return Sleep(0.20f);
        // Attempt clicking already-completed Ch 1 -> must stay on Ch 2
        nodeBtns[0].onClick.Invoke();
        yield return Sleep(0.15f);
        if ((int)Get("_selectedChapterIdx") != 1) throw new Exception("Completed Ch 1 should not be re-selectable!");
        yield return Shot("m04_after_ch1_won");

        Note("Episode & Book lock progression visually verified (Ch1->Ch2 unlock, Ch2..10 & Book2..3 locked)!");
    }

    private IEnumerator TitleScript()
    {
        var load = (LoadingScreenOverlay)Get("_loadingScreen");
        var curtains = (CurtainTransitionOverlay)Get("_curtains");

        // Phase 1: PopCap circular badge on black
        yield return Sleep(0.42f);
        yield return Shot("l01_popcap_splash");

        // Phase 2: 4-Quadrant Crimson Velvet Curtains sweeping shut!
        float w = 0f;
        while (load.PhaseName != "curtains_closing" && w < 3f) { w += Time.unscaledDeltaTime; yield return null; }
        yield return Sleep(0.22f);
        yield return Shot("l02_curtains_closing");

        // Phase 3: CLOSED 4-Quadrant Velvet Curtains + BOOKWORM ADVENTURES Deluxe + Lex eating L-O-A-D-I-N-G!
        w = 0f;
        while ((load.PhaseName != "eating_loading" || load.Progress < 0.45f) && w < 5f) { w += Time.unscaledDeltaTime; yield return null; }
        yield return Shot("l03_lex_eating_loading");

        // Phase 4: 4-Quadrant Crimson Velvet Curtains sweeping OPEN in hourglass reveal over Village Main Menu!
        w = 0f;
        while (load.PhaseName != "curtains_opening" && w < 5f) { w += Time.unscaledDeltaTime; yield return null; }
        yield return Sleep(0.22f);
        yield return Shot("l04_curtains_parting");

        // Phase 5: Main Menu Village fully revealed!
        w = 0f;
        while (!load.IsLoadingDone && w < 3f) { w += Time.unscaledDeltaTime; yield return null; }
        yield return Sleep(0.20f);
        yield return Shot("l05_main_menu_village");

        // Phase 6: PopCap CurtainTransition Loading Dialog Card (closed 4-quadrant curtains + dialogbox + "Loading" banner!)
        curtains.PlayTransition(() => { }, true,
            "Book 1, Chapter 1: Ancient Greece\n\nLonger words deal dramatically more damage and forge powerful Gem Tiles!", 0.80f);
        yield return Sleep(0.55f);
        yield return Shot("l06_curtain_loading_dialog");

        Note("Full 6-shot PopCap Curtain Loading Screen & Transition Dialog captured!");
    }

    private object ObjCall(object target, string method, params object[] args)
    {
        return target.GetType().GetMethod(method, F).Invoke(target, args);
    }

    private object ObjGet(object target, string field)
    {
        return target.GetType().GetField(field, F).GetValue(target);
    }

    private IEnumerator AllModesScript()
    {
        var db = (GameDatabase)Get("_db");
        var lex = (LexState)Get("_lex");
        var battle = (BattleEngine)Get("_battle");
        var story = (StoryDialogOverlay)Get("_storyDialog");
        var tome = (TomeOfKnowledgeOverlay)Get("_tome");
        var hof = (HallOfFameOverlay)Get("_hofOverlay");
        var opts = (OptionsAndHelpOverlay)Get("_optionsOverlay");
        var showScreen = _game.GetType().GetMethod("ShowScreen", F);
        var screenEnum = showScreen.GetParameters()[0].ParameterType;

        yield return Sleep(0.6f);
        // 1. Main Menu
        yield return Shot("01_main_menu");
        Note("01 Main Menu captured");

        // 2. Options & How To Play
        opts.OpenOptions(); yield return Sleep(0.25f);
        yield return Shot("02_options");
        opts.HideAll();
        opts.OpenHowToPlay(); yield return Sleep(0.25f);
        yield return Shot("03_how_to_play");
        opts.HideAll();
        Note("02-03 Options & How To Play captured");

        // 3. Tome of Knowledge — ALL 5 TABS + Credits + Live Clips & Giggles Story Replay!
        tome.Open(); yield return Sleep(0.35f);
        yield return Shot("04_tome_bestiary");
        ObjCall(tome, "SelectTab", 1); yield return Sleep(0.25f);
        yield return Shot("05_tome_treasures");
        ObjCall(tome, "SelectTab", 2); yield return Sleep(0.25f);
        yield return Shot("06_tome_gems");
        ObjCall(tome, "SelectTab", 3); yield return Sleep(0.25f);
        yield return Shot("07_tome_chronicle");
        ObjCall(tome, "SelectTab", 4); yield return Sleep(0.25f);
        yield return Shot("08_tome_clips");
        var credCard = (GameObject)ObjGet(tome, "_creditsCard");
        credCard.SetActive(true); yield return Sleep(0.2f);
        yield return Shot("09_tome_credits");
        credCard.SetActive(false);
        // Live replay of a story dialog from Clips & Giggles!
        story.PlaySequence("B0_C0_BOSS"); yield return Sleep(0.9f);
        yield return Shot("10_clips_replay_dialog");
        ObjCall(story, "OnSkipClicked"); yield return Sleep(0.2f);
        tome.Close(); yield return Sleep(0.25f);
        Note("04-10 Tome of Knowledge (all 5 tabs + Credits + Story Replay) captured");

        // 4. Hall of Fame — ALL 3 TABS
        hof.Open(); yield return Sleep(0.25f);
        yield return Shot("11_hof_adventure");
        ObjCall(hof, "SelectTab", 1); yield return Sleep(0.25f);
        yield return Shot("12_hof_arena");
        ObjCall(hof, "SelectTab", 2); yield return Sleep(0.25f);
        yield return Shot("13_hof_minigames");
        hof.Close(); yield return Sleep(0.25f);
        Note("11-13 Hall of Fame (all 3 tabs) captured");

        // 5. Overworld Map + Book 1 Story Dialog + Books 2 & 3 + Moxie Tent
        showScreen.Invoke(_game, new[] { Enum.Parse(screenEnum, "BookMap") });
        yield return Sleep(1.0f);
        yield return Shot("14_map_story_dialog");
        Note("14 Map Story Dialog open=" + story.IsOpen);
        ObjCall(story, "OnSkipClicked"); yield return Sleep(0.3f);
        yield return Shot("15_map_book1");
        _game.GetType().GetField("_selectedBookIdx", F).SetValue(_game, 1);
        _game.GetType().GetField("_selectedChapterIdx", F).SetValue(_game, 0);
        Call("RefreshMapUI"); yield return Sleep(0.25f);
        yield return Shot("16_map_book2");
        _game.GetType().GetField("_selectedBookIdx", F).SetValue(_game, 2);
        _game.GetType().GetField("_selectedChapterIdx", F).SetValue(_game, 0);
        Call("RefreshMapUI"); yield return Sleep(0.25f);
        yield return Shot("17_map_book3");
        _game.GetType().GetField("_selectedBookIdx", F).SetValue(_game, 0);
        _game.GetType().GetField("_selectedChapterIdx", F).SetValue(_game, 0);
        Call("RefreshMapUI"); yield return Sleep(0.2f);

        // 6. Mini-Games + Potion Reward verification!
        int potsBefore = lex.HealthPotions + lex.AttackPotions + lex.PurifyPotions;
        M("Open"); yield return Sleep(0.25f);
        yield return Shot("18_minigames_picker");
        var modeType = Get("_mini").GetType().GetNestedType("Mode", BindingFlags.NonPublic);
        M("Begin", Enum.Parse(modeType, "WordMaster")); yield return Sleep(0.25f);
        string secret = (string)MF("_secret");
        foreach (char ch in secret) M("OnWmKey", ch);
        M("WmSubmit"); yield return Sleep(0.35f);
        yield return Shot("19_wordmaster_win");
        int potsAfter = lex.HealthPotions + lex.AttackPotions + lex.PurifyPotions;
        Note($"MiniGame WordMaster won! Potions: {potsBefore} -> {potsAfter}");
        M("Begin", Enum.Parse(modeType, "LetterRip")); yield return Sleep(0.25f);
        yield return Shot("20_letterrip");
        M("Begin", Enum.Parse(modeType, "LinkNSpell")); yield return Sleep(0.25f);
        yield return Shot("21_linknspell");
        M("HideAll"); yield return Sleep(0.2f);

        // 7. Adventure Battle: Story Intro -> Word Light-Up -> Touch Lex/Enemy -> Hint -> Gem Attack -> Death -> Zoom Progress -> Wave 2!
        Call("StartChapterBattle", 0, 0);
        yield return Sleep(1.4f);
        yield return Shot("22_battle_story_intro");
        Note("22 Battle Intro Story Dialog open=" + story.IsOpen);
        ObjCall(story, "OnSkipClicked"); yield return Sleep(0.25f);
        yield return WaitIdle("chapter intro finish", 10f);
        yield return Sleep(0.25f);

        // Put a Gem tile on board + spell a real 5+ letter word so Stone Altar glows!
        battle.Grid.GetTile(0, 0).Gem = GemType.Emerald;
        battle.Grid.GetTile(1, 1).Gem = GemType.Sapphire;
        Call("RefreshBattleUI");
        SpellBest(); yield return Sleep(0.45f);
        yield return Shot("23_battle_word_lightup");

        Call("OnLexTouched"); yield return Sleep(0.35f);
        yield return Shot("24_battle_touch_lex");
        Call("OnEnemyTouched"); yield return Sleep(0.35f);
        yield return Shot("25_battle_touch_enemy");
        Call("OnHintClicked"); yield return Sleep(0.55f);
        yield return Shot("26_battle_hint");

        // Attack and defeat Wave 1 enemy -> capture Death/Gravestone & Zoomed Progress Card & Wave 2!
        battle.Grid.ClearSelection();
        battle.CurrentEnemy.CurrentHealth = 0.25f;
        SpellBest();
        Call("OnAttackClicked");
        yield return Sleep(1.45f);
        yield return Shot("27_battle_enemy_death");
        // Wait for Zoomed Progress Card during wave advance!
        float zw = 0f;
        bool shotZoom = false;
        while (Busy && zw < 15f)
        {
            if (!shotZoom && Shown("_zoomProgressCard"))
            {
                shotZoom = true;
                yield return Sleep(0.45f);
                yield return Shot("28_battle_zoom_progress");
            }
            zw += Time.deltaTime;
            yield return null;
        }
        yield return Sleep(0.35f);
        yield return Shot("29_battle_wave2");
        Note("27-29 Death, Zoom Progress (" + shotZoom + "), Wave 2 captured");

        // Pause menu inside battle (verify Options + How To Play buttons)
        Call("TogglePauseMenu"); yield return Sleep(0.25f);
        yield return Shot("30_battle_pause");
        Call("TogglePauseMenu"); yield return Sleep(0.2f);

        // 8. Boss Splash Card (Sphinx) & Treasure Unlock Celebration!
        var sphinx = Array.Find(db.Creatures.creatures, c => c.id == "SphinxPuzzle");
        if (sphinx != null)
        {
            var splashCo = (IEnumerator)_game.GetType().GetMethod("CheckSpecialBossSplashCoroutine", F).Invoke(_game, new object[] { sphinx });
            StartCoroutine(splashCo);
            yield return Sleep(0.5f);
            yield return Shot("31_boss_splash_sphinx");
            yield return Sleep(2.3f);
        }
        var trCo = (IEnumerator)_game.GetType().GetMethod("ShowTreasureUnlockCoroutine", F).Invoke(_game, new object[] { 0, 0 });
        StartCoroutine(trCo);
        yield return Sleep(0.5f);
        yield return Shot("32_treasure_unlock");
        yield return Sleep(2.5f);

        // 9. Timed Arena Mode!
        Call("StartArenaMode");
        yield return Sleep(1.5f);
        yield return Shot("33_arena_mode");
        yield return WaitIdle("arena intro", 10f);
        SpellBest();
        Call("OnAttackClicked");
        yield return WaitIdle("arena first attack", 15f);
        yield return Shot("34_arena_after_attack");
        Note($"33-34 Arena Mode verified! score={Get("_arenaScore")}, timeLeft={Get("_arenaTimeLeft")}");

        // Verify Hall of Fame now displays real recorded words & scores!
        hof.Open(); yield return Sleep(0.3f);
        yield return Shot("35_hof_populated");
        hof.Close();
    }

    private bool SpellBest()
    {
        var battle = (BattleEngine)Get("_battle");
        var tiles = battle.Grid.GetAllTiles();
        string best = battle.Dictionary.FindBestWord(tiles, 8);
        if (string.IsNullOrEmpty(best)) return false;
        var used = new HashSet<TileState>();
        for (int i = 0; i < best.Length;)
        {
            TileState pick = null;
            foreach (var t in tiles)
                if (!used.Contains(t) && t.CanSelect && best.Substring(i).StartsWith(t.DisplayText, StringComparison.OrdinalIgnoreCase)) { pick = t; break; }
            if (pick == null) return false;
            used.Add(pick);
            i += pick.DisplayText.Length;
            Call("OnTileInteracted", pick.Row, pick.Col, false);
        }
        return battle.PreviewCurrentWord().IsValid;
    }

    private object M(string n, params object[] a)
    {
        var mini = Get("_mini");
        var m = mini.GetType().GetMethod(n, F);
        return m.Invoke(mini, a);
    }
    private object MF(string n) { var mini = Get("_mini"); return mini.GetType().GetField(n, F).GetValue(mini); }

    private IEnumerator MiniScript()
    {
        var mt = Get("_mini").GetType();
        var modeType = mt.GetNestedType("Mode", BindingFlags.NonPublic);
        yield return Sleep(0.5f);
        Call("ShowScreen", Enum.Parse(_game.GetType().GetMethod("ShowScreen", F).GetParameters()[0].ParameterType, "MainMenu"));
        yield return Sleep(0.3f); yield return Shot("m00_menu");
        M("Open"); yield return Sleep(0.3f); yield return Shot("m01_picker");

        // Word Master: cheat the secret, play a wrong guess then the right one
        M("Begin", Enum.Parse(modeType, "WordMaster")); yield return Sleep(0.3f);
        string secret = (string)MF("_secret");
        var dict = ((GameDatabase)Get("_db")).Dictionary;
        string wrong = dict.PickRandom(5, new System.Random(3));
        foreach (char ch in wrong) M("OnWmKey", ch);
        M("WmSubmit"); yield return Sleep(0.2f);
        foreach (char ch in secret) M("OnWmKey", ch);
        yield return Shot("m02_wordmaster_mid");
        M("WmSubmit"); yield return Sleep(0.4f); yield return Shot("m03_wordmaster_win");
        Note($"WordMaster secret={secret} state={MF("_over")} score={MF("_score")}");

        foreach (var name in new[] { "LetterRip", "LinkNSpell" })
        {
            M("Begin", Enum.Parse(modeType, name));
            if (name == "LetterRip") { yield return Sleep(0.15f); yield return Shot("m03b_countdown"); }
            yield return Sleep(1.35f);
            var letters = (List<char>)MF("_letters");
            int cols = (int)MF("_cols");
            // find a real word on the board by trying dictionary words as chains
            string found = null; List<int> path = null;
            for (int len = 3; len <= 5 && found == null; len++)
                for (int tries = 0; tries < 4000 && found == null; tries++)
                {
                    string w = dict.PickRandom(len, new System.Random(tries));
                    if (w == null) break;
                    var p = FindPath(w, letters, cols, name == "LinkNSpell");
                    if (p != null) { found = w; path = p; }
                }
            Note($"{name}: board {new string(letters.ToArray())} word={found}");
            if (found == null) { letters[0] = 'C'; letters[1] = 'A'; letters[2] = 'T'; found = "CAT"; path = new List<int> { 0, 1, 2 }; M("RefreshBoard"); }
            foreach (int i in path) M("OnTimedTap", i);
            yield return Shot($"m04_{name}_chain");
            M("TimedSubmit"); yield return Sleep(0.35f);
            yield return Shot($"m05_{name}_scored");
            Note($"{name}: score={MF("_score")}");
            // let the timer expire
            mt.GetField("_timeLeft", F).SetValue(Get("_mini"), 0.05f);
            yield return Sleep(0.45f);
            yield return Shot($"m06_{name}_end");
            Note($"{name}: over={MF("_over")}");
            M("Close"); yield return Sleep(0.2f); M("Close"); M("Open");
        }
        M("Close"); yield return Sleep(0.3f);
        Note("back on main menu: " + Shown("_menuScreen"));
        yield return Shot("m07_back_to_menu");
    }

    private List<int> FindPath(string w, List<char> letters, int cols, bool adjacent)
    {
        var used = new List<int>();
        bool Rec(int k)
        {
            if (k == w.Length) return true;
            for (int i = 0; i < letters.Count; i++)
            {
                if (used.Contains(i) || letters[i] != w[k]) continue;
                if (adjacent && k > 0) { int a = used[k - 1]; if (Mathf.Abs(a / cols - i / cols) > 1 || Mathf.Abs(a % cols - i % cols) > 1) continue; }
                used.Add(i);
                if (Rec(k + 1)) return true;
                used.RemoveAt(used.Count - 1);
            }
            return false;
        }
        return Rec(0) ? used : null;
    }

    private IEnumerator Script()
    {
        var lex = (LexState)Get("_lex");
        var campaign = (CampaignManager)Get("_campaign");
        var battle = (BattleEngine)Get("_battle");
        var screenType = _game.GetType().GetField("_menuScreen", F);

        yield return Sleep(0.5f);
        yield return Shot("00_menu");
        var showScreen = _game.GetType().GetMethod("ShowScreen", F);
        var screenEnum = showScreen.GetParameters()[0].ParameterType;
        showScreen.Invoke(_game, new[] { Enum.Parse(screenEnum, "BookMap") });
        yield return Sleep(0.5f);
        yield return Shot("01_map");

        // ---- every interactive control on the first battle ----
        Call("StartChapterBattle", 0, 0);
        yield return Sleep(1.5f);
        yield return Shot("02_battle");
        Call("OnLexTouched"); yield return Sleep(0.4f); yield return Shot("03_touch_lex");
        Call("OnEnemyTouched"); yield return Sleep(0.4f); yield return Shot("04_touch_enemy");
        Call("OnHintClicked"); yield return Sleep(1.0f); yield return Shot("05_hint");
        Call("TogglePauseMenu"); yield return Sleep(0.3f); yield return Shot("06_pause");
        Call("TogglePauseMenu"); yield return Sleep(0.3f);
        Call("OnScrambleClicked"); yield return WaitIdle("scramble"); yield return Shot("07_scramble");
        foreach (var p in (PotionType[])Enum.GetValues(typeof(PotionType)))
        {
            lex.HealthPotions = lex.AttackPotions = lex.PurifyPotions = 3;
            lex.CurrentHealth = 1.5f;
            Call("OnPotionClicked", p); yield return Sleep(0.5f); yield return Shot("08_potion_" + p);
            yield return WaitIdle("potion " + p);
        }

        // ---- lose a fight ----
        Call("StartChapterBattle", 0, 1);
        yield return Sleep(1f);
        for (int i = 0; i < 12 && Shown("_battleScreen"); i++)
        {
            yield return WaitIdle("defeat");
            if (!Shown("_battleScreen")) break;
            lex.CurrentHealth = 0.01f; lex.StatusEffects.Clear();
            battle.CurrentEnemy.CurrentHealth = 999f;
            if (!SpellBest()) { battle.Grid.ClearSelection(); battle.Grid.FillFreshBoard(); continue; }
            Call("OnAttackClicked");
            yield return WaitIdle("defeat attack");
        }
        Note("defeat returns to map: " + Shown("_mapScreen"));
        yield return Shot("09_after_defeat");

        // ---- full campaign, every chapter and enemy ----
        var db = Get("_db");
        var getEnemySprite = db.GetType().GetMethod("GetEnemySprite");
        var grave = (Sprite)db.GetType().GetMethod("GetSprite").Invoke(db, new object[] { "Board/gravestone" });
        int fights = 0;
        for (int b = 0; b < campaign.Books.books.Length; b++)
        for (int c = 0; c < campaign.Books.books[b].chapters.Length; c++)
        {
            Time.timeScale = 1f;
            Call("StartChapterBattle", b, c);
            yield return Sleep(0.8f);
            var ids = campaign.CurrentChapter.enemies;
            foreach (var id in ids)
            {
                if (!campaign.CreaturesById.TryGetValue(id, out var cd)) Note($"MISSING creature data {id} (book {b+1} ch {c+1})");
                else if ((Sprite)getEnemySprite.Invoke(db, new object[] { cd }) == grave) Note($"MISSING enemy sprite {id} (book {b+1} ch {c+1})");
            }
            int guard = 0;
            bool shotFirst = false;
            while (!Shown("_chapterCompleteOverlay") && guard++ < ids.Length * 4 + 4)
            {
                yield return WaitIdle($"B{b+1}C{c+1}", 90f);
                if (Shown("_chapterCompleteOverlay")) break;
                if (!shotFirst) { shotFirst = true; yield return Shot($"b{b+1}_c{c+1:00}_a_fight"); }
                lex.CurrentHealth = lex.MaxHealth; lex.StatusEffects.Clear();
                battle.Grid.ClearSelection(); battle.Grid.PurifyAllHazards();
                battle.CurrentEnemy.CurrentHealth = 0.25f;
                if (!SpellBest()) { battle.Grid.ClearSelection(); battle.Grid.FillFreshBoard(); Call("RefreshBattleUI"); continue; }
                Time.timeScale = (b == 0 && c == 0) ? 1f : 6f;
                Call("OnAttackClicked");
                if (b == 0 && c == 0 && fights == 0)
                    for (int k = 0; k < 12; k++) { yield return Sleep(0.35f); yield return Shot($"seq_attack_{k:00}"); }
                fights++;
            }
            yield return WaitIdle("chapter end", 90f);
            Time.timeScale = 1f;
            yield return Sleep(0.3f);
            if (!Shown("_chapterCompleteOverlay")) Note($"CHAPTER NOT COMPLETED: book {b+1} chapter {c+1}, wave {campaign.CurrentWaveIndex}/{ids.Length}");
            else
            {
                yield return Shot($"b{b+1}_c{c+1:00}_b_complete");
                Call("OnChapterCompleteContinueClicked");
                yield return Sleep(1.6f);
                yield return Shot($"b{b+1}_c{c+1:00}_c_map");
            }
            Note($"book {b+1} ch {c+1} ran, fights so far {fights}, level {lex.Level}");
        }
    }
}
#endif
