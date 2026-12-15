using System;
using UnityEngine;
using UnityEngine.UI;
using BookwormAdventures.Core;

namespace BookwormAdventures.Unity
{
    /// <summary>
    /// Authentic PopCap Hall of Fame using extracted HOF sprites & sliced tabs:
    /// Adventure (Top 10 Power Words, Lex Power Rating, Boss Achievements), Arena Records, and Mini-Games High Scores.
    /// </summary>
    public class HallOfFameOverlay : MonoBehaviour
    {
        private GameDatabase _db;
        private AudioManager _audio;
        private Font _font;
        private LexState _lex;
        private HallOfFameStats _hof;
        private Func<int> _getCompletedChapters;
        private Action _onClose;
        private Action _onLaunchArena;
        private Action _onLaunchMiniGames;

        private GameObject _root;
        private int _tab = 0; // 0=Adventure, 1=Arena, 2=MiniGames
        private readonly Image[] _tabImgs = new Image[3];
        private Text _leftTitleText, _leftBodyText;
        private Text _rightTitleText, _rightBodyText;
        private Button _actionBtn;
        private Text _actionBtnText;

        public bool IsOpen => _root != null && _root.activeSelf;

        public void Build(Transform parent, GameDatabase db, AudioManager audio, Font font,
            LexState lex, HallOfFameStats hof, Func<int> getCompletedChapters,
            Action onClose, Action onLaunchArena, Action onLaunchMiniGames)
        {
            _db = db; _audio = audio; _font = font; _lex = lex; _hof = hof;
            _getCompletedChapters = getCompletedChapters;
            _onClose = onClose; _onLaunchArena = onLaunchArena; _onLaunchMiniGames = onLaunchMiniGames;

            _root = Panel("HallOfFame", parent, new Color(0.10f, 0.02f, 0.02f));
            Stretch(_root.GetComponent<RectTransform>());

            var wcL = Panel("HOFCurtainL", _root.transform, Color.white, _db.GetSprite("Root/widescreen_left"));
            wcL.GetComponent<Image>().raycastTarget = false;
            Rect(wcL.GetComponent<RectTransform>(), 0f, 0f, 0.28f, 1f);
            var wcR = Panel("HOFCurtainR", _root.transform, Color.white, _db.GetSprite("Root/widescreen_right"));
            wcR.GetComponent<Image>().raycastTarget = false;
            Rect(wcR.GetComponent<RectTransform>(), 0.72f, 0f, 1f, 1f);

            var stage = Panel("HOFStage800x600", _root.transform, Color.white, _db.GetSprite("HOF/background"));
            var stRt = stage.GetComponent<RectTransform>();
            stRt.anchorMin = new Vector2(0.5f, 0f);
            stRt.anchorMax = new Vector2(0.5f, 1f);
            stRt.pivot = new Vector2(0.5f, 0.5f);
            stRt.offsetMin = Vector2.zero;
            stRt.offsetMax = Vector2.zero;
            var arf = stage.AddComponent<AspectRatioFitter>();
            arf.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
            arf.aspectRatio = 800f / 600f;

            // Top bar (PopCap HOF/background.png already has the golden "HALL OF FAME" header baked in!)
            var backBtn = ImgBtn("HOFBack", stage.transform, _db.GetSprite("Sliced/btn_back_normal"), Close);
            Rect(backBtn.GetComponent<RectTransform>(), 0.02f, 0.88f, 0.18f, 0.97f);

            // 3 PopCap Sliced HOF Tabs (`hof_tab_adventure`, `hof_tab_arena`, `hof_tab_minigames`)
            string[] tabSprites = { "hof_tab_adventure", "hof_tab_arena", "hof_tab_minigames" };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var go = Panel($"HOFTab_{i}", stage.transform, Color.white, _db.GetSprite($"Sliced/{tabSprites[i]}_lit"));
                var img = go.GetComponent<Image>();
                img.preserveAspect = true;
                var btn = go.AddComponent<Button>();
                btn.onClick.AddListener(() => SelectTab(idx));
                Rect(go.GetComponent<RectTransform>(), 0.08f + i * 0.28f, 0.77f, 0.35f + i * 0.28f, 0.86f);
                _tabImgs[i] = img;
            }

            // Left & Right Parchment Record Panels
            var leftCard = Panel("HOFLeft", stage.transform, Color.white, _db.GetSprite("Root/dialogbox"));
            Rect(leftCard.GetComponent<RectTransform>(), 0.03f, 0.12f, 0.49f, 0.76f);

            _leftTitleText = Txt("HOFLTitle", leftCard.transform, 16, TextAnchor.MiddleCenter, new Color(0.22f, 0.08f, 0.02f));
            _leftTitleText.fontStyle = FontStyle.Bold;
            Rect(_leftTitleText.rectTransform, 0.16f, 0.80f, 0.84f, 0.94f);

            _leftBodyText = Txt("HOFLBody", leftCard.transform, 13, TextAnchor.UpperLeft, new Color(0.16f, 0.07f, 0.02f));
            _leftBodyText.fontStyle = FontStyle.Bold;
            Rect(_leftBodyText.rectTransform, 0.155f, 0.14f, 0.855f, 0.74f);

            var rightCard = Panel("HOFRight", stage.transform, Color.white, _db.GetSprite("Root/dialogbox"));
            Rect(rightCard.GetComponent<RectTransform>(), 0.51f, 0.12f, 0.97f, 0.76f);

            _rightTitleText = Txt("HOFRTitle", rightCard.transform, 16, TextAnchor.MiddleCenter, new Color(0.22f, 0.08f, 0.02f));
            _rightTitleText.fontStyle = FontStyle.Bold;
            Rect(_rightTitleText.rectTransform, 0.16f, 0.80f, 0.84f, 0.94f);

            _rightBodyText = Txt("HOFRBody", rightCard.transform, 13, TextAnchor.UpperLeft, new Color(0.16f, 0.07f, 0.02f));
            _rightBodyText.fontStyle = FontStyle.Bold;
            Rect(_rightBodyText.rectTransform, 0.155f, 0.14f, 0.855f, 0.74f);

            // Bottom contextual Play Action button
            var actGo = Panel("HOFActionBtn", stage.transform, Color.white, _db.GetSprite("Sliced/dialog_btn_normal"));
            Rect(actGo.GetComponent<RectTransform>(), 0.34f, 0.02f, 0.66f, 0.11f);
            _actionBtn = actGo.AddComponent<Button>();
            _actionBtn.onClick.AddListener(() =>
            {
                _audio.PlaySfx("v_go", 0.9f);
                _root.SetActive(false);
                if (_tab == 1) _onLaunchArena?.Invoke();
                else if (_tab == 2) _onLaunchMiniGames?.Invoke();
                else _onClose?.Invoke();
            });
            _actionBtnText = Txt("ActLbl", actGo.transform, 18, TextAnchor.MiddleCenter, Color.white);
            _actionBtnText.fontStyle = FontStyle.Bold;
            AddOutline(_actionBtnText.gameObject, Color.black);
            Stretch(_actionBtnText.rectTransform);

            _root.SetActive(false);
        }

        public void Open()
        {
            _root.transform.SetAsLastSibling();
            _root.SetActive(true);
            _audio.PlaySfx("v_halloffame", 1.0f);
            SelectTab(_tab);
        }

        public void Close()
        {
            _audio.PlaySfx("click2", 0.8f);
            _root.SetActive(false);
            _onClose?.Invoke();
        }

        public void HideAll() { if (_root != null) _root.SetActive(false); }

        private void SelectTab(int idx)
        {
            _tab = idx;
            _audio.PlaySfx("click1", 0.75f);
            string[] tabSprites = { "hof_tab_adventure", "hof_tab_arena", "hof_tab_minigames" };
            for (int i = 0; i < 3; i++)
                _tabImgs[i].sprite = _db.GetSprite($"Sliced/{tabSprites[i]}_{(i == _tab ? "lit" : "dim")}");

            if (_tab == 0) RenderAdventureTab();
            else if (_tab == 1) RenderArenaTab();
            else RenderMiniGamesTab();
        }

        private void RenderAdventureTab()
        {
            _leftTitleText.text = "TOP 10 POWER WORDS";
            var sb = new System.Text.StringBuilder();
            if (_hof.TopWords.Count == 0)
                sb.AppendLine("No words recorded yet!\n\nSpell words in Adventure or Arena Mode to climb the Top 10!");
            else
            {
                for (int i = 0; i < _hof.TopWords.Count; i++)
                    sb.AppendLine($"{i + 1,2}.  {_hof.TopWords[i].Word,-14}  {_hof.TopWords[i].Damage:0.##} HP");
            }
            _leftBodyText.text = sb.ToString().TrimEnd();

            int chDone = _getCompletedChapters != null ? _getCompletedChapters() : 0;
            int powerRating = _lex.Level * 120 + _hof.TotalEnemiesDefeated * 35 + chDone * 250 + (_hof.TopWords.Count > 0 ? Mathf.RoundToInt(_hof.TopWords[0].Damage * 100) : 0);

            _rightTitleText.text = "LEX POWER & ACHIEVEMENTS";
            string BossCheck(string id, string label) => (_hof.DefeatedCreatureIds.Contains(id) ? "✓ " : "○ ") + label;
            _rightBodyText.text =
                $"LEX POWER RATING:  {powerRating:N0}\n" +
                $"Hero Level: {_lex.Level}   |   XP: {_lex.XP}\n" +
                $"Chapters Cleared: {chDone} / 30\n" +
                $"Longest Word: {(string.IsNullOrEmpty(_hof.LongestWord) ? "—" : _hof.LongestWord)}\n\n" +
                "MAJOR BOSS ACHIEVEMENTS:\n" +
                $"  {BossCheck("Alexander", "Alexander (Ch.1)")}\n" +
                $"  {BossCheck("Medusa", "Medusa (Book 1 Finale)")}\n" +
                $"  {BossCheck("Sphinx", "Sphinx (Book 2 Riddle)")}\n" +
                $"  {BossCheck("Dracula", "Count Dracula (Book 3)")}\n" +
                $"  {BossCheck("Codex", "Evil Codex (Final Boss)")}";
            _actionBtnText.text = "BACK TO MAIN MENU";
        }

        private void RenderArenaTab()
        {
            _leftTitleText.text = "ARENA GAUNTLET RECORDS";
            string bestTime = _hof.ArenaBestTimeSec > 0.1f
                ? $"{Mathf.FloorToInt(_hof.ArenaBestTimeSec / 60f)}m {Mathf.FloorToInt(_hof.ArenaBestTimeSec % 60f):00}s"
                : "Not Cleared Yet";
            _leftBodyText.text =
                $"Best Arena Score:  {_hof.ArenaBestScore:N0}\n\n" +
                $"Best Champion Streak:  {_hof.ArenaBestKills} / 10\n\n" +
                $"Fastest Full Clear:  {bestTime}\n\n" +
                $"Total Gauntlets Won:  {_hof.ArenaClears}";

            _rightTitleText.text = "ARENA RULES & BONUSES";
            _rightBodyText.text =
                "• Battle 10 legendary champions back-to-back against a live countdown clock!\n\n" +
                "• Every enemy defeated adds +18 seconds to your timer and awards speed bonus points.\n\n" +
                "• Long words (5+ letters) forge Gem tiles and multiply your score!";
            _actionBtnText.text = "PLAY ARENA MODE NOW!";
        }

        private void RenderMiniGamesTab()
        {
            _leftTitleText.text = "MINI-GAME HIGH SCORES";
            _leftBodyText.text =
                $"WORD MASTER\n  Best Score:  {_hof.BestWordMaster:N0}\n\n" +
                $"LETTER RIP\n  Best Score:  {_hof.BestLetterRip:N0}\n\n" +
                $"LINK 'N SPELL\n  Best Score:  {_hof.BestLinkNSpell:N0}";

            _rightTitleText.text = "MOXIE'S BONUS PRIZES";
            _rightBodyText.text =
                "Win any of Moxie's 3 Mini-Games to earn real Potions straight into your Adventure Mode inventory!\n\n" +
                "• Word Master: Guess Moxie's secret 5-letter word\n" +
                "• Letter Rip: Beat the clock with big words\n" +
                "• Link 'n Spell: Chain neighboring letters";
            _actionBtnText.text = "PLAY MINI-GAMES NOW!";
        }

        private GameObject Panel(string n, Transform p, Color c, Sprite s = null)
        {
            var go = new GameObject(n); go.transform.SetParent(p, false);
            var img = go.AddComponent<Image>(); img.color = c; if (s != null) img.sprite = s; return go;
        }
        private Text Txt(string n, Transform p, int sz, TextAnchor a, Color c)
        {
            var go = new GameObject(n); go.transform.SetParent(p, false);
            var t = go.AddComponent<Text>(); t.font = _font; t.fontSize = sz; t.alignment = a; t.color = c; return t;
        }
        private Button ImgBtn(string n, Transform p, Sprite s, UnityEngine.Events.UnityAction act)
        {
            var go = Panel(n, p, Color.white, s); go.GetComponent<Image>().preserveAspect = true;
            var b = go.AddComponent<Button>(); b.onClick.AddListener(act); return b;
        }
        private static void AddOutline(GameObject go, Color c) { var o = go.AddComponent<Outline>(); o.effectColor = c; o.effectDistance = new Vector2(1.5f, -1.5f); }
        private static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
        private static void Rect(RectTransform r, float x0, float y0, float x1, float y1) { r.anchorMin = new Vector2(x0, y0); r.anchorMax = new Vector2(x1, y1); r.offsetMin = r.offsetMax = Vector2.zero; }
    }
}
