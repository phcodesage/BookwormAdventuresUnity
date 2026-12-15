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
    private string _savedDone;
    private void PlayerPrefsBackup(bool save)
    {
        if (save)
        {
            foreach (var k in IntKeys) if (PlayerPrefs.HasKey(k)) _saved[k] = PlayerPrefs.GetInt(k);
            _savedDone = PlayerPrefs.GetString("BWA_Completed", null);
            return;
        }
        PlayerPrefs.DeleteAll();
        foreach (var kv in _saved) PlayerPrefs.SetInt(kv.Key, kv.Value);
        if (!string.IsNullOrEmpty(_savedDone)) PlayerPrefs.SetString("BWA_Completed", _savedDone);
        PlayerPrefs.Save();
    }

    private IEnumerator Shot(string name)
    {
        yield return new WaitForEndOfFrame();
        Canvas.ForceUpdateCanvases();
        _cam.Render();
        var prev = RenderTexture.active;
        var small = RenderTexture.GetTemporary(800, 360);
        Graphics.Blit(_rt, small);
        RenderTexture.active = small;
        var tex = new Texture2D(800, 360, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 800, 360), 0, 0);
        File.WriteAllBytes(Path.Combine(_out, name + ".jpg"), tex.EncodeToJPG(80));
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

    private IEnumerator Play() => Environment.GetEnvironmentVariable("BWA_ONLY") == "mini" ? Flat(MiniScript()) : Flat(Script());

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
            M("Begin", Enum.Parse(modeType, name)); yield return Sleep(0.3f);
            var letters = (List<char>)MF("_letters");
            int cols = (int)MF("_cols");
            // find a real word on the board by trying dictionary words as chains
            string found = null; List<int> path = null;
            var words = new List<string>();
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
            M("TimedSubmit"); yield return Sleep(0.3f);
            yield return Shot($"m05_{name}_scored");
            Note($"{name}: score={MF("_score")}");
            // let the timer expire
            MF("_timeLeft").GetType();
            mt.GetField("_timeLeft", F).SetValue(Get("_mini"), 0.05f);
            yield return Sleep(0.4f);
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
