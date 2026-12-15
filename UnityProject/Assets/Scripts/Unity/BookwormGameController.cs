using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using BookwormAdventures.Core;

namespace BookwormAdventures.Unity
{
    public enum GameScreen
    {
        MainMenu,
        BookMap,
        Battle
    }

    /// <summary>
    /// Full-featured Bookworm Adventures Deluxe Unity Android Edition.
    /// Features:
    /// - Flying Stone Altar word tiles (tap/drag from 4x4 grid -> tile flies to Altar; tap Altar tile -> flies back down!)
    /// - Gravity tile drop-in refill & scramble tumble animations + pulsing Gem halos
    /// - Full multi-phase turn-based Attack & Counter-Attack animations (Lex lunge, projectile streak,
    ///   PopCap impact starburst, hit flash/shake, floating damage popups, Gravestone, Overkill & Level-Up banners)
    /// - Animated Potion Power-Ups (Heal sparkle burst, persistent golden Power-Up x2 aura, Purify board wave)
    /// - Interactive PopCap Pause/Menu Dialog (Resume, Audio Toggle, Enemy Bestiary Info, Restart, Map, Main Menu)
    /// </summary>
    public class BookwormGameController : MonoBehaviour
    {
        private GameDatabase _db;
        private AudioManager _audio;
        private LexState _lex;
        private CampaignManager _campaign;
        private BattleEngine _battle;

        private Canvas _canvas;
        private RectTransform _safeAreaRoot;
        private Rect _lastSafeArea;
        private Font _font;

        // Screens & Modals
        private GameObject _menuScreen;
        private GameObject _mapScreen;
        private GameObject _battleScreen;
        private GameObject _pauseDialogOverlay;
        private GameObject _levelUpOverlay;
        private GameObject _chapterCompleteOverlay;
        private MiniGames _mini;

        // Pause Menu & Victory Summary UI
        private Text _pauseAudioBtnText;
        private Text _pauseEnemyInfoText;
        private Text _chCompleteTitleText;
        private Text _chCompleteStatsText;
        private Image _chCompleteTreasureImg;

        // Level Up UI
        private Text _levelUpDetailText;
        private RectTransform _levelUpTrophyGlowRect;
        private Image _levelUpStatIconImage;
        private readonly RectTransform[] _levelUpSparkles = new RectTransform[10];

        // Map Screen UI (Complete Illustrated Overworld Map)
        private Image _mapBgImage;
        private Image _mapBannerImage;
        private Image _mapHighlightRing;
        private RectTransform _mapLexMarker;
        private Image _mapBossPreviewImage;
        private PopCapSpriteAnimator _mapBossAnim;
        private Text _mapChapterTitleText;
        private Text _mapChapterInfoText;
        private Text _mapTreasuresText;
        private int _selectedBookIdx = 0;
        private int _selectedChapterIdx = 0;
        private int _treasurePage = 0;
        private readonly Button[] _mapNodeBtns = new Button[10];
        private readonly Image[] _mapNodeIcons = new Image[10];
        private readonly Image[] _mapNodeChecks = new Image[10];
        private readonly Text[] _mapNodeNums = new Text[10];
        private readonly List<RectTransform> _mapTrailDots = new List<RectTransform>();
        private readonly List<Image> _mapTrailDotImgs = new List<Image>();
        private readonly List<Button> _treasureButtons = new List<Button>();

        // Persistent Campaign Progression
        private readonly HashSet<string> _completedChapters = new HashSet<string>();
        private int _pendingWalkFromCh = -1;
        private int _pendingWalkToCh = -1;

        // Battle Mini-Map UI (inside top center scroll of ui_top.png!)
        private Image _battleMiniMapImage;
        private Image _miniMapProgressFill;
        private Image _miniMapBossPin;
        private RectTransform _miniMapLexPin;
        private readonly Image[] _miniMapWaveDots = new Image[8];

        // Zoomed Between-Wave PopCap Chapter Progress Banner (unmistakable progression on mobile!)
        private GameObject _zoomProgressCard;
        private Text _zoomProgressHeaderText;
        private Text _zoomProgressFooterText;
        private Image _zoomMiniMapBg;
        private Image _zoomMiniMapProgressFill;
        private Image _zoomMiniMapBossIcon;
        private RectTransform _zoomMiniMapLexPin;
        private readonly Image[] _zoomMiniMapDots = new Image[8];
        private readonly Image[] _zoomMiniMapChecks = new Image[8];

        // Chapter Stats & Victory Transition State
        private int _chEnemiesDefeated = 0;
        private int _chWordsSpelled = 0;
        private int _chXpEarned = 0;
        private string _chLongestWord = "";
        private int _pendingNextBookAfterVictory = 0;
        private int _pendingNextChAfterVictory = 0;
        private int _pendingCompletedBookAfterVictory = -1;
        private int _pendingCompletedChAfterVictory = -1;

        // Battle Screen UI
        private RectTransform _arenaStageRect;
        private Image _arenaBgImage;
        private Image _arenaBgImage2;
        private Image _milestoneBannerImage;
        private Image _lexSpriteImage;
        private Image _lexPowerAuraImage;
        private Image _enemySpriteImage;
        private PopCapSpriteAnimator _lexAnim;
        private PopCapSpriteAnimator _enemyAnim;
        private Image _gravestoneImage;
        private Image _gravestoneGlowImage;
        private Image _gravestoneSmokeImage;
        private Image _bossBannerImage;
        private Image _attackBtnImage;
        private Image _impactVfxImage;
        private Image _projectileVfxImage;
        private Image _statusBannerImage;
        private Image _purifyWaveOverlay;
        private Image _overkillBannerImage;
        private Image _altarGlowBeamImage;
        private Image _altarBubbleLeft;
        private Image _altarBubbleRight;
        private Image _xpBarFillImage;
        private Image _xpBarFlashImage;
        private GameObject _enemySpeechBubble;
        private Text _enemySpeechText;
        private GameObject _lexSpeechBubble;
        private Text _lexSpeechText;
        private GameObject _lexStatsPopup;
        private Text _lexStatsHpVal;
        private Text _lexStatsAtkVal;
        private Text _lexStatsDefVal;
        private Text _lexStatsBodyText;
        private GameObject _enemyInfoPopup;
        private Text _enemyInfoTitleText;
        private Text _enemyInfoBodyText;
        private float _lexPopupTimer = 0f;
        private float _enemyPopupTimer = 0f;
        private int _lexPokeIndex = 0;
        private GameObject _lexHintBanner;
        private Text _lexHintBannerText;
        private float _hintBannerTimer = 0f;
        private readonly Image[] _lexStatusIcons = new Image[4];
        private readonly Text[] _lexStatusCounts = new Text[4];
        private readonly Image[] _enemyStatusIcons = new Image[4];
        private readonly Text[] _enemyStatusCounts = new Text[4];
        private RectTransform _attackBtnRect;
        private RectTransform _healthPotionRect;
        private RectTransform _altarTilesRowRect;

        private Text _battleHeaderText;
        private Text _lexHpLabelText;
        private Text _enemyNameLabelText;
        private Text _lexStatusText;
        private Text _enemyStatusText;
        private Text _wordPowerSubText;
        private Text _combatLogText;
        private Text _hpPotionCountText;
        private Text _atkPotionCountText;
        private Text _purPotionCountText;
        private Text _muteBtnText;
        private Text _floatingBannerText;
        private Text _floatingDamageText;

        private const int MaxHeartIcons = 10;
        private const int MaxAltarTiles = 12;
        private readonly Image[] _lexHearts = new Image[MaxHeartIcons];
        private readonly Image[] _enemyHearts = new Image[MaxHeartIcons];
        private readonly Image[] _equippedTreasureIcons = new Image[3];
        private readonly TileView[,] _tileViews = new TileView[TileGrid.Rows, TileGrid.Cols];

        // Altar tile slots (clickable to deselect with fly-back animation!)
        private readonly Button[] _altarSlotBtns = new Button[MaxAltarTiles];
        private readonly Image[] _altarSlotImgs = new Image[MaxAltarTiles];
        private readonly Text[] _altarSlotTexts = new Text[MaxAltarTiles];

        // Animation state
        private bool _isBusyAnimating = false;
        private bool _isWordValid = false;
        private Vector2 _lexBaseMin, _lexBaseMax;
        private Vector2 _enemyBaseMin, _enemyBaseMax;
        private float _lexAnimX = 0f, _lexAnimY = 0f;
        private float _enemyAnimX = 0f, _enemyAnimY = 0f;
        private float _bannerTimer = 0f;
        private string _lastSpokenWord = "";

        private static readonly (string voice, string banner)[] OverkillPairs =
        {
            ("vo_vanquished", "Characters/overkill_vanquished"),
            ("vo_crushed", "Characters/overkill_crushed"),
            ("vo_annihilated", "Characters/overkill_annihilated"),
            ("vo_obliterated", "Characters/overkill_obliterated"),
            ("vo_decimated", "Characters/overkill_decimated"),
            ("vo_destroyed", "Characters/overkill_destroyed"),
            ("vo_routed", "Characters/overkill_routed"),
            ("vo_whomped", "Characters/overkill_whomped")
        };

        private static readonly (string sfx, string quip)[] LexPokeLines =
        {
            ("v_giggle1", "Hehe! That tickles!"),
            ("lex_burp", "*BURP!* Excuse me!"),
            ("v_giggle2", "Haha! Let's spell a big word!"),
            ("v_sneeze", "Achoo! Must be dusty books!"),
            ("v_iloveyou", "Aw, I love you too!"),
            ("v_clipsandgiggles", "Let's read 'em the riot act!"),
            ("lex_wow", "Whoa! Ready for action!"),
            ("lex_nice", "Watch out, bad guys!")
        };

        private static readonly string[] EnemyTauntLines =
        {
            "Grrr! Don't poke me!",
            "You dare challenge me, worm?!",
            "My turn is coming soon!",
            "Spell your worst, bookworm!",
            "Hmph! Is that all you've got?"
        };

        private static readonly Dictionary<string, string> WordPowerVoices = new Dictionary<string, string>
        {
            { "GOOD!", "lex_good" },
            { "WOW!", "lex_wow" },
            { "NICE!", "lex_nice" },
            { "VERY GOOD!", "lex_verygood" },
            { "AWESOME!", "lex_awesome" },
            { "EXCELLENT!", "lex_excellent" },
            { "FANTASTIC!", "lex_fantastic" },
            { "ASTONISHING!", "lex_astonishing" }
        };

        private void Awake()
        {
            Application.targetFrameRate = 60;
            Input.multiTouchEnabled = true;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.orientation = ScreenOrientation.AutoRotation;
        }

        private void Start()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            _db = new GameDatabase();
            _db.LoadAll();

            _audio = gameObject.AddComponent<AudioManager>();
            _audio.Initialize(_db);

            _lex = new LexState();
            if (_db.Treasures.treasures != null)
            {
                for (int i = 0; i < Mathf.Min(10, _db.Treasures.treasures.Length); i++)
                    _lex.UnlockedTreasures.Add(_db.Treasures.treasures[i].id);
            }

            _campaign = new CampaignManager(_db.Books, _db.Creatures, _db.Treasures, _lex);
            _battle = new BattleEngine(_db.Constants, _db.Dictionary, _lex);
            LoadProgress();

            BuildAllScreens();
            ApplySafeArea();
            ShowScreen(GameScreen.MainMenu);
            _audio.PlaySfx("v_welcometobookwormadventures", 1.0f);
        }

        private void SaveProgress()
        {
            PlayerPrefs.SetInt("BWA_Level", _lex.Level);
            PlayerPrefs.SetInt("BWA_XP", _lex.XP);
            PlayerPrefs.SetInt("BWA_HPLv", _lex.HealthLevel);
            PlayerPrefs.SetInt("BWA_ATKLv", _lex.OffenseLevel);
            PlayerPrefs.SetInt("BWA_DEFLv", _lex.DefenseLevel);
            PlayerPrefs.SetInt("BWA_PotHP", _lex.HealthPotions);
            PlayerPrefs.SetInt("BWA_PotATK", _lex.AttackPotions);
            PlayerPrefs.SetInt("BWA_PotPUR", _lex.PurifyPotions);
            PlayerPrefs.SetString("BWA_Completed", string.Join(",", _completedChapters));
            PlayerPrefs.Save();
        }

        private void LoadProgress()
        {
            if (!PlayerPrefs.HasKey("BWA_Level")) return;
            _lex.Level = Mathf.Max(1, PlayerPrefs.GetInt("BWA_Level", 1));
            _lex.XP = Mathf.Max(0, PlayerPrefs.GetInt("BWA_XP", 0));
            _lex.HealthLevel = PlayerPrefs.GetInt("BWA_HPLv", 0);
            _lex.OffenseLevel = PlayerPrefs.GetInt("BWA_ATKLv", 0);
            _lex.DefenseLevel = PlayerPrefs.GetInt("BWA_DEFLv", 0);
            _lex.MaxHealth = _db.Constants.baseLexMaxHealth + _lex.HealthLevel;
            _lex.CurrentHealth = _lex.MaxHealth;
            _lex.HealthPotions = PlayerPrefs.GetInt("BWA_PotHP", 2);
            _lex.AttackPotions = PlayerPrefs.GetInt("BWA_PotATK", 1);
            _lex.PurifyPotions = PlayerPrefs.GetInt("BWA_PotPUR", 1);
            string comp = PlayerPrefs.GetString("BWA_Completed", "");
            _completedChapters.Clear();
            if (!string.IsNullOrEmpty(comp))
            {
                foreach (var k in comp.Split(','))
                    if (!string.IsNullOrEmpty(k)) _completedChapters.Add(k);
            }
        }

        private void Update()
        {
            if (Screen.safeArea != _lastSafeArea)
                ApplySafeArea();

            if (Input.GetMouseButtonUp(0) ||
                (Input.touchCount > 0 && (Input.GetTouch(0).phase == TouchPhase.Ended || Input.GetTouch(0).phase == TouchPhase.Canceled)))
            {
                TileView.ResetDragState();
            }

            // Android Back button toggles Pause Menu in Battle or navigates back
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (_mini != null && _mini.IsOpen)
                {
                    _mini.SendMessage("Close");
                }
                else if (_battleScreen != null && _battleScreen.activeSelf)
                {
                    TogglePauseMenu();
                }
                else if (_mapScreen != null && _mapScreen.activeSelf)
                {
                    ShowScreen(GameScreen.MainMenu);
                }
            }

            if (_mapScreen != null && _mapScreen.activeSelf && _mapHighlightRing != null)
            {
                _mapHighlightRing.rectTransform.Rotate(0f, 0f, 32f * Time.deltaTime);
                float hs = 1.0f + 0.12f * Mathf.Sin(Time.time * 5f);
                _mapHighlightRing.rectTransform.localScale = new Vector3(hs, hs, 1f);
            }

            if (_levelUpOverlay != null && _levelUpOverlay.activeSelf)
            {
                if (_levelUpTrophyGlowRect != null)
                    _levelUpTrophyGlowRect.Rotate(0f, 0f, 38f * Time.deltaTime);
                for (int i = 0; i < _levelUpSparkles.Length; i++)
                {
                    var sp = _levelUpSparkles[i];
                    if (sp == null) continue;
                    float phase = (Time.time * 0.45f + i * 0.13f) % 1f;
                    float bx = 0.22f + (i * 0.062f) + Mathf.Sin(Time.time * 3f + i) * 0.015f;
                    float by = 0.22f + phase * 0.62f;
                    sp.anchorMin = new Vector2(bx, by);
                    sp.anchorMax = new Vector2(bx, by);
                    sp.anchoredPosition = Vector2.zero;
                    float sc = Mathf.Sin(phase * Mathf.PI) * 1.4f;
                    sp.localScale = new Vector3(sc, sc, 1f);
                }
            }

            if (_battleScreen != null && _battleScreen.activeSelf)
            {
                AnimateBattleLoop();
                if (!_isBusyAnimating && !_pauseDialogOverlay.activeSelf)
                    HandleBattleKeyboardInput();
            }
        }

        private void AnimateBattleLoop()
        {
            // Keep characters planted firmly on the arena ground so their real .pam idle/attack/flinch animations shine!
            if (_lexSpriteImage != null)
            {
                var rt = _lexSpriteImage.rectTransform;
                rt.anchorMin = new Vector2(_lexBaseMin.x + _lexAnimX, _lexBaseMin.y + _lexAnimY);
                rt.anchorMax = new Vector2(_lexBaseMax.x + _lexAnimX, _lexBaseMax.y + _lexAnimY);
            }
            if (_enemySpriteImage != null)
            {
                var rt = _enemySpriteImage.rectTransform;
                rt.anchorMin = new Vector2(_enemyBaseMin.x + _enemyAnimX, _enemyBaseMin.y + _enemyAnimY);
                rt.anchorMax = new Vector2(_enemyBaseMax.x + _enemyAnimX, _enemyBaseMax.y + _enemyAnimY);
            }

            // Persistent golden Power-Up x2 aura pulsing behind Lex!
            if (_lexPowerAuraImage != null)
            {
                bool powered = _lex.HasEffect(AilmentType.PowerUp);
                _lexPowerAuraImage.enabled = powered;
                if (powered)
                {
                    float pulse = 1.0f + 0.12f * Mathf.Sin(Time.time * 6f);
                    _lexPowerAuraImage.rectTransform.localScale = new Vector3(pulse, pulse, 1f);
                    _lexPowerAuraImage.rectTransform.Rotate(0f, 0f, -45f * Time.deltaTime);
                    var c = _lexPowerAuraImage.color;
                    c.a = 0.65f + 0.25f * Mathf.Sin(Time.time * 5f);
                    _lexPowerAuraImage.color = c;
                }
            }

            // Subtle visual ailment tint on Lex when afflicted (Poison green, Burn flicker, Freeze blue, Petrify gray)!
            if (_lexSpriteImage != null && !_isBusyAnimating)
            {
                if (_lex.HasEffect(AilmentType.Poison))
                {
                    float g = 0.85f + 0.15f * Mathf.Sin(Time.time * 5f);
                    _lexSpriteImage.color = new Color(0.62f, g, 0.62f, 1f);
                }
                else if (_lex.HasEffect(AilmentType.Burn))
                {
                    float f = 0.72f + 0.28f * Mathf.Sin(Time.time * 12f);
                    _lexSpriteImage.color = new Color(1f, f, 0.45f, 1f);
                }
                else if (_lex.HasEffect(AilmentType.Freeze))
                {
                    _lexSpriteImage.color = new Color(0.60f, 0.88f, 1f, 1f);
                }
                else if (_lex.HasEffect(AilmentType.Petrify))
                {
                    _lexSpriteImage.color = new Color(0.68f, 0.68f, 0.68f, 1f);
                }
                else
                {
                    _lexSpriteImage.color = Color.white;
                }
            }

            // Stone Altar Word-Power Glow Beams & rising mystic bubbles shimmer!
            if (_altarGlowBeamImage != null && _altarGlowBeamImage.enabled)
            {
                var c = _altarGlowBeamImage.color;
                c.a = 0.55f + 0.30f * Mathf.Sin(Time.time * 6f);
                _altarGlowBeamImage.color = c;
            }
            if (_altarBubbleLeft != null && _altarBubbleLeft.enabled)
            {
                float b1 = (Time.time * 0.85f) % 1f;
                float b2 = (Time.time * 0.85f + 0.5f) % 1f;
                _altarBubbleLeft.rectTransform.anchoredPosition = new Vector2(0f, b1 * 55f);
                _altarBubbleLeft.color = new Color(1f, 0.95f, 0.55f, Mathf.Sin(b1 * Mathf.PI) * 0.85f);
                _altarBubbleRight.rectTransform.anchoredPosition = new Vector2(0f, b2 * 55f);
                _altarBubbleRight.color = new Color(1f, 0.95f, 0.55f, Mathf.Sin(b2 * Mathf.PI) * 0.85f);
            }

            if (_hintBannerTimer > 0f)
            {
                _hintBannerTimer -= Time.deltaTime;
                if (_hintBannerTimer <= 0f && _lexHintBanner != null)
                    _lexHintBanner.SetActive(false);
            }

            if (_lexPopupTimer > 0f)
            {
                _lexPopupTimer -= Time.deltaTime;
                if (_lexPopupTimer <= 0f)
                {
                    if (_lexSpeechBubble != null) _lexSpeechBubble.SetActive(false);
                    if (_lexStatsPopup != null) _lexStatsPopup.SetActive(false);
                }
            }

            if (_enemyPopupTimer > 0f)
            {
                _enemyPopupTimer -= Time.deltaTime;
                if (_enemyPopupTimer <= 0f)
                {
                    if (_enemyInfoPopup != null) _enemyInfoPopup.SetActive(false);
                    if (!_isBusyAnimating && _enemySpeechBubble != null) _enemySpeechBubble.SetActive(false);
                }
            }

            // Pulse Attack button gently when a valid word is spelled!
            if (_attackBtnRect != null)
            {
                float s = (_isWordValid && !_isBusyAnimating) ? (1.0f + 0.045f * Mathf.Sin(Time.time * 7f)) : 1.0f;
                _attackBtnRect.localScale = new Vector3(s, s, 1f);
            }

            // Pulse Health potion gently when Lex is low on health
            if (_healthPotionRect != null)
            {
                bool lowHp = _lex.CurrentHealth <= 1.0f && _lex.HealthPotions > 0;
                float s = lowHp ? (1.0f + 0.06f * Mathf.Sin(Time.time * 8f)) : 1.0f;
                _healthPotionRect.localScale = new Vector3(s, s, 1f);
            }

            if (_bannerTimer > 0f)
            {
                _bannerTimer -= Time.deltaTime;
                if (_bannerTimer <= 0f)
                {
                    if (_floatingBannerText != null) _floatingBannerText.enabled = false;
                    if (_overkillBannerImage != null) _overkillBannerImage.enabled = false;
                    if (_statusBannerImage != null) _statusBannerImage.enabled = false;
                }
            }
        }

        private void ApplySafeArea()
        {
            if (_safeAreaRoot == null || Screen.width <= 0 || Screen.height <= 0) return;
            _lastSafeArea = Screen.safeArea;
            Vector2 anchorMin = _lastSafeArea.position;
            Vector2 anchorMax = _lastSafeArea.position + _lastSafeArea.size;
            anchorMin.x /= Screen.width;
            anchorMin.y /= Screen.height;
            anchorMax.x /= Screen.width;
            anchorMax.y /= Screen.height;
            _safeAreaRoot.anchorMin = anchorMin;
            _safeAreaRoot.anchorMax = anchorMax;
            _safeAreaRoot.offsetMin = Vector2.zero;
            _safeAreaRoot.offsetMax = Vector2.zero;
        }

        private void HandleBattleKeyboardInput()
        {
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                OnAttackClicked();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Backspace))
            {
                int count = _battle.Grid.SelectedTiles.Count;
                if (count > 0) OnAltarTileClicked(count - 1);
                return;
            }
            if (Input.GetKeyDown(KeyCode.Tab))
            {
                OnScrambleClicked();
                return;
            }
            foreach (char c in Input.inputString)
            {
                char upper = char.ToUpperInvariant(c);
                if (upper >= 'A' && upper <= 'Z')
                    SelectUnusedTileWithLetter(upper);
            }
        }

        private void SelectUnusedTileWithLetter(char letter)
        {
            for (int r = 0; r < TileGrid.Rows; r++)
            {
                for (int c = 0; c < TileGrid.Cols; c++)
                {
                    var t = _battle.Grid.GetTile(r, c);
                    if (!t.IsSelected && t.CanSelect && t.Letter == letter)
                    {
                        OnTileInteracted(r, c, false);
                        return;
                    }
                }
            }
        }

        private void ShowScreen(GameScreen screen)
        {
            _pauseDialogOverlay.SetActive(false);
            _levelUpOverlay.SetActive(false);
            if (_chapterCompleteOverlay != null) _chapterCompleteOverlay.SetActive(false);
            if (_zoomProgressCard != null) _zoomProgressCard.SetActive(false);
            if (_mini != null && screen != GameScreen.MainMenu) _mini.gameObject.SendMessage("HideAll", SendMessageOptions.DontRequireReceiver);
            _menuScreen.SetActive(screen == GameScreen.MainMenu);
            _mapScreen.SetActive(screen == GameScreen.BookMap);
            _battleScreen.SetActive(screen == GameScreen.Battle);

            if (screen == GameScreen.MainMenu)
                _audio.PlayBgm("bgm_theme", 0.42f);
            else if (screen == GameScreen.BookMap)
            {
                _audio.PlayBgm("bgm_map", 0.40f);
                RefreshMapUI();
                if (_pendingWalkFromCh >= 0 && _pendingWalkToCh >= 0)
                {
                    int fromC = _pendingWalkFromCh;
                    int toC = _pendingWalkToCh;
                    _pendingWalkFromCh = -1;
                    _pendingWalkToCh = -1;
                    StartCoroutine(AnimateOverworldAdvanceCoroutine(fromC, toC));
                }
            }
            else if (screen == GameScreen.Battle)
            {
                _audio.PlayBgm("bgm_battle", 0.38f);
                RefreshBattleUI();
            }
        }

        public void StartChapterBattle(int bookIdx, int chapterIdx)
        {
            StopAllCoroutines();
            _isBusyAnimating = false;
            _lexAnimX = _lexAnimY = _enemyAnimX = _enemyAnimY = 0f;
            _chEnemiesDefeated = 0;
            _chWordsSpelled = 0;
            _chXpEarned = 0;
            _chLongestWord = "";
            if (_gravestoneImage != null) _gravestoneImage.enabled = false;
            if (_gravestoneGlowImage != null) _gravestoneGlowImage.enabled = false;
            if (_gravestoneSmokeImage != null) _gravestoneSmokeImage.enabled = false;
            if (_enemySpeechBubble != null) _enemySpeechBubble.SetActive(false);
            if (_lexSpeechBubble != null) _lexSpeechBubble.SetActive(false);
            if (_lexStatsPopup != null) _lexStatsPopup.SetActive(false);
            if (_enemyInfoPopup != null) _enemyInfoPopup.SetActive(false);
            _lexPopupTimer = 0f;
            _enemyPopupTimer = 0f;
            if (_lexHintBanner != null) _lexHintBanner.SetActive(false);
            if (_milestoneBannerImage != null) _milestoneBannerImage.enabled = false;
            if (_zoomProgressCard != null) _zoomProgressCard.SetActive(false);
            if (_chapterCompleteOverlay != null) _chapterCompleteOverlay.SetActive(false);
            if (_arenaBgImage != null) SetRect(_arenaBgImage.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f));
            if (_arenaBgImage2 != null) SetRect(_arenaBgImage2.rectTransform, new Vector2(1f, 0f), new Vector2(2f, 1f));
            if (_enemySpriteImage != null) _enemySpriteImage.color = Color.white;
            if (_lexSpriteImage != null)
            {
                _lexSpriteImage.color = Color.white;
                if (_lexAnim != null) _lexAnim.LoadCharacter("Lex", _db, _db.GetLexPose("idle"));
            }

            _selectedBookIdx = bookIdx;
            _selectedChapterIdx = chapterIdx;
            _campaign.SelectChapter(bookIdx, chapterIdx);
            var enemy = _campaign.GetCurrentWaveEnemy();
            if (enemy != null)
            {
                _battle.StartEncounter(enemy);
                _battle.Grid.FillFreshBoard();
                SetCombatLog($"{_campaign.CurrentChapter.title} - Defeat {enemy.name}!");
            }
            ShowScreen(GameScreen.Battle);
            PlayBoardDropAnimation();
            StartCoroutine(SlideEnemyInCoroutine());
        }

        private void PlayBoardDropAnimation()
        {
            for (int r = 0; r < TileGrid.Rows; r++)
                for (int c = 0; c < TileGrid.Cols; c++)
                    _tileViews[r, c].PlayDropIn(140f + (3 - r) * 35f, c * 0.035f + (3 - r) * 0.025f);
        }

        // ==================== TILE SELECT / DESELECT FLYING ANIMATIONS ====================

        private void OnTileInteracted(int row, int col, bool isDrag)
        {
            if (_isBusyAnimating || _pauseDialogOverlay.activeSelf) return;
            if (_lexStatsPopup != null && _lexStatsPopup.activeSelf) _lexStatsPopup.SetActive(false);
            if (_enemyInfoPopup != null && _enemyInfoPopup.activeSelf) _enemyInfoPopup.SetActive(false);

            var tile = _battle.Grid.GetTile(row, col);
            if (!tile.CanSelect)
            {
                _audio.PlaySfx("buzzer", 0.5f);
                return;
            }

            if (tile.IsSelected)
            {
                if (isDrag) return; // Don't deselect while dragging across
                int idx = -1;
                for (int i = 0; i < _battle.Grid.SelectedTiles.Count; i++)
                {
                    if (_battle.Grid.SelectedTiles[i] == tile) { idx = i; break; }
                }
                if (idx >= 0) OnAltarTileClicked(idx);
                return;
            }

            if (_battle.Grid.SelectedTiles.Count >= MaxAltarTiles) return;

            int targetSlot = _battle.Grid.SelectedTiles.Count;
            if (_battle.Grid.SelectTile(row, col))
            {
                float pitch = 0.88f + _battle.Grid.SelectedTiles.Count * 0.08f;
                _audio.PlaySfxPitched("tile_select", pitch, 0.9f);
                _tileViews[row, col].PlayPop(1.16f, 0.12f);

                // Animate a PopCap letter tile flying smoothly from the 4x4 grid up onto the Stone Altar!
                StartCoroutine(FlyTileEffect(
                    _tileViews[row, col].transform.position,
                    _altarSlotBtns[targetSlot].transform.position,
                    tile.DisplayText, tile.Gem, true, targetSlot));

                RefreshBattleUI();
            }
        }

        private void OnAltarTileClicked(int slotIdx)
        {
            if (_isBusyAnimating || _pauseDialogOverlay.activeSelf) return;
            if (slotIdx < 0 || slotIdx >= _battle.Grid.SelectedTiles.Count) return;

            Vector3 fromPos = _altarSlotBtns[slotIdx].transform.position;
            var tile = _battle.Grid.DeselectAt(slotIdx);
            if (tile == null) return;

            _audio.PlaySfx("click2", 0.75f);
            Vector3 toPos = _tileViews[tile.Row, tile.Col].transform.position;
            StartCoroutine(FlyTileEffect(fromPos, toPos, tile.DisplayText, tile.Gem, false, -1));
            _tileViews[tile.Row, tile.Col].PlayPop(1.20f, 0.14f);
            RefreshBattleUI();
        }

        private void OnClearWordClicked()
        {
            if (_isBusyAnimating || _pauseDialogOverlay.activeSelf) return;
            if (_battle.Grid.SelectedTiles.Count == 0) return;

            _audio.PlaySfx("click2", 0.8f);
            for (int i = _battle.Grid.SelectedTiles.Count - 1; i >= 0; i--)
            {
                var t = _battle.Grid.SelectedTiles[i];
                StartCoroutine(FlyTileEffect(
                    _altarSlotBtns[i].transform.position,
                    _tileViews[t.Row, t.Col].transform.position,
                    t.DisplayText, t.Gem, false, -1));
                _tileViews[t.Row, t.Col].PlayPop(1.15f, 0.12f);
            }
            _battle.Grid.ClearSelection();
            RefreshBattleUI();
        }

        private IEnumerator FlyTileEffect(Vector3 startWorldPos, Vector3 endWorldPos, string letter, GemType gem, bool selecting, int altarIdx)
        {
            var ghostGo = CreatePanel("FlyingTile", _battleScreen.transform, Color.white,
                _db.GetSprite(TileView.GetTileSpritePath(gem, selecting)));
            var ghostRt = ghostGo.GetComponent<RectTransform>();
            ghostRt.sizeDelta = new Vector2(64, 52);
            ghostRt.position = startWorldPos;
            ghostGo.GetComponent<Image>().raycastTarget = false;

            var txt = CreateText("L", ghostGo.transform, 28, TextAnchor.MiddleCenter,
                gem != GemType.None ? Color.white : new Color(0.20f, 0.10f, 0.02f));
            txt.fontStyle = FontStyle.Bold;
            txt.text = letter;
            txt.raycastTarget = false;
            StretchFull(txt.rectTransform);

            // Temporarily hide destination altar tile until ghost lands
            if (selecting && altarIdx >= 0 && altarIdx < MaxAltarTiles)
                _altarSlotBtns[altarIdx].transform.localScale = Vector3.zero;

            float dur = 0.13f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                float ease = 1f - Mathf.Pow(1f - u, 3f);
                Vector3 pos = Vector3.Lerp(startWorldPos, endWorldPos, ease);
                pos.y += Mathf.Sin(u * Mathf.PI) * 28f; // crisp arc
                ghostRt.position = pos;
                float sc = selecting ? Mathf.Lerp(1.05f, 0.88f, ease) : Mathf.Lerp(0.88f, 1.05f, ease);
                ghostRt.localScale = new Vector3(sc, sc, 1f);
                yield return null;
            }

            Destroy(ghostGo);

            // Pop destination altar tile on landing
            if (selecting && altarIdx >= 0 && altarIdx < MaxAltarTiles && _altarSlotBtns[altarIdx].gameObject.activeSelf)
            {
                _altarSlotBtns[altarIdx].transform.localScale = new Vector3(1.22f, 1.22f, 1f);
                float pt = 0f;
                while (pt < 0.08f)
                {
                    pt += Time.deltaTime;
                    float s = Mathf.Lerp(1.22f, 1f, pt / 0.08f);
                    _altarSlotBtns[altarIdx].transform.localScale = new Vector3(s, s, 1f);
                    yield return null;
                }
                _altarSlotBtns[altarIdx].transform.localScale = Vector3.one;
            }
        }

        // ==================== FULL MULTI-PHASE ATTACK & COUNTER-ATTACK ANIMATIONS ====================

        private void OnAttackClicked()
        {
            if (_isBusyAnimating || _pauseDialogOverlay.activeSelf) return;
            var preview = _battle.PreviewCurrentWord();
            if (!preview.IsValid)
            {
                _audio.PlaySfx("buzzer", 0.85f);
                SetCombatLog(string.IsNullOrEmpty(preview.Word) ? "Select at least 3 letters!" : $"'{preview.Word}' is not in the dictionary.");
                return;
            }
            StartCoroutine(ExecuteAttackCoroutine());
        }

        private IEnumerator ExecuteAttackCoroutine()
        {
            _isBusyAnimating = true;
            var preview = _battle.PreviewCurrentWord();
            int usedTileCount = _battle.Grid.SelectedTiles.Count;

            // Snapshot enemy & lex HP before resolving turn
            float enemyHpBefore = _battle.CurrentEnemy.CurrentHealth;
            float lexHpBefore = _lex.CurrentHealth;

            // Execute core combat logic (we animate the visual timeline step by step!)
            var outcome = _battle.SubmitCurrentWord();
            if (!outcome.PlayerActionSucceeded)
            {
                _isBusyAnimating = false;
                yield break;
            }
            _chWordsSpelled++;
            if (outcome.WordResult != null && outcome.WordResult.Word != null && outcome.WordResult.Word.Length > _chLongestWord.Length)
                _chLongestWord = outcome.WordResult.Word;

            // PHASE 1: Word Power Charge on Altar + Lex Word Power Voice!
            _audio.PlaySfx("word_power", 0.9f);
            if (WordPowerVoices.TryGetValue(outcome.WordResult.WordPowerLabel, out string wpVoice))
                _audio.PlaySfx(wpVoice, 1.0f);

            for (int i = 0; i < Mathf.Min(usedTileCount, MaxAltarTiles); i++)
            {
                if (_altarSlotImgs[i] != null) _altarSlotImgs[i].color = new Color(1f, 0.95f, 0.45f);
                if (_altarSlotBtns[i] != null) _altarSlotBtns[i].transform.localScale = new Vector3(1.18f, 1.18f, 1f);
            }
            yield return new WaitForSeconds(0.20f);

            // PHASE 2: Real Multi-Frame PopCap Lex Attack Animation (normal attack1 OR epic backflip attack_big!) + Spinning Star Projectile!
            bool bigAttack = outcome.WordResult.Word.Length >= 5 || outcome.DamageDealtToEnemy >= 1.5f;
            string lexClip = bigAttack ? "attack_big" : "attack";
            if (_lexAnim != null)
                _lexAnim.PlayOnce(lexClip, fps: 14f, returnToIdle: true);

            _audio.PlaySfx(bigAttack ? "lexbeam" : "lex_chomp", 0.9f);
            Vector3 projStart = _altarTilesRowRect.position;
            Vector3 projEnd = _enemySpriteImage.rectTransform.position;
            _projectileVfxImage.enabled = true;
            _projectileVfxImage.rectTransform.position = projStart;
            _projectileVfxImage.color = bigAttack ? new Color(1f, 0.88f, 0.25f, 1f) : Color.white;
            float projScale = bigAttack ? 1.35f : 0.95f;
            _projectileVfxImage.rectTransform.localScale = new Vector3(projScale, projScale, 1f);

            float t = 0f;
            float lungeDur = bigAttack ? 0.42f : 0.32f;
            int spinIdx = 0;
            while (t < lungeDur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / lungeDur);
                _lexAnimX = Mathf.Sin(u * Mathf.PI) * 0.16f;
                _lexAnimY = Mathf.Sin(u * Mathf.PI) * 0.04f;
                Vector3 p = Vector3.Lerp(projStart, projEnd, u);
                p.y += Mathf.Sin(u * Mathf.PI) * 70f;
                _projectileVfxImage.rectTransform.position = p;
                _projectileVfxImage.rectTransform.Rotate(0f, 0f, 540f * Time.deltaTime);
                int nf = Mathf.FloorToInt(t * 24f) % 6;
                if (nf != spinIdx)
                {
                    spinIdx = nf;
                    var ssp = _db.GetSprite($"Sliced/star_spin_{spinIdx}");
                    if (ssp != null) _projectileVfxImage.sprite = ssp;
                }
                yield return null;
            }
            _projectileVfxImage.enabled = false;
            _lexAnimX = 0f;
            _lexAnimY = 0f;

            // PHASE 3: Enemy Real PopCap Flinch/Death + Impact Burst + Sparkle Explosion + Heart Shards + Screen Shake!
            bool heavyHit = outcome.DamageDealtToEnemy >= 1.5f;
            _audio.PlaySfx(outcome.DamageDealtToEnemy >= 2.0f ? "LargeImpact_01" : "SwordSpearImpact_WithWoosh", 1.0f);
            StartCoroutine(PlayImpactBurst(_enemySpriteImage.rectTransform.position, heavyHit ? 1.85f : 1.35f));
            StartCoroutine(SpawnSparkleBurst(_enemySpriteImage.rectTransform.position, bigAttack ? 10 : 6, bigAttack ? "red" : "blue"));
            if (_enemyHearts[0] != null)
                StartCoroutine(SpawnHeartShardsBurst(_enemyHearts[0].rectTransform.position, Mathf.Clamp(Mathf.CeilToInt(outcome.DamageDealtToEnemy * 2f), 2, 7)));
            if (heavyHit)
                StartCoroutine(PlayArenaShake(outcome.DamageDealtToEnemy >= 2.5f ? 14f : 8f, 0.28f));

            StartCoroutine(PlayFloatingDamage(_enemySpriteImage.rectTransform.position,
                $"-{outcome.DamageDealtToEnemy:0.##}", new Color(1f, 0.92f, 0.25f)));

            // Select matching PopCap Overkill banner + announcer voice when defeating an enemy!
            int okIdx = Random.Range(0, OverkillPairs.Length);
            if (outcome.EnemyDefeated && _overkillBannerImage != null)
            {
                var okSp = _db.GetSprite(OverkillPairs[okIdx].banner);
                if (okSp != null) _overkillBannerImage.sprite = okSp;
                StartCoroutine(PopBannerSlam(_overkillBannerImage.rectTransform));
            }
            ShowFloatingBanner($"{outcome.WordResult.WordPowerLabel}", outcome.EnemyDefeated);

            if (outcome.WasBonusWord && !outcome.EnemyDefeated)
            {
                ShowCustomStatusBanner("Effects/statustext_bonusword");
                if (outcome.LexHealAmount > 0f)
                {
                    StartCoroutine(SpawnSparkleBurst(_lexSpriteImage.rectTransform.position, 6, "blue"));
                    StartCoroutine(PlayFloatingDamage(_lexSpriteImage.rectTransform.position, $"+{outcome.LexHealAmount:0.##} HP", new Color(0.45f, 1f, 0.65f)));
                }
            }

            // Update Enemy hearts visually now
            UpdateHeartRow(_enemyHearts, _battle.CurrentEnemy.CurrentHealth, _battle.CurrentEnemy.MaxHealth);
            _enemyNameLabelText.text = $"{_battle.CurrentEnemy.Data.name} ({_battle.CurrentEnemy.CurrentHealth:0.##}/{_battle.CurrentEnemy.MaxHealth:0.##})";

            // Trigger enemy's REAL PopCap flinch/death animation + hit flash & knockback!
            if (_enemyAnim != null)
                _enemyAnim.PlayOnce(outcome.EnemyDefeated ? "death" : "flinch", fps: 12f, returnToIdle: !outcome.EnemyDefeated);

            _enemySpriteImage.color = new Color(1f, 0.30f, 0.30f, 1f);
            for (int i = 0; i < 6; i++)
            {
                _enemyAnimX = (i % 2 == 0) ? 0.024f : -0.014f;
                yield return new WaitForSeconds(0.05f);
            }
            _enemyAnimX = 0f;
            _enemySpriteImage.color = Color.white;

            // Refill board with smooth gravity drop-in & gem spawn chime + sparkles!
            RefreshBattleUI();
            PlayBoardDropAnimation();
            if (outcome.WordResult.SpawnedGem != GemType.None)
            {
                _audio.PlaySfx("gemspawn", 0.95f);
                StartCoroutine(SpawnSparkleBurst(_altarTilesRowRect.position, 8, "blue"));
            }

            SetCombatLog(outcome.Message);
            yield return new WaitForSeconds(0.32f);

            // PHASE 4A: Enemy Defeated -> Enemy Death SFX -> 10-Frame Rising Gravestone + Smoke + Glow + XP Bar Flash + Next Enemy!
            if (outcome.EnemyDefeated)
            {
                _chEnemiesDefeated++;
                if (_battle.CurrentEnemy != null && _battle.CurrentEnemy.Data != null)
                {
                    _chXpEarned += _battle.CurrentEnemy.Data.xp;
                    string deathSfx = GetCreatureDeathSfx(_battle.CurrentEnemy.Data);
                    if (!string.IsNullOrEmpty(deathSfx)) _audio.PlaySfx(deathSfx, 0.85f);
                }

                _audio.PlaySfx(OverkillPairs[okIdx].voice, 1.0f);
                _audio.PlaySfx("XPGain4", 0.9f);
                StartCoroutine(PlayXpBarFlash(outcome.LeveledUp));
                if (_lexAnim != null) _lexAnim.PlayOnce("victory", fps: 12f, returnToIdle: true);

                yield return new WaitForSeconds(0.25f);
                float dt = 0f;
                while (dt < 0.28f)
                {
                    dt += Time.deltaTime;
                    float u = dt / 0.28f;
                    _enemyAnimY = -0.14f * u;
                    _enemySpriteImage.color = new Color(1f, 1f, 1f, 1f - u);
                    yield return null;
                }
                _enemyAnimY = 0f;
                _enemySpriteImage.enabled = false;

                // Full 10-Frame PopCap Gravestone Rising Animation + Billowing Smoke + Ground Glow!
                yield return StartCoroutine(PlayGravestoneRiseCoroutine());

                if (outcome.DroppedPotion.HasValue)
                {
                    _audio.PlaySfx("potionpickup", 0.95f);
                    StartCoroutine(SpawnSparkleBurst(_lexSpriteImage.rectTransform.position, 8, "blue"));
                    StartCoroutine(PlayFloatingDamage(_lexSpriteImage.rectTransform.position, $"+1 {outcome.DroppedPotion.Value} Potion!", new Color(0.45f, 1f, 0.65f)));
                }

                if (outcome.LeveledUp)
                {
                    _audio.PlaySfx("lex_levelup", 1.0f);
                    _audio.PlaySfx("crowdcheer", 0.85f);
                    _audio.PlaySfx("firework1", 0.85f);
                    _levelUpDetailText.text = outcome.LevelUpMessage;
                    if (_levelUpStatIconImage != null)
                    {
                        string iconName = outcome.LevelUpStatIndex == 0 ? "levelup_icon_hp" : (outcome.LevelUpStatIndex == 1 ? "levelup_icon_atk" : "levelup_icon_def");
                        _levelUpStatIconImage.sprite = _db.GetSprite($"Sliced/{iconName}");
                    }
                    _levelUpOverlay.SetActive(true);
                    yield return new WaitForSeconds(2.2f);
                    _levelUpOverlay.SetActive(false);
                }
                else
                {
                    yield return new WaitForSeconds(0.55f);
                }

                if (_gravestoneImage != null) _gravestoneImage.enabled = false;
                if (_gravestoneGlowImage != null) _gravestoneGlowImage.enabled = false;
                if (_gravestoneSmokeImage != null) _gravestoneSmokeImage.enabled = false;

                if (_campaign.AdvanceWave())
                {
                    var next = _campaign.GetCurrentWaveEnemy();
                    int totalW = _campaign.CurrentChapter.enemies != null ? _campaign.CurrentChapter.enemies.Length : 1;
                    int prevWave = Mathf.Max(0, _campaign.CurrentWaveIndex - 1);
                    int currWave = _campaign.CurrentWaveIndex;
                    SaveProgress();

                    // SMOOTH SCROLLING ARENA + TOP MINI-MAP + ZOOMED CHAPTER PROGRESS STRIP + MILESTONE BANNERS!
                    SetCombatLog($"Victory! Lex marches forward on the map toward {next.name}...");
                    yield return StartCoroutine(AnimateMiniMapAndArenaAdvanceCoroutine(prevWave, currWave, totalW, next));

                    _enemySpriteImage.enabled = true;
                    _enemySpriteImage.color = Color.white;
                    _battle.StartEncounter(next);
                    SetCombatLog($"Wave {currWave + 1}/{totalW} — Defeat {next.name}!");
                    RefreshBattleUI();
                    yield return StartCoroutine(SlideEnemyInCoroutine());
                }
                else
                {
                    // Mark Chapter Completed & Save Progress!
                    int completedBk = _campaign.CurrentBookIndex;
                    int completedCh = _campaign.CurrentChapterIndex;
                    _completedChapters.Add($"{completedBk}-{completedCh}");
                    SaveProgress();

                    // Fill battle mini-map to 100% cleared!
                    SetProgressBarFill(_miniMapProgressFill, 1f);
                    for (int i = 0; i < _miniMapWaveDots.Length; i++)
                        if (_miniMapWaveDots[i].gameObject.activeSelf)
                            _miniMapWaveDots[i].color = new Color(0.30f, 1f, 0.42f);

                    _audio.PlaySfx("newtreasure", 1.0f);
                    _audio.PlaySfx("crowdcheer", 0.9f);
                    _audio.PlaySfx("firework1", 0.85f);
                    ShowFloatingBanner("CHAPTER COMPLETE!", true);
                    yield return new WaitForSeconds(1.1f);

                    int nextCh = (completedCh + 1) % _campaign.CurrentBook.chapters.Length;
                    int nextBk = completedBk + (nextCh == 0 ? 1 : 0);
                    if (nextBk >= _campaign.Books.books.Length) nextBk = 0;
                    _pendingNextBookAfterVictory = nextBk;
                    _pendingNextChAfterVictory = nextCh;
                    _pendingCompletedBookAfterVictory = completedBk;
                    _pendingCompletedChAfterVictory = completedCh;

                    ShowChapterCompleteOverlay(completedBk, completedCh);
                    _isBusyAnimating = false;
                    yield break;
                }

                _isBusyAnimating = false;
                yield break;
            }

            // PHASE 4B: Enemy Counter-Attack Sequence!
            if (outcome.DamageDealtToLex > 0 || !string.IsNullOrEmpty(outcome.EnemyAttackName))
            {
                yield return StartCoroutine(PlayEnemyCounterAttackCoroutine(outcome));
            }

            if (outcome.LexDefeated)
            {
                _audio.PlaySfx("buzzer", 0.95f);
                SetCombatLog("Lex fell! Returning to Chapter Map (XP preserved).");
                yield return new WaitForSeconds(1.2f);
                _isBusyAnimating = false;
                ShowScreen(GameScreen.BookMap);
                yield break;
            }

            if (_lex.CurrentHealth <= 1.0f && lexHpBefore > 1.0f)
                _audio.PlaySfx("low_health", 0.9f);

            RefreshBattleUI();
            _isBusyAnimating = false;
        }

        private IEnumerator PlayEnemyCounterAttackCoroutine(TurnOutcome outcome)
        {
            // Authentic PopCap "Enemy is Attacking..." button swap!
            var enemyAtkBtnSp = _db.GetSprite("Sliced/btn_enemy_attacking");
            if (_attackBtnImage != null && enemyAtkBtnSp != null)
                _attackBtnImage.sprite = enemyAtkBtnSp;

            // Pop Enemy Comic Speech Bubble above the enemy's head!
            if (_enemySpeechBubble != null && !string.IsNullOrEmpty(outcome.EnemyAttackName))
            {
                _enemySpeechText.text = $"{outcome.EnemyAttackName}!";
                _enemySpeechBubble.SetActive(true);
                StartCoroutine(PopBannerSlam(_enemySpeechBubble.GetComponent<RectTransform>()));
            }

            // Play authentic creature-specific battle roar / attack SFX!
            if (_battle.CurrentEnemy != null && _battle.CurrentEnemy.Data != null)
            {
                string cSfx = GetCreatureAttackSfx(_battle.CurrentEnemy.Data, outcome.EnemyAttackName);
                if (!string.IsNullOrEmpty(cSfx)) _audio.PlaySfx(cSfx, 0.9f);
            }

            // Play the enemy's REAL multi-frame PopCap attack animation (spear thrust, snake beam, bite, smash!)
            if (_enemyAnim != null)
                _enemyAnim.PlayOnce("attack", fps: 13f, returnToIdle: true);

            float t = 0f;
            float dur = 0.36f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                _enemyAnimX = -Mathf.Sin(u * Mathf.PI) * 0.14f;
                _enemyAnimY = Mathf.Sin(u * Mathf.PI) * 0.03f;
                yield return null;
            }
            _enemyAnimX = 0f;
            _enemyAnimY = 0f;

            // Handle Dodged Attack!
            if (outcome.EnemyDodged)
            {
                _audio.PlaySfx("warpout", 0.9f);
                StartCoroutine(PlayFloatingDamage(_lexSpriteImage.rectTransform.position, "DODGED!", new Color(0.55f, 0.95f, 1f)));
                yield return new WaitForSeconds(0.45f);
                if (_enemySpeechBubble != null) _enemySpeechBubble.SetActive(false);
                yield break;
            }

            // Handle Elemental / Tile Hazard VFX & Authentic PopCap SFX!
            if (outcome.EnemyEffectsTriggered != null)
            {
                foreach (var eff in outcome.EnemyEffectsTriggered)
                {
                    switch (eff)
                    {
                        case "FireAilment":
                        case "FireTileEffect":
                            _audio.PlaySfx("fire1", 0.95f);
                            StartCoroutine(PlayElementalFlash(new Color(1f, 0.42f, 0.08f, 0.42f)));
                            StartCoroutine(SpawnSparkleBurst(_lexSpriteImage.rectTransform.position, 8, "red"));
                            break;
                        case "PoisonAilment":
                            _audio.PlaySfx("Poison_Attack_01", 0.95f);
                            StartCoroutine(PlayElementalFlash(new Color(0.28f, 0.90f, 0.25f, 0.38f)));
                            break;
                        case "PoisonTileEffect":
                            _audio.PlaySfx("Tiles_Plagued_01", 0.95f);
                            StartCoroutine(PlayElementalFlash(new Color(0.35f, 0.85f, 0.22f, 0.35f)));
                            break;
                        case "PetrifyEffect":
                            _audio.PlaySfx("Petrify_Attack_01", 0.95f);
                            StartCoroutine(PlayElementalFlash(new Color(0.65f, 0.65f, 0.70f, 0.45f)));
                            break;
                        case "StunEffect":
                            _audio.PlaySfx("BoardStunned_01", 0.95f);
                            StartCoroutine(PlayElementalFlash(new Color(1f, 0.95f, 0.25f, 0.45f)));
                            break;
                        case "FreezeEffect":
                            _audio.PlaySfx("BoardFrozen_01", 0.95f);
                            StartCoroutine(PlayElementalFlash(new Color(0.35f, 0.85f, 1f, 0.48f)));
                            break;
                        case "DestroyedTileEffect":
                            _audio.PlaySfx("Tiles_Smashed_01", 0.95f);
                            StartCoroutine(PlayArenaShake(10f, 0.25f));
                            break;
                        case "LockTileEffect":
                            _audio.PlaySfx("Lockit", 0.95f);
                            break;
                        case "DamageMultiplierEffect":
                            _audio.PlaySfx("PowerDown_01", 0.95f);
                            break;
                    }
                }
            }

            // Enemy Heal VFX!
            if (outcome.EnemyHealed)
            {
                _audio.PlaySfx("heal2", 0.85f);
                StartCoroutine(SpawnSparkleBurst(_enemySpriteImage.rectTransform.position, 8, "blue"));
                StartCoroutine(PlayFloatingDamage(_enemySpriteImage.rectTransform.position, "+1.5 HP!", new Color(0.45f, 1f, 0.55f)));
                UpdateHeartRow(_enemyHearts, _battle.CurrentEnemy.CurrentHealth, _battle.CurrentEnemy.MaxHealth);
            }

            // Impact on Lex with Lex's REAL PopCap flinch animation + Heart Shards + Screen Shake!
            if (outcome.DamageDealtToLex > 0)
            {
                _audio.PlaySfx(outcome.DamageDealtToLex >= 1.25f ? "LargeImpact_01" : "SmallImpact_01", 0.95f);
                StartCoroutine(PlayImpactBurst(_lexSpriteImage.rectTransform.position, outcome.DamageDealtToLex >= 1.25f ? 1.55f : 1.15f));
                StartCoroutine(SpawnSparkleBurst(_lexSpriteImage.rectTransform.position, 6, "red"));
                if (_lexHearts[0] != null)
                    StartCoroutine(SpawnHeartShardsBurst(_lexHearts[0].rectTransform.position, Mathf.Clamp(Mathf.CeilToInt(outcome.DamageDealtToLex * 2f), 2, 6)));
                if (outcome.DamageDealtToLex >= 1.0f || (_battle.CurrentEnemy != null && _battle.CurrentEnemy.Data.isBoss))
                    StartCoroutine(PlayArenaShake(9f, 0.24f));

                StartCoroutine(PlayFloatingDamage(_lexSpriteImage.rectTransform.position,
                    $"-{outcome.DamageDealtToLex:0.##}", new Color(1f, 0.32f, 0.28f)));

                UpdateHeartRow(_lexHearts, _lex.CurrentHealth, _lex.MaxHealth);
                _lexHpLabelText.text = $"Lv.{_lex.Level}  HP: {_lex.CurrentHealth:0.##}/{_lex.MaxHealth:0.##}  XP: {_lex.XP}";

                if (_lexAnim != null) _lexAnim.PlayOnce("flinch", fps: 13f, returnToIdle: true);
                _lexSpriteImage.color = new Color(1f, 0.35f, 0.35f, 1f);
                for (int i = 0; i < 5; i++)
                {
                    _lexAnimX = (i % 2 == 0) ? -0.022f : 0.014f;
                    yield return new WaitForSeconds(0.05f);
                }
                _lexAnimX = 0f;
                _lexSpriteImage.color = Color.white;
            }

            if (!string.IsNullOrEmpty(outcome.ResistedStatusBanner))
            {
                ShowCustomStatusBanner(outcome.ResistedStatusBanner);
            }
            else if (_lex.StatusEffects.Count > 0)
            {
                var latest = _lex.StatusEffects[_lex.StatusEffects.Count - 1];
                ShowStatusBanner(latest.Type);
            }

            yield return new WaitForSeconds(0.28f);
            if (_enemySpeechBubble != null) _enemySpeechBubble.SetActive(false);
        }

        private IEnumerator PlayGravestoneRiseCoroutine()
        {
            if (_gravestoneImage == null) yield break;
            _gravestoneImage.enabled = true;
            _gravestoneImage.transform.localScale = Vector3.one;
            if (_gravestoneGlowImage != null) _gravestoneGlowImage.enabled = true;
            if (_gravestoneSmokeImage != null) _gravestoneSmokeImage.enabled = true;

            for (int f = 0; f < 10; f++)
            {
                var gsp = _db.GetSprite($"Sliced/gravestone_{f}");
                if (gsp != null) _gravestoneImage.sprite = gsp;
                if (_gravestoneSmokeImage != null)
                {
                    var ssp = _db.GetSprite($"Sliced/gravestone_smoke_{f}");
                    if (ssp != null) _gravestoneSmokeImage.sprite = ssp;
                }
                if (_gravestoneGlowImage != null)
                    _gravestoneGlowImage.color = new Color(1f, 0.94f, 0.55f, Mathf.Sin((f / 9f) * Mathf.PI) * 0.9f);
                yield return new WaitForSeconds(0.036f);
            }
            if (_gravestoneSmokeImage != null) _gravestoneSmokeImage.enabled = false;
            if (_gravestoneGlowImage != null) _gravestoneGlowImage.color = new Color(1f, 0.94f, 0.55f, 0.45f);
        }

        private IEnumerator PlayArenaShake(float magnitude, float duration)
        {
            if (_arenaStageRect == null) yield break;
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float decay = 1f - Mathf.Clamp01(t / duration);
                float ox = (Random.value * 2f - 1f) * magnitude * decay;
                float oy = (Random.value * 2f - 1f) * magnitude * 0.65f * decay;
                _arenaStageRect.anchoredPosition = new Vector2(ox, oy);
                yield return null;
            }
            _arenaStageRect.anchoredPosition = Vector2.zero;
        }

        private IEnumerator SpawnHeartShardsBurst(Vector3 originWorldPos, int count)
        {
            for (int i = 0; i < count; i++)
                StartCoroutine(SingleParticleArc(originWorldPos, $"Sliced/heartbit_{Random.Range(3, 7)}", 24f, Random.Range(-110f, 110f), Random.Range(50f, 130f), 0.55f, Color.white));
            yield break;
        }

        private IEnumerator SpawnSparkleBurst(Vector3 originWorldPos, int count, string colorSet)
        {
            for (int i = 0; i < count; i++)
            {
                string spPath = (i % 3 == 0)
                    ? (colorSet == "red" ? "Root/star_orange" : "Root/star_yellow")
                    : $"Sliced/sparkle_{colorSet}_{Random.Range(0, 6)}";
                StartCoroutine(SingleParticleArc(originWorldPos, spPath, Random.Range(24f, 44f), Random.Range(-150f, 150f), Random.Range(70f, 180f), 0.48f, Color.white));
            }
            yield break;
        }

        private IEnumerator SingleParticleArc(Vector3 startPos, string spritePath, float size, float vx, float vy, float dur, Color tint)
        {
            var sp = _db.GetSprite(spritePath);
            if (sp == null || _battleScreen == null) yield break;
            var go = CreatePanel("VfxParticle", _battleScreen.transform, tint, sp);
            var img = go.GetComponent<Image>();
            img.raycastTarget = false;
            img.preserveAspect = true;
            var rt = img.rectTransform;
            rt.sizeDelta = new Vector2(size, size);
            rt.position = startPos;

            float rotSpeed = Random.Range(-420f, 420f);
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                float dx = vx * t;
                float dy = vy * t - 360f * t * t;
                rt.position = startPos + new Vector3(dx, dy, 0f);
                rt.Rotate(0f, 0f, rotSpeed * Time.deltaTime);
                float sc = Mathf.Lerp(1.1f, 0.25f, u);
                rt.localScale = new Vector3(sc, sc, 1f);
                img.color = new Color(tint.r, tint.g, tint.b, 1f - u * u);
                yield return null;
            }
            Destroy(go);
        }

        private IEnumerator PlayElementalFlash(Color flashColor)
        {
            if (_purifyWaveOverlay == null) yield break;
            _purifyWaveOverlay.enabled = true;
            float dur = 0.36f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float a = Mathf.Sin((t / dur) * Mathf.PI) * flashColor.a;
                _purifyWaveOverlay.color = new Color(flashColor.r, flashColor.g, flashColor.b, a);
                yield return null;
            }
            _purifyWaveOverlay.enabled = false;
        }

        private IEnumerator PlayXpBarFlash(bool showBarFullBanner)
        {
            if (showBarFullBanner && _xpBarFlashImage != null)
            {
                _xpBarFlashImage.enabled = true;
                float dur = 0.65f;
                float t = 0f;
                while (t < dur)
                {
                    t += Time.deltaTime;
                    float a = Mathf.Sin((t / dur) * Mathf.PI);
                    _xpBarFlashImage.color = new Color(0.65f, 1f, 1f, a);
                    yield return null;
                }
                _xpBarFlashImage.enabled = false;
            }
            else if (_xpBarFillImage != null)
            {
                float dur = 0.45f;
                float t = 0f;
                while (t < dur)
                {
                    t += Time.deltaTime;
                    float pulse = Mathf.Sin((t / dur) * Mathf.PI);
                    _xpBarFillImage.color = Color.Lerp(Color.white, new Color(1f, 1f, 0.55f, 1f), pulse);
                    yield return null;
                }
                _xpBarFillImage.color = Color.white;
            }
        }

        private IEnumerator PopBannerSlam(RectTransform rt)
        {
            if (rt == null) yield break;
            float t = 0f;
            float dur = 0.20f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                float s = u < 0.7f ? Mathf.Lerp(0.35f, 1.18f, u / 0.7f) : Mathf.Lerp(1.18f, 1f, (u - 0.7f) / 0.3f);
                rt.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            rt.localScale = Vector3.one;
        }

        private void ShowCustomStatusBanner(string spritePath)
        {
            var sp = _db.GetSprite(spritePath);
            if (sp != null && _statusBannerImage != null)
            {
                _statusBannerImage.sprite = sp;
                _statusBannerImage.enabled = true;
                _bannerTimer = 1.6f;
                StartCoroutine(PopBannerSlam(_statusBannerImage.rectTransform));
            }
        }

        private static string GetCreatureAttackSfx(CreatureData c, string attackName)
        {
            string key = ((c.id ?? "") + " " + (c.name ?? "") + " " + (attackName ?? "")).ToLowerInvariant();
            if (key.Contains("dragon") || key.Contains("hydra") || key.Contains("wyrm")) return "dragon_roar";
            if (key.Contains("wolf") || key.Contains("hound") || key.Contains("cerberus") || key.Contains("dog")) return "Dog_Barking_01";
            if (key.Contains("snake") || key.Contains("medusa") || key.Contains("gorgon") || key.Contains("cobra") || key.Contains("serpent")) return "Snake_Hiss_01";
            if (key.Contains("arrow") || key.Contains("bow") || key.Contains("archer")) return "Arrow_Shot_01";
            if (key.Contains("skeleton") || key.Contains("skull") || key.Contains("mummy")) return "Skeleton_Warcry_01";
            if (key.Contains("giant") || key.Contains("cyclops") || key.Contains("titan") || key.Contains("minotaur") || key.Contains("golem")) return "GiantGruntEcho2";
            if (key.Contains("witch") || key.Contains("siren") || key.Contains("harpy") || key.Contains("circe")) return "Witchy_Laugh_01";
            if (key.Contains("ghost") || key.Contains("wraith") || key.Contains("shade") || key.Contains("spectre")) return "Fading_Ghostly_Wail_01";
            if (key.Contains("elephant") || key.Contains("mammoth")) return "Elephant_01";
            if (key.Contains("eagle") || key.Contains("roc") || key.Contains("griffin") || key.Contains("phoenix")) return "Eagle_Cry_01";
            if (key.Contains("bite") || key.Contains("chomp") || key.Contains("fang")) return "bite_01";
            if (key.Contains("spear") || key.Contains("sword") || key.Contains("slash") || key.Contains("axe") || key.Contains("blade")) return "Slicing_Attack_01";
            if (key.Contains("lightning") || key.Contains("thunder") || key.Contains("bolt")) return "Lightning_Attack_01";
            return "male_low_warcry";
        }

        private static string GetCreatureDeathSfx(CreatureData c)
        {
            string key = ((c.id ?? "") + " " + (c.name ?? "")).ToLowerInvariant();
            if (key.Contains("dragon") || key.Contains("hydra")) return "dragon_death";
            if (key.Contains("wolf") || key.Contains("hound") || key.Contains("cerberus")) return "Dog_Whimper_01";
            if (key.Contains("bat") || key.Contains("harpy")) return "Bat_Death_01";
            if (key.Contains("elephant")) return "Elephant_Death_01";
            if (key.Contains("witch") || key.Contains("siren") || key.Contains("medusa")) return "Female_Groan_01";
            if (key.Contains("ghost") || key.Contains("wraith")) return "Fading_Ghostly_Wail_02";
            return "Slump_Small_01";
        }

        private static int GetStatusIconIndex(AilmentType type) => type switch
        {
            AilmentType.Burn => 0,
            AilmentType.Poison => 1,
            AilmentType.Bleed => 2,
            AilmentType.Weaken => 3,
            AilmentType.Stun => 4,
            AilmentType.Freeze => 5,
            AilmentType.Petrify => 6,
            AilmentType.PowerUp => 7,
            _ => 8
        };

        private IEnumerator AnimateMiniMapAndArenaAdvanceCoroutine(int fromWave, int toWave, int totalWaves, CreatureData nextEnemy)
        {
            int bkIdx = _campaign.CurrentBookIndex;
            int chIdx = _campaign.CurrentChapterIndex;
            var ch = _campaign.CurrentChapter;
            int waves = Mathf.Clamp(totalWaves, 1, _miniMapWaveDots.Length);
            float xStart = waves <= 1 ? 0.12f : Mathf.Lerp(0.09f, 0.91f, Mathf.Clamp01(fromWave / (float)(waves - 1)));
            float xEnd = waves <= 1 ? 0.91f : Mathf.Lerp(0.09f, 0.91f, Mathf.Clamp01(toWave / (float)(waves - 1)));
            bool isBossNext = (toWave == waves - 1) || (nextEnemy != null && nextEnemy.isBoss);
            bool isCheckpoint = (toWave == waves / 2 && waves >= 3 && !isBossNext);

            // Mark previous wave dot as cleared (bright green) on top mini-map
            if (fromWave >= 0 && fromWave < _miniMapWaveDots.Length)
                _miniMapWaveDots[fromWave].color = new Color(0.30f, 1f, 0.42f);

            // Populate & pop the Zoomed Chapter Progress Card so progression is unmistakable on mobile!
            if (_zoomProgressCard != null)
            {
                _zoomProgressCard.SetActive(true);
                _zoomProgressHeaderText.text = isBossNext
                    ? $"CHAPTER {ch.chapterNumber} PROGRESS  —  FINAL BOSS AHEAD! ({toWave + 1}/{waves})"
                    : $"CHAPTER {ch.chapterNumber} PROGRESS  —  ADVANCING TO WAVE {toWave + 1} / {waves}";
                _zoomProgressFooterText.text = nextEnemy != null
                    ? (isBossNext ? $"Approaching Boss: {nextEnemy.name}!" : $"Next Foe: {nextEnemy.name}")
                    : "Advancing through Chapter...";

                var mmSp = _db.GetMiniMapSprite(bkIdx, chIdx);
                if (mmSp != null && _zoomMiniMapBg != null) _zoomMiniMapBg.sprite = mmSp;
                var bossSp = _db.GetMiniMapBossIcon(bkIdx, chIdx);
                if (bossSp != null && _zoomMiniMapBossIcon != null) _zoomMiniMapBossIcon.sprite = bossSp;

                for (int i = 0; i < _zoomMiniMapDots.Length; i++)
                {
                    if (i >= waves)
                    {
                        _zoomMiniMapDots[i].gameObject.SetActive(false);
                        _zoomMiniMapChecks[i].gameObject.SetActive(false);
                        continue;
                    }
                    _zoomMiniMapDots[i].gameObject.SetActive(true);
                    float dx = waves == 1 ? 0.5f : Mathf.Lerp(0.09f, 0.91f, i / (float)(waves - 1));
                    var drt = _zoomMiniMapDots[i].rectTransform;
                    drt.anchorMin = new Vector2(dx, 0.50f);
                    drt.anchorMax = new Vector2(dx, 0.50f);
                    drt.anchoredPosition = Vector2.zero;

                    bool cleared = i <= fromWave;
                    bool isBossDot = (i == waves - 1);
                    _zoomMiniMapDots[i].color = cleared
                        ? new Color(0.30f, 1f, 0.42f)
                        : (isBossDot ? new Color(1f, 0.28f, 0.25f) : new Color(1f, 0.90f, 0.35f));

                    _zoomMiniMapChecks[i].gameObject.SetActive(cleared);
                    var crt = _zoomMiniMapChecks[i].rectTransform;
                    crt.anchorMin = new Vector2(dx, 0.72f);
                    crt.anchorMax = new Vector2(dx, 0.72f);
                    crt.anchoredPosition = Vector2.zero;
                }
            }

            if (_lexAnim != null) _lexAnim.PlayOnce("victory", fps: 12f, returnToIdle: true);
            _audio.PlaySfx("click1", 0.85f);

            // Smoothly scroll the arena left while Lex marches & BOTH top + zoomed mini-maps animate!
            float dur = 1.25f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                float smooth = u * u * (3f - 2f * u);
                float curX = Mathf.Lerp(xStart, xEnd, smooth);
                float hop = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 4f));

                // 1. Scroll dual arena backgrounds smoothly to the left!
                if (_arenaBgImage != null && _arenaBgImage2 != null)
                {
                    SetRect(_arenaBgImage.rectTransform, new Vector2(-smooth, 0f), new Vector2(1f - smooth, 1f));
                    SetRect(_arenaBgImage2.rectTransform, new Vector2(1f - smooth, 0f), new Vector2(2f - smooth, 1f));
                }

                // 2. Top Battle Mini-Map (inside ui_top.png) Lex medallion + golden progress bar!
                if (_miniMapLexPin != null)
                {
                    _miniMapLexPin.anchorMin = new Vector2(curX, 0.52f);
                    _miniMapLexPin.anchorMax = new Vector2(curX, 0.52f);
                    _miniMapLexPin.anchoredPosition = new Vector2(0f, hop * 5f);
                    float pinScale = 1.0f + 0.25f * Mathf.Sin(u * Mathf.PI);
                    _miniMapLexPin.localScale = new Vector3(pinScale, pinScale, 1f);
                }
                SetProgressBarFill(_miniMapProgressFill, curX);

                // 3. Zoomed Chapter Progress Mini-Map Lex medallion + golden progress bar!
                if (_zoomMiniMapLexPin != null)
                {
                    _zoomMiniMapLexPin.anchorMin = new Vector2(curX, 0.52f);
                    _zoomMiniMapLexPin.anchorMax = new Vector2(curX, 0.52f);
                    _zoomMiniMapLexPin.anchoredPosition = new Vector2(0f, hop * 10f);
                    float zScale = 1.0f + 0.22f * Mathf.Sin(u * Mathf.PI);
                    _zoomMiniMapLexPin.localScale = new Vector3(zScale, zScale, 1f);
                }
                SetProgressBarFill(_zoomMiniMapProgressFill, curX);

                // 4. Lex walk-hop forward across the scrolling arena!
                _lexAnimX = Mathf.Sin(u * Mathf.PI) * 0.11f;
                _lexAnimY = hop * 0.045f;
                yield return null;
            }

            // Hold destination beat briefly so player clearly sees Lex's new spot on the mini-map!
            _lexAnimX = 0f;
            _lexAnimY = 0f;
            if (_arenaBgImage != null) SetRect(_arenaBgImage.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f));
            if (_arenaBgImage2 != null) SetRect(_arenaBgImage2.rectTransform, new Vector2(1f, 0f), new Vector2(2f, 1f));
            if (_miniMapLexPin != null)
            {
                _miniMapLexPin.anchoredPosition = Vector2.zero;
                _miniMapLexPin.localScale = Vector3.one;
            }
            if (_zoomMiniMapLexPin != null)
            {
                _zoomMiniMapLexPin.anchoredPosition = Vector2.zero;
                _zoomMiniMapLexPin.localScale = Vector3.one;
            }
            yield return new WaitForSeconds(0.35f);
            if (_zoomProgressCard != null) _zoomProgressCard.SetActive(false);

            // PopCap Milestone Banners: CHECKPOINT REACHED! or BOSS BATTLE!
            if (isBossNext && _milestoneBannerImage != null)
            {
                var sp = _db.GetSprite("Board/bossbattle_text");
                if (sp != null)
                {
                    _milestoneBannerImage.sprite = sp;
                    _milestoneBannerImage.enabled = true;
                    _audio.PlaySfx("v_bossbattle", 1.0f);
                    _audio.PlayBgm("bgm_boss", 0.42f);
                    yield return new WaitForSeconds(0.95f);
                    _milestoneBannerImage.enabled = false;
                }
            }
            else if (isCheckpoint && _milestoneBannerImage != null)
            {
                var sp = _db.GetSprite("Board/checkpointreached");
                if (sp != null)
                {
                    _milestoneBannerImage.sprite = sp;
                    _milestoneBannerImage.enabled = true;
                    _audio.PlaySfx("chaching", 0.9f);
                    yield return new WaitForSeconds(0.80f);
                    _milestoneBannerImage.enabled = false;
                }
            }
        }

        private void ShowChapterCompleteOverlay(int completedBookIdx, int completedChIdx)
        {
            if (_chapterCompleteOverlay == null)
            {
                OnChapterCompleteContinueClicked();
                return;
            }
            var bk = _db.Books.books[completedBookIdx];
            var ch = bk.chapters[completedChIdx];
            _chCompleteTitleText.text = $"{bk.title}  —  {ch.title} Cleared!";
            int trIdx = completedBookIdx * 10 + completedChIdx;
            string trName = (_db.Treasures?.treasures != null && trIdx < _db.Treasures.treasures.Length)
                ? _db.Treasures.treasures[trIdx].name
                : "Chapter Relic";
            if (_chCompleteTreasureImg != null)
                _chCompleteTreasureImg.sprite = _db.GetTreasureSprite(trIdx);

            _chCompleteStatsText.text =
                $"Enemies Vanquished:  {_chEnemiesDefeated}\n" +
                $"Words Spelled:  {_chWordsSpelled}\n" +
                $"Longest Word:  {(string.IsNullOrEmpty(_chLongestWord) ? "—" : _chLongestWord)}\n" +
                $"Chapter XP Earned:  +{_chXpEarned} XP\n" +
                $"Treasure Trophy:  {trName}";

            _chapterCompleteOverlay.SetActive(true);
        }

        private void OnChapterCompleteContinueClicked()
        {
            _audio.PlaySfx("click1", 0.9f);
            if (_chapterCompleteOverlay != null) _chapterCompleteOverlay.SetActive(false);
            _selectedBookIdx = _pendingNextBookAfterVictory;
            _selectedChapterIdx = _pendingNextChAfterVictory;
            if (_pendingNextBookAfterVictory == _pendingCompletedBookAfterVictory && _pendingCompletedChAfterVictory >= 0)
            {
                _pendingWalkFromCh = _pendingCompletedChAfterVictory;
                _pendingWalkToCh = _pendingNextChAfterVictory;
            }
            ShowScreen(GameScreen.BookMap);
        }

        private IEnumerator AnimateOverworldAdvanceCoroutine(int fromCh, int toCh)
        {
            if (fromCh < 0 || fromCh >= 10 || toCh < 0 || toCh >= 10 || _mapLexMarker == null) yield break;
            Vector2 a0 = _mapNodeBtns[fromCh].GetComponent<RectTransform>().anchorMin;
            Vector2 a1 = _mapNodeBtns[toCh].GetComponent<RectTransform>().anchorMin;
            Vector2 p0 = new Vector2(Mathf.Clamp(a0.x - 0.055f, 0.05f, 0.95f), Mathf.Clamp(a0.y + 0.045f, 0.08f, 0.90f));
            Vector2 p1 = new Vector2(Mathf.Clamp(a1.x - 0.055f, 0.05f, 0.95f), Mathf.Clamp(a1.y + 0.045f, 0.08f, 0.90f));
            _audio.PlaySfx("XPGain4", 0.95f);
            float dur = 1.2f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                Vector2 pos = Vector2.Lerp(p0, p1, u * u * (3f - 2f * u));
                pos.y += Mathf.Abs(Mathf.Sin(u * Mathf.PI * 5f)) * 0.028f;
                _mapLexMarker.anchorMin = pos;
                _mapLexMarker.anchorMax = pos;
                _mapLexMarker.anchoredPosition = Vector2.zero;
                float sc = 1.0f + 0.25f * Mathf.Sin(u * Mathf.PI);
                _mapLexMarker.localScale = new Vector3(sc, sc, 1f);
                yield return null;
            }
            _mapLexMarker.localScale = Vector3.one;
            RefreshMapUI();
        }

        private IEnumerator SlideEnemyInCoroutine()
        {
            _enemyAnimX = 0.35f;
            float t = 0f;
            while (t < 0.32f)
            {
                t += Time.deltaTime;
                float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.32f), 3f);
                _enemyAnimX = Mathf.Lerp(0.35f, 0f, ease);
                yield return null;
            }
            _enemyAnimX = 0f;
        }

        private IEnumerator PlayImpactBurst(Vector3 worldPos, float maxScale)
        {
            if (_impactVfxImage == null) yield break;
            _impactVfxImage.enabled = true;
            _impactVfxImage.rectTransform.position = worldPos;
            float t = 0f;
            float dur = 0.28f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                float s = Mathf.Lerp(0.35f, maxScale, u);
                _impactVfxImage.rectTransform.localScale = new Vector3(s, s, 1f);
                _impactVfxImage.color = new Color(1f, 1f, 1f, 1f - u);
                yield return null;
            }
            _impactVfxImage.enabled = false;
        }

        private IEnumerator PlayFloatingDamage(Vector3 worldPos, string text, Color color)
        {
            if (_floatingDamageText == null) yield break;
            _floatingDamageText.enabled = true;
            _floatingDamageText.text = text;
            _floatingDamageText.color = color;
            var rt = _floatingDamageText.rectTransform;
            rt.position = worldPos + new Vector3(0f, 35f, 0f);
            Vector3 start = rt.position;

            float t = 0f;
            float dur = 0.95f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                rt.position = start + new Vector3(0f, u * 75f, 0f);
                float alpha = u < 0.65f ? 1f : Mathf.Lerp(1f, 0f, (u - 0.65f) / 0.35f);
                _floatingDamageText.color = new Color(color.r, color.g, color.b, alpha);
                yield return null;
            }
            _floatingDamageText.enabled = false;
        }

        private void ShowStatusBanner(AilmentType type)
        {
            string path = type switch
            {
                AilmentType.PowerUp => "Effects/statustext_powerup",
                AilmentType.Poison => "Effects/statustext_poisoned",
                AilmentType.Burn => "Effects/statustext_burning",
                AilmentType.Bleed => "Effects/statustext_bleeding",
                AilmentType.Stun => "Effects/statustext_stunned",
                AilmentType.Petrify => "Effects/statustext_petrified",
                AilmentType.Freeze => "Effects/statustext_frozen",
                AilmentType.Weaken => "Effects/statustext_powerdown",
                _ => null
            };
            var sp = _db.GetSprite(path);
            if (sp != null && _statusBannerImage != null)
            {
                _statusBannerImage.sprite = sp;
                _statusBannerImage.enabled = true;
                _bannerTimer = 1.6f;
            }
        }

        private void ShowFloatingBanner(string text, bool showOverkill)
        {
            _bannerTimer = 1.5f;
            if (_floatingBannerText != null)
            {
                _floatingBannerText.text = text;
                _floatingBannerText.enabled = true;
            }
            if (_overkillBannerImage != null)
                _overkillBannerImage.enabled = showOverkill;
        }

        // ==================== SCRAMBLE & ANIMATED POTION POWER-UPS ====================

        private void OnScrambleClicked()
        {
            if (_isBusyAnimating || _pauseDialogOverlay.activeSelf) return;
            StartCoroutine(ScrambleCoroutine());
        }

        private IEnumerator ScrambleCoroutine()
        {
            _isBusyAnimating = true;
            _audio.PlaySfx("v_scramble", 1.0f);
            var outcome = _battle.ScrambleBoard();
            RefreshBattleUI();
            PlayBoardDropAnimation();
            SetCombatLog(outcome.Message);
            yield return new WaitForSeconds(0.32f);

            if (outcome.DamageDealtToLex > 0 || !string.IsNullOrEmpty(outcome.EnemyAttackName))
                yield return StartCoroutine(PlayEnemyCounterAttackCoroutine(outcome));

            if (outcome.LexDefeated)
            {
                _audio.PlaySfx("buzzer", 0.9f);
                yield return new WaitForSeconds(1.0f);
                _isBusyAnimating = false;
                ShowScreen(GameScreen.BookMap);
                yield break;
            }

            RefreshBattleUI();
            _isBusyAnimating = false;
        }

        private void OnPotionClicked(PotionType type)
        {
            if (_isBusyAnimating || _pauseDialogOverlay.activeSelf) return;
            var outcome = _battle.UsePotion(type);
            if (!outcome.PlayerActionSucceeded)
            {
                _audio.PlaySfx("buzzer", 0.8f);
                SetCombatLog(outcome.Message);
                return;
            }

            SetCombatLog(outcome.Message);
            RefreshBattleUI();
            StartCoroutine(PlayPotionPowerUpVfx(type));
        }

        private IEnumerator PlayPotionPowerUpVfx(PotionType type)
        {
            if (type == PotionType.Health)
            {
                _audio.PlaySfx("HealPotionUsed_02", 1.0f);
                _audio.PlaySfx("heal2", 0.8f);
                if (_lexAnim != null) _lexAnim.PlayOnce("victory", fps: 12f, returnToIdle: true);
                StartCoroutine(SpawnSparkleBurst(_lexSpriteImage.rectTransform.position, 10, "blue"));
                StartCoroutine(PlayFloatingDamage(_lexSpriteImage.rectTransform.position, "+2 HP!", new Color(0.35f, 1f, 0.45f)));
                _lexSpriteImage.color = new Color(0.65f, 1f, 0.65f, 1f);
                yield return new WaitForSeconds(0.45f);
                _lexSpriteImage.color = Color.white;
            }
            else if (type == PotionType.Attack)
            {
                _audio.PlaySfx("PowerUpPotion_02", 1.0f);
                _audio.PlaySfx("powerup3", 0.85f);
                ShowStatusBanner(AilmentType.PowerUp);
                StartCoroutine(SpawnSparkleBurst(_lexSpriteImage.rectTransform.position, 10, "red"));
                StartCoroutine(PlayFloatingDamage(_lexSpriteImage.rectTransform.position, "POWER UP x2!", new Color(1f, 0.85f, 0.20f)));
                if (_lexAnim != null) _lexAnim.PlayOnce("attack", fps: 14f, returnToIdle: true);
                yield return new WaitForSeconds(0.40f);
            }
            else if (type == PotionType.Purify)
            {
                _audio.PlaySfx("purify2", 1.0f);
                StartCoroutine(SpawnSparkleBurst(_lexSpriteImage.rectTransform.position, 12, "blue"));
                StartCoroutine(PlayFloatingDamage(_lexSpriteImage.rectTransform.position, "PURIFIED!", new Color(0.45f, 0.92f, 1f)));
                yield return StartCoroutine(PlayElementalFlash(new Color(0.35f, 0.88f, 1f, 0.48f)));
            }
        }

        private void OnHintClicked()
        {
            if (_isBusyAnimating || _pauseDialogOverlay.activeSelf) return;
            _audio.PlaySfx("click1", 0.85f);
            string best = _db.Dictionary.FindBestWord(_battle.Grid.GetAllTiles(), 8);

            // Pop authentic PopCap Lex Peeking Hint Banner + pulse matching tiles on the 4x4 grid!
            for (int r = 0; r < TileGrid.Rows; r++)
                for (int c = 0; c < TileGrid.Cols; c++)
                    _tileViews[r, c].ClearHintPulse();

            if (string.IsNullOrEmpty(best))
            {
                SetCombatLog("No valid words found - tap Scramble!");
                if (_lexHintBanner != null)
                {
                    _lexHintBannerText.text = "No words found — try Scramble!";
                    _lexHintBanner.SetActive(true);
                    _hintBannerTimer = 2.4f;
                }
                return;
            }

            SetCombatLog($"Lex's Hint: Try spelling '{best}'!");
            if (_lexHintBanner != null)
            {
                _lexHintBannerText.text = $"Try spelling \"{best}\"!";
                _lexHintBanner.SetActive(true);
                _hintBannerTimer = 3.0f;
                StartCoroutine(PopBannerSlam(_lexHintBanner.GetComponent<RectTransform>()));
            }

            // Highlight exact tiles needed to spell 'best' sequentially with golden PopCap halo!
            var used = new bool[TileGrid.Rows, TileGrid.Cols];
            int step = 0;
            for (int i = 0; i < best.Length; i++)
            {
                char ch = best[i];
                if (ch == 'Q' && i + 1 < best.Length && best[i + 1] == 'U') i++;
                bool found = false;
                for (int r = 0; r < TileGrid.Rows && !found; r++)
                {
                    for (int c = 0; c < TileGrid.Cols && !found; c++)
                    {
                        var tile = _battle.Grid.GetTile(r, c);
                        if (!used[r, c] && tile.CanSelect && tile.Letter == ch)
                        {
                            used[r, c] = true;
                            _tileViews[r, c].PlayHintPulse(step * 0.10f, 2.8f);
                            step++;
                            found = true;
                        }
                    }
                }
            }
        }

        // ==================== TOUCH LEX & TOUCH ENEMY INTERACTIONS ====================

        private void OnLexTouched()
        {
            if (_isBusyAnimating || _pauseDialogOverlay.activeSelf) return;
            if (_enemyInfoPopup != null) _enemyInfoPopup.SetActive(false);
            if (_enemySpeechBubble != null) _enemySpeechBubble.SetActive(false);

            // Play rotating PopCap Lex voice easter egg (giggle, burp, sneeze, I love you!) + happy jump & sparkles!
            var poke = LexPokeLines[_lexPokeIndex % LexPokeLines.Length];
            _lexPokeIndex++;
            _audio.PlaySfx(poke.sfx, 1.0f);
            if (_lexAnim != null) _lexAnim.PlayOnce("victory", fps: 13f, returnToIdle: true);
            StartCoroutine(PlayLexPokeHopCoroutine());
            StartCoroutine(SpawnSparkleBurst(_lexSpriteImage.rectTransform.position, 6, "blue"));

            // Pop cute Lex comic speech bubble above Lex's head!
            if (_lexSpeechBubble != null)
            {
                _lexSpeechText.text = poke.quip;
                _lexSpeechBubble.SetActive(true);
                StartCoroutine(PopBannerSlam(_lexSpeechBubble.GetComponent<RectTransform>()));
            }

            // Show authentic PopCap Lex Stats Box (`Board/statsbox.png`) beside Lex!
            if (_lexStatsPopup != null)
            {
                int lvIdx = Mathf.Clamp(_lex.Level - 1, 0, _db.Constants.xpLevels.Length - 1);
                int nextXp = _db.Constants.xpLevels[lvIdx];
                string rankName = (_db.Constants.rankNames != null && _db.Constants.rankNames.Length > 0)
                    ? _db.Constants.rankNames[Mathf.Clamp(_lex.Level - 1, 0, _db.Constants.rankNames.Length - 1)]
                    : "Bookworm";

                _lexStatsHpVal.text = $"{_lex.CurrentHealth:0.##}/{_lex.MaxHealth:0.##}";
                _lexStatsAtkVal.text = $"+{_lex.OffenseLevel * 12.5f:0.#}%";
                _lexStatsDefVal.text = $"-{_lex.DefenseLevel * 10}%";

                string trStr = _lex.EquippedTreasures.Count == 0
                    ? "None"
                    : string.Join(", ", _lex.EquippedTreasures.ConvertAll(t => t.name));
                string stStr = _lex.StatusEffects.Count == 0
                    ? "Healthy & Ready!"
                    : string.Join(", ", _lex.StatusEffects.ConvertAll(s => $"{s.Type} ({s.TurnsRemaining}t)"));

                _lexStatsBodyText.text =
                    $"LEX  —  Lv.{_lex.Level} ({rankName})\n" +
                    $"XP: {_lex.XP} / {nextXp}   |   Potions: {_lex.HealthPotions}/{_lex.AttackPotions}/{_lex.PurifyPotions}\n" +
                    $"Treasures: {trStr}\n" +
                    $"Status: {stStr}";

                _lexStatsPopup.SetActive(true);
                StartCoroutine(PopBannerSlam(_lexStatsPopup.GetComponent<RectTransform>()));
            }
            _lexPopupTimer = 4.5f;
        }

        private void OnEnemyTouched()
        {
            if (_isBusyAnimating || _pauseDialogOverlay.activeSelf || _battle.CurrentEnemy == null) return;
            if (_lexStatsPopup != null) _lexStatsPopup.SetActive(false);
            if (_lexSpeechBubble != null) _lexSpeechBubble.SetActive(false);

            var e = _battle.CurrentEnemy;
            var d = e.Data;

            // Play authentic creature growl/roar + angry shake + taunt animation!
            string cSfx = GetCreatureAttackSfx(d, "");
            if (!string.IsNullOrEmpty(cSfx)) _audio.PlaySfx(cSfx, 0.9f);
            if (_enemyAnim != null) _enemyAnim.PlayOnce("attack", fps: 13f, returnToIdle: true);
            StartCoroutine(PlayEnemyPokeShakeCoroutine());

            // Pop angry taunt bubble above enemy's head!
            if (_enemySpeechBubble != null)
            {
                _enemySpeechText.text = d.isBoss
                    ? $"I am {d.name}! Tremble!"
                    : EnemyTauntLines[Random.Range(0, EnemyTauntLines.Length)];
                _enemySpeechBubble.SetActive(true);
                StartCoroutine(PopBannerSlam(_enemySpeechBubble.GetComponent<RectTransform>()));
            }

            // Show authentic PopCap Enemy Inspection Card (HP, XP, Traits, & Full Attack List with Effects)!
            if (_enemyInfoPopup != null)
            {
                string tags = d.isBoss ? "  [BOSS]" : "";
                if (e.IsArmored) tags += "  [ARMORED]";
                _enemyInfoTitleText.text = $"{d.name}{tags}";

                var sb = new System.Text.StringBuilder();
                sb.AppendLine($"HP: {e.CurrentHealth:0.##} / {e.MaxHealth:0.##}   |   Reward: +{d.xp} XP");
                if (d.traits != null && d.traits.Length > 0)
                    sb.AppendLine($"Traits: {string.Join(", ", d.traits)}");
                if (e.StatusEffects.Count > 0)
                    sb.AppendLine($"Status: {string.Join(", ", e.StatusEffects.ConvertAll(s => $"{s.Type} ({s.TurnsRemaining}t)"))}");

                sb.AppendLine("Attacks:");
                if (d.attacks != null && d.attacks.Length > 0)
                {
                    int shown = Mathf.Min(d.attacks.Length, 3);
                    for (int i = 0; i < shown; i++)
                    {
                        var a = d.attacks[i];
                        string effStr = (a.effects != null && a.effects.Length > 0)
                            ? $" [{string.Join(", ", a.effects).Replace("Effect", "").Replace("Ailment", "")}]"
                            : "";
                        sb.AppendLine($"• {a.name} ({a.damage:0.##} HP){effStr}");
                    }
                }
                else
                {
                    sb.AppendLine("• Standard Strike");
                }

                _enemyInfoBodyText.text = sb.ToString().TrimEnd();
                _enemyInfoPopup.SetActive(true);
                StartCoroutine(PopBannerSlam(_enemyInfoPopup.GetComponent<RectTransform>()));
            }
            _enemyPopupTimer = 5.0f;
        }

        private IEnumerator PlayLexPokeHopCoroutine()
        {
            float t = 0f;
            float dur = 0.30f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                _lexAnimY = Mathf.Sin(u * Mathf.PI) * 0.09f;
                yield return null;
            }
            _lexAnimY = 0f;
        }

        private IEnumerator PlayEnemyPokeShakeCoroutine()
        {
            for (int i = 0; i < 6; i++)
            {
                _enemyAnimX = (i % 2 == 0) ? -0.022f : 0.018f;
                yield return new WaitForSeconds(0.042f);
            }
            _enemyAnimX = 0f;
        }

        // ==================== POPCAP PAUSE / MENU DIALOG ====================

        private void TogglePauseMenu()
        {
            if (_pauseDialogOverlay == null) return;
            bool show = !_pauseDialogOverlay.activeSelf;
            _audio.PlaySfx(show ? "click1" : "click2", 0.85f);
            _pauseDialogOverlay.SetActive(show);

            if (show && _battle.CurrentEnemy != null)
            {
                var e = _battle.CurrentEnemy.Data;
                string atkNames = (e.attacks != null && e.attacks.Length > 0)
                    ? string.Join(", ", System.Array.ConvertAll(e.attacks, a => $"{a.name} ({a.damage:0.##})"))
                    : "Standard Strike";
                _pauseEnemyInfoText.text =
                    $"CURRENT FOE: {e.name}\n" +
                    $"HP: {_battle.CurrentEnemy.CurrentHealth:0.##}/{e.maxHealth:0.##}   |   XP Reward: {e.xp}\n" +
                    $"Attacks: {atkNames}";
                _pauseAudioBtnText.text = _audio.IsMuted ? "SOUND & MUSIC: OFF" : "SOUND & MUSIC: ON";
            }
        }

        private void ToggleEquipTreasure(string treasureId)
        {
            if (_lex.EquippedTreasures.Exists(t => t.id == treasureId))
                _campaign.UnequipTreasure(treasureId);
            else
                _campaign.EquipTreasure(treasureId);
            _audio.PlaySfx("click1", 0.85f);
            RefreshMapUI();
        }

        // ==================== UI BUILDERS ====================

        private void BuildAllScreens()
        {
            var canvasGo = new GameObject("BookwormCanvas");
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var bgFill = CreatePanel("LetterboxBg", canvasGo.transform, new Color(0.06f, 0.04f, 0.02f));
            StretchFull(bgFill.GetComponent<RectTransform>());

            var safeGo = new GameObject("SafeAreaRoot");
            safeGo.transform.SetParent(canvasGo.transform, false);
            _safeAreaRoot = safeGo.AddComponent<RectTransform>();
            StretchFull(_safeAreaRoot);

            BuildMainMenuScreen(_safeAreaRoot);
            BuildBookMapScreen(_safeAreaRoot);
            BuildBattleScreen(_safeAreaRoot);
            BuildPauseMenuDialog(_safeAreaRoot);
            BuildLevelUpOverlay(_safeAreaRoot);
            BuildChapterCompleteOverlay(_safeAreaRoot);
            _mini = gameObject.AddComponent<MiniGames>();
            _mini.Build(_safeAreaRoot, _db, _audio, _font, () => ShowScreen(GameScreen.MainMenu));
        }

        private void BuildMainMenuScreen(Transform root)
        {
            _menuScreen = CreatePanel("MainMenuScreen", root, Color.white, _db.GetArenaSprite(0, 0));
            StretchFull(_menuScreen.GetComponent<RectTransform>());

            var scrollBack = CreatePanel("ScrollBack", _menuScreen.transform, Color.white, _db.GetSprite("MainMenu/mainmenu_scrollback"));
            SetRect(scrollBack.GetComponent<RectTransform>(), new Vector2(0.18f, 0.06f), new Vector2(0.84f, 0.96f));
            scrollBack.GetComponent<Image>().preserveAspect = true;

            var scroll = CreatePanel("Scroll", _menuScreen.transform, Color.white, _db.GetSprite("MainMenu/mainmenu_scroll"));
            SetRect(scroll.GetComponent<RectTransform>(), new Vector2(0.22f, 0.12f), new Vector2(0.80f, 0.92f));
            scroll.GetComponent<Image>().preserveAspect = true;

            var title = CreateText("Title", _menuScreen.transform, 46, TextAnchor.MiddleCenter, new Color(1f, 0.88f, 0.22f));
            title.fontStyle = FontStyle.Bold;
            title.text = "BOOKWORM ADVENTURES";
            AddOutline(title.gameObject, new Color(0.25f, 0.09f, 0.02f));
            SetRect(title.rectTransform, new Vector2(0.14f, 0.74f), new Vector2(0.86f, 0.88f));

            var deluxe = CreatePanel("DeluxeBadge", _menuScreen.transform, Color.white, _db.GetSprite("MainMenu/deluxe"));
            deluxe.GetComponent<Image>().preserveAspect = true;
            SetRect(deluxe.GetComponent<RectTransform>(), new Vector2(0.38f, 0.65f), new Vector2(0.62f, 0.75f));

            var lexMenu = CreatePanel("LexMascot", _menuScreen.transform, Color.white, _db.GetLexPose("victory"));
            lexMenu.GetComponent<Image>().preserveAspect = true;
            SetRect(lexMenu.GetComponent<RectTransform>(), new Vector2(0.02f, 0.08f), new Vector2(0.30f, 0.68f));
            var menuLexAnim = lexMenu.AddComponent<PopCapSpriteAnimator>();
            menuLexAnim.Initialize(lexMenu.GetComponent<Image>());
            menuLexAnim.LoadCharacter("Lex", _db, _db.GetLexPose("victory"));

            var medusaMenu = CreatePanel("MedusaMascot", _menuScreen.transform, Color.white, _db.GetSprite("AssembledCharacters/Medusa"));
            medusaMenu.GetComponent<Image>().preserveAspect = true;
            SetRect(medusaMenu.GetComponent<RectTransform>(), new Vector2(0.70f, 0.08f), new Vector2(0.98f, 0.72f));
            var menuMedusaAnim = medusaMenu.AddComponent<PopCapSpriteAnimator>();
            menuMedusaAnim.Initialize(medusaMenu.GetComponent<Image>());
            menuMedusaAnim.LoadCharacter("Medusa", _db, _db.GetSprite("AssembledCharacters/Medusa"));

            var advBtn = CreateStyledButton("AdventureBtn", _menuScreen.transform, "ADVENTURE MODE", () =>
            {
                _audio.PlaySfx("v_adventure", 1.0f);
                ShowScreen(GameScreen.BookMap);
            }, _db.GetSprite("Sliced/dialog_btn_normal"), new Color(0.75f, 0.22f, 0.12f), 24);
            SetRect(advBtn.GetComponent<RectTransform>(), new Vector2(0.32f, 0.45f), new Vector2(0.68f, 0.58f));

            var quickBtn = CreateStyledButton("QuickBattleBtn", _menuScreen.transform, "PLAY CHAPTER 1 NOW", () =>
            {
                _audio.PlaySfx("v_go", 1.0f);
                StartChapterBattle(0, 0);
            }, _db.GetSprite("Sliced/dialog_btn_normal"), new Color(0.18f, 0.55f, 0.26f), 24);
            SetRect(quickBtn.GetComponent<RectTransform>(), new Vector2(0.32f, 0.29f), new Vector2(0.68f, 0.41f));

            var miniBtn = CreateStyledButton("MiniGamesBtn", _menuScreen.transform, "MINI-GAMES", () =>
            {
                _audio.PlaySfx("click1", 0.9f);
                _mini.Open();
            }, _db.GetSprite("Sliced/dialog_btn_normal"), new Color(0.20f, 0.35f, 0.62f), 24);
            SetRect(miniBtn.GetComponent<RectTransform>(), new Vector2(0.32f, 0.14f), new Vector2(0.68f, 0.26f));

            var touchNote = CreateText("TouchHint", _menuScreen.transform, 17, TextAnchor.MiddleCenter, new Color(1f, 0.94f, 0.78f));
            touchNote.text = "Tap OR Drag your finger across tiles to spell!  (167,624 Words | 3 Books | 155 Enemies)";
            AddOutline(touchNote.gameObject, Color.black);
            SetRect(touchNote.rectTransform, new Vector2(0.08f, 0.01f), new Vector2(0.92f, 0.09f));
        }

        private void BuildBookMapScreen(Transform root)
        {
            _mapScreen = CreatePanel("BookMapScreen", root, new Color(0.09f, 0.06f, 0.04f));
            StretchFull(_mapScreen.GetComponent<RectTransform>());

            // Top Bar: Menu Back + Book 1 / Book 2 / Book 3 Switcher
            var topBar = CreatePanel("MapTopBar", _mapScreen.transform, new Color(0.12f, 0.07f, 0.04f, 0.96f));
            SetRect(topBar.GetComponent<RectTransform>(), new Vector2(0f, 0.87f), new Vector2(1f, 1f));

            var backBtn = CreateImageButton("BackToMenu", topBar.transform, _db.GetSprite("Sliced/btn_back_normal"), () =>
            {
                _audio.PlaySfx("click1", 0.8f);
                ShowScreen(GameScreen.MainMenu);
            });
            SetRect(backBtn.GetComponent<RectTransform>(), new Vector2(0.015f, 0.14f), new Vector2(0.13f, 0.86f));

            string[] bookLabels = { "Book 1: Oedipus Lex", "Book 2: Arabian Knight", "Book 3: Lexonomicon" };
            for (int b = 0; b < 3; b++)
            {
                int idx = b;
                var btn = CreateStyledButton($"BookTab_{b}", topBar.transform, bookLabels[b], () =>
                {
                    _selectedBookIdx = idx;
                    _selectedChapterIdx = 0;
                    _audio.PlaySfx("click1", 0.85f);
                    RefreshMapUI();
                }, _db.GetSprite("Board/lore_plate"), new Color(0.45f, 0.26f, 0.11f), 18);
                SetRect(btn.GetComponent<RectTransform>(), new Vector2(0.15f + b * 0.28f, 0.12f), new Vector2(0.41f + b * 0.28f, 0.88f));
            }

            // LEFT/CENTER: COMPLETE ILLUSTRATED POPCAP OVERWORLD MAP (`638 x 526`!)
            var mapCanvasGo = CreatePanel("OverworldMapCanvas", _mapScreen.transform, Color.white, _db.GetBookMapSprite(0));
            _mapBgImage = mapCanvasGo.GetComponent<Image>();
            SetRect(mapCanvasGo.GetComponent<RectTransform>(), new Vector2(0.015f, 0.03f), new Vector2(0.645f, 0.855f));

            // PopCap Book Title Banner at top of map
            var bannerGo = CreatePanel("MapBanner", mapCanvasGo.transform, Color.white, _db.GetBookBannerSprite(0));
            _mapBannerImage = bannerGo.GetComponent<Image>();
            _mapBannerImage.preserveAspect = true;
            _mapBannerImage.raycastTarget = false;
            SetRect(_mapBannerImage.rectTransform, new Vector2(0.24f, 0.89f), new Vector2(0.76f, 0.99f));

            // Dotted Adventure Trail connecting Chapter 1 -> 2 -> ... -> 10 (6 dots per segment = 54 dots)
            _mapTrailDots.Clear();
            _mapTrailDotImgs.Clear();
            var dotSp = _db.GetSprite("Sliced/map_dot_0");
            for (int i = 0; i < 54; i++)
            {
                var d = CreatePanel($"TrailDot_{i}", mapCanvasGo.transform, new Color(1f, 0.92f, 0.45f, 0.9f), dotSp);
                var drt = d.GetComponent<RectTransform>();
                drt.sizeDelta = new Vector2(10, 10);
                var dimg = d.GetComponent<Image>();
                dimg.raycastTarget = false;
                _mapTrailDots.Add(drt);
                _mapTrailDotImgs.Add(dimg);
            }

            // Spinning Golden Selection Starburst behind active chapter landmark
            var hiGo = CreatePanel("MapHighlight", mapCanvasGo.transform, Color.white, _db.GetSprite("Books/ui_book_hilight"));
            _mapHighlightRing = hiGo.GetComponent<Image>();
            _mapHighlightRing.preserveAspect = true;
            _mapHighlightRing.raycastTarget = false;
            _mapHighlightRing.rectTransform.sizeDelta = new Vector2(96, 96);

            // 10 Real PopCap Illustrated Landmark Nodes positioned at exact (mapX, mapY) coordinates!
            for (int ch = 0; ch < 10; ch++)
            {
                int cIdx = ch;
                var nodeGo = CreatePanel($"MapNode_{ch + 1}", mapCanvasGo.transform, Color.white);
                var nrt = nodeGo.GetComponent<RectTransform>();
                nrt.sizeDelta = new Vector2(76, 62);
                var img = nodeGo.GetComponent<Image>();
                img.preserveAspect = true;
                var btn = nodeGo.AddComponent<Button>();
                btn.onClick.AddListener(() =>
                {
                    _selectedChapterIdx = cIdx;
                    _audio.PlaySfx("click1", 0.9f);
                    RefreshMapUI();
                });

                // Small crisp gold chapter number badge at bottom-right of each landmark
                var badgeGo = CreatePanel("Badge", nodeGo.transform, new Color(0.14f, 0.08f, 0.03f, 0.88f));
                SetRect(badgeGo.GetComponent<RectTransform>(), new Vector2(0.62f, 0.0f), new Vector2(1.0f, 0.38f));
                badgeGo.GetComponent<Image>().raycastTarget = false;
                var numTxt = CreateText("Num", badgeGo.transform, 14, TextAnchor.MiddleCenter, new Color(1f, 0.90f, 0.30f));
                numTxt.fontStyle = FontStyle.Bold;
                numTxt.text = (ch + 1).ToString();
                numTxt.raycastTarget = false;
                StretchFull(numTxt.rectTransform);

                // Completed Chapter green PopCap Checkmark badge (top-right of landmark!)
                var chkGo = CreatePanel("Check", nodeGo.transform, Color.white, _db.GetSprite("Root/checkmark"));
                SetRect(chkGo.GetComponent<RectTransform>(), new Vector2(0.58f, 0.56f), new Vector2(1.04f, 1.04f));
                var chkImg = chkGo.GetComponent<Image>();
                chkImg.preserveAspect = true;
                chkImg.raycastTarget = false;
                chkImg.enabled = false;

                _mapNodeBtns[ch] = btn;
                _mapNodeIcons[ch] = img;
                _mapNodeChecks[ch] = chkImg;
                _mapNodeNums[ch] = numTxt;
            }

            // Tiny Lex Standing Marker on selected Chapter!
            var lexPinGo = CreatePanel("MapLexPin", mapCanvasGo.transform, Color.white, _db.GetLexPose("victory"));
            lexPinGo.GetComponent<Image>().preserveAspect = true;
            lexPinGo.GetComponent<Image>().raycastTarget = false;
            _mapLexMarker = lexPinGo.GetComponent<RectTransform>();
            _mapLexMarker.sizeDelta = new Vector2(44, 48);

            // RIGHT PANEL: Warm crisp PopCap parchment dialogbox + high-contrast text!
            var rightPanel = CreatePanel("MapRightPanel", _mapScreen.transform, Color.white, _db.GetSprite("Root/dialogbox"));
            SetRect(rightPanel.GetComponent<RectTransform>(), new Vector2(0.655f, 0.03f), new Vector2(0.985f, 0.855f));

            _mapChapterTitleText = CreateText("MapChTitle", rightPanel.transform, 19, TextAnchor.MiddleCenter, new Color(1f, 0.94f, 0.35f));
            _mapChapterTitleText.fontStyle = FontStyle.Bold;
            AddOutline(_mapChapterTitleText.gameObject, Color.black);
            SetRect(_mapChapterTitleText.rectTransform, new Vector2(0.06f, 0.86f), new Vector2(0.94f, 0.96f));

            // Animated Boss Preview on top-right of panel
            var bossPrevGo = CreatePanel("MapBossPreview", rightPanel.transform, Color.white);
            _mapBossPreviewImage = bossPrevGo.GetComponent<Image>();
            _mapBossPreviewImage.preserveAspect = true;
            SetRect(_mapBossPreviewImage.rectTransform, new Vector2(0.62f, 0.54f), new Vector2(0.93f, 0.84f));
            _mapBossAnim = bossPrevGo.AddComponent<PopCapSpriteAnimator>();
            _mapBossAnim.Initialize(_mapBossPreviewImage);

            _mapChapterInfoText = CreateText("ChapterInfo", rightPanel.transform, 14, TextAnchor.UpperLeft, new Color(0.16f, 0.07f, 0.02f));
            _mapChapterInfoText.fontStyle = FontStyle.Bold;
            SetRect(_mapChapterInfoText.rectTransform, new Vector2(0.135f, 0.50f), new Vector2(0.62f, 0.84f));

            // Treasure Armory Header + Page Controls
            _mapTreasuresText = CreateText("EquippedTreasures", rightPanel.transform, 13, TextAnchor.MiddleLeft, new Color(0.16f, 0.07f, 0.02f));
            _mapTreasuresText.fontStyle = FontStyle.Bold;
            SetRect(_mapTreasuresText.rectTransform, new Vector2(0.135f, 0.40f), new Vector2(0.75f, 0.50f));

            var prevTrBtn = CreateStyledButton("PrevTr", rightPanel.transform, "<", () =>
            {
                _treasurePage = (_treasurePage + 2) % 3;
                _audio.PlaySfx("click2", 0.7f);
                RefreshMapUI();
            }, null, new Color(0.38f, 0.24f, 0.12f), 16);
            SetRect(prevTrBtn.GetComponent<RectTransform>(), new Vector2(0.76f, 0.41f), new Vector2(0.84f, 0.49f));

            var nextTrBtn = CreateStyledButton("NextTr", rightPanel.transform, ">", () =>
            {
                _treasurePage = (_treasurePage + 1) % 3;
                _audio.PlaySfx("click2", 0.7f);
                RefreshMapUI();
            }, null, new Color(0.38f, 0.24f, 0.12f), 16);
            SetRect(nextTrBtn.GetComponent<RectTransform>(), new Vector2(0.85f, 0.41f), new Vector2(0.93f, 0.49f));

            // 10 Treasure Icons per page (2 rows x 5 cols)
            var trGridGo = CreatePanel("MapTreasureGrid", rightPanel.transform, new Color(0.12f, 0.07f, 0.03f, 0.75f));
            SetRect(trGridGo.GetComponent<RectTransform>(), new Vector2(0.07f, 0.17f), new Vector2(0.93f, 0.40f));
            var tglg = trGridGo.AddComponent<GridLayoutGroup>();
            tglg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            tglg.constraintCount = 5;
            tglg.cellSize = new Vector2(60, 52);
            tglg.spacing = new Vector2(8, 6);
            tglg.childAlignment = TextAnchor.MiddleCenter;

            _treasureButtons.Clear();
            for (int i = 0; i < 10; i++)
            {
                int slot = i;
                var tBtn = CreateStyledButton($"TrSlotBtn_{i}", trGridGo.transform, "", () =>
                {
                    int globalIdx = _treasurePage * 10 + slot;
                    if (_db.Treasures.treasures != null && globalIdx < _db.Treasures.treasures.Length)
                        ToggleEquipTreasure(_db.Treasures.treasures[globalIdx].id);
                }, null, Color.white, 12);
                tBtn.GetComponent<Image>().preserveAspect = true;
                _treasureButtons.Add(tBtn);
            }

            // Big PopCap ENTER BATTLE! Button
            var enterBtn = CreateImageButton("EnterBattleBtn", rightPanel.transform, _db.GetSprite("Sliced/btn_enter_normal"), () =>
            {
                _audio.PlaySfx("v_go", 1.0f);
                StartChapterBattle(_selectedBookIdx, _selectedChapterIdx);
            });
            SetRect(enterBtn.GetComponent<RectTransform>(), new Vector2(0.12f, 0.04f), new Vector2(0.88f, 0.15f));
        }

        private void BuildBattleScreen(Transform root)
        {
            _battleScreen = CreatePanel("BattleScreen", root, new Color(0.08f, 0.05f, 0.03f));
            StretchFull(_battleScreen.GetComponent<RectTransform>());

            // 1. SCROLLING ARENA STAGE (y: 0.495 .. 0.90) with RectMask2D for smooth wave-to-wave walking scroll & hit shake!
            var arenaContainer = CreatePanel("ArenaStage", _battleScreen.transform, new Color(0.10f, 0.07f, 0.04f));
            arenaContainer.AddComponent<RectMask2D>();
            _arenaStageRect = arenaContainer.GetComponent<RectTransform>();
            SetRect(_arenaStageRect, new Vector2(0f, 0.495f), new Vector2(1f, 0.90f));

            var bg1 = CreatePanel("ArenaBg1", arenaContainer.transform, Color.white);
            _arenaBgImage = bg1.GetComponent<Image>();
            _arenaBgImage.raycastTarget = false;
            SetRect(_arenaBgImage.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f));

            var bg2 = CreatePanel("ArenaBg2", arenaContainer.transform, Color.white);
            _arenaBgImage2 = bg2.GetComponent<Image>();
            _arenaBgImage2.raycastTarget = false;
            SetRect(_arenaBgImage2.rectTransform, new Vector2(1f, 0f), new Vector2(2f, 1f));

            // Golden Power-Up x2 Aura behind Lex (true transparent radial glow)!
            var auraGo = CreatePanel("LexPowerAura", arenaContainer.transform, new Color(1f, 0.88f, 0.22f, 0.85f), _db.GetSprite("Sliced/lex_power_aura") ?? _db.GetSprite("Tiles/glow_topaz_"));
            _lexPowerAuraImage = auraGo.GetComponent<Image>();
            _lexPowerAuraImage.preserveAspect = true;
            _lexPowerAuraImage.raycastTarget = false;
            _lexPowerAuraImage.enabled = false;
            SetRect(_lexPowerAuraImage.rectTransform, new Vector2(0.06f, 0.04f), new Vector2(0.29f, 0.82f));

            // Full-Body Animated Lex (interactive touch target — tap Lex for voice easter eggs & PopCap Stats Box!)
            var lexGo = CreatePanel("LexSprite", arenaContainer.transform, Color.white, _db.GetLexPose("idle"));
            _lexSpriteImage = lexGo.GetComponent<Image>();
            _lexSpriteImage.preserveAspect = true;
            _lexBaseMin = new Vector2(0.04f, 0.02f);
            _lexBaseMax = new Vector2(0.32f, 0.88f);
            SetRect(_lexSpriteImage.rectTransform, _lexBaseMin, _lexBaseMax);
            var lexBtn = lexGo.AddComponent<Button>();
            lexBtn.transition = Selectable.Transition.None;
            lexBtn.onClick.AddListener(OnLexTouched);
            _lexAnim = lexGo.AddComponent<PopCapSpriteAnimator>();
            _lexAnim.Initialize(_lexSpriteImage);
            _lexAnim.LoadCharacter("Lex", _db, _db.GetLexPose("idle"));

            // Full-Body Animated Enemy (interactive touch target — tap Enemy for growl & PopCap Enemy Inspection Card!)
            var enemyGo = CreatePanel("EnemySprite", arenaContainer.transform, Color.white);
            _enemySpriteImage = enemyGo.GetComponent<Image>();
            _enemySpriteImage.preserveAspect = true;
            _enemyBaseMin = new Vector2(0.62f, 0.02f);
            _enemyBaseMax = new Vector2(0.97f, 0.90f);
            SetRect(_enemySpriteImage.rectTransform, _enemyBaseMin, _enemyBaseMax);
            var enemyBtn = enemyGo.AddComponent<Button>();
            enemyBtn.transition = Selectable.Transition.None;
            enemyBtn.onClick.AddListener(OnEnemyTouched);
            _enemyAnim = enemyGo.AddComponent<PopCapSpriteAnimator>();
            _enemyAnim.Initialize(_enemySpriteImage);

            // PopCap Gravestone (10-frame rising animation + ground glow + billowing dust smoke!)
            var graveGlowGo = CreatePanel("GravestoneGlow", arenaContainer.transform, new Color(1f, 0.92f, 0.45f, 0.7f), _db.GetSprite("Board/gravestone_glow"));
            _gravestoneGlowImage = graveGlowGo.GetComponent<Image>();
            _gravestoneGlowImage.preserveAspect = true;
            _gravestoneGlowImage.raycastTarget = false;
            _gravestoneGlowImage.enabled = false;
            SetRect(_gravestoneGlowImage.rectTransform, new Vector2(0.72f, 0.02f), new Vector2(0.90f, 0.22f));

            var graveGo = CreatePanel("Gravestone", arenaContainer.transform, Color.white, _db.GetSprite("Sliced/gravestone_9"));
            _gravestoneImage = graveGo.GetComponent<Image>();
            _gravestoneImage.preserveAspect = true;
            _gravestoneImage.raycastTarget = false;
            _gravestoneImage.enabled = false;
            SetRect(_gravestoneImage.rectTransform, new Vector2(0.74f, 0.06f), new Vector2(0.88f, 0.62f));

            var graveSmokeGo = CreatePanel("GravestoneSmoke", arenaContainer.transform, Color.white, _db.GetSprite("Sliced/gravestone_smoke_4"));
            _gravestoneSmokeImage = graveSmokeGo.GetComponent<Image>();
            _gravestoneSmokeImage.preserveAspect = true;
            _gravestoneSmokeImage.raycastTarget = false;
            _gravestoneSmokeImage.enabled = false;
            SetRect(_gravestoneSmokeImage.rectTransform, new Vector2(0.73f, 0.02f), new Vector2(0.89f, 0.34f));

            // Real PopCap Enemy Comic Attack Speech Bubble compactly positioned above Enemy's head!
            _enemySpeechBubble = CreatePanel("EnemySpeechBubble", arenaContainer.transform, new Color(1f, 0.98f, 0.90f, 0.96f));
            SetRect(_enemySpeechBubble.GetComponent<RectTransform>(), new Vector2(0.64f, 0.74f), new Vector2(0.94f, 0.91f));
            _enemySpeechBubble.GetComponent<Image>().raycastTarget = false;
            AddOutline(_enemySpeechBubble, new Color(0.24f, 0.11f, 0.03f, 1f));
            var sbArrow = CreatePanel("BubbleArrow", _enemySpeechBubble.transform, Color.white, _db.GetSprite("Characters/wordbubble_downarrow"));
            sbArrow.GetComponent<Image>().raycastTarget = false;
            SetRect(sbArrow.GetComponent<RectTransform>(), new Vector2(0.55f, -0.24f), new Vector2(0.63f, 0.02f));
            _enemySpeechText = CreateText("BubbleText", _enemySpeechBubble.transform, 17, TextAnchor.MiddleCenter, new Color(0.58f, 0.06f, 0.04f));
            _enemySpeechText.fontStyle = FontStyle.Bold;
            _enemySpeechText.raycastTarget = false;
            SetRect(_enemySpeechText.rectTransform, new Vector2(0.06f, 0.08f), new Vector2(0.94f, 0.92f));
            _enemySpeechBubble.SetActive(false);

            // Real PopCap Status Icon Badges beneath Lex's & Enemy's headers!
            BuildStatusIconRow(arenaContainer.transform, "LexStatusIcons", new Vector2(0.02f, 0.78f), new Vector2(0.28f, 0.96f), TextAnchor.MiddleLeft, _lexStatusIcons, _lexStatusCounts);
            BuildStatusIconRow(arenaContainer.transform, "EnemyStatusIcons", new Vector2(0.72f, 0.78f), new Vector2(0.98f, 0.96f), TextAnchor.MiddleRight, _enemyStatusIcons, _enemyStatusCounts);

            // Real PopCap Lex Comic Speech Bubble above Lex's head (when poked!)
            _lexSpeechBubble = CreatePanel("LexSpeechBubble", arenaContainer.transform, new Color(1f, 0.99f, 0.92f, 0.96f));
            SetRect(_lexSpeechBubble.GetComponent<RectTransform>(), new Vector2(0.04f, 0.74f), new Vector2(0.34f, 0.91f));
            _lexSpeechBubble.GetComponent<Image>().raycastTarget = false;
            AddOutline(_lexSpeechBubble, new Color(0.16f, 0.36f, 0.08f, 1f));
            var lbArrow = CreatePanel("LexBubbleArrow", _lexSpeechBubble.transform, Color.white, _db.GetSprite("Characters/wordbubble_downarrow"));
            lbArrow.GetComponent<Image>().raycastTarget = false;
            SetRect(lbArrow.GetComponent<RectTransform>(), new Vector2(0.42f, -0.24f), new Vector2(0.50f, 0.02f));
            _lexSpeechText = CreateText("LexBubbleText", _lexSpeechBubble.transform, 15, TextAnchor.MiddleCenter, new Color(0.10f, 0.35f, 0.08f));
            _lexSpeechText.fontStyle = FontStyle.Bold;
            _lexSpeechText.raycastTarget = false;
            SetRect(_lexSpeechText.rectTransform, new Vector2(0.06f, 0.08f), new Vector2(0.94f, 0.92f));
            _lexSpeechBubble.SetActive(false);

            // Real PopCap Lex Stats Inspection Box (`Board/statsbox.png` — Heart, Attack Fist, Defense Shield!)
            _lexStatsPopup = CreatePanel("LexStatsPopup", arenaContainer.transform, Color.white, _db.GetSprite("Board/statsbox"));
            SetRect(_lexStatsPopup.GetComponent<RectTransform>(), new Vector2(0.28f, 0.14f), new Vector2(0.62f, 0.88f));
            var lexStatsClose = _lexStatsPopup.AddComponent<Button>();
            lexStatsClose.transition = Selectable.Transition.None;
            lexStatsClose.onClick.AddListener(() => _lexStatsPopup.SetActive(false));

            _lexStatsHpVal = CreateText("StatHP", _lexStatsPopup.transform, 15, TextAnchor.MiddleLeft, new Color(1f, 0.65f, 0.65f));
            _lexStatsHpVal.fontStyle = FontStyle.Bold; _lexStatsHpVal.raycastTarget = false;
            SetRect(_lexStatsHpVal.rectTransform, new Vector2(0.16f, 0.76f), new Vector2(0.35f, 0.96f));

            _lexStatsAtkVal = CreateText("StatATK", _lexStatsPopup.transform, 15, TextAnchor.MiddleLeft, new Color(0.55f, 1f, 0.55f));
            _lexStatsAtkVal.fontStyle = FontStyle.Bold; _lexStatsAtkVal.raycastTarget = false;
            SetRect(_lexStatsAtkVal.rectTransform, new Vector2(0.39f, 0.76f), new Vector2(0.65f, 0.96f));

            _lexStatsDefVal = CreateText("StatDEF", _lexStatsPopup.transform, 15, TextAnchor.MiddleLeft, new Color(0.55f, 0.88f, 1f));
            _lexStatsDefVal.fontStyle = FontStyle.Bold; _lexStatsDefVal.raycastTarget = false;
            SetRect(_lexStatsDefVal.rectTransform, new Vector2(0.76f, 0.76f), new Vector2(0.98f, 0.96f));

            _lexStatsBodyText = CreateText("StatBody", _lexStatsPopup.transform, 14, TextAnchor.UpperLeft, new Color(1f, 0.95f, 0.82f));
            _lexStatsBodyText.fontStyle = FontStyle.Bold; _lexStatsBodyText.raycastTarget = false;
            SetRect(_lexStatsBodyText.rectTransform, new Vector2(0.06f, 0.06f), new Vector2(0.94f, 0.72f));
            _lexStatsPopup.SetActive(false);

            // Real PopCap Enemy Bestiary & Attack Inspection Box (shown when tapping Enemy!)
            _enemyInfoPopup = CreatePanel("EnemyInfoPopup", arenaContainer.transform, new Color(0.10f, 0.06f, 0.03f, 0.94f));
            SetRect(_enemyInfoPopup.GetComponent<RectTransform>(), new Vector2(0.33f, 0.12f), new Vector2(0.67f, 0.88f));
            AddOutline(_enemyInfoPopup, new Color(0.95f, 0.74f, 0.22f, 1f));
            var enemyInfoClose = _enemyInfoPopup.AddComponent<Button>();
            enemyInfoClose.transition = Selectable.Transition.None;
            enemyInfoClose.onClick.AddListener(() => _enemyInfoPopup.SetActive(false));

            _enemyInfoTitleText = CreateText("EnemyInfoTitle", _enemyInfoPopup.transform, 17, TextAnchor.MiddleCenter, new Color(1f, 0.88f, 0.30f));
            _enemyInfoTitleText.fontStyle = FontStyle.Bold; _enemyInfoTitleText.raycastTarget = false;
            AddOutline(_enemyInfoTitleText.gameObject, Color.black);
            SetRect(_enemyInfoTitleText.rectTransform, new Vector2(0.05f, 0.76f), new Vector2(0.95f, 0.96f));

            _enemyInfoBodyText = CreateText("EnemyInfoBody", _enemyInfoPopup.transform, 13, TextAnchor.UpperLeft, new Color(1f, 0.94f, 0.82f));
            _enemyInfoBodyText.fontStyle = FontStyle.Bold; _enemyInfoBodyText.raycastTarget = false;
            SetRect(_enemyInfoBodyText.rectTransform, new Vector2(0.06f, 0.06f), new Vector2(0.94f, 0.75f));
            _enemyInfoPopup.SetActive(false);

            // Boss Banner
            var bossGo = CreatePanel("BossBanner", arenaContainer.transform, Color.white, _db.GetSprite("Board/bossbanner"));
            _bossBannerImage = bossGo.GetComponent<Image>();
            _bossBannerImage.preserveAspect = true;
            _bossBannerImage.raycastTarget = false;
            SetRect(_bossBannerImage.rectTransform, new Vector2(0.36f, 0.76f), new Vector2(0.64f, 0.96f));

            _lexStatusText = CreateText("LexStatus", arenaContainer.transform, 13, TextAnchor.MiddleLeft, new Color(0.65f, 1f, 0.65f));
            _lexStatusText.raycastTarget = false;
            AddOutline(_lexStatusText.gameObject, Color.black);
            SetRect(_lexStatusText.rectTransform, new Vector2(0.02f, 0.69f), new Vector2(0.34f, 0.79f));

            _enemyStatusText = CreateText("EnemyStatus", arenaContainer.transform, 13, TextAnchor.MiddleRight, new Color(1f, 0.78f, 0.45f));
            _enemyStatusText.raycastTarget = false;
            AddOutline(_enemyStatusText.gameObject, Color.black);
            SetRect(_enemyStatusText.rectTransform, new Vector2(0.66f, 0.69f), new Vector2(0.98f, 0.79f));

            // Authentic PopCap Lex Peeking Hint Banner (`Root/lexhint.png`) with text cleanly inside parchment!
            _lexHintBanner = CreatePanel("LexHintBanner", arenaContainer.transform, Color.white, _db.GetSprite("Root/lexhint"));
            _lexHintBanner.GetComponent<Image>().preserveAspect = true;
            _lexHintBanner.GetComponent<Image>().raycastTarget = false;
            SetRect(_lexHintBanner.GetComponent<RectTransform>(), new Vector2(0.28f, 0.62f), new Vector2(0.72f, 0.98f));
            _lexHintBannerText = CreateText("LexHintText", _lexHintBanner.transform, 15, TextAnchor.MiddleCenter, new Color(0.18f, 0.08f, 0.02f));
            _lexHintBannerText.fontStyle = FontStyle.Bold;
            _lexHintBannerText.raycastTarget = false;
            SetRect(_lexHintBannerText.rectTransform, new Vector2(0.32f, 0.18f), new Vector2(0.78f, 0.64f));
            _lexHintBanner.SetActive(false);

            // Center Arena Overkill, Status, & Word Power Banners
            var okGo = CreatePanel("OverkillBanner", arenaContainer.transform, Color.white, _db.GetSprite("Characters/overkill_vanquished"));
            _overkillBannerImage = okGo.GetComponent<Image>();
            _overkillBannerImage.preserveAspect = true;
            _overkillBannerImage.raycastTarget = false;
            _overkillBannerImage.enabled = false;
            SetRect(_overkillBannerImage.rectTransform, new Vector2(0.28f, 0.48f), new Vector2(0.72f, 0.80f));

            var stGo = CreatePanel("StatusBanner", arenaContainer.transform, Color.white);
            _statusBannerImage = stGo.GetComponent<Image>();
            _statusBannerImage.preserveAspect = true;
            _statusBannerImage.raycastTarget = false;
            _statusBannerImage.enabled = false;
            SetRect(_statusBannerImage.rectTransform, new Vector2(0.28f, 0.36f), new Vector2(0.72f, 0.62f));

            // PopCap Milestone Banner (CHECKPOINT REACHED! / BOSS BATTLE!)
            var msGo = CreatePanel("MilestoneBanner", arenaContainer.transform, Color.white);
            _milestoneBannerImage = msGo.GetComponent<Image>();
            _milestoneBannerImage.preserveAspect = true;
            _milestoneBannerImage.raycastTarget = false;
            _milestoneBannerImage.enabled = false;
            SetRect(_milestoneBannerImage.rectTransform, new Vector2(0.22f, 0.25f), new Vector2(0.78f, 0.85f));

            _floatingBannerText = CreateText("FloatingBanner", arenaContainer.transform, 34, TextAnchor.MiddleCenter, new Color(1f, 0.94f, 0.22f));
            _floatingBannerText.fontStyle = FontStyle.Bold;
            _floatingBannerText.raycastTarget = false;
            AddOutline(_floatingBannerText.gameObject, Color.black);
            _floatingBannerText.enabled = false;
            SetRect(_floatingBannerText.rectTransform, new Vector2(0.26f, 0.12f), new Vector2(0.74f, 0.56f));

            // 2. TOP POPCAP HEADER BAR (`ui_top.png`)
            var topHeader = CreatePanel("UITopHeader", _battleScreen.transform, Color.white, _db.GetSprite("Board/ui_top"));
            SetRect(topHeader.GetComponent<RectTransform>(), new Vector2(0f, 0.878f), new Vector2(1f, 1f));

            var lexHeartsRow = new GameObject("LexHearts");
            lexHeartsRow.transform.SetParent(topHeader.transform, false);
            SetRect(lexHeartsRow.AddComponent<RectTransform>(), new Vector2(0.105f, 0.28f), new Vector2(0.32f, 0.78f));
            var lhl = lexHeartsRow.AddComponent<HorizontalLayoutGroup>();
            lhl.spacing = 2; lhl.childForceExpandWidth = false; lhl.childForceExpandHeight = false;
            lhl.childAlignment = TextAnchor.MiddleLeft;
            for (int i = 0; i < MaxHeartIcons; i++)
            {
                var h = CreatePanel($"LexH_{i}", lexHeartsRow.transform, Color.white, _db.GetSprite("Sliced/heart_4"));
                var le = h.AddComponent<LayoutElement>();
                le.preferredWidth = 24; le.preferredHeight = 20;
                _lexHearts[i] = h.GetComponent<Image>();
                _lexHearts[i].preserveAspect = true;
            }

            _lexHpLabelText = CreateText("LexHpNum", topHeader.transform, 13, TextAnchor.MiddleLeft, Color.white);
            _lexHpLabelText.fontStyle = FontStyle.Bold;
            AddOutline(_lexHpLabelText.gameObject, Color.black);
            SetRect(_lexHpLabelText.rectTransform, new Vector2(0.012f, 0.02f), new Vector2(0.19f, 0.30f));

            // Authentic PopCap Glowing Cyan XP Progress Bar (`XPBar_empty` + `XPBar_filled` + `xpbar_effect`)!
            var xpEmptyGo = CreatePanel("XPBarEmpty", topHeader.transform, Color.white, _db.GetSprite("Root/XPBar_empty"));
            xpEmptyGo.GetComponent<Image>().raycastTarget = false;
            SetRect(xpEmptyGo.GetComponent<RectTransform>(), new Vector2(0.195f, 0.04f), new Vector2(0.305f, 0.28f));

            var xpFillGo = CreatePanel("XPBarFill", xpEmptyGo.transform, Color.white, _db.GetSprite("Root/XPBar_filled"));
            _xpBarFillImage = xpFillGo.GetComponent<Image>();
            _xpBarFillImage.type = Image.Type.Filled;
            _xpBarFillImage.fillMethod = Image.FillMethod.Horizontal;
            _xpBarFillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
            _xpBarFillImage.raycastTarget = false;
            SetRect(_xpBarFillImage.rectTransform, Vector2.zero, Vector2.one);

            var xpFlashGo = CreatePanel("XPBarFlash", xpEmptyGo.transform, new Color(0.6f, 1f, 1f, 0f), _db.GetSprite("Root/xpbar_effect"));
            _xpBarFlashImage = xpFlashGo.GetComponent<Image>();
            _xpBarFlashImage.raycastTarget = false;
            _xpBarFlashImage.enabled = false;
            SetRect(_xpBarFlashImage.rectTransform, new Vector2(-0.35f, -0.8f), new Vector2(1.35f, 1.8f));

            _battleHeaderText = CreateText("BattleHeader", topHeader.transform, 16, TextAnchor.MiddleCenter, new Color(0.22f, 0.11f, 0.03f));
            _battleHeaderText.fontStyle = FontStyle.Bold;
            SetRect(_battleHeaderText.rectTransform, new Vector2(0.32f, 0.46f), new Vector2(0.68f, 0.94f));

            // REAL POPCAP BATTLE MINI-MAP inside the exact center cutout of ui_top.png!
            var mmGo = CreatePanel("BattleMiniMap", topHeader.transform, Color.white, _db.GetMiniMapSprite(0, 0));
            _battleMiniMapImage = mmGo.GetComponent<Image>();
            _battleMiniMapImage.raycastTarget = false;
            SetRect(_battleMiniMapImage.rectTransform, new Vector2(0.356f, 0.08f), new Vector2(0.648f, 0.43f));

            // Dark track + bright golden progress fill bar along the bottom edge of the Battle Mini-Map!
            var mmTrackGo = CreatePanel("MMTrack", mmGo.transform, new Color(0.10f, 0.06f, 0.02f, 0.85f));
            mmTrackGo.GetComponent<Image>().raycastTarget = false;
            SetRect(mmTrackGo.GetComponent<RectTransform>(), new Vector2(0.04f, 0.0f), new Vector2(0.96f, 0.24f));

            var mmProgGo = CreatePanel("MMProgressBar", mmGo.transform, new Color(1f, 0.88f, 0.16f, 0.98f));
            _miniMapProgressFill = mmProgGo.GetComponent<Image>();
            _miniMapProgressFill.raycastTarget = false;
            SetRect(_miniMapProgressFill.rectTransform, new Vector2(0.04f, 0.02f), new Vector2(0.10f, 0.22f));

            // Wave checkpoint dots along the Battle Mini-Map
            var mmDotSp = _db.GetSprite("Sliced/map_dot_0");
            for (int i = 0; i < _miniMapWaveDots.Length; i++)
            {
                var d = CreatePanel($"MMDot_{i}", mmGo.transform, Color.white, mmDotSp);
                var drt = d.GetComponent<RectTransform>();
                drt.sizeDelta = new Vector2(12, 12);
                _miniMapWaveDots[i] = d.GetComponent<Image>();
                _miniMapWaveDots[i].raycastTarget = false;
            }

            // Authentic PopCap Chapter Boss Circular Golden Medallion waiting at right end of Battle Mini-Map!
            var bossMini = CreatePanel("MMBossPin", mmGo.transform, Color.white, _db.GetMiniMapBossIcon(0, 0));
            _miniMapBossPin = bossMini.GetComponent<Image>();
            _miniMapBossPin.preserveAspect = true;
            _miniMapBossPin.raycastTarget = false;
            var bossMiniRt = _miniMapBossPin.rectTransform;
            bossMiniRt.anchorMin = new Vector2(0.91f, 0.52f);
            bossMiniRt.anchorMax = new Vector2(0.91f, 0.52f);
            bossMiniRt.anchoredPosition = Vector2.zero;
            bossMiniRt.sizeDelta = new Vector2(30, 30);

            // Authentic PopCap Lex Circular Golden Medallion marching across the Battle Mini-Map!
            var lexMini = CreatePanel("MMLexPin", mmGo.transform, Color.white, _db.GetMiniMapLexIcon());
            lexMini.GetComponent<Image>().preserveAspect = true;
            lexMini.GetComponent<Image>().raycastTarget = false;
            _miniMapLexPin = lexMini.GetComponent<RectTransform>();
            _miniMapLexPin.sizeDelta = new Vector2(32, 32);

            _enemyNameLabelText = CreateText("EnemyName", topHeader.transform, 15, TextAnchor.MiddleRight, new Color(1f, 0.90f, 0.55f));
            _enemyNameLabelText.fontStyle = FontStyle.Bold;
            AddOutline(_enemyNameLabelText.gameObject, Color.black);
            SetRect(_enemyNameLabelText.rectTransform, new Vector2(0.70f, 0.52f), new Vector2(0.985f, 0.92f));

            var enemyHeartsRow = new GameObject("EnemyHearts");
            enemyHeartsRow.transform.SetParent(topHeader.transform, false);
            SetRect(enemyHeartsRow.AddComponent<RectTransform>(), new Vector2(0.73f, 0.14f), new Vector2(0.985f, 0.54f));
            var ehl = enemyHeartsRow.AddComponent<HorizontalLayoutGroup>();
            ehl.spacing = 2; ehl.childForceExpandWidth = false; ehl.childForceExpandHeight = false;
            ehl.childAlignment = TextAnchor.MiddleRight;
            for (int i = 0; i < MaxHeartIcons; i++)
            {
                var h = CreatePanel($"EnemyH_{i}", enemyHeartsRow.transform, Color.white, _db.GetSprite("Sliced/heart_4"));
                var le = h.AddComponent<LayoutElement>();
                le.preferredWidth = 22; le.preferredHeight = 18;
                _enemyHearts[i] = h.GetComponent<Image>();
                _enemyHearts[i].preserveAspect = true;
            }

            // 3. DIVIDER RAIL + INTERACTIVE STONE ALTAR WITH FLYING LETTER TILES!
            var rail = CreatePanel("UIBottomRail", _battleScreen.transform, Color.white, _db.GetSprite("Board/ui_bottom1"));
            SetRect(rail.GetComponent<RectTransform>(), new Vector2(0f, 0.445f), new Vector2(1f, 0.515f));

            // Real working PopCap MENU button (opens Pause / Options / Enemy Info dialog!)
            var menuBtn = CreateImageButton("BattleMenuBtn", rail.transform, _db.GetSprite("Sliced/btn_menu_normal"), TogglePauseMenu);
            SetRect(menuBtn.GetComponent<RectTransform>(), new Vector2(0.015f, 0.08f), new Vector2(0.145f, 0.92f));

            var muteBtn = CreateStyledButton("MuteBtn", rail.transform, "SFX: ON", () =>
            {
                _audio.ToggleMute();
                _muteBtnText.text = _audio.IsMuted ? "SFX: OFF" : "SFX: ON";
            }, null, new Color(0.28f, 0.18f, 0.10f, 0.92f), 14);
            _muteBtnText = muteBtn.GetComponentInChildren<Text>();
            SetRect(muteBtn.GetComponent<RectTransform>(), new Vector2(0.155f, 0.14f), new Vector2(0.24f, 0.86f));

            // Stone Altar Word-Power Glow Beams & Mystic Bubbles (illuminates on 4+ letter words!)
            var altarGlowGo = CreatePanel("AltarGlowBeam", _battleScreen.transform, new Color(1f, 0.90f, 0.35f, 0.75f), _db.GetSprite("Board/altar_glow2"));
            _altarGlowBeamImage = altarGlowGo.GetComponent<Image>();
            _altarGlowBeamImage.raycastTarget = false;
            _altarGlowBeamImage.enabled = false;
            SetRect(_altarGlowBeamImage.rectTransform, new Vector2(0.32f, 0.50f), new Vector2(0.68f, 0.84f));

            var bubL = CreatePanel("AltarBubbleL", _battleScreen.transform, Color.white, _db.GetSprite("Board/altar_bubble"));
            _altarBubbleLeft = bubL.GetComponent<Image>();
            _altarBubbleLeft.preserveAspect = true;
            _altarBubbleLeft.raycastTarget = false;
            _altarBubbleLeft.enabled = false;
            SetRect(_altarBubbleLeft.rectTransform, new Vector2(0.36f, 0.53f), new Vector2(0.42f, 0.63f));

            var bubR = CreatePanel("AltarBubbleR", _battleScreen.transform, Color.white, _db.GetSprite("Board/altar_bubble"));
            _altarBubbleRight = bubR.GetComponent<Image>();
            _altarBubbleRight.preserveAspect = true;
            _altarBubbleRight.raycastTarget = false;
            _altarBubbleRight.enabled = false;
            SetRect(_altarBubbleRight.rectTransform, new Vector2(0.58f, 0.53f), new Vector2(0.64f, 0.63f));

            // Stone Altar Base (cleanly positioned above the bookcase with zero text overlap!)
            var altarGo = CreatePanel("StoneAltar", _battleScreen.transform, Color.white, _db.GetSprite("Board/altar"));
            SetRect(altarGo.GetComponent<RectTransform>(), new Vector2(0.27f, 0.458f), new Vector2(0.73f, 0.568f));

            // Interactive Row of Clickable PopCap Letter Tiles standing ON the Stone Altar!
            var altarRow = new GameObject("AltarTilesRow");
            altarRow.transform.SetParent(altarGo.transform, false);
            _altarTilesRowRect = altarRow.AddComponent<RectTransform>();
            SetRect(_altarTilesRowRect, new Vector2(0.04f, 0.28f), new Vector2(0.96f, 0.98f));
            var ahl = altarRow.AddComponent<HorizontalLayoutGroup>();
            ahl.spacing = 4;
            ahl.childForceExpandWidth = false;
            ahl.childForceExpandHeight = false;
            ahl.childAlignment = TextAnchor.MiddleCenter;

            for (int i = 0; i < MaxAltarTiles; i++)
            {
                int slotIdx = i;
                var st = CreatePanel($"AltarTile_{i}", altarRow.transform, Color.white, _db.GetSprite("Sliced/tile_basic_selected"));
                var le = st.AddComponent<LayoutElement>();
                le.preferredWidth = 48;
                le.preferredHeight = 46;
                var btn = st.AddComponent<Button>();
                btn.onClick.AddListener(() => OnAltarTileClicked(slotIdx));
                var txt = CreateText("Char", st.transform, 24, TextAnchor.MiddleCenter, new Color(0.18f, 0.08f, 0.02f));
                txt.fontStyle = FontStyle.Bold;
                txt.raycastTarget = false;
                StretchFull(txt.rectTransform);

                _altarSlotBtns[i] = btn;
                _altarSlotImgs[i] = st.GetComponent<Image>();
                _altarSlotTexts[i] = txt;
                st.SetActive(false);
            }

            // Word Power / Damage preview caption along bottom edge of Altar
            _wordPowerSubText = CreateText("WordPowerSub", altarGo.transform, 15, TextAnchor.MiddleCenter, Color.white);
            _wordPowerSubText.fontStyle = FontStyle.Bold;
            AddOutline(_wordPowerSubText.gameObject, Color.black);
            SetRect(_wordPowerSubText.rectTransform, new Vector2(0.05f, 0.0f), new Vector2(0.95f, 0.32f));

            // 4. ICONIC POPCAP BOTTOM BOARD (`ui_bottom2.png`)
            var boardBg = CreatePanel("BoardBottom", _battleScreen.transform, Color.white, _db.GetSprite("Board/ui_bottom2"));
            SetRect(boardBg.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(1f, 0.45f));

            for (int i = 0; i < 3; i++)
            {
                var slot = CreatePanel($"TrSlot_{i}", boardBg.transform, Color.white);
                _equippedTreasureIcons[i] = slot.GetComponent<Image>();
                _equippedTreasureIcons[i].preserveAspect = true;
                _equippedTreasureIcons[i].enabled = false;
                SetRect(slot.GetComponent<RectTransform>(), new Vector2(0.055f + i * 0.095f, 0.73f), new Vector2(0.125f + i * 0.095f, 0.97f));
            }

            _hpPotionCountText = CreatePotionButton(boardBg.transform, "Health", PotionType.Health, "Sliced/potion_health", new Vector2(0.035f, 0.50f), new Vector2(0.325f, 0.68f), out _healthPotionRect);
            _atkPotionCountText = CreatePotionButton(boardBg.transform, "Power Up", PotionType.Attack, "Sliced/potion_attack", new Vector2(0.035f, 0.30f), new Vector2(0.325f, 0.48f), out _);
            _purPotionCountText = CreatePotionButton(boardBg.transform, "Purify", PotionType.Purify, "Sliced/potion_purify", new Vector2(0.035f, 0.10f), new Vector2(0.325f, 0.28f), out _);

            var gridContainer = new GameObject("TileGrid");
            gridContainer.transform.SetParent(boardBg.transform, false);
            SetRect(gridContainer.AddComponent<RectTransform>(), new Vector2(0.362f, 0.22f), new Vector2(0.638f, 0.97f));
            var glg = gridContainer.AddComponent<GridLayoutGroup>();
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = TileGrid.Cols;
            glg.cellSize = new Vector2(78, 54);
            glg.spacing = new Vector2(8, 6);
            glg.childAlignment = TextAnchor.MiddleCenter;

            for (int r = 0; r < TileGrid.Rows; r++)
                for (int c = 0; c < TileGrid.Cols; c++)
                    _tileViews[r, c] = CreateTileView(gridContainer.transform, r, c);

            var atkBtn = CreateImageButton("AttackBtn", boardBg.transform, _db.GetSprite("Sliced/btn_attack_normal"), OnAttackClicked);
            _attackBtnImage = atkBtn.GetComponent<Image>();
            _attackBtnRect = atkBtn.GetComponent<RectTransform>();
            SetRect(_attackBtnRect, new Vector2(0.365f, 0.03f), new Vector2(0.635f, 0.20f));

            var scrBtn = CreateImageButton("ScrambleBtn", boardBg.transform, _db.GetSprite("Sliced/btn_scramble_normal"), OnScrambleClicked);
            SetRect(scrBtn.GetComponent<RectTransform>(), new Vector2(0.68f, 0.74f), new Vector2(0.955f, 0.92f));

            var clrBtn = CreateStyledButton("ClearBtn", boardBg.transform, "CLEAR WORD", OnClearWordClicked, _db.GetSprite("Board/lore_plate"), new Color(0.36f, 0.30f, 0.36f), 16);
            SetRect(clrBtn.GetComponent<RectTransform>(), new Vector2(0.68f, 0.56f), new Vector2(0.812f, 0.71f));

            var hintBtn = CreateStyledButton("HintBtn", boardBg.transform, "WORD HINT", OnHintClicked, _db.GetSprite("Board/lore_plate_lit"), new Color(0.18f, 0.52f, 0.34f), 16);
            SetRect(hintBtn.GetComponent<RectTransform>(), new Vector2(0.823f, 0.56f), new Vector2(0.955f, 0.71f));

            var logBar = CreatePanel("CombatLogBar", boardBg.transform, new Color(0.08f, 0.04f, 0.02f, 0.85f));
            SetRect(logBar.GetComponent<RectTransform>(), new Vector2(0.68f, 0.11f), new Vector2(0.955f, 0.52f));
            _combatLogText = CreateText("CombatLog", logBar.transform, 15, TextAnchor.MiddleCenter, new Color(1f, 0.93f, 0.75f));
            SetRect(_combatLogText.rectTransform, new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.96f));

            // 5. TOP-LAYER BATTLE VFX (Crisp Single-Star Projectile, Impact Starburst, Floating Damage, Elemental/Purify Flash!)
            var projGo = CreatePanel("ProjectileVfx", _battleScreen.transform, Color.white, _db.GetSprite("Sliced/star_spin_0"));
            _projectileVfxImage = projGo.GetComponent<Image>();
            _projectileVfxImage.preserveAspect = true;
            _projectileVfxImage.rectTransform.sizeDelta = new Vector2(68, 68);
            _projectileVfxImage.raycastTarget = false;
            _projectileVfxImage.enabled = false;

            var impGo = CreatePanel("ImpactVfx", _battleScreen.transform, Color.white, _db.GetSprite("Characters/impact_lrg"));
            _impactVfxImage = impGo.GetComponent<Image>();
            _impactVfxImage.rectTransform.sizeDelta = new Vector2(140, 140);
            _impactVfxImage.raycastTarget = false;
            _impactVfxImage.enabled = false;

            _floatingDamageText = CreateText("FloatingDamage", _battleScreen.transform, 38, TextAnchor.MiddleCenter, Color.yellow);
            _floatingDamageText.fontStyle = FontStyle.Bold;
            _floatingDamageText.raycastTarget = false;
            _floatingDamageText.rectTransform.sizeDelta = new Vector2(260, 70);
            AddOutline(_floatingDamageText.gameObject, Color.black);
            _floatingDamageText.enabled = false;

            var purGo = CreatePanel("PurifyWave", _battleScreen.transform, new Color(0.35f, 0.9f, 1f, 0f));
            _purifyWaveOverlay = purGo.GetComponent<Image>();
            _purifyWaveOverlay.raycastTarget = false;
            _purifyWaveOverlay.enabled = false;
            StretchFull(_purifyWaveOverlay.rectTransform);

            // 6. ZOOMED POPCAP CHAPTER PROGRESS MINI-MAP CARD (pops smoothly between enemies!)
            _zoomProgressCard = CreatePanel("ZoomProgressCard", _battleScreen.transform, new Color(0.14f, 0.08f, 0.03f, 0.95f), _db.GetSprite("Board/lore_plate"));
            SetRect(_zoomProgressCard.GetComponent<RectTransform>(), new Vector2(0.20f, 0.59f), new Vector2(0.80f, 0.855f));
            _zoomProgressCard.GetComponent<Image>().raycastTarget = false;
            AddOutline(_zoomProgressCard, new Color(1f, 0.84f, 0.22f, 0.95f));

            _zoomProgressHeaderText = CreateText("ZoomProgHdr", _zoomProgressCard.transform, 18, TextAnchor.MiddleCenter, new Color(1f, 0.94f, 0.35f));
            _zoomProgressHeaderText.fontStyle = FontStyle.Bold;
            _zoomProgressHeaderText.raycastTarget = false;
            AddOutline(_zoomProgressHeaderText.gameObject, Color.black);
            SetRect(_zoomProgressHeaderText.rectTransform, new Vector2(0.04f, 0.72f), new Vector2(0.96f, 0.96f));

            var zmMapFrame = CreatePanel("ZoomMapFrame", _zoomProgressCard.transform, new Color(0.22f, 0.13f, 0.05f, 1f));
            zmMapFrame.GetComponent<Image>().raycastTarget = false;
            SetRect(zmMapFrame.GetComponent<RectTransform>(), new Vector2(0.06f, 0.26f), new Vector2(0.94f, 0.68f));

            var zmBgGo = CreatePanel("ZoomMapBg", zmMapFrame.transform, Color.white, _db.GetMiniMapSprite(0, 0));
            _zoomMiniMapBg = zmBgGo.GetComponent<Image>();
            _zoomMiniMapBg.raycastTarget = false;
            SetRect(_zoomMiniMapBg.rectTransform, new Vector2(0.01f, 0.08f), new Vector2(0.99f, 0.92f));

            var zmTrack = CreatePanel("ZoomTrack", zmBgGo.transform, new Color(0.08f, 0.04f, 0.01f, 0.88f));
            zmTrack.GetComponent<Image>().raycastTarget = false;
            SetRect(zmTrack.GetComponent<RectTransform>(), new Vector2(0.04f, 0.02f), new Vector2(0.96f, 0.22f));

            var zmFillGo = CreatePanel("ZoomFill", zmBgGo.transform, new Color(1f, 0.88f, 0.16f, 1f));
            _zoomMiniMapProgressFill = zmFillGo.GetComponent<Image>();
            _zoomMiniMapProgressFill.raycastTarget = false;
            SetRect(_zoomMiniMapProgressFill.rectTransform, new Vector2(0.04f, 0.04f), new Vector2(0.10f, 0.20f));

            var zmChkSp = _db.GetSprite("Root/checkmark");
            for (int i = 0; i < _zoomMiniMapDots.Length; i++)
            {
                var d = CreatePanel($"ZmDot_{i}", zmBgGo.transform, Color.white, mmDotSp);
                d.GetComponent<RectTransform>().sizeDelta = new Vector2(18, 18);
                _zoomMiniMapDots[i] = d.GetComponent<Image>();
                _zoomMiniMapDots[i].raycastTarget = false;

                var chk = CreatePanel($"ZmChk_{i}", zmBgGo.transform, Color.white, zmChkSp);
                chk.GetComponent<RectTransform>().sizeDelta = new Vector2(24, 22);
                _zoomMiniMapChecks[i] = chk.GetComponent<Image>();
                _zoomMiniMapChecks[i].preserveAspect = true;
                _zoomMiniMapChecks[i].raycastTarget = false;
                chk.SetActive(false);
            }

            var zmBossGo = CreatePanel("ZmBossIcon", zmBgGo.transform, Color.white, _db.GetMiniMapBossIcon(0, 0));
            _zoomMiniMapBossIcon = zmBossGo.GetComponent<Image>();
            _zoomMiniMapBossIcon.preserveAspect = true;
            _zoomMiniMapBossIcon.raycastTarget = false;
            var zmBossRt = _zoomMiniMapBossIcon.rectTransform;
            zmBossRt.anchorMin = new Vector2(0.91f, 0.52f);
            zmBossRt.anchorMax = new Vector2(0.91f, 0.52f);
            zmBossRt.anchoredPosition = Vector2.zero;
            zmBossRt.sizeDelta = new Vector2(48, 48);

            var zmLexGo = CreatePanel("ZmLexPin", zmBgGo.transform, Color.white, _db.GetMiniMapLexIcon());
            zmLexGo.GetComponent<Image>().preserveAspect = true;
            zmLexGo.GetComponent<Image>().raycastTarget = false;
            _zoomMiniMapLexPin = zmLexGo.GetComponent<RectTransform>();
            _zoomMiniMapLexPin.sizeDelta = new Vector2(52, 52);

            _zoomProgressFooterText = CreateText("ZoomProgFtr", _zoomProgressCard.transform, 16, TextAnchor.MiddleCenter, Color.white);
            _zoomProgressFooterText.fontStyle = FontStyle.Bold;
            _zoomProgressFooterText.raycastTarget = false;
            AddOutline(_zoomProgressFooterText.gameObject, Color.black);
            SetRect(_zoomProgressFooterText.rectTransform, new Vector2(0.04f, 0.02f), new Vector2(0.96f, 0.24f));

            _zoomProgressCard.SetActive(false);
        }

        private void BuildPauseMenuDialog(Transform root)
        {
            _pauseDialogOverlay = CreatePanel("PauseOverlay", root, new Color(0f, 0f, 0f, 0.68f));
            StretchFull(_pauseDialogOverlay.GetComponent<RectTransform>());

            var box = CreatePanel("DialogBox", _pauseDialogOverlay.transform, Color.white, _db.GetSprite("Root/dialogbox"));
            SetRect(box.GetComponent<RectTransform>(), new Vector2(0.24f, 0.08f), new Vector2(0.76f, 0.92f));

            var titleBanner = CreatePanel("DialogTitle", box.transform, Color.white, _db.GetSprite("Root/dialogtitle_menu"));
            titleBanner.GetComponent<Image>().preserveAspect = true;
            SetRect(titleBanner.GetComponent<RectTransform>(), new Vector2(0.25f, 0.84f), new Vector2(0.75f, 0.96f));

            _pauseEnemyInfoText = CreateText("EnemyInfoBox", box.transform, 15, TextAnchor.MiddleCenter, new Color(1f, 0.95f, 0.80f));
            AddOutline(_pauseEnemyInfoText.gameObject, Color.black);
            SetRect(_pauseEnemyInfoText.rectTransform, new Vector2(0.08f, 0.65f), new Vector2(0.92f, 0.83f));

            var btnSp = _db.GetSprite("Sliced/dialog_btn_normal");
            var resumeBtn = CreateStyledButton("ResumeBtn", box.transform, "RESUME GAME", TogglePauseMenu, btnSp, new Color(0.2f, 0.55f, 0.25f), 20);
            SetRect(resumeBtn.GetComponent<RectTransform>(), new Vector2(0.14f, 0.52f), new Vector2(0.86f, 0.63f));

            var audioBtn = CreateStyledButton("PauseAudioBtn", box.transform, "SOUND & MUSIC: ON", () =>
            {
                _audio.ToggleMute();
                _pauseAudioBtnText.text = _audio.IsMuted ? "SOUND & MUSIC: OFF" : "SOUND & MUSIC: ON";
                if (_muteBtnText != null) _muteBtnText.text = _audio.IsMuted ? "SFX: OFF" : "SFX: ON";
            }, btnSp, new Color(0.32f, 0.25f, 0.45f), 19);
            _pauseAudioBtnText = audioBtn.GetComponentInChildren<Text>();
            SetRect(audioBtn.GetComponent<RectTransform>(), new Vector2(0.14f, 0.39f), new Vector2(0.86f, 0.50f));

            var restartBtn = CreateStyledButton("RestartChBtn", box.transform, "RESTART CHAPTER", () =>
            {
                _audio.PlaySfx("click1", 0.85f);
                StartChapterBattle(_selectedBookIdx, _selectedChapterIdx);
            }, btnSp, new Color(0.55f, 0.35f, 0.14f), 19);
            SetRect(restartBtn.GetComponent<RectTransform>(), new Vector2(0.14f, 0.26f), new Vector2(0.86f, 0.37f));

            var mapBtn = CreateStyledButton("MapMenuBtn", box.transform, "CHAPTER MAP & TREASURES", () =>
            {
                _audio.PlaySfx("click1", 0.85f);
                ShowScreen(GameScreen.BookMap);
            }, btnSp, new Color(0.28f, 0.38f, 0.55f), 19);
            SetRect(mapBtn.GetComponent<RectTransform>(), new Vector2(0.14f, 0.13f), new Vector2(0.86f, 0.24f));

            var mainBtn = CreateStyledButton("QuitMainBtn", box.transform, "MAIN MENU", () =>
            {
                _audio.PlaySfx("click2", 0.85f);
                ShowScreen(GameScreen.MainMenu);
            }, btnSp, new Color(0.58f, 0.18f, 0.18f), 18);
            SetRect(mainBtn.GetComponent<RectTransform>(), new Vector2(0.24f, 0.03f), new Vector2(0.76f, 0.11f));

            _pauseDialogOverlay.SetActive(false);
        }

        private void BuildLevelUpOverlay(Transform root)
        {
            _levelUpOverlay = CreatePanel("LevelUpOverlay", root, new Color(0f, 0f, 0f, 0.55f));
            StretchFull(_levelUpOverlay.GetComponent<RectTransform>());

            var glow = CreatePanel("TrophyGlow", _levelUpOverlay.transform, Color.white, _db.GetSprite("LevelUp/levelup_trophy_glow"));
            glow.GetComponent<Image>().preserveAspect = true;
            _levelUpTrophyGlowRect = glow.GetComponent<RectTransform>();
            SetRect(_levelUpTrophyGlowRect, new Vector2(0.28f, 0.18f), new Vector2(0.72f, 0.88f));

            var spkSp = _db.GetSprite("LevelUp/LevelUp_SparkleSmall");
            for (int i = 0; i < _levelUpSparkles.Length; i++)
            {
                var spGo = CreatePanel($"LUSparkle_{i}", _levelUpOverlay.transform, new Color(1f, 0.96f, 0.55f, 1f), spkSp);
                spGo.GetComponent<Image>().preserveAspect = true;
                spGo.GetComponent<Image>().raycastTarget = false;
                var rt = spGo.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(28, 28);
                _levelUpSparkles[i] = rt;
            }

            var trophy = CreatePanel("Trophy", _levelUpOverlay.transform, Color.white, _db.GetSprite("LevelUp/levelup_trophy"));
            trophy.GetComponent<Image>().preserveAspect = true;
            SetRect(trophy.GetComponent<RectTransform>(), new Vector2(0.36f, 0.26f), new Vector2(0.64f, 0.78f));

            var statIconGo = CreatePanel("LUStatIcon", _levelUpOverlay.transform, Color.white, _db.GetSprite("Sliced/levelup_icon_hp"));
            _levelUpStatIconImage = statIconGo.GetComponent<Image>();
            _levelUpStatIconImage.preserveAspect = true;
            SetRect(_levelUpStatIconImage.rectTransform, new Vector2(0.45f, 0.34f), new Vector2(0.55f, 0.49f));

            var banner = CreatePanel("LUBanner", _levelUpOverlay.transform, Color.white, _db.GetSprite("LevelUp/levelup_banner"));
            banner.GetComponent<Image>().preserveAspect = true;
            SetRect(banner.GetComponent<RectTransform>(), new Vector2(0.22f, 0.68f), new Vector2(0.78f, 0.90f));

            _levelUpDetailText = CreateText("LUDetail", _levelUpOverlay.transform, 28, TextAnchor.MiddleCenter, new Color(1f, 0.94f, 0.30f));
            _levelUpDetailText.fontStyle = FontStyle.Bold;
            AddOutline(_levelUpDetailText.gameObject, Color.black);
            SetRect(_levelUpDetailText.rectTransform, new Vector2(0.15f, 0.10f), new Vector2(0.85f, 0.26f));

            _levelUpOverlay.SetActive(false);
        }

        private void BuildChapterCompleteOverlay(Transform root)
        {
            _chapterCompleteOverlay = CreatePanel("ChapterCompleteOverlay", root, new Color(0f, 0f, 0f, 0.72f));
            StretchFull(_chapterCompleteOverlay.GetComponent<RectTransform>());

            var card = CreatePanel("VictoryCard", _chapterCompleteOverlay.transform, Color.white, _db.GetSprite("Root/dialogbox"));
            SetRect(card.GetComponent<RectTransform>(), new Vector2(0.20f, 0.08f), new Vector2(0.80f, 0.92f));

            var titleImg = CreatePanel("CongratsBanner", card.transform, Color.white, _db.GetSprite("Books/endstats_title"));
            titleImg.GetComponent<Image>().preserveAspect = true;
            SetRect(titleImg.GetComponent<RectTransform>(), new Vector2(0.14f, 0.80f), new Vector2(0.86f, 0.96f));

            _chCompleteTitleText = CreateText("ChCompSub", card.transform, 21, TextAnchor.MiddleCenter, new Color(1f, 0.93f, 0.30f));
            _chCompleteTitleText.fontStyle = FontStyle.Bold;
            AddOutline(_chCompleteTitleText.gameObject, Color.black);
            SetRect(_chCompleteTitleText.rectTransform, new Vector2(0.08f, 0.70f), new Vector2(0.92f, 0.80f));

            var statsPanel = CreatePanel("StatsBox", card.transform, Color.white, _db.GetSprite("Books/endstats_box"));
            SetRect(statsPanel.GetComponent<RectTransform>(), new Vector2(0.08f, 0.24f), new Vector2(0.64f, 0.68f));

            _chCompleteStatsText = CreateText("ChCompStats", statsPanel.transform, 17, TextAnchor.MiddleLeft, new Color(0.16f, 0.07f, 0.02f));
            _chCompleteStatsText.fontStyle = FontStyle.Bold;
            SetRect(_chCompleteStatsText.rectTransform, new Vector2(0.10f, 0.08f), new Vector2(0.92f, 0.92f));

            var lexWin = CreatePanel("LexVictoryIcon", card.transform, Color.white, _db.GetLexPose("victory"));
            lexWin.GetComponent<Image>().preserveAspect = true;
            SetRect(lexWin.GetComponent<RectTransform>(), new Vector2(0.66f, 0.42f), new Vector2(0.94f, 0.70f));

            var trImgGo = CreatePanel("UnlockedTreasure", card.transform, Color.white, _db.GetTreasureSprite(0));
            _chCompleteTreasureImg = trImgGo.GetComponent<Image>();
            _chCompleteTreasureImg.preserveAspect = true;
            SetRect(_chCompleteTreasureImg.rectTransform, new Vector2(0.71f, 0.24f), new Vector2(0.89f, 0.42f));

            var contBtn = CreateImageButton("ContinueToMapBtn", card.transform, _db.GetSprite("Sliced/btn_continue_normal"), OnChapterCompleteContinueClicked);
            SetRect(contBtn.GetComponent<RectTransform>(), new Vector2(0.20f, 0.05f), new Vector2(0.80f, 0.20f));

            _chapterCompleteOverlay.SetActive(false);
        }

        private Text CreatePotionButton(Transform parent, string label, PotionType type, string spritePath, Vector2 min, Vector2 max, out RectTransform rtOut)
        {
            var go = CreatePanel($"Potion_{type}", parent, new Color(0.12f, 0.07f, 0.04f, 0.72f));
            rtOut = go.GetComponent<RectTransform>();
            SetRect(rtOut, min, max);
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => OnPotionClicked(type));

            var iconGo = CreatePanel("Icon", go.transform, Color.white, _db.GetSprite(spritePath));
            iconGo.GetComponent<Image>().preserveAspect = true;
            iconGo.GetComponent<Image>().raycastTarget = false;
            SetRect(iconGo.GetComponent<RectTransform>(), new Vector2(0.04f, 0.06f), new Vector2(0.28f, 0.94f));

            var txt = CreateText("Label", go.transform, 17, TextAnchor.MiddleLeft, Color.white);
            txt.fontStyle = FontStyle.Bold;
            txt.raycastTarget = false;
            AddOutline(txt.gameObject, Color.black);
            SetRect(txt.rectTransform, new Vector2(0.32f, 0.05f), new Vector2(0.96f, 0.95f));
            txt.text = label;
            return txt;
        }

        private TileView CreateTileView(Transform parent, int row, int col)
        {
            var go = new GameObject($"Tile_{row}_{col}");
            go.transform.SetParent(parent, false);
            var hitImg = go.AddComponent<Image>();
            hitImg.color = new Color(0, 0, 0, 0); // Transparent raycast target inside GridLayoutGroup

            // VisualRoot child so drop-in & pop animations can freely move/scale without fighting GridLayoutGroup!
            var visGo = new GameObject("Visual");
            visGo.transform.SetParent(go.transform, false);
            var visRt = visGo.AddComponent<RectTransform>();
            StretchFull(visRt);

            var glowGo = CreatePanel("GemGlow", visGo.transform, Color.white);
            var glowImg = glowGo.GetComponent<Image>();
            glowImg.raycastTarget = false;
            glowImg.enabled = false;
            SetRect(glowGo.GetComponent<RectTransform>(), new Vector2(-0.18f, -0.22f), new Vector2(1.18f, 1.22f));

            var bgGo = CreatePanel("Bg", visGo.transform, Color.white);
            var bg = bgGo.GetComponent<Image>();
            bg.raycastTarget = false;
            StretchFull(bgGo.GetComponent<RectTransform>());

            var glintGo = CreatePanel("GemGlint", visGo.transform, new Color(1f, 1f, 1f, 0.85f));
            var glintImg = glintGo.GetComponent<Image>();
            glintImg.raycastTarget = false;
            glintImg.enabled = false;
            StretchFull(glintGo.GetComponent<RectTransform>());

            var hazGo = CreatePanel("Hazard", visGo.transform, Color.white);
            var hazImg = hazGo.GetComponent<Image>();
            hazImg.raycastTarget = false;
            StretchFull(hazGo.GetComponent<RectTransform>());

            var hintGo = CreatePanel("HintGlow", visGo.transform, new Color(1f, 0.92f, 0.25f, 0.9f), _db.GetSprite("Root/hintarrow_glow_add"));
            var hintImg = hintGo.GetComponent<Image>();
            hintImg.raycastTarget = false;
            hintImg.enabled = false;
            SetRect(hintGo.GetComponent<RectTransform>(), new Vector2(-0.22f, -0.26f), new Vector2(1.22f, 1.26f));

            var letterText = CreateText("Letter", visGo.transform, 30, TextAnchor.MiddleCenter, Color.black);
            letterText.fontStyle = FontStyle.Bold;
            letterText.raycastTarget = false;
            StretchFull(letterText.rectTransform);

            var pipGo = CreatePanel("Pip", visGo.transform, Color.white);
            var pipImg = pipGo.GetComponent<Image>();
            pipImg.preserveAspect = true;
            pipImg.raycastTarget = false;
            SetRect(pipGo.GetComponent<RectTransform>(), new Vector2(0.68f, 0.06f), new Vector2(0.93f, 0.30f));

            var tv = go.AddComponent<TileView>();
            tv.VisualRoot = visRt;
            tv.GemGlowImage = glowImg;
            tv.GemGlintImage = glintImg;
            tv.HintGlowImage = hintImg;
            tv.BackgroundImage = bg;
            tv.HazardOverlayImage = hazImg;
            tv.LetterText = letterText;
            tv.PipImage = pipImg;
            tv.Setup(row, col, OnTileInteracted);
            return tv;
        }

        private void BuildStatusIconRow(Transform parent, string name, Vector2 min, Vector2 max, TextAnchor align, Image[] iconsOut, Text[] countsOut)
        {
            var row = new GameObject(name);
            row.transform.SetParent(parent, false);
            SetRect(row.AddComponent<RectTransform>(), min, max);
            var hl = row.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 6;
            hl.childForceExpandWidth = false;
            hl.childForceExpandHeight = false;
            hl.childAlignment = align;
            for (int i = 0; i < iconsOut.Length; i++)
            {
                var slot = CreatePanel($"StIcon_{i}", row.transform, Color.white);
                var le = slot.AddComponent<LayoutElement>();
                le.preferredWidth = 34;
                le.preferredHeight = 34;
                var img = slot.GetComponent<Image>();
                img.preserveAspect = true;
                img.raycastTarget = false;
                var cnt = CreateText("Cnt", slot.transform, 13, TextAnchor.LowerRight, new Color(1f, 0.96f, 0.35f));
                cnt.fontStyle = FontStyle.Bold;
                cnt.raycastTarget = false;
                AddOutline(cnt.gameObject, Color.black);
                StretchFull(cnt.rectTransform);
                slot.SetActive(false);
                iconsOut[i] = img;
                countsOut[i] = cnt;
            }
        }

        private void RefreshStatusIcons(List<StatusEffectInstance> effects, bool showArmored, Image[] icons, Text[] counts)
        {
            int idx = 0;
            if (showArmored && idx < icons.Length)
            {
                icons[idx].gameObject.SetActive(true);
                icons[idx].sprite = _db.GetSprite("Sliced/status_icon_18");
                counts[idx].text = "";
                idx++;
            }
            if (effects != null)
            {
                for (int i = 0; i < effects.Count && idx < icons.Length; i++)
                {
                    var eff = effects[i];
                    icons[idx].gameObject.SetActive(true);
                    icons[idx].sprite = _db.GetSprite($"Sliced/status_icon_{GetStatusIconIndex(eff.Type)}");
                    counts[idx].text = eff.TurnsRemaining > 0 ? eff.TurnsRemaining.ToString() : "";
                    idx++;
                }
            }
            for (; idx < icons.Length; idx++)
                icons[idx].gameObject.SetActive(false);
        }

        private void RefreshXpBar()
        {
            if (_xpBarFillImage == null || _db.Constants.xpLevels == null || _db.Constants.xpLevels.Length == 0) return;
            int lvIdx = Mathf.Clamp(_lex.Level - 1, 0, _db.Constants.xpLevels.Length - 1);
            int prevReq = lvIdx > 0 ? _db.Constants.xpLevels[lvIdx - 1] : 0;
            int nextReq = _db.Constants.xpLevels[lvIdx];
            float frac = Mathf.Clamp01((_lex.XP - prevReq) / (float)Mathf.Max(1, nextReq - prevReq));
            _xpBarFillImage.fillAmount = Mathf.Max(0.06f, frac);
        }

        // ==================== UI REFRESH ====================

        private void UpdateHeartRow(Image[] hearts, float currentHp, float maxHp)
        {
            int totalSlots = Mathf.Clamp(Mathf.CeilToInt(maxHp), 1, MaxHeartIcons);
            float hpPerHeart = maxHp > MaxHeartIcons ? (maxHp / MaxHeartIcons) : 1.0f;

            for (int i = 0; i < MaxHeartIcons; i++)
            {
                if (i >= totalSlots)
                {
                    hearts[i].gameObject.SetActive(false);
                    continue;
                }
                hearts[i].gameObject.SetActive(true);
                float fill = Mathf.Clamp01((currentHp - i * hpPerHeart) / hpPerHeart);
                int q = Mathf.RoundToInt(fill * 4f);
                hearts[i].sprite = _db.GetSprite($"Sliced/heart_{q}");
            }
        }

        private void RefreshMapUI()
        {
            if (_db.Books.books == null || _db.Books.books.Length == 0) return;
            var book = _db.Books.books[_selectedBookIdx];
            var ch = book.chapters[_selectedChapterIdx];

            var mapSp = _db.GetBookMapSprite(_selectedBookIdx);
            if (mapSp != null) { _mapBgImage.sprite = mapSp; _mapBgImage.color = Color.white; }

            var banSp = _db.GetBookBannerSprite(_selectedBookIdx);
            if (banSp != null && _mapBannerImage != null) _mapBannerImage.sprite = banSp;

            // Convert PopCap (mapX, mapY) in 638x526 top-left coordinates -> Unity normalized anchors (0..1, bottom-left)!
            Vector2[] anchors = new Vector2[10];
            for (int i = 0; i < 10 && i < book.chapters.Length; i++)
            {
                var c = book.chapters[i];
                float ax = Mathf.Clamp((c.mapX > 0 ? c.mapX : 80 + i * 50) / 638f, 0.08f, 0.92f);
                float ay = Mathf.Clamp(1f - ((c.mapY > 0 ? c.mapY : 200) / 526f), 0.12f, 0.86f);
                anchors[i] = new Vector2(ax, ay);

                var nrt = _mapNodeBtns[i].GetComponent<RectTransform>();
                nrt.anchorMin = anchors[i];
                nrt.anchorMax = anchors[i];
                nrt.anchoredPosition = Vector2.zero;

                var iconSp = _db.GetChapterIconSprite(_selectedBookIdx, i);
                if (iconSp != null) _mapNodeIcons[i].sprite = iconSp;
                bool isSel = (i == _selectedChapterIdx);
                bool isDone = _completedChapters.Contains($"{_selectedBookIdx}-{i}");
                if (_mapNodeChecks[i] != null) _mapNodeChecks[i].enabled = isDone;
                _mapNodeIcons[i].color = isSel ? Color.white : (isDone ? new Color(0.95f, 1f, 0.90f) : new Color(0.86f, 0.86f, 0.86f));
                nrt.localScale = isSel ? new Vector3(1.22f, 1.22f, 1f) : Vector3.one;
            }

            // Place dotted adventure trail connecting Chapter 1 -> 2 -> ... -> 10 (lit green/gold for completed paths!)
            int dotIdx = 0;
            for (int seg = 0; seg < 9; seg++)
            {
                Vector2 p0 = anchors[seg];
                Vector2 p1 = anchors[seg + 1];
                bool segDone = _completedChapters.Contains($"{_selectedBookIdx}-{seg}");
                for (int k = 1; k <= 6 && dotIdx < _mapTrailDots.Count; k++)
                {
                    Vector2 p = Vector2.Lerp(p0, p1, k / 7f);
                    var drt = _mapTrailDots[dotIdx];
                    drt.anchorMin = p;
                    drt.anchorMax = p;
                    drt.anchoredPosition = Vector2.zero;
                    if (dotIdx < _mapTrailDotImgs.Count)
                        _mapTrailDotImgs[dotIdx].color = segDone ? new Color(0.35f, 1f, 0.45f, 1f) : new Color(1f, 0.72f, 0.30f, 0.85f);
                    dotIdx++;
                }
            }

            // Place spinning Golden Starburst & Lex standing marker on selected chapter!
            Vector2 selA = anchors[_selectedChapterIdx];
            if (_mapHighlightRing != null)
            {
                var hrt = _mapHighlightRing.rectTransform;
                hrt.anchorMin = selA;
                hrt.anchorMax = selA;
                hrt.anchoredPosition = Vector2.zero;
            }
            if (_mapLexMarker != null)
            {
                Vector2 lexPos = new Vector2(Mathf.Clamp(selA.x - 0.055f, 0.05f, 0.95f), Mathf.Clamp(selA.y + 0.045f, 0.08f, 0.90f));
                _mapLexMarker.anchorMin = lexPos;
                _mapLexMarker.anchorMax = lexPos;
                _mapLexMarker.anchoredPosition = Vector2.zero;
            }

            // Right Panel: Chapter Title, Lore, Boss Preview, & 30-Treasure Armory
            _mapChapterTitleText.text = ch.title;
            int enemyCount = ch.enemies != null ? ch.enemies.Length : 0;
            string bossId = enemyCount > 0 ? ch.enemies[enemyCount - 1] : "Medusa";
            if (_mapBossAnim != null)
                _mapBossAnim.LoadCharacter(bossId, _db, _db.GetSprite($"AssembledCharacters/{bossId}"));

            string enemyList = ch.enemies != null ? string.Join(" -> ", ch.enemies) : "";
            _mapChapterInfoText.text = $"{ch.description}\n\nWaves ({enemyCount}): {enemyList}";

            string eqNames = _lex.EquippedTreasures.Count == 0
                ? "None (tap icons below)"
                : string.Join(", ", _lex.EquippedTreasures.ConvertAll(t => t.name));
            _mapTreasuresText.text = $"Treasures ({_lex.EquippedTreasures.Count}/3) [Bk {_treasurePage + 1}]: {eqNames}";

            for (int i = 0; i < _treasureButtons.Count; i++)
            {
                int idx = _treasurePage * 10 + i;
                var img = _treasureButtons[i].GetComponent<Image>();
                if (_db.Treasures.treasures != null && idx < _db.Treasures.treasures.Length)
                {
                    var tr = _db.Treasures.treasures[idx];
                    img.sprite = _db.GetTreasureSprite(idx);
                    bool eq = _lex.EquippedTreasures.Exists(e => e.id == tr.id);
                    img.color = eq ? new Color(1f, 0.96f, 0.35f) : new Color(0.76f, 0.76f, 0.76f);
                }
            }
        }

        private void RefreshBattleUI()
        {
            var bk = _campaign.CurrentBook;
            var ch = _campaign.CurrentChapter;
            int totalWaves = ch.enemies != null ? ch.enemies.Length : 1;

            var arenaSp = _db.GetArenaSprite(_campaign.CurrentBookIndex, _campaign.CurrentChapterIndex);
            if (arenaSp != null)
            {
                _arenaBgImage.sprite = arenaSp;
                if (_arenaBgImage2 != null) _arenaBgImage2.sprite = arenaSp;
            }

            _battleHeaderText.text = $"{bk.title}  |  Ch.{ch.chapterNumber}  (Wave {_campaign.CurrentWaveIndex + 1}/{totalWaves})";

            // Refresh real PopCap Battle Mini-Map, Boss Medallion, & Lex wave progress medallion!
            if (_battleMiniMapImage != null)
            {
                var mmSp = _db.GetMiniMapSprite(_campaign.CurrentBookIndex, _campaign.CurrentChapterIndex);
                if (mmSp != null) _battleMiniMapImage.sprite = mmSp;
                var bossIconSp = _db.GetMiniMapBossIcon(_campaign.CurrentBookIndex, _campaign.CurrentChapterIndex);
                if (bossIconSp != null && _miniMapBossPin != null) _miniMapBossPin.sprite = bossIconSp;

                int waves = Mathf.Clamp(totalWaves, 1, _miniMapWaveDots.Length);
                for (int i = 0; i < _miniMapWaveDots.Length; i++)
                {
                    if (i >= waves)
                    {
                        _miniMapWaveDots[i].gameObject.SetActive(false);
                        continue;
                    }
                    _miniMapWaveDots[i].gameObject.SetActive(true);
                    float x = waves == 1 ? 0.5f : Mathf.Lerp(0.09f, 0.91f, i / (float)(waves - 1));
                    var drt = _miniMapWaveDots[i].rectTransform;
                    drt.anchorMin = new Vector2(x, 0.50f);
                    drt.anchorMax = new Vector2(x, 0.50f);
                    drt.anchoredPosition = Vector2.zero;
                    bool isBossDot = (i == waves - 1);
                    bool cleared = i < _campaign.CurrentWaveIndex;
                    _miniMapWaveDots[i].color = cleared
                        ? new Color(0.30f, 1f, 0.42f)
                        : (isBossDot ? new Color(1f, 0.25f, 0.25f) : new Color(1f, 0.90f, 0.35f));
                }
                if (_miniMapLexPin != null)
                {
                    float lx = waves == 1 ? 0.5f : Mathf.Lerp(0.09f, 0.91f, Mathf.Clamp01(_campaign.CurrentWaveIndex / (float)(waves - 1)));
                    _miniMapLexPin.anchorMin = new Vector2(lx, 0.52f);
                    _miniMapLexPin.anchorMax = new Vector2(lx, 0.52f);
                    _miniMapLexPin.anchoredPosition = Vector2.zero;
                    SetProgressBarFill(_miniMapProgressFill, lx);
                }
            }

            UpdateHeartRow(_lexHearts, _lex.CurrentHealth, _lex.MaxHealth);
            _lexHpLabelText.text = $"Lv.{_lex.Level}  HP: {_lex.CurrentHealth:0.##}/{_lex.MaxHealth:0.##}  XP: {_lex.XP}";
            RefreshXpBar();
            RefreshStatusIcons(_lex.StatusEffects, false, _lexStatusIcons, _lexStatusCounts);
            _lexStatusText.text = _lex.StatusEffects.Count > 0
                ? string.Join(" ", _lex.StatusEffects.ConvertAll(s => $"[{s.Type} {s.TurnsRemaining}t]"))
                : "";

            if (_battle.CurrentEnemy != null)
            {
                var e = _battle.CurrentEnemy;
                UpdateHeartRow(_enemyHearts, e.CurrentHealth, e.MaxHealth);
                _enemyNameLabelText.text = $"{e.Data.name} ({e.CurrentHealth:0.##}/{e.MaxHealth:0.##})";
                if (_enemyAnim != null)
                    _enemyAnim.LoadCharacter(e.Data.id, _db, _db.GetEnemySprite(e.Data));
                else
                    _enemySpriteImage.sprite = _db.GetEnemySprite(e.Data);
                _bossBannerImage.enabled = e.Data.isBoss;
                RefreshStatusIcons(e.StatusEffects, e.IsArmored, _enemyStatusIcons, _enemyStatusCounts);
                _enemyStatusText.text = e.StatusEffects.Count > 0
                    ? string.Join(" ", e.StatusEffects.ConvertAll(s => $"[{s.Type} {s.TurnsRemaining}t]"))
                    : (e.IsArmored ? "[ARMORED]" : "");
            }

            // Refresh Stone Altar clickable letter tiles!
            var sel = _battle.Grid.SelectedTiles;
            for (int i = 0; i < MaxAltarTiles; i++)
            {
                if (i < sel.Count)
                {
                    _altarSlotBtns[i].gameObject.SetActive(true);
                    _altarSlotImgs[i].sprite = _db.GetSprite(TileView.GetTileSpritePath(sel[i].Gem, true));
                    _altarSlotImgs[i].color = Color.white;
                    _altarSlotTexts[i].text = sel[i].DisplayText;
                    _altarSlotTexts[i].color = sel[i].Gem != GemType.None ? Color.white : new Color(0.18f, 0.08f, 0.02f);
                }
                else
                {
                    _altarSlotBtns[i].gameObject.SetActive(false);
                }
            }

            var preview = _battle.PreviewCurrentWord();
            _isWordValid = preview.IsValid;
            if (string.IsNullOrEmpty(preview.Word))
            {
                _wordPowerSubText.text = "Tap or drag tiles to spell a word";
                _wordPowerSubText.color = new Color(0.95f, 0.90f, 0.78f);
                _attackBtnImage.sprite = _db.GetSprite("Sliced/btn_attack_disabled");
                _lastSpokenWord = "";
            }
            else if (preview.IsValid)
            {
                _wordPowerSubText.text = $"{preview.WordPowerLabel}  -  {preview.FinalDamage:0.##} DMG  (tap any tile above to remove)";
                _wordPowerSubText.color = new Color(0.45f, 1f, 0.50f);
                _attackBtnImage.sprite = _db.GetSprite("Sliced/btn_attack_normal");
                if (preview.Word != _lastSpokenWord && preview.Word.Length >= 5)
                {
                    _lastSpokenWord = preview.Word;
                    _audio.PlaySfx("word_power", 0.55f);
                }
            }
            else
            {
                _wordPowerSubText.text = "Tap any tile above to deselect";
                _wordPowerSubText.color = new Color(1f, 0.78f, 0.45f);
                _attackBtnImage.sprite = _db.GetSprite("Sliced/btn_attack_disabled");
            }

            // Dynamic Stone Altar Word-Power Light Shafts & Bubbles (glows brighter as word length increases!)
            if (_altarGlowBeamImage != null)
            {
                int wlen = preview.IsValid ? preview.Word.Length : 0;
                bool showGlow = wlen >= 4;
                _altarGlowBeamImage.enabled = showGlow;
                if (_altarBubbleLeft != null) _altarBubbleLeft.enabled = wlen >= 5;
                if (_altarBubbleRight != null) _altarBubbleRight.enabled = wlen >= 5;
                if (showGlow)
                {
                    string glowName = wlen >= 7 ? "Board/altar_glow3" : (wlen >= 5 ? "Board/altar_glow2" : "Board/altar_glow1");
                    _altarGlowBeamImage.sprite = _db.GetSprite(glowName);
                    _altarGlowBeamImage.color = wlen >= 7
                        ? new Color(1f, 0.55f, 1f, 0.85f)
                        : (wlen >= 5 ? new Color(1f, 0.88f, 0.25f, 0.82f) : new Color(0.65f, 0.92f, 1f, 0.70f));
                }
            }

            _hpPotionCountText.text = $"Health x{_lex.HealthPotions}";
            _atkPotionCountText.text = $"Power Up x{_lex.AttackPotions}";
            _purPotionCountText.text = $"Purify x{_lex.PurifyPotions}";

            for (int i = 0; i < 3; i++)
            {
                if (i < _lex.EquippedTreasures.Count)
                {
                    int idx = System.Array.FindIndex(_db.Treasures.treasures, t => t.id == _lex.EquippedTreasures[i].id);
                    _equippedTreasureIcons[i].sprite = _db.GetTreasureSprite(Mathf.Max(0, idx));
                    _equippedTreasureIcons[i].enabled = true;
                }
                else
                {
                    _equippedTreasureIcons[i].enabled = false;
                }
            }

            for (int r = 0; r < TileGrid.Rows; r++)
                for (int c = 0; c < TileGrid.Cols; c++)
                    _tileViews[r, c].Refresh(_battle.Grid.GetTile(r, c), _db);
        }

        private void SetCombatLog(string text)
        {
            if (_combatLogText != null) _combatLogText.text = text;
        }

        private GameObject CreatePanel(string name, Transform parent, Color color, Sprite sprite = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            if (sprite != null) img.sprite = sprite;
            return go;
        }

        private Text CreateText(string name, Transform parent, int fontSize, TextAnchor anchor, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var txt = go.AddComponent<Text>();
            txt.font = _font;
            txt.fontSize = fontSize;
            txt.alignment = anchor;
            txt.color = color;
            return txt;
        }

        private Button CreateImageButton(string name, Transform parent, Sprite sprite, UnityEngine.Events.UnityAction onClick)
        {
            var go = CreatePanel(name, parent, Color.white, sprite);
            go.GetComponent<Image>().preserveAspect = true;
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(onClick);
            return btn;
        }

        private Button CreateStyledButton(string name, Transform parent, string label, UnityEngine.Events.UnityAction onClick, Sprite sprite, Color fallbackColor, int fontSize)
        {
            var go = CreatePanel(name, parent, sprite != null ? Color.white : fallbackColor, sprite);
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(onClick);
            var txt = CreateText("Label", go.transform, fontSize, TextAnchor.MiddleCenter, Color.white);
            txt.fontStyle = FontStyle.Bold;
            txt.text = label;
            AddOutline(txt.gameObject, Color.black);
            StretchFull(txt.rectTransform);
            return btn;
        }

        private static void AddOutline(GameObject go, Color color)
        {
            var ol = go.AddComponent<Outline>();
            ol.effectColor = color;
            ol.effectDistance = new Vector2(1.5f, -1.5f);
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void SetProgressBarFill(Image bar, float normalizedX)
        {
            if (bar == null) return;
            var rt = bar.rectTransform;
            float rightX = Mathf.Clamp(normalizedX, 0.05f, 0.96f);
            rt.anchorMin = new Vector2(0.04f, rt.anchorMin.y);
            rt.anchorMax = new Vector2(rightX, rt.anchorMax.y);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void SetRect(RectTransform rt, Vector2 min, Vector2 max)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
