using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BookwormAdventures.Core;
using UnityEngine;
using UnityEngine.UI;

namespace BookwormAdventures.Unity
{
    /// <summary>
    /// 100% Authentic PopCap Moxie's Mini-Games Tent:
    /// - Tent Picker (`miniUI_introbg`, `miniUI_title`, animated Lex & Moxie, 3-state PopCap picker buttons, `bgm_minigame`)
    /// - Word Master (`tentbackground`, `WordMaster/entryboxes`, Gold/Silver/Red metallic tiles, `wordmaster_legend`, Turn 1..5 side tabs)
    /// - Letter Rip (`tentbackground`, `LetterRip/goldfill` & `spellingbox`, vertical alarm-clock `timer_left` + `timer_fillbar`, 3-2-1-GO countdown)
    /// - Link 'n Spell (`tentbackground`, `LinkNSpell/entryboxes`, 5x5 Silver 2x + Gold tile transmutation & Gold Row/Column clear blasts!)
    /// - Full PopCap SFX, voices (`v_three/two/one/go`, `lex_good..astonishing`, `count`, `chaching`, `crowdcheer`), star bursts, & Adventure potion prizes!
    /// </summary>
    public class MiniGames : MonoBehaviour
    {
        private GameDatabase _db;
        private AudioManager _audio;
        private WordDictionary _dict;
        private Font _font;
        private Action _onClose;
        private Func<string, int, bool, string> _onRewardCallback;

        private GameObject _root, _menu, _play;
        private Transform _playHost;
        private System.Random _rng = new System.Random();

        private enum Mode { None, WordMaster, LetterRip, LinkNSpell }
        private Mode _mode;

        // Shared animated characters & HUD
        private PopCapSpriteAnimator _menuLexAnim, _menuMoxieAnim;
        private PopCapSpriteAnimator _playLexAnim, _playMoxieAnim;
        private Text _status, _scoreText, _wordsCountText, _timeText, _wordText;
        private RectTransform _timerFill;
        private Image _timerFillImg;
        private Image _submitBtnImg;
        private Image _feedbackMarkImg;
        private Image _countdownImg;
        private Text _recentWordsText;
        private float _timeLeft, _timeTotal;
        private int _score;
        private int _wordsFound;
        private bool _over;
        private float _lowTimeTick;
        private readonly List<string> _recentWords = new List<string>();

        // Shared letter buttons (Letter Rip & Link 'n Spell)
        private readonly List<Button> _letterBtns = new List<Button>();
        private readonly List<char> _letters = new List<char>();
        private readonly List<int> _chain = new List<int>();
        private readonly List<bool> _goldTiles = new List<bool>();
        private readonly List<bool> _silverTiles = new List<bool>();
        private int _cols, _rows;

        // Word Master (authentic PopCap 5 turns x 5 letters!)
        private string _secret;
        private int _turn;
        private const int WmLen = 5, WmTurns = 5;
        private string _guess = "";
        private Image[,] _wmCells;
        private Text[,] _wmText;
        private readonly Image[] _wmTurnTabs = new Image[WmTurns];
        private readonly Dictionary<char, Image> _wmKeyImgs = new Dictionary<char, Image>();
        private readonly Dictionary<char, int> _wmKeyState = new Dictionary<char, int>(); // 0=unknown, 1=red, 2=silver, 3=gold

        private static readonly string[] LexWordVoices =
        {
            "lex_good", "lex_nice", "lex_verygood", "lex_awesome", "lex_excellent", "lex_fantastic", "lex_astonishing"
        };

        public bool IsOpen => _root != null && _root.activeSelf;
        public string DebugState => $"{_mode} score={_score} over={_over} chain={_chain.Count}";

        public void Build(Transform parent, GameDatabase db, AudioManager audio, Font font, Action onClose, Func<string, int, bool, string> onRewardCallback = null)
        {
            _db = db; _audio = audio; _font = font; _onClose = onClose; _onRewardCallback = onRewardCallback; _dict = db.Dictionary;

            _root = Panel("MiniGamesScreen", parent, new Color(0.10f, 0.02f, 0.02f));
            Stretch(_root.GetComponent<RectTransform>());

            // Official PopCap Widescreen Crimson Velvet Side Curtains flanking the 4:3 (800x600) Mini-Games Stage!
            var wcL = Panel("MiniCurtainL", _root.transform, Color.white, _db.GetSprite("Root/widescreen_left"));
            wcL.GetComponent<Image>().raycastTarget = false;
            Rect(wcL.GetComponent<RectTransform>(), 0f, 0f, 0.28f, 1f);
            var wcR = Panel("MiniCurtainR", _root.transform, Color.white, _db.GetSprite("Root/widescreen_right"));
            wcR.GetComponent<Image>().raycastTarget = false;
            Rect(wcR.GetComponent<RectTransform>(), 0.72f, 0f, 1f, 1f);

            var stage = Panel("MiniStage800x600", _root.transform, Color.black);
            var stRt = stage.GetComponent<RectTransform>();
            stRt.anchorMin = new Vector2(0.5f, 0f);
            stRt.anchorMax = new Vector2(0.5f, 1f);
            stRt.pivot = new Vector2(0.5f, 0.5f);
            stRt.offsetMin = Vector2.zero;
            stRt.offsetMax = Vector2.zero;
            var arf = stage.AddComponent<AspectRatioFitter>();
            arf.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
            arf.aspectRatio = 800f / 600f;

            _root.SetActive(false);

            BuildTentPickerMenu(stage.transform);

            _play = Panel("Play", stage.transform, Color.white, _db.GetSprite("MiniGames/tentbackground"));
            Stretch(_play.GetComponent<RectTransform>());
            _play.SetActive(false);
            _playHost = _play.transform;
        }

        private void BuildTentPickerMenu(Transform stageParent)
        {
            _menu = Panel("TentMenu", stageParent, Color.white, _db.GetSprite("MiniGames/miniUI_introbg"));
            Stretch(_menu.GetComponent<RectTransform>());

            // Top-left authentic PopCap Back button
            var backBtn = ImgBtn("MiniBackBtn", _menu.transform, _db.GetSprite("Sliced/btn_back_normal"), Close);
            Rect(backBtn.GetComponent<RectTransform>(), 0.015f, 0.88f, 0.135f, 0.975f);

            // Animated Lex standing left inside Moxie's tent (tappable!)
            var lexGo = Panel("TentLex", _menu.transform, Color.white, _db.GetLexPose("idle"));
            var lexImg = lexGo.GetComponent<Image>();
            lexImg.preserveAspect = true;
            Rect(lexImg.rectTransform, 0.02f, 0.18f, 0.25f, 0.72f);
            _menuLexAnim = lexGo.AddComponent<PopCapSpriteAnimator>();
            _menuLexAnim.Initialize(lexImg);
            _menuLexAnim.LoadCharacter("Lex", _db, _db.GetLexPose("idle"), forceResetIdle: true);
            var lexBtn = lexGo.AddComponent<Button>();
            lexBtn.transition = Selectable.Transition.None;
            lexBtn.onClick.AddListener(() =>
            {
                _audio.PlaySfx("v_giggle1", 0.9f);
                _menuLexAnim.PlayOnce("victory", 12f, true);
            });

            // Animated Moxie sitting at her crystal ball table on the right (tappable!)
            var moxGo = Panel("TentMoxie", _menu.transform, Color.white, _db.GetSprite("AssembledCharacters/Moxie"));
            var moxImg = moxGo.GetComponent<Image>();
            moxImg.preserveAspect = true;
            Rect(moxImg.rectTransform, 0.73f, 0.16f, 0.98f, 0.80f);
            _menuMoxieAnim = moxGo.AddComponent<PopCapSpriteAnimator>();
            _menuMoxieAnim.Initialize(moxImg);
            _menuMoxieAnim.LoadCharacter("Moxie", _db, _db.GetSprite("AssembledCharacters/Moxie"), forceResetIdle: true);
            var moxBtn = moxGo.AddComponent<Button>();
            moxBtn.transition = Selectable.Transition.None;
            moxBtn.onClick.AddListener(() =>
            {
                _audio.PlaySfx("v_cashmoney", 0.95f);
                _menuMoxieAnim.PlayOnce("attack", 11f, true);
                StartCoroutine(SpawnStarBurst(moxImg.rectTransform.position, 6));
            });

            // Center PopCap Parchment Dialog Card (`layout_minihut.xml`) crowned by `miniUI_title` ("Moxie's Mini-Games")!
            var card = Panel("MiniSelectCard", _menu.transform, Color.white, _db.GetSprite("Root/dialogbox"));
            Rect(card.GetComponent<RectTransform>(), 0.24f, 0.14f, 0.76f, 0.86f);

            var titleBanner = Panel("MiniTitleArt", _menu.transform, Color.white, _db.GetSprite("MiniGames/miniUI_title"));
            titleBanner.GetComponent<Image>().preserveAspect = true;
            titleBanner.GetComponent<Image>().raycastTarget = false;
            Rect(titleBanner.GetComponent<RectTransform>(), 0.27f, 0.72f, 0.73f, 0.985f);

            var welcome = Label(card.transform, "Welcome back, Lex! Choose a mini-game to win Adventure Potions!", 17, new Color(0.28f, 0.08f, 0.02f), 0.14f, 0.65f, 0.86f, 0.77f, outline: false);
            welcome.fontStyle = FontStyle.Bold;

            // 3 Official PopCap Glossy 3-State Mini-Game Buttons!
            BuildMiniGamePickerBtn(card.transform, "PickWordMaster", "mini_btn_wordmaster", 0.17f, 0.49f, 0.83f, 0.64f, () => Begin(Mode.WordMaster));
            BuildMiniGamePickerBtn(card.transform, "PickLetterRip", "mini_btn_letterrip", 0.17f, 0.33f, 0.83f, 0.48f, () => Begin(Mode.LetterRip));
            BuildMiniGamePickerBtn(card.transform, "PickLinkNSpell", "mini_btn_linknspell", 0.17f, 0.17f, 0.83f, 0.32f, () => Begin(Mode.LinkNSpell));

            // Bottom Tent stage prize footer
            var prizeNote = Label(_menu.transform, "Win any Mini-Game to earn Health, Power Up, or Purify Potions for Adventure Mode!", 16, new Color(1f, 0.92f, 0.45f), 0.14f, 0.03f, 0.86f, 0.11f, outline: true);
            prizeNote.fontStyle = FontStyle.Bold;
        }

        private void BuildMiniGamePickerBtn(Transform parent, string name, string prefix, float x0, float y0, float x1, float y1, UnityEngine.Events.UnityAction onClick)
        {
            var sp0 = _db.GetSprite($"Sliced/{prefix}_0");
            var sp1 = _db.GetSprite($"Sliced/{prefix}_1");
            var sp2 = _db.GetSprite($"Sliced/{prefix}_2");
            var go = Panel(name, parent, Color.white, sp0);
            var img = go.GetComponent<Image>();
            img.preserveAspect = true;
            Rect(img.rectTransform, x0, y0, x1, y1);
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            if (sp1 != null && sp2 != null)
            {
                btn.transition = Selectable.Transition.SpriteSwap;
                btn.spriteState = new SpriteState { highlightedSprite = sp1, pressedSprite = sp2, selectedSprite = sp1 };
            }
            btn.onClick.AddListener(onClick);
        }

        public void Open()
        {
            _root.transform.SetAsLastSibling();
            _root.SetActive(true);
            _menu.SetActive(true);
            _play.SetActive(false);
            _mode = Mode.None;
            _audio.PlayBgm("bgm_minigame", 0.40f);
            _audio.PlaySfx("v_minigames", 1f);
            if (_menuLexAnim != null) _menuLexAnim.PlayOnce("victory", 12f, true);
            if (_menuMoxieAnim != null) _menuMoxieAnim.PlayOnce("victory", 11f, true);
        }

        private void HideAll()
        {
            StopAllCoroutines();
            if (_root != null) _root.SetActive(false);
        }

        private void Close()
        {
            StopAllCoroutines();
            _audio.PlaySfx("click2", 0.85f);
            if (_play.activeSelf)
            {
                _play.SetActive(false);
                _menu.SetActive(true);
                _mode = Mode.None;
                _audio.PlayBgm("bgm_minigame", 0.40f);
                return;
            }
            _root.SetActive(false);
            _onClose?.Invoke();
        }

        // ---------------------------------------------------------------- SHARED TENT STAGE SCAFFOLD
        private void Begin(Mode m)
        {
            StopAllCoroutines();
            _audio.PlaySfx("click1", 0.85f);
            _audio.PlayBgm("bgm_minigame", 0.40f);
            _mode = m; _over = false; _score = 0; _wordsFound = 0; _guess = ""; _lowTimeTick = 0f;
            _chain.Clear(); _letters.Clear(); _letterBtns.Clear(); _goldTiles.Clear(); _silverTiles.Clear();
            _recentWords.Clear(); _wmKeyImgs.Clear(); _wmKeyState.Clear();
            for (int i = _playHost.childCount - 1; i >= 0; i--) Destroy(_playHost.GetChild(i).gameObject);

            _menu.SetActive(false);
            _play.SetActive(true);

            // Top-left PopCap Back Button
            var quitBtn = ImgBtn("PlayBackBtn", _playHost, _db.GetSprite("Sliced/btn_back_normal"), Close);
            Rect(quitBtn.GetComponent<RectTransform>(), 0.015f, 0.89f, 0.125f, 0.98f);

            // Top Golden Ribbon Title Graphic (fits inside `tentbackground.png` top golden scroll!)
            string titlePath = m == Mode.WordMaster ? "MiniGames/WordMaster/title_wordmaster"
                : m == Mode.LetterRip ? "MiniGames/LetterRip/title_letterrip"
                : "MiniGames/LinkNSpell/title_linknspell";
            var titleArt = Panel("ModeTitleArt", _playHost, Color.white, _db.GetSprite(titlePath));
            titleArt.GetComponent<Image>().preserveAspect = true;
            titleArt.GetComponent<Image>().raycastTarget = false;
            Rect(titleArt.GetComponent<RectTransform>(), 0.35f, 0.895f, 0.65f, 0.985f);

            // Left Tent Side: Animated Lex + Authentic PopCap Scorebox (`miniUI_scorebox`)!
            var lexGo = Panel("PlayLex", _playHost, Color.white, _db.GetLexPose("idle"));
            var lexImg = lexGo.GetComponent<Image>();
            lexImg.preserveAspect = true;
            Rect(lexImg.rectTransform, 0.02f, 0.34f, 0.21f, 0.78f);
            _playLexAnim = lexGo.AddComponent<PopCapSpriteAnimator>();
            _playLexAnim.Initialize(lexImg);
            _playLexAnim.LoadCharacter("Lex", _db, _db.GetLexPose("idle"), forceResetIdle: true);

            var scoreBox = Panel("ScoreBox", _playHost, Color.white, _db.GetSprite("MiniGames/miniUI_scorebox"));
            Rect(scoreBox.GetComponent<RectTransform>(), 0.02f, 0.725f, 0.195f, 0.885f);

            _scoreText = Label(scoreBox.transform, "0", 20, new Color(0.22f, 0.09f, 0.02f), 0.45f, 0.52f, 0.90f, 0.86f, outline: false);
            _scoreText.fontStyle = FontStyle.Bold;
            _scoreText.alignment = TextAnchor.MiddleRight;

            _wordsCountText = Label(scoreBox.transform, m == Mode.WordMaster ? "1/5" : "0", 20, new Color(0.22f, 0.09f, 0.02f), 0.45f, 0.14f, 0.90f, 0.48f, outline: false);
            _wordsCountText.fontStyle = FontStyle.Bold;
            _wordsCountText.alignment = TextAnchor.MiddleRight;

            // Right Tent Side: Animated Moxie at her crystal ball table!
            var moxGo = Panel("PlayMoxie", _playHost, Color.white, _db.GetSprite("AssembledCharacters/Moxie"));
            var moxImg = moxGo.GetComponent<Image>();
            moxImg.preserveAspect = true;
            Rect(moxImg.rectTransform, 0.76f, 0.48f, 0.99f, 0.95f);
            _playMoxieAnim = moxGo.AddComponent<PopCapSpriteAnimator>();
            _playMoxieAnim.Initialize(moxImg);
            _playMoxieAnim.LoadCharacter("Moxie", _db, _db.GetSprite("AssembledCharacters/Moxie"), forceResetIdle: true);

            // Status bar along lower velvet pedestal
            _status = Label(_playHost, "", 16, new Color(1f, 0.95f, 0.65f), 0.14f, 0.005f, 0.86f, 0.055f, outline: true);
            _status.fontStyle = FontStyle.Bold;

            // Green Check / Red X PopCap Feedback Mark
            var fbGo = Panel("FeedbackMark", _playHost, Color.white, _db.GetSprite("Sliced/mini_check"));
            _feedbackMarkImg = fbGo.GetComponent<Image>();
            _feedbackMarkImg.preserveAspect = true;
            _feedbackMarkImg.raycastTarget = false;
            _feedbackMarkImg.enabled = false;
            Rect(_feedbackMarkImg.rectTransform, 0.68f, 0.22f, 0.76f, 0.34f);

            // 3-2-1-GO Countdown Overlay Image
            var cdGo = Panel("CountdownImg", _playHost, Color.white, _db.GetSprite("Sliced/mini_countdown_0"));
            _countdownImg = cdGo.GetComponent<Image>();
            _countdownImg.preserveAspect = true;
            _countdownImg.raycastTarget = false;
            _countdownImg.enabled = false;
            Rect(_countdownImg.rectTransform, 0.40f, 0.46f, 0.60f, 0.74f);

            if (m == Mode.WordMaster) BeginWordMaster();
            else BeginTimed(m);
        }

        private void Update()
        {
            if (_mode == Mode.None || _over || !_play.activeSelf) return;

            // Hardware keyboard support for Word Master
            if (_mode == Mode.WordMaster)
            {
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) { WmSubmit(); return; }
                if (Input.GetKeyDown(KeyCode.Backspace)) { OnWmBackspace(); return; }
                foreach (char c in Input.inputString)
                {
                    char u = char.ToUpperInvariant(c);
                    if (u >= 'A' && u <= 'Z') OnWmKey(u);
                }
                return;
            }

            // Timed Mini-Games countdown (Letter Rip / Link 'n Spell)
            _timeLeft -= Time.unscaledDeltaTime;
            if (_timeLeft <= 0f) { _timeLeft = 0f; Finish(); return; }

            float pct = Mathf.Clamp01(_timeLeft / _timeTotal);
            if (_timerFill != null) _timerFill.anchorMax = new Vector2(1f, pct);
            if (_timerFillImg != null)
            {
                Color baseC = _timeLeft <= 15f ? new Color(1f, 0.48f, 0.14f) : new Color(0.98f, 0.80f, 0.16f);
                _timerFillImg.color = _timeLeft <= 10f ? Color.Lerp(baseC, new Color(1f, 0.18f, 0.12f), 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 12f)) : baseC;
            }
            if (_timeText != null) _timeText.text = $"{Mathf.CeilToInt(_timeLeft)}";

            if (_timeLeft <= 10f)
            {
                _lowTimeTick -= Time.unscaledDeltaTime;
                if (_lowTimeTick <= 0f)
                {
                    _lowTimeTick = 1.0f;
                    _audio.PlaySfx("count", 0.55f);
                }
            }
        }

        private void Finish()
        {
            if (_over) return;
            _over = true;
            bool good = _mode == Mode.WordMaster ? _score > 0 : _score >= 40;
            string rewardLine = _onRewardCallback != null ? _onRewardCallback(_mode.ToString(), _score, good) : "";

            if (good)
            {
                _audio.PlayBgm("bgm_win_level", 0.42f);
                _audio.PlaySfx("crowdcheer", 0.95f);
                _audio.PlaySfx("chaching", 0.95f);
                _audio.PlaySfx("firework1", 0.85f);
                if (_playLexAnim != null) _playLexAnim.PlayOnce("victory", 12f, true);
                if (_playMoxieAnim != null) _playMoxieAnim.PlayOnce("victory", 11f, true);
                StartCoroutine(SpawnStarBurst(new Vector3(Screen.width * 0.5f, Screen.height * 0.55f, 0f), 14));
            }
            else
            {
                _audio.PlaySfx("buzzer", 0.9f);
                if (_playLexAnim != null) _playLexAnim.PlayOnce("flinch", 12f, true);
            }

            // Authentic PopCap Result Parchment Dialog Card!
            var dim = Panel("ResultOverlay", _playHost, new Color(0f, 0f, 0f, 0.72f));
            Stretch(dim.GetComponent<RectTransform>());

            var card = Panel("ResultCard", dim.transform, Color.white, _db.GetSprite("Root/dialogbox"));
            Rect(card.GetComponent<RectTransform>(), 0.21f, 0.10f, 0.79f, 0.90f);

            string bannerPath = good ? "MiniGames/banner_welldone" : (_mode == Mode.WordMaster ? "MiniGames/banner_nicetry" : "MiniGames/miniUI_gameover");
            var banner = Panel("ResultBanner", dim.transform, Color.white, _db.GetSprite(bannerPath));
            banner.GetComponent<Image>().preserveAspect = true;
            banner.GetComponent<Image>().raycastTarget = false;
            Rect(banner.GetComponent<RectTransform>(), 0.26f, 0.74f, 0.74f, 0.94f);

            // Winnings ribbon & potion icon if prize won!
            if (good)
            {
                var winRib = Panel("WinningsRib", card.transform, Color.white, _db.GetSprite("MiniGames/banner_winnings"));
                winRib.GetComponent<Image>().preserveAspect = true;
                Rect(winRib.GetComponent<RectTransform>(), 0.24f, 0.62f, 0.76f, 0.74f);

                string potSprite = rewardLine.Contains("Power") ? "Sliced/potion_attack"
                    : rewardLine.Contains("Purify") ? "Sliced/potion_purify"
                    : "Sliced/potion_health";
                var potIc = Panel("PrizePotion", card.transform, Color.white, _db.GetSprite(potSprite));
                potIc.GetComponent<Image>().preserveAspect = true;
                Rect(potIc.GetComponent<RectTransform>(), 0.42f, 0.44f, 0.58f, 0.62f);
            }

            string extra = _mode == Mode.WordMaster && !good ? $"\nMystery Word: {_secret}" : "";
            string detail = $"Final Score: {_score:N0}   |   Words: {_wordsFound}{extra}";
            if (!string.IsNullOrEmpty(rewardLine)) detail += $"\n{rewardLine}";

            var body = Label(card.transform, detail, 19, new Color(0.20f, 0.08f, 0.02f), 0.14f, 0.27f, 0.86f, good ? 0.45f : 0.70f, outline: false);
            body.fontStyle = FontStyle.Bold;

            var btnSp = _db.GetSprite("Sliced/dialog_btn_normal");
            var againBtn = StyledBtn("PlayAgainBtn", card.transform, "PLAY AGAIN", () => Begin(_mode), btnSp, new Color(0.18f, 0.55f, 0.24f), 18);
            Rect(againBtn.GetComponent<RectTransform>(), 0.16f, 0.14f, 0.48f, 0.25f);

            var menuBtn = StyledBtn("TentMenuBtn", card.transform, "TENT MENU", Close, btnSp, new Color(0.58f, 0.20f, 0.14f), 18);
            Rect(menuBtn.GetComponent<RectTransform>(), 0.52f, 0.14f, 0.84f, 0.25f);
        }

        // ================================================================ 1. WORD MASTER (AUTHENTIC 5x5 POPCAP)
        private void BeginWordMaster()
        {
            _secret = _dict.PickRandom(WmLen, _rng) ?? "WORLD";
            _turn = 0;
            _scoreText.text = "0";
            _wordsCountText.text = $"1/{WmTurns}";
            _status.text = "Spell a 5-letter word! Gold = right spot • Silver = wrong spot • Red = not in word";

            // Center 5x5 Wooden Entry Box Grid (`MiniGames/WordMaster/entryboxes`) inside Tent Center Frame!
            var boardFrame = Panel("WmEntryBoxes", _playHost, Color.white, _db.GetSprite("MiniGames/WordMaster/entryboxes"));
            Rect(boardFrame.GetComponent<RectTransform>(), 0.305f, 0.355f, 0.695f, 0.865f);

            // Left Turn Tabs (`label_turns` + 5 PopCap `tab_left_lit/dark` + `mini_turn_1..5`)!
            var turnsLbl = Panel("LabelTurns", _playHost, Color.white, _db.GetSprite("MiniGames/WordMaster/label_turns"));
            turnsLbl.GetComponent<Image>().preserveAspect = true;
            Rect(turnsLbl.GetComponent<RectTransform>(), 0.242f, 0.865f, 0.302f, 0.905f);

            for (int r = 0; r < WmTurns; r++)
            {
                float y1 = 0.865f - r * (0.51f / WmTurns);
                float y0 = y1 - (0.51f / WmTurns);
                var tabGo = Panel($"TurnTab_{r}", _playHost, Color.white, _db.GetSprite(r == 0 ? "MiniGames/WordMaster/tab_left_lit" : "MiniGames/WordMaster/tab_left_dark"));
                var tImg = tabGo.GetComponent<Image>();
                tImg.preserveAspect = true;
                Rect(tImg.rectTransform, 0.252f, y0 + 0.006f, 0.305f, y1 - 0.006f);
                _wmTurnTabs[r] = tImg;

                var numGo = Panel($"TurnNum_{r}", tabGo.transform, Color.white, _db.GetSprite($"Sliced/mini_turn_{r + 1}"));
                numGo.GetComponent<Image>().preserveAspect = true;
                Rect(numGo.GetComponent<RectTransform>(), 0.16f, 0.16f, 0.84f, 0.84f);
            }

            // Right Side: Authentic PopCap Word Master Legend Card (`wordmaster_legend`)!
            var legend = Panel("WmLegend", _playHost, Color.white, _db.GetSprite("MiniGames/WordMaster/wordmaster_legend"));
            legend.GetComponent<Image>().preserveAspect = true;
            Rect(legend.GetComponent<RectTransform>(), 0.72f, 0.31f, 0.98f, 0.52f);

            // 5x5 Tile Slots inside `entryboxes.png`
            _wmCells = new Image[WmTurns, WmLen];
            _wmText = new Text[WmTurns, WmLen];
            for (int r = 0; r < WmTurns; r++)
            {
                for (int c = 0; c < WmLen; c++)
                {
                    float x0 = 0.025f + c * 0.193f;
                    float y1 = 0.975f - r * 0.196f;
                    var cell = Panel($"Cell_{r}_{c}", boardFrame.transform, new Color(1f, 1f, 1f, 0f));
                    Rect(cell.GetComponent<RectTransform>(), x0, y1 - 0.178f, x0 + 0.178f, y1);
                    _wmCells[r, c] = cell.GetComponent<Image>();
                    _wmText[r, c] = Label(cell.transform, "", 28, new Color(0.16f, 0.07f, 0.02f), 0f, 0f, 1f, 1f, outline: false);
                    _wmText[r, c].fontStyle = FontStyle.Bold;
                }
            }

            // Lower Velvet Stage: PopCap Stone Tile QWERTY Keyboard + Official Submit! & Delete Buttons
            BuildWmKeyboard(0.05f, 0.07f, 0.73f, 0.305f);

            var subBtn = BuildPopCapSubmitButton(_playHost, 0.75f, 0.185f, 0.96f, 0.285f, WmSubmit);
            _submitBtnImg = subBtn.GetComponent<Image>();

            var delBtn = StyledBtn("WmDelBtn", _playHost, "DELETE", OnWmBackspace, _db.GetSprite("Sliced/dialog_btn_normal"), new Color(0.62f, 0.20f, 0.14f), 17);
            Rect(delBtn.GetComponent<RectTransform>(), 0.75f, 0.08f, 0.96f, 0.17f);
            UpdateWmSubmitVisual();
        }

        private void BuildWmKeyboard(float x0, float y0, float x1, float y1)
        {
            string[] rows = { "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM" };
            var tileSp = _db.GetSprite("Sliced/tile_basic_normal");
            float rh = (y1 - y0) / 3f;
            for (int r = 0; r < 3; r++)
            {
                float rw = (x1 - x0) / 10f;
                float off = x0 + (10 - rows[r].Length) * rw * 0.5f;
                for (int i = 0; i < rows[r].Length; i++)
                {
                    char ch = rows[r][i];
                    var go = Panel($"Key_{ch}", _playHost, Color.white, tileSp);
                    Rect(go.GetComponent<RectTransform>(), off + i * rw + 0.003f, y1 - (r + 1) * rh + 0.006f, off + (i + 1) * rw - 0.003f, y1 - r * rh - 0.006f);
                    var b = go.AddComponent<Button>();
                    b.onClick.AddListener(() => OnWmKey(ch));
                    var t = Label(go.transform, ch.ToString(), 22, new Color(0.18f, 0.09f, 0.03f), 0f, 0f, 1f, 1f, outline: false);
                    t.fontStyle = FontStyle.Bold;
                    _wmKeyImgs[ch] = go.GetComponent<Image>();
                    _wmKeyState[ch] = 0;
                }
            }
        }

        private void OnWmKey(char c)
        {
            if (_over || _guess.Length >= WmLen) return;
            _audio.PlaySfxPitched("tile_select", 0.92f + _guess.Length * 0.07f, 0.8f);
            _guess += c;
            WmShow();
        }

        private void OnWmBackspace()
        {
            if (_over || _guess.Length == 0) return;
            _audio.PlaySfx("click2", 0.7f);
            _guess = _guess.Substring(0, _guess.Length - 1);
            WmShow();
        }

        private void WmShow()
        {
            var stoneSp = _db.GetSprite("Sliced/tile_basic_normal");
            for (int c = 0; c < WmLen; c++)
            {
                bool has = c < _guess.Length;
                _wmText[_turn, c].text = has ? _guess[c].ToString() : "";
                _wmCells[_turn, c].sprite = has ? stoneSp : null;
                _wmCells[_turn, c].color = has ? Color.white : new Color(1f, 1f, 1f, 0f);
            }
            UpdateWmSubmitVisual();
        }

        private void UpdateWmSubmitVisual()
        {
            if (_submitBtnImg == null) return;
            bool valid = _guess.Length == WmLen && _dict.IsValidWord(_guess);
            _submitBtnImg.sprite = _db.GetSprite(valid ? "Sliced/mini_submit_0" : "Sliced/mini_submit_3");
        }

        private void WmSubmit()
        {
            if (_over) return;
            if (_guess.Length != WmLen || !_dict.IsValidWord(_guess))
            {
                _audio.PlaySfx("buzzer", 0.8f);
                StartCoroutine(FlashFeedbackMark(false));
                if (_playLexAnim != null) _playLexAnim.PlayOnce("flinch", 12f, true);
                _status.text = _guess.Length != WmLen ? "Spell all 5 letters first!" : $"'{_guess}' is not in the dictionary!";
                return;
            }

            var used = new bool[WmLen];
            var res = new int[WmLen]; // 2=gold (exact), 1=silver (wrong spot), 0=red (absent)
            for (int i = 0; i < WmLen; i++) if (_guess[i] == _secret[i]) { res[i] = 2; used[i] = true; }
            for (int i = 0; i < WmLen; i++)
            {
                if (res[i] == 2) continue;
                for (int j = 0; j < WmLen; j++) if (!used[j] && _guess[i] == _secret[j]) { res[i] = 1; used[j] = true; break; }
            }

            var spGold = _db.GetSprite("Sliced/mini_tile_gold_0");
            var spSilver = _db.GetSprite("Sliced/mini_tile_silver_0");
            var spRed = _db.GetSprite("Sliced/mini_tile_red_0");
            int exactHits = 0;

            for (int i = 0; i < WmLen; i++)
            {
                _wmCells[_turn, i].sprite = res[i] == 2 ? spGold : (res[i] == 1 ? spSilver : spRed);
                _wmCells[_turn, i].color = Color.white;
                _wmText[_turn, i].color = res[i] == 0 ? Color.white : new Color(0.16f, 0.07f, 0.02f);
                if (res[i] == 2) exactHits++;

                // Tint keyboard key with best discovered state (Gold > Silver > Red)
                char ch = _guess[i];
                int newSt = res[i] == 2 ? 3 : (res[i] == 1 ? 2 : 1);
                if (_wmKeyState.TryGetValue(ch, out int oldSt) && newSt > oldSt)
                {
                    _wmKeyState[ch] = newSt;
                    if (_wmKeyImgs.TryGetValue(ch, out var kImg))
                    {
                        kImg.sprite = newSt == 3 ? spGold : (newSt == 2 ? spSilver : spRed);
                        var kTxt = kImg.GetComponentInChildren<Text>();
                        if (kTxt != null) kTxt.color = newSt == 1 ? Color.white : new Color(0.16f, 0.07f, 0.02f);
                    }
                }
            }

            _wordsFound++;
            if (_guess == _secret)
            {
                _score = (WmTurns - _turn) * 50 + 50;
                _scoreText.text = _score.ToString();
                _wordsCountText.text = $"{_turn + 1}/{WmTurns}";
                StartCoroutine(FlashFeedbackMark(true));
                _audio.PlaySfx(LexWordVoices[Mathf.Clamp(WmTurns - _turn + 1, 0, LexWordVoices.Length - 1)], 1f);
                Finish();
                return;
            }

            _turn++;
            _guess = "";
            if (_turn >= WmTurns)
            {
                _score = 0;
                _status.text = $"Out of turns! The mystery word was {_secret}.";
                Finish();
                return;
            }

            for (int r = 0; r < WmTurns; r++)
                _wmTurnTabs[r].sprite = _db.GetSprite(r == _turn ? "MiniGames/WordMaster/tab_left_lit" : "MiniGames/WordMaster/tab_left_dark");

            _wordsCountText.text = $"{_turn + 1}/{WmTurns}";
            _status.text = exactHits > 0 ? $"Close! {exactHits} Gold match{(exactHits > 1 ? "es" : "")} — keep guessing!" : "Keep trying — watch the Silver & Gold clues!";
            _audio.PlaySfx(exactHits > 0 ? "gemspawn" : "click2", 0.85f);
            if (exactHits > 0 && _playMoxieAnim != null) _playMoxieAnim.PlayOnce("attack", 11f, true);
            UpdateWmSubmitVisual();
        }

        // ================================================================ 2 & 3. LETTER RIP + LINK 'N SPELL
        private void BeginTimed(Mode m)
        {
            _timeTotal = _timeLeft = m == Mode.LetterRip ? 60f : 75f;
            _cols = m == Mode.LetterRip ? 4 : 5;
            _rows = m == Mode.LetterRip ? 3 : 5;

            // Left Vertical Golden Alarm-Clock Timer Column (`timer_left` + `timer_fillbar` + `label_time`)!
            var timeLbl = Panel("LabelTime", _playHost, Color.white, _db.GetSprite("MiniGames/label_time"));
            timeLbl.GetComponent<Image>().preserveAspect = true;
            Rect(timeLbl.GetComponent<RectTransform>(), 0.242f, 0.865f, 0.302f, 0.905f);

            var timerCol = Panel("TimerLeftCol", _playHost, Color.white, _db.GetSprite("MiniGames/timer_left"));
            Rect(timerCol.GetComponent<RectTransform>(), 0.248f, 0.355f, 0.300f, 0.865f);

            var fillMask = Panel("TimerTrack", timerCol.transform, Color.clear);
            Rect(fillMask.GetComponent<RectTransform>(), 0.31f, 0.22f, 0.69f, 0.955f);

            var fillGo = Panel("TimerFill", fillMask.transform, new Color(0.98f, 0.80f, 0.16f), _db.GetSprite("MiniGames/timer_fillbar"));
            _timerFillImg = fillGo.GetComponent<Image>();
            _timerFill = fillGo.GetComponent<RectTransform>();
            Stretch(_timerFill);

            _timeText = Label(timerCol.transform, $"{Mathf.CeilToInt(_timeLeft)}", 18, new Color(0.18f, 0.08f, 0.02f), 0.14f, 0.02f, 0.86f, 0.20f, outline: false);
            _timeText.fontStyle = FontStyle.Bold;

            // Center Board Frame Backdrop (`LetterRip/goldfill` vs `LinkNSpell/entryboxes`)!
            string frameBg = m == Mode.LetterRip ? "MiniGames/LetterRip/goldfill" : "MiniGames/LinkNSpell/entryboxes";
            var boardFrame = Panel("TimedBoardFrame", _playHost, Color.white, _db.GetSprite(frameBg));
            Rect(boardFrame.GetComponent<RectTransform>(), 0.305f, 0.355f, 0.695f, 0.865f);

            // Right side under Moxie: Bonus Label + Recent Spelled Words Log!
            var bonusLbl = Panel("BonusLbl", _playHost, Color.white, _db.GetSprite("MiniGames/label_bonus"));
            bonusLbl.GetComponent<Image>().preserveAspect = true;
            Rect(bonusLbl.GetComponent<RectTransform>(), 0.77f, 0.44f, 0.93f, 0.495f);

            var logCard = Panel("RecentWordsCard", _playHost, new Color(0.14f, 0.07f, 0.04f, 0.82f));
            Rect(logCard.GetComponent<RectTransform>(), 0.73f, 0.31f, 0.97f, 0.44f);
            var logOut = logCard.AddComponent<Outline>(); logOut.effectColor = new Color(0.92f, 0.74f, 0.22f, 0.85f);
            _recentWordsText = Label(logCard.transform, m == Mode.LinkNSpell
                ? "Chain adjacent tiles!\nGold row/col = +150!"
                : "Spell fast!\nLong words = huge pts!", 14, new Color(1f, 0.94f, 0.72f), 0.06f, 0.06f, 0.94f, 0.94f, outline: false);
            _recentWordsText.fontStyle = FontStyle.Bold;

            // Lower Red Velvet Stage: Official PopCap `LetterRip/spellingbox` + Official `Submit!` + `CLEAR`!
            var spellBox = Panel("SpellingBox", _playHost, Color.white, _db.GetSprite("MiniGames/LetterRip/spellingbox"));
            Rect(spellBox.GetComponent<RectTransform>(), 0.12f, 0.165f, 0.88f, 0.305f);

            _wordText = Label(spellBox.transform, "", 36, new Color(1f, 0.94f, 0.45f), 0.08f, 0.10f, 0.92f, 0.90f, outline: true);
            _wordText.fontStyle = FontStyle.Bold;

            var subBtn = BuildPopCapSubmitButton(_playHost, 0.34f, 0.065f, 0.66f, 0.155f, TimedSubmit);
            _submitBtnImg = subBtn.GetComponent<Image>();

            var clrBtn = StyledBtn("TimedClearBtn", _playHost, "CLEAR", () =>
            {
                _audio.PlaySfx("click2", 0.7f);
                _chain.Clear();
                RefreshBoard();
            }, _db.GetSprite("Sliced/dialog_btn_normal"), new Color(0.58f, 0.20f, 0.14f), 17);
            Rect(clrBtn.GetComponent<RectTransform>(), 0.68f, 0.068f, 0.86f, 0.150f);

            if (m == Mode.LetterRip)
            {
                var shufBtn = StyledBtn("RipShuffleBtn", _playHost, "SCRAMBLE", () =>
                {
                    _audio.PlaySfx("v_scramble", 0.85f);
                    _chain.Clear();
                    for (int i = 0; i < _letters.Count; i++) _letters[i] = RandomLetter();
                    EnsureVowels();
                    RefreshBoard();
                }, _db.GetSprite("Sliced/dialog_btn_normal"), new Color(0.45f, 0.28f, 0.10f), 16);
                Rect(shufBtn.GetComponent<RectTransform>(), 0.14f, 0.068f, 0.32f, 0.150f);
            }

            _status.text = m == Mode.LetterRip
                ? "Tap any tiles to rip words fast — longer words earn huge points & bonus time!"
                : "Chain adjacent tiles to transmute them to GOLD — complete a full Gold row or column for +150!";

            int total = _cols * _rows;
            for (int i = 0; i < total; i++)
            {
                _letters.Add(RandomLetter());
                _goldTiles.Add(false);
                _silverTiles.Add(false);
            }
            EnsureVowels();

            // Place 2 sparkling Silver 2x bonus tiles on Link 'n Spell!
            if (m == Mode.LinkNSpell && total >= 25)
            {
                _silverTiles[_rng.Next(0, 12)] = true;
                _silverTiles[_rng.Next(13, 25)] = true;
            }

            BuildBoard(boardFrame.transform);
            RefreshBoard();
            StartCoroutine(PlayCountdownCoroutine());
        }

        private IEnumerator PlayCountdownCoroutine()
        {
            if (_countdownImg == null) yield break;
            string[] voices = { "v_three", "v_two", "v_one", "v_go" };
            _countdownImg.transform.SetAsLastSibling();
            _countdownImg.enabled = true;
            for (int i = 0; i < 4; i++)
            {
                var sp = _db.GetSprite($"Sliced/mini_countdown_{i}");
                if (sp != null) _countdownImg.sprite = sp;
                _audio.PlaySfx(voices[i], 0.9f);
                float t = 0f;
                while (t < 0.28f)
                {
                    t += Time.unscaledDeltaTime;
                    float s = Mathf.Lerp(1.35f, 1.0f, Mathf.Clamp01(t / 0.16f));
                    _countdownImg.rectTransform.localScale = new Vector3(s, s, 1f);
                    yield return null;
                }
            }
            _countdownImg.enabled = false;
        }

        private char RandomLetter()
        {
            const string pool = "EEEEEEEEEEEEAAAAAAAAAIIIIIIIIOOOOOOOONNNNNNRRRRRRTTTTTTLLLLSSSSUUUUDDDDGGGBBCCMMPPFFHHVVWWYYKJXQZ";
            char c = pool[_rng.Next(pool.Length)];
            return c == 'Q' ? 'U' : c;
        }

        private void EnsureVowels()
        {
            int target = _mode == Mode.LinkNSpell ? 8 : 4;
            int guard = 0;
            while (_letters.Count(ch => "AEIOU".IndexOf(ch) >= 0) < target && guard++ < 10)
                _letters[_rng.Next(_letters.Count)] = "AEIOU"[_rng.Next(5)];
        }

        private void BuildBoard(Transform parent)
        {
            float padX = 0.03f, padY = 0.03f;
            float cw = (1f - padX * 2f) / _cols;
            float ch = (1f - padY * 2f) / _rows;
            int fontSz = _mode == Mode.LetterRip ? 34 : 26;

            for (int i = 0; i < _cols * _rows; i++)
            {
                int idx = i, r = i / _cols, c = i % _cols;
                float x0 = padX + c * cw + 0.008f;
                float y1 = 1f - padY - r * ch - 0.008f;
                var go = Panel($"Tile_{i}", parent, Color.white, _db.GetSprite("Sliced/tile_basic_normal"));
                Rect(go.GetComponent<RectTransform>(), x0, y1 - ch + 0.016f, x0 + cw - 0.016f, y1);
                var b = go.AddComponent<Button>();
                b.onClick.AddListener(() => OnTimedTap(idx));
                var t = Label(go.transform, "", fontSz, new Color(0.18f, 0.09f, 0.03f), 0f, 0f, 1f, 1f, outline: false);
                t.fontStyle = FontStyle.Bold;
                _letterBtns.Add(b);
            }
        }

        private void RefreshBoard()
        {
            var spNorm = _db.GetSprite("Sliced/tile_basic_normal");
            var spSel = _db.GetSprite("Sliced/tile_basic_selected");
            var spGold0 = _db.GetSprite("Sliced/mini_tile_gold_0");
            var spGold1 = _db.GetSprite("Sliced/mini_tile_gold_1");
            var spSilv0 = _db.GetSprite("Sliced/mini_tile_silver_0");
            var spSilv1 = _db.GetSprite("Sliced/mini_tile_silver_1");

            for (int i = 0; i < _letterBtns.Count; i++)
            {
                _letterBtns[i].GetComponentInChildren<Text>().text = _letters[i].ToString();
                bool sel = _chain.Contains(i);
                bool isGold = i < _goldTiles.Count && _goldTiles[i];
                bool isSilv = i < _silverTiles.Count && _silverTiles[i];
                var img = _letterBtns[i].GetComponent<Image>();

                if (isGold) img.sprite = sel ? (spGold1 ?? spGold0) : spGold0;
                else if (isSilv) img.sprite = sel ? (spSilv1 ?? spSilv0) : spSilv0;
                else img.sprite = sel ? spSel : spNorm;

                img.color = sel ? new Color(1f, 0.96f, 0.45f) : Color.white;
            }

            string cur = new string(_chain.Select(i => _letters[i]).ToArray());
            if (_wordText != null) _wordText.text = cur;
            if (_scoreText != null) _scoreText.text = _score.ToString();
            if (_wordsCountText != null) _wordsCountText.text = _wordsFound.ToString();
            if (_submitBtnImg != null)
            {
                bool ok = cur.Length >= 3 && _dict.IsValidWord(cur);
                _submitBtnImg.sprite = _db.GetSprite(ok ? "Sliced/mini_submit_0" : "Sliced/mini_submit_3");
            }
        }

        private bool Adjacent(int a, int b) => Mathf.Abs(a / _cols - b / _cols) <= 1 && Mathf.Abs(a % _cols - b % _cols) <= 1;

        private void OnTimedTap(int i)
        {
            if (_over) return;
            int at = _chain.IndexOf(i);
            if (at >= 0)
            {
                if (at == _chain.Count - 1) { _chain.RemoveAt(at); _audio.PlaySfx("click2", 0.6f); }
                else _audio.PlaySfx("buzzer", 0.55f);
            }
            else if (_mode == Mode.LinkNSpell && _chain.Count > 0 && !Adjacent(_chain[_chain.Count - 1], i))
            {
                _audio.PlaySfx("buzzer", 0.6f);
                return;
            }
            else
            {
                _chain.Add(i);
                _audio.PlaySfxPitched("tile_select", 0.90f + _chain.Count * 0.06f, 0.85f);
            }
            RefreshBoard();
        }

        private void TimedSubmit()
        {
            if (_over) return;
            string w = new string(_chain.Select(i => _letters[i]).ToArray());
            if (!_dict.IsValidWord(w))
            {
                _audio.PlaySfx("buzzer", 0.85f);
                StartCoroutine(FlashFeedbackMark(false));
                if (_playLexAnim != null) _playLexAnim.PlayOnce("flinch", 12f, true);
                _status.text = w.Length < 3 ? "Words need at least 3 letters!" : $"'{w}' is not in the dictionary!";
                return;
            }

            bool hitSilver = _chain.Any(i => i < _silverTiles.Count && _silverTiles[i]);
            int rareMult = w.Any(ch => "JQXZKV".IndexOf(ch) >= 0) ? 2 : 1;
            int pts = w.Length * w.Length * 3 * rareMult * (hitSilver ? 2 : 1);
            _score += pts;
            _wordsFound++;
            _timeLeft = Mathf.Min(_timeTotal, _timeLeft + (w.Length >= 5 ? 3.5f : 2.0f));

            StartCoroutine(FlashFeedbackMark(true));
            StartCoroutine(SpawnStarBurst(new Vector3(Screen.width * 0.5f, Screen.height * 0.60f, 0f), Mathf.Clamp(w.Length + 2, 4, 10)));
            _audio.PlaySfx("word_power", 0.85f);
            int vIdx = Mathf.Clamp(w.Length - 3, 0, LexWordVoices.Length - 1);
            _audio.PlaySfx(LexWordVoices[vIdx], 0.95f);
            if (_playLexAnim != null) _playLexAnim.PlayOnce(w.Length >= 5 ? "attack_big" : "victory", 12f, true);
            if (_playMoxieAnim != null) _playMoxieAnim.PlayOnce("attack", 11f, true);

            string bonusNote = hitSilver ? " (2x SILVER!)" : "";

            foreach (int i in _chain)
            {
                _letters[i] = RandomLetter();
                if (_mode == Mode.LinkNSpell)
                {
                    _goldTiles[i] = true; // Transmute tile into shining Gold!
                    _silverTiles[i] = false;
                }
            }
            _chain.Clear();

            // Authentic PopCap Link 'n Spell Gold Row / Column Transmutation Blast!
            if (_mode == Mode.LinkNSpell)
            {
                int goldLines = CheckAndClearGoldLines();
                if (goldLines > 0)
                {
                    int lineBonus = goldLines * 150;
                    _score += lineBonus;
                    _timeLeft = Mathf.Min(_timeTotal, _timeLeft + goldLines * 6f);
                    bonusNote += $"  ★ GOLD LINE +{lineBonus}! +{goldLines * 6}s!";
                    _audio.PlaySfx("chaching", 1.0f);
                    _audio.PlaySfx("gemspawn", 0.95f);
                    _audio.PlaySfx("crowdcheer", 0.9f);
                    StartCoroutine(SpawnStarBurst(new Vector3(Screen.width * 0.5f, Screen.height * 0.60f, 0f), 14));
                }
            }

            _status.text = $"{w}!  +{pts} pts{bonusNote}";
            _recentWords.Insert(0, $"{w} (+{pts})");
            if (_recentWords.Count > 4) _recentWords.RemoveAt(_recentWords.Count - 1);
            if (_recentWordsText != null) _recentWordsText.text = string.Join("\n", _recentWords);

            EnsureVowels();
            RefreshBoard();
        }

        private int CheckAndClearGoldLines()
        {
            var fullRows = new List<int>();
            var fullCols = new List<int>();
            for (int r = 0; r < _rows; r++)
            {
                bool all = true;
                for (int c = 0; c < _cols; c++) if (!_goldTiles[r * _cols + c]) { all = false; break; }
                if (all) fullRows.Add(r);
            }
            for (int c = 0; c < _cols; c++)
            {
                bool all = true;
                for (int r = 0; r < _rows; r++) if (!_goldTiles[r * _cols + c]) { all = false; break; }
                if (all) fullCols.Add(c);
            }
            foreach (int r in fullRows) for (int c = 0; c < _cols; c++) _goldTiles[r * _cols + c] = false;
            foreach (int c in fullCols) for (int r = 0; r < _rows; r++) _goldTiles[r * _cols + c] = false;
            return fullRows.Count + fullCols.Count;
        }

        // ---------------------------------------------------------------- POPCAP VFX COROUTINES
        private IEnumerator FlashFeedbackMark(bool isCheck)
        {
            if (_feedbackMarkImg == null) yield break;
            _feedbackMarkImg.sprite = _db.GetSprite(isCheck ? "Sliced/mini_check" : "Sliced/mini_x");
            _feedbackMarkImg.enabled = true;
            _feedbackMarkImg.transform.SetAsLastSibling();
            float t = 0f;
            while (t < 0.55f)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / 0.55f);
                float sc = u < 0.25f ? Mathf.Lerp(0.4f, 1.25f, u / 0.25f) : Mathf.Lerp(1.25f, 1.0f, (u - 0.25f) / 0.75f);
                _feedbackMarkImg.rectTransform.localScale = new Vector3(sc, sc, 1f);
                _feedbackMarkImg.color = new Color(1f, 1f, 1f, 1f - u * u);
                yield return null;
            }
            _feedbackMarkImg.enabled = false;
        }

        private IEnumerator SpawnStarBurst(Vector3 origin, int count)
        {
            string[] stars = { "MiniGames/star_yellow", "MiniGames/star_orange", "MiniGames/star_red" };
            for (int i = 0; i < count; i++)
                StartCoroutine(SingleStarArc(origin, stars[i % stars.Length]));
            yield break;
        }

        private IEnumerator SingleStarArc(Vector3 origin, string spPath)
        {
            var sp = _db.GetSprite(spPath);
            if (sp == null || _root == null) yield break;
            var go = Panel("MiniStar", _root.transform, Color.white, sp);
            var img = go.GetComponent<Image>();
            img.raycastTarget = false; img.preserveAspect = true;
            var rt = img.rectTransform;
            float sz = UnityEngine.Random.Range(28f, 48f);
            rt.sizeDelta = new Vector2(sz, sz);
            rt.position = origin;
            float vx = UnityEngine.Random.Range(-220f, 220f);
            float vy = UnityEngine.Random.Range(80f, 230f);
            float rot = UnityEngine.Random.Range(-420f, 420f);
            float t = 0f;
            while (t < 0.58f)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / 0.58f);
                rt.position = origin + new Vector3(vx * t, vy * t - 420f * t * t, 0f);
                rt.Rotate(0f, 0f, rot * Time.unscaledDeltaTime);
                float sc = Mathf.Lerp(1.1f, 0.2f, u);
                rt.localScale = new Vector3(sc, sc, 1f);
                img.color = new Color(1f, 1f, 1f, 1f - u * u);
                yield return null;
            }
            Destroy(go);
        }

        // ---------------------------------------------------------------- POPCAP UI HELPERS
        private Button BuildPopCapSubmitButton(Transform parent, float x0, float y0, float x1, float y1, UnityEngine.Events.UnityAction act)
        {
            var sp0 = _db.GetSprite("Sliced/mini_submit_0");
            var sp1 = _db.GetSprite("Sliced/mini_submit_1");
            var sp2 = _db.GetSprite("Sliced/mini_submit_2");
            var go = Panel("PopCapSubmitBtn", parent, Color.white, sp0);
            var img = go.GetComponent<Image>();
            img.preserveAspect = true;
            Rect(img.rectTransform, x0, y0, x1, y1);
            var b = go.AddComponent<Button>();
            b.targetGraphic = img;
            if (sp1 != null && sp2 != null)
            {
                b.transition = Selectable.Transition.SpriteSwap;
                b.spriteState = new SpriteState { highlightedSprite = sp1, pressedSprite = sp2, selectedSprite = sp1 };
            }
            b.onClick.AddListener(act);
            return b;
        }

        private GameObject Panel(string name, Transform parent, Color color, Sprite sprite = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            if (sprite != null) { img.sprite = sprite; if (color.a < 0.01f) img.color = Color.white; }
            return go;
        }

        private static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
        private static void Rect(RectTransform r, float x0, float y0, float x1, float y1) { r.anchorMin = new Vector2(x0, y0); r.anchorMax = new Vector2(x1, y1); r.offsetMin = r.offsetMax = Vector2.zero; }

        private Text Label(Transform parent, string text, int size, Color color, float x0, float y0, float x1, float y1, bool outline = true)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = _font; t.fontSize = size; t.color = color; t.text = text; t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.resizeTextForBestFit = true; t.resizeTextMinSize = 10; t.resizeTextMaxSize = size;
            if (outline) { var ol = go.AddComponent<Outline>(); ol.effectColor = Color.black; }
            Rect(t.rectTransform, x0, y0, x1, y1);
            return t;
        }

        private Button ImgBtn(string name, Transform parent, Sprite sp, UnityEngine.Events.UnityAction act)
        {
            var go = Panel(name, parent, Color.white, sp);
            go.GetComponent<Image>().preserveAspect = true;
            var b = go.AddComponent<Button>(); b.onClick.AddListener(act); return b;
        }

        private Button StyledBtn(string name, Transform parent, string label, UnityEngine.Events.UnityAction act, Sprite sprite, Color fb, int size)
        {
            var go = Panel(name, parent, sprite != null ? Color.white : fb, sprite);
            var b = go.AddComponent<Button>(); b.onClick.AddListener(act);
            var t = Label(go.transform, label, size, Color.white, 0.04f, 0.04f, 0.96f, 0.96f, outline: true);
            t.fontStyle = FontStyle.Bold;
            return b;
        }
    }
}
