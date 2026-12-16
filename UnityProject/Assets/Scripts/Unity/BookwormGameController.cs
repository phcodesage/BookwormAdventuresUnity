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
        // Official PopCap Bitmap Fonts extracted directly from main.pak/fonts/!
        private Font _tileFont;    // CooperBlack24 (native black core + luminous white outer halo + Qu ligature!)
        private Font _miniTileFont;// CooperBlack20 (compact Best Words mini tiles)
        private Font _comicFont;   // BlambotPro10 (comic speech bubbles)
        private Font _uiBoldFont;  // Humanst521BT13Bold (headers, potion counts, treasure titles)
        private Font _uiBodyFont;  // Humanst521BT11 (enemy lore, hint text, compact captions)

        // Screens & Modals
        private GameObject _menuScreen;
        private GameObject _mapScreen;
        private GameObject _battleScreen;
        private GameObject _pauseDialogOverlay;
        private GameObject _levelUpOverlay;
        private GameObject _chapterCompleteOverlay;
        private MiniGames _mini;
        private StoryDialogOverlay _storyDialog;
        private ComicCutsceneOverlay _comicCutscene;
        private TomeOfKnowledgeOverlay _tome;
        private HallOfFameOverlay _hofOverlay;
        private OptionsAndHelpOverlay _optionsOverlay;
        private HallOfFameStats _hofStats;
        private readonly HashSet<string> _seenMapDialogs = new HashSet<string>();
        private bool _seenIntroCutscene = false;

        // Interactive First-Battle "How to Play" Tutorial, Side Velvet Curtains & "Best words" Scroll
        private static readonly (int r, int c)[] TutorialPlayOrder = { (1, 0), (3, 1), (0, 2), (2, 3) };
        private int _tutorialStage = 0; // 0 = off, 1 = Wave 1 P-L-A-Y, 2 = Wave 2 Keep Spelling
        private int _tutorialStep = 0;  // 0..3 = next tile, 4 = ready to Attack
        private GameObject _howToPlayPanel;
        private GameObject _hintArrowBox;
        private RectTransform _hintArrowBoxRt;
        private Text _hintArrowBoxText;
        private RectTransform _hintArrowBoxPtrRt;
        private RectTransform _tutorialTileArrowRt;
        private GameObject _combatLogBarGo;
        private Image _leftTrayCurtain;
        private Image _rightTrayCurtain;
        private bool _leftCurtainOpen = true;
        private bool _rightCurtainOpen = true;
        private readonly List<(string word, float dmg, char[] letters, GemType[] gems)> _battleBestWords = new List<(string, float, char[], GemType[])>();
        private readonly Transform[] _bestWordRowContainers = new Transform[5];

        // Arena Mode (Timed Survival Gauntlet) state & UI
        private bool _isArenaMode = false;
        private int _arenaWaveIdx = 0;
        private int _arenaScore = 0;
        private float _arenaTimeLeft = 120f;
        private float _arenaTimeMax = 120f;
        private float _arenaElapsed = 0f;
        private readonly List<CreatureData> _arenaRoster = new List<CreatureData>();
        private Image _topHeaderBgImage;
        private GameObject _arenaTimerContainer;
        private Image _arenaTimerFillImage;
        private Text _arenaTimerText;

        // Special Boss Splash (Sphinx / Hydra / Codex) + Full PopCap Boss Battle Intro + End-of-Chapter Stone Altar + Treasure Unlock & Room!
        private GameObject _bossSplashOverlay;
        private Image _bossSplashImage;
        private Image _sphinxRiddleOverlayImage;
        private bool _sphinxRiddleActive = false;

        // Authentic PopCap BattleEngine.luc (protos 93-95) Full Boss Battle Spotlight Intro Overlay
        private GameObject _bossIntroOverlay;
        private Image _bossIntroDim;
        private readonly Image[] _bossIntroStars = new Image[24];
        private Image _bossIntroTextImg;
        private Image _bossIntroSpecialPortrait;
        private Image _bossIntroBossImg;
        private PopCapSpriteAnimator _bossIntroBossAnim;
        private Image _bossIntroBannerImg;
        private Text _bossIntroNameText;
        private Image _bossIntroWhiteFlash;

        // Authentic PopCap BattleEngine.luc (protos 87-90) End-of-Chapter Stone Treasure Altar props inside arena
        private RectTransform _endAltarRoot;
        private Image _endAltarStoneImg;
        private readonly Image[] _endAltarGlows = new Image[3];
        private Image _endAltarFireImg;
        private Image _endAltarBubbleImg;
        private Image _endAltarTreasureImg;
        private Image _endAltarWhiteFlash;

        // Upgraded PopCap "NEW TREASURE!" Unlock Celebration Overlay
        private GameObject _treasureUnlockOverlay;
        private readonly Image[] _treasureUnlockStars = new Image[20];
        private Image _treasureUnlockIcon;
        private Image _treasureUnlockFxImg;
        private Image _treasureUnlockTitlePlate;
        private Text _treasureUnlockTitle;
        private Text _treasureUnlockDesc;
        private bool _treasureUnlockDismissed;

        // Authentic PopCap TreasureScreen.luc Treasure Room Overlay (sharedui_bg_treasure + selectyourtreasures + treasure_box!)
        private GameObject _treasureRoomOverlay;
        private readonly Button[] _trRoomSlotBtns = new Button[30];
        private readonly Image[] _trRoomSlotIcons = new Image[30];
        private readonly Image[] _trRoomSlotHilights = new Image[30];
        private Image _trRoomDescIcon;
        private Image _trRoomDescTitlePlate;
        private Text _trRoomDescName;
        private Text _trRoomDescBody;
        private Text _trRoomCountText;
        private System.Action _trRoomOnContinue;
        private int _trRoomInspectedIdx = 0;

        // Live Battle fx_activetreasure.pam sparkle overlay on Lex's 3 Glass-Dome Treasure Alcoves
        private readonly Image[] _treasureAlcoveFxImages = new Image[3];
        private float _treasureProcFxTimer = 0f;

        // Authentic PopCap Curtain Loading Animation, Main Menu Village, Change User & Weepy Lex "Really Quit?" Overlays
        private CurtainTransitionOverlay _curtains;
        private LoadingScreenOverlay _loadingScreen;
        private GameObject _reallyQuitOverlay;
        private GameObject _changeUserOverlay;
        private InputField _userNameInput;
        private Text _menuPlayerNameText;
        private Image _gridLowHealthImage;

        // Pause Menu & Victory Summary UI
        private Text _pauseAudioBtnText;
        private Text _pauseEnemyInfoText;
        private Text _chCompleteTitleText;
        private Text _chCompleteStatsText;
        private Image _chCompleteTreasureImg;

        // Level Up UI (Authentic PopCap LevelupEffect.luc: XP Bar Full Zoom + 800x600 Trophy + Banner + Stars/Fireworks/Confetti + Flying Award Icon!)
        private Image _levelUpBgDimImage;
        private RectTransform _levelUpFrame43Rect;
        private Image _levelUpXpZoomImage;
        private Image _levelUpXpZoomWhiteImage;
        private Image _levelUpWhiteFlashImage;
        private CanvasGroup _levelUpTrophyGroup;
        private Image _levelUpWatermarkImage;
        private Image _levelUpTrophyGlowImage;
        private RectTransform _levelUpTrophyGlowRect;
        private Image _levelUpTrophyImage;
        private Image _levelUpTitleTextImage;
        private Image _levelUpStatIconImage;
        private Text _levelUpRankText;
        private Text _levelUpDetailText;
        private Text _levelUpNextXpText;
        private Text _levelUpTapPromptText;
        private RectTransform _levelUpParticlesRoot;
        private readonly RectTransform[] _levelUpSparkles = new RectTransform[10];
        private bool _levelUpDismissed = false;
        private bool _levelUpCanDismiss = false;
        private Color _levelUpAwardColor = new Color(1f, 0.85f, 0.30f, 1f);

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
        private readonly Button[] _bookTabBtns = new Button[3];
        private readonly Image[] _bookTabImgs = new Image[3];
        private readonly Image[] _bookTabLocks = new Image[3];
        private readonly Text[] _bookTabTexts = new Text[3];
        private readonly Button[] _mapNodeBtns = new Button[10];
        private readonly Image[] _mapNodeIcons = new Image[10];
        private readonly Image[] _mapNodeChecks = new Image[10];
        private readonly Image[] _mapNodeLocks = new Image[10];
        private readonly Text[] _mapNodeNums = new Text[10];
        private Button _mapEnterBtn;
        private Image _mapEnterBtnImg;
        private GameObject _mapToastGo;
        private Text _mapToastText;
        private float _mapToastTimer = 0f;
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

        // Battle Screen UI (4:3 PopCap 800x600 Stage + Widescreen Velvet Curtains)
        private GameObject _battleStage;
        private RectTransform _arenaStageRect;
        private Image _arenaBgImage;
        private Image _arenaBgImage2;
        private Image _milestoneBannerImage;
        private Image _lexSpriteImage;
        private Image _lexPowerAuraImage;
        private Image _lexPotionFxImage;
        private Image _boardPurifyFxImage;
        private Image _enemySpriteImage;
        private readonly Image[] _potionHintFxImages = new Image[3];
        private RectTransform _lowHealthArrowRt;
        private float _lexHeartBlinkTimer = 0f;
        private bool _isAnimatingHealHearts = false;
        private PopCapSpriteAnimator _lexAnim;
        private PopCapSpriteAnimator _enemyAnim;
        private Image _gravestoneImage;
        private Image _gravestoneGlowImage;
        private Image _gravestoneSmokeImage;
        private Text _gravestoneXpText;
        private Image _bossBannerImage;
        private Image _attackBtnImage;
        private Image _attackBtnFxImage;
        private Image _scrambleBtnImage;
        private Image _impactVfxImage;
        private Image _projectileVfxImage;
        private Image _statusBannerImage;
        private Image _purifyWaveOverlay;
        private Image _overkillBannerImage;
        private Image _altarGlowBeamImage;
        private Image _altarBubbleLeft;
        private Image _altarBubbleRight;
        private RectTransform _xpBarEmptyRect;
        private Image _xpBarFillImage;
        private Image _xpBarGlowImage;
        private Image _xpBarFlashImage;
        private bool _isAnimatingXpBar = false;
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
        private readonly Image[] _potionBottleImages = new Image[3];
        private readonly GameObject[] _potionBadgeGos = new GameObject[3];
        private readonly Text[] _treasureAlcoveNames = new Text[3];
        private readonly Text[] _treasureAlcoveMore = new Text[3];
        private readonly GameObject[] _treasureDomeGos = new GameObject[3];
        private GameObject _bestWordsScrollRoot;
        private GameObject _rightEnemyLorePanel;
        private Text _rightBayToggleText;
        private bool _showEnemyLoreInRightBay = false;
        private readonly Image[] _rightLoreAtkIcons = new Image[3];
        private readonly Text[] _rightLoreAtkNames = new Text[3];
        private readonly GameObject[] _rightLoreAtkRows = new GameObject[3];
        private Text _rightLoreDescText;
        private readonly RectTransform[] _altarSlotRects = new RectTransform[MaxAltarTiles];
        private readonly float[] _altarSlotTargetX = new float[MaxAltarTiles];
        private readonly bool[] _altarSlotWasActive = new bool[MaxAltarTiles];
        private readonly int[] _altarSlotFlyToken = new int[MaxAltarTiles];
        private readonly Image[] _altarSlotInnerGlows = new Image[MaxAltarTiles];
        private readonly Image[] _altarSlotGemGlows = new Image[MaxAltarTiles];
        private readonly Image[] _altarSlotPips = new Image[MaxAltarTiles];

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

        // Altar tile slots (clickable to deselect with fly-back animation + PopCap wordpower_glow light-up!)
        private readonly Button[] _altarSlotBtns = new Button[MaxAltarTiles];
        private readonly Image[] _altarSlotImgs = new Image[MaxAltarTiles];
        private readonly Image[] _altarSlotGlows = new Image[MaxAltarTiles];
        private readonly Text[] _altarSlotTexts = new Text[MaxAltarTiles];
        private Color _currentWordGlowColor = new Color(1f, 0.90f, 0.28f, 1f);
        private int _currentValidWordLen = 0;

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
            { "ASTONISHING!", "lex_astonishing" },
            { "INCREDIBLE!", "lex_incredible" },
            { "UNBELIEVABLE!", "lex_unbelievable" }
        };

        private static readonly Dictionary<string, (string text, string sfx)> PopCapSecretWords = new Dictionary<string, (string, string)>
        {
            { "TYSEN",   ("Baaaa!", "SheepBleat") },
            { "JEFF",    ("Cash Money!", "v_cashmoney") },
            { "STEVE",   ("Cash Money!", "v_cashmoney") },
            { "JULIE",   ("I love you!", "v_iloveyou") },
            { "JASON",   ("I love you!", "v_iloveyou") },
            { "SUKHBIR", ("BUUUUUUUUUUUURP!", "lex_burp") }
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

            // Load all 5 official PopCap bitmap fonts extracted from main.pak/fonts/!
            _tileFont = _db.GetFont("CooperBlack24") ?? _font;
            _miniTileFont = _db.GetFont("CooperBlack20") ?? _font;
            _comicFont = _db.GetFont("BlambotPro10") ?? _font;
            _uiBoldFont = _db.GetFont("Humanst521BT13Bold") ?? _font;
            _uiBodyFont = _db.GetFont("Humanst521BT11") ?? _font;

            _audio = gameObject.AddComponent<AudioManager>();
            _audio.Initialize(_db);

            _lex = new LexState();
            _campaign = new CampaignManager(_db.Books, _db.Creatures, _db.Treasures, _lex);
            _battle = new BattleEngine(_db.Constants, _db.Dictionary, _lex);
            _hofStats = new HallOfFameStats();
            _hofStats.Load();
            LoadProgress();
            _campaign.GetAdventureFrontier(_completedChapters, out _selectedBookIdx, out _selectedChapterIdx);

            BuildAllScreens();
            ApplySafeArea();
            ShowScreen(GameScreen.MainMenu);
            if (_loadingScreen != null)
            {
                _audio.StopBgm();
                _loadingScreen.BeginSequence();
            }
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
            PlayerPrefs.SetString("BWA_Treasures", string.Join(",", _lex.UnlockedTreasures));
            PlayerPrefs.SetString("BWA_EquippedTreasures", string.Join(",", _lex.EquippedTreasures.ConvertAll(t => t.id)));
            PlayerPrefs.SetInt("BWA_SeenIntro", _seenIntroCutscene ? 1 : 0);
            PlayerPrefs.Save();
        }

        private void LoadProgress()
        {
            _seenIntroCutscene = PlayerPrefs.GetInt("BWA_SeenIntro", 0) == 1;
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
            _lex.UnlockedTreasures.Clear();
            string trSaved = PlayerPrefs.GetString("BWA_Treasures", "");
            if (!string.IsNullOrEmpty(trSaved))
            {
                foreach (var tid in trSaved.Split(','))
                    if (!string.IsNullOrEmpty(tid) && !_lex.UnlockedTreasures.Contains(tid))
                        _lex.UnlockedTreasures.Add(tid);
            }
            // Guarantee every completed chapter grants its corresponding treasure
            if (_db.Treasures?.treasures != null)
            {
                foreach (var key in _completedChapters)
                {
                    var parts = key.Split('-');
                    if (parts.Length == 2 && int.TryParse(parts[0], out int bk) && int.TryParse(parts[1], out int ch))
                    {
                        int trIdx = bk * 10 + ch;
                        if (trIdx >= 0 && trIdx < _db.Treasures.treasures.Length)
                        {
                            string tid = _db.Treasures.treasures[trIdx].id;
                            if (!_lex.UnlockedTreasures.Contains(tid))
                                _lex.UnlockedTreasures.Add(tid);
                        }
                    }
                }
            }

            // Restore equipped Treasures (or auto-equip up to 3 unlocked Treasures matching PopCap Book 1 Ch 1-3!)
            _lex.EquippedTreasures.Clear();
            string eqSaved = PlayerPrefs.GetString("BWA_EquippedTreasures", "");
            if (!string.IsNullOrEmpty(eqSaved))
            {
                foreach (var tid in eqSaved.Split(','))
                    if (!string.IsNullOrEmpty(tid) && _lex.UnlockedTreasures.Contains(tid) && _lex.EquippedTreasures.Count < 3)
                        _campaign.EquipTreasure(tid);
            }
            if (_lex.EquippedTreasures.Count == 0 && _lex.UnlockedTreasures.Count > 0)
            {
                for (int i = 0; i < _lex.UnlockedTreasures.Count && _lex.EquippedTreasures.Count < 3; i++)
                    _campaign.EquipTreasure(_lex.UnlockedTreasures[i]);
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
                if (_comicCutscene != null && _comicCutscene.IsOpen)
                {
                    _comicCutscene.RequestSkip();
                }
                else if (_mini != null && _mini.IsOpen)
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

            if (_levelUpOverlay != null && _levelUpOverlay.activeSelf && _levelUpTrophyGroup != null && _levelUpTrophyGroup.alpha > 0.01f)
            {
                // Authentic PopCap LevelupEffect.luc: horizontal rim glow pulses softly along the trophy rim (never spins!)
                if (_levelUpTrophyGlowImage != null)
                {
                    float pulse = 0.55f + 0.45f * (0.5f + 0.5f * Mathf.Sin(Time.time * 5.5f));
                    _levelUpTrophyGlowImage.color = new Color(
                        Mathf.Lerp(1f, _levelUpAwardColor.r, 0.35f),
                        Mathf.Lerp(1f, _levelUpAwardColor.g, 0.35f),
                        Mathf.Lerp(1f, _levelUpAwardColor.b, 0.35f),
                        pulse);
                }
                if (_levelUpWatermarkImage != null)
                {
                    float wmAlpha = 0.32f + 0.24f * (0.5f + 0.5f * Mathf.Sin(Time.time * 2.8f));
                    _levelUpWatermarkImage.color = new Color(1f, 1f, 1f, wmAlpha);
                }
                for (int i = 0; i < _levelUpSparkles.Length; i++)
                {
                    var sp = _levelUpSparkles[i];
                    if (sp == null) continue;
                    float phase = (Time.time * 0.65f + i * 0.17f) % 1f;
                    // Authentic PopCap mTrophyParticles rising softly out of the trophy rim (ax: 0.28..0.72, ay: 0.56..0.78)!
                    float bx = 0.30f + (i * 0.044f) + Mathf.Sin(Time.time * 3.5f + i * 1.1f) * 0.016f;
                    float by = 0.56f + phase * 0.22f;
                    sp.anchorMin = new Vector2(bx, by);
                    sp.anchorMax = new Vector2(bx, by);
                    sp.anchoredPosition = Vector2.zero;
                    float sc = Mathf.Sin(phase * Mathf.PI) * 1.15f;
                    sp.localScale = new Vector3(sc, sc, 1f);
                }
            }

            if (_mapToastTimer > 0f)
            {
                _mapToastTimer -= Time.unscaledDeltaTime;
                if (_mapToastTimer <= 0f && _mapToastGo != null)
                    _mapToastGo.SetActive(false);
            }

            if (_battleScreen != null && _battleScreen.activeSelf)
            {
                AnimateBattleLoop();
                bool modalOpen = _pauseDialogOverlay.activeSelf
                    || (_storyDialog != null && _storyDialog.IsOpen)
                    || (_comicCutscene != null && _comicCutscene.IsOpen)
                    || (_optionsOverlay != null && _optionsOverlay.IsOpen)
                    || (_bossSplashOverlay != null && _bossSplashOverlay.activeSelf)
                    || (_bossIntroOverlay != null && _bossIntroOverlay.activeSelf)
                    || (_treasureUnlockOverlay != null && _treasureUnlockOverlay.activeSelf)
                    || (_treasureRoomOverlay != null && _treasureRoomOverlay.activeSelf);

                // Live Arena Mode countdown timer!
                if (_isArenaMode && !modalOpen && !_isBusyAnimating && _chapterCompleteOverlay != null && !_chapterCompleteOverlay.activeSelf)
                {
                    _arenaElapsed += Time.deltaTime;
                    _arenaTimeLeft -= Time.deltaTime;
                    if (_arenaTimerFillImage != null)
                        _arenaTimerFillImage.fillAmount = Mathf.Clamp01(_arenaTimeLeft / Mathf.Max(1f, _arenaTimeMax));
                    if (_arenaTimerText != null)
                        _arenaTimerText.text = $"TIME: {Mathf.CeilToInt(Mathf.Max(0f, _arenaTimeLeft))}s  |  SCORE: {_arenaScore:N0}";
                    if (_arenaTimeLeft <= 0f)
                    {
                        _arenaTimeLeft = 0f;
                        EndArenaRun(false);
                    }
                }

                if (!_isBusyAnimating && !modalOpen)
                    HandleBattleKeyboardInput();
            }
        }

        private void AnimateBattleLoop()
        {
            // Authentic PopCap per-frame PAM positioning inside 800x292 ArenaStage!
            // Idle Lex stands grounded at foot=(0.20, 0.08), idleH=0.47; Enemy stands at foot=(0.80, 0.08), idleH=0.56.
            // During attack1..attack7 (Torpedo, Big Bite, Orbital Meteor) and Enemy attack1..attack5 (arrows, beams, melee),
            // each frame's exact unclipped PAM rect (rx0, ry0, rx1, ry1) keeps 1:1 pixel scale with 0px seam and 0 clipping!
            const float arenaAspect = 800f / 292f;
            if (_lexSpriteImage != null)
            {
                var rt = _lexSpriteImage.rectTransform;
                if (_lexAnim != null && _lexAnim.HasCurrentFrameRect)
                {
                    var fr = _lexAnim.CurrentFrameRect;
                    const float footX = 0.20f, footY = 0.08f, idleH = 0.47f;
                    rt.anchorMin = new Vector2(footX + _lexAnimX + (fr.rx0 * idleH) / arenaAspect, footY + _lexAnimY + fr.ry0 * idleH);
                    rt.anchorMax = new Vector2(footX + _lexAnimX + (fr.rx1 * idleH) / arenaAspect, footY + _lexAnimY + fr.ry1 * idleH);
                }
                else
                {
                    rt.anchorMin = new Vector2(_lexBaseMin.x + _lexAnimX, _lexBaseMin.y + _lexAnimY);
                    rt.anchorMax = new Vector2(_lexBaseMax.x + _lexAnimX, _lexBaseMax.y + _lexAnimY);
                }
            }
            if (_enemySpriteImage != null)
            {
                var rt = _enemySpriteImage.rectTransform;
                if (_enemyAnim != null && _enemyAnim.HasCurrentFrameRect)
                {
                    var fr = _enemyAnim.CurrentFrameRect;
                    const float footX = 0.80f, footY = 0.08f, idleH = 0.56f;
                    rt.anchorMin = new Vector2(footX + _enemyAnimX + (fr.rx0 * idleH) / arenaAspect, footY + _enemyAnimY + fr.ry0 * idleH);
                    rt.anchorMax = new Vector2(footX + _enemyAnimX + (fr.rx1 * idleH) / arenaAspect, footY + _enemyAnimY + fr.ry1 * idleH);
                }
                else
                {
                    rt.anchorMin = new Vector2(_enemyBaseMin.x + _enemyAnimX, _enemyBaseMin.y + _enemyAnimY);
                    rt.anchorMax = new Vector2(_enemyBaseMax.x + _enemyAnimX, _enemyBaseMax.y + _enemyAnimY);
                }
            }

            // Official PopCap fx_powerup.pam effectloop ("Powered Up!" radiant green arrow + rising green energy orbs behind Lex when standing idle!)
            if (_lexPowerAuraImage != null)
            {
                bool powered = _lex.HasEffect(AilmentType.PowerUp) && !_isBusyAnimating;
                _lexPowerAuraImage.enabled = powered;
                if (powered)
                {
                    var frames = _db.GetSlicedSheetFrames("fx_powerup_loop", 10);
                    if (frames != null && frames.Length > 0)
                    {
                        int fi = Mathf.FloorToInt(Time.time * 12f) % frames.Length;
                        _lexPowerAuraImage.sprite = frames[fi];
                        _lexPowerAuraImage.rectTransform.localEulerAngles = Vector3.zero;
                        _lexPowerAuraImage.rectTransform.localScale = Vector3.one;
                        _lexPowerAuraImage.color = new Color(1f, 1f, 1f, 0.90f);
                    }
                    else
                    {
                        float pulse = 1.0f + 0.12f * Mathf.Sin(Time.time * 6f);
                        _lexPowerAuraImage.rectTransform.localScale = new Vector3(pulse, pulse, 1f);
                        _lexPowerAuraImage.color = new Color(0.45f, 1f, 0.45f, 0.72f);
                    }
                }
            }

            // Official PopCap HealthBar.luc heart blink (heartblink_c 16-frame animation on low health or recent heal/hit!)
            if (_lexHeartBlinkTimer > 0f) _lexHeartBlinkTimer = Mathf.Max(0f, _lexHeartBlinkTimer - Time.deltaTime);
            bool lexLowHp = _lex != null && _lex.CurrentHealth > 0f && (_lex.CurrentHealth <= 1.0f || _lex.CurrentHealth <= _lex.MaxHealth * 0.30f);
            if (!_isAnimatingHealHearts && (lexLowHp || _lexHeartBlinkTimer > 0f) && _lex != null)
            {
                int totalSlots = Mathf.Clamp(Mathf.CeilToInt(_lex.MaxHealth), 1, MaxHeartIcons);
                float hpPerHeart = _lex.MaxHealth > MaxHeartIcons ? (_lex.MaxHealth / MaxHeartIcons) : 1.0f;
                int blinkFrame = Mathf.FloorToInt(Time.time * 18f) % 16;
                var blinkSp = _db.GetSprite($"Sliced/heart_blink_{blinkFrame}");
                if (blinkSp != null)
                {
                    for (int i = 0; i < totalSlots; i++)
                    {
                        float fill = Mathf.Clamp01((_lex.CurrentHealth - i * hpPerHeart) / hpPerHeart);
                        if (fill > 0.01f && _lexHearts[i] != null && _lexHearts[i].gameObject.activeSelf)
                        {
                            // Blink full/partial living hearts cleanly when low health or right after heal/hit!
                            bool flashOn = (blinkFrame % 4 < 2);
                            if (flashOn && fill >= 0.75f)
                                _lexHearts[i].sprite = blinkSp;
                            else
                                _lexHearts[i].sprite = _db.GetSprite($"Sliced/heart_{Mathf.RoundToInt(fill * 4f)}");
                        }
                    }
                }
            }

            // Official PopCap fx_potionhint_heal / fx_potionhint_purify PAM rings + bright bottle highlight + bouncing golden low-health arrow!
            bool hidePots = (_tutorialStage >= 1 || !_leftCurtainOpen);
            bool showHealHint = !hidePots && lexLowHp && _lex != null && _lex.HealthPotions > 0 && !_isBusyAnimating;
            bool gridNeedsPurify = false;
            if (!hidePots && _battle != null && _lex != null && _lex.PurifyPotions > 0)
            {
                for (int r = 0; r < TileGrid.Rows && !gridNeedsPurify; r++)
                    for (int c = 0; c < TileGrid.Cols && !gridNeedsPurify; c++)
                        if (_battle.Grid.GetTile(r, c).Hazard != TileHazard.None) gridNeedsPurify = true;
            }
            bool lexHasDebuff = _lex != null && _lex.StatusEffects.Exists(e => e.Type != AilmentType.PowerUp);
            bool showPurifyHint = !hidePots && (lexHasDebuff || gridNeedsPurify) && _lex != null && _lex.PurifyPotions > 0 && !_isBusyAnimating;

            if (_potionBottleImages[0] != null && _potionBottleImages[0].enabled)
                _potionBottleImages[0].sprite = _db.GetSprite(showHealHint && (Mathf.FloorToInt(Time.time * 6f) % 2 == 0) ? "Sliced/item_health_2" : "Sliced/item_health_1");
            if (_potionBottleImages[1] != null && _potionBottleImages[1].enabled)
                _potionBottleImages[1].sprite = _db.GetSprite(_lex.HasEffect(AilmentType.PowerUp) ? "Sliced/item_attack_2" : "Sliced/item_attack_1");
            if (_potionBottleImages[2] != null && _potionBottleImages[2].enabled)
                _potionBottleImages[2].sprite = _db.GetSprite(showPurifyHint && (Mathf.FloorToInt(Time.time * 6f) % 2 == 0) ? "Sliced/item_purify_2" : "Sliced/item_purify_1");

            if (_potionHintFxImages[0] != null)
            {
                _potionHintFxImages[0].enabled = showHealHint;
                if (showHealHint)
                {
                    var hf = _db.GetSlicedSheetFrames("fx_potionhint_heal", 10);
                    if (hf != null && hf.Length > 0) _potionHintFxImages[0].sprite = hf[Mathf.FloorToInt(Time.time * 14f) % hf.Length];
                }
            }
            if (_potionHintFxImages[1] != null) _potionHintFxImages[1].enabled = false;
            if (_potionHintFxImages[2] != null)
            {
                _potionHintFxImages[2].enabled = showPurifyHint;
                if (showPurifyHint)
                {
                    var pf = _db.GetSlicedSheetFrames("fx_potionhint_purify", 10);
                    if (pf != null && pf.Length > 0) _potionHintFxImages[2].sprite = pf[Mathf.FloorToInt(Time.time * 14f) % pf.Length];
                }
            }
            if (_lowHealthArrowRt != null)
            {
                _lowHealthArrowRt.gameObject.SetActive(showHealHint);
                if (showHealHint)
                    _lowHealthArrowRt.anchoredPosition = new Vector2(0f, Mathf.Abs(Mathf.Sin(Time.time * 5.5f)) * 10f);
            }

            // Authentic PopCap Lex ailment animations (stunned / frozen / petrify PAM clips + Book 3 Ch 6-7 idlesad!)
            if (_lexSpriteImage != null && !_isBusyAnimating)
            {
                if (_lexAnim != null && !_lexAnim.IsPlayingOneShot)
                {
                    string desiredIdle = _lex.HasEffect(AilmentType.Freeze) ? "frozen"
                        : (_lex.HasEffect(AilmentType.Petrify) ? "petrify"
                        : (_lex.HasEffect(AilmentType.Stun) ? "stunned" : GetLexIdleClip()));
                    if (_lexAnim.HasClip(desiredIdle) && !string.Equals(_lexAnim.CurrentClipName, desiredIdle, System.StringComparison.OrdinalIgnoreCase))
                        _lexAnim.PlayLoop(desiredIdle, 8f);
                }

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

            // Smoothly slide existing spelled word tiles horizontally whenever a new tile is added at the end or removed!
            float slideFactor = 1f - Mathf.Exp(-24f * Time.deltaTime);
            for (int i = 0; i < MaxAltarTiles; i++)
            {
                if (_altarSlotWasActive[i] && _altarSlotRects[i] != null && _altarSlotBtns[i] != null && _altarSlotBtns[i].gameObject.activeSelf)
                {
                    Vector2 ap = _altarSlotRects[i].anchoredPosition;
                    float dx = _altarSlotTargetX[i] - ap.x;
                    if (Mathf.Abs(dx) > 0.25f)
                        _altarSlotRects[i].anchoredPosition = new Vector2(ap.x + dx * slideFactor, 0f);
                    else if (Mathf.Abs(dx) > 0.001f || Mathf.Abs(ap.y) > 0.001f)
                        _altarSlotRects[i].anchoredPosition = new Vector2(_altarSlotTargetX[i], 0f);
                }
            }

            // Live PopCap fx_activetreasure.pam sparkle halo over Lex's equipped Glass-Dome Treasure Alcoves when triggered!
            if (_treasureProcFxTimer > 0f)
            {
                _treasureProcFxTimer -= Time.deltaTime;
                var fxFrames = _db.GetSlicedSheetFrames("fx_activetreasure", 16);
                bool alive = _treasureProcFxTimer > 0f && fxFrames != null && fxFrames.Length > 0;
                int fIdx = alive ? Mathf.Abs(Mathf.FloorToInt(Time.time * 18f)) % fxFrames.Length : 0;
                for (int i = 0; i < 3; i++)
                {
                    if (_treasureAlcoveFxImages[i] == null) continue;
                    bool showSlot = alive && i < _lex.EquippedTreasures.Count;
                    _treasureAlcoveFxImages[i].enabled = showSlot;
                    if (showSlot)
                    {
                        _treasureAlcoveFxImages[i].sprite = fxFrames[fIdx];
                        _treasureAlcoveFxImages[i].color = new Color(1f, 0.96f, 0.72f, Mathf.Clamp01(_treasureProcFxTimer * 2.2f));
                    }
                }
            }

            // Pulse ONLY authentic PopCap wordpower_glow halo tightly around spelled tiles (Tile.luc mWPBrightness!)
            if (_isWordValid && !_isBusyAnimating && _currentValidWordLen >= 3)
            {
                float wave = 0.62f + 0.38f * (0.5f + 0.5f * Mathf.Sin(Time.time * 5.2f));
                Color baseC = _currentWordGlowColor;
                for (int i = 0; i < MaxAltarTiles; i++)
                {
                    if (_altarSlotGlows[i] != null && _altarSlotGlows[i].enabled)
                        _altarSlotGlows[i].color = new Color(baseC.r, baseC.g, baseC.b, wave);
                    if (_altarSlotInnerGlows[i] != null && _altarSlotInnerGlows[i].enabled)
                        _altarSlotInnerGlows[i].color = new Color(baseC.r, baseC.g, baseC.b, wave * 0.55f);
                }
            }

            // Official PopCap fx_attackbutton.pam shimmering sparkle sweep around Attack button (NO scale bounce!)
            if (_attackBtnRect != null)
                _attackBtnRect.localScale = Vector3.one;
            if (_attackBtnFxImage != null)
            {
                bool showAtkFx = _isWordValid && !_isBusyAnimating;
                _attackBtnFxImage.enabled = showAtkFx;
                if (showAtkFx)
                {
                    var atkFrames = _db.GetSlicedSheetFrames("fx_attackbutton", 16);
                    if (atkFrames != null && atkFrames.Length > 0)
                    {
                        _attackBtnFxImage.sprite = atkFrames[Mathf.FloorToInt(Time.time * 16f) % atkFrames.Length];
                        _attackBtnFxImage.color = Color.white;
                    }
                }
            }

            // Animate bouncing PopCap golden tutorial arrow over next guided tile (`P -> L -> A -> Y`)!
            if (_tutorialTileArrowRt != null)
            {
                bool showTileArr = _tutorialStage == 1 && _tutorialStep < TutorialPlayOrder.Length
                    && !_isBusyAnimating && (_storyDialog == null || !_storyDialog.IsOpen);
                _tutorialTileArrowRt.gameObject.SetActive(showTileArr);
                if (showTileArr)
                {
                    var (tr, tc) = TutorialPlayOrder[_tutorialStep];
                    var tv = _tileViews[tr, tc];
                    if (tv != null && _battleStage != null)
                    {
                        float bounce = Mathf.Abs(Mathf.Sin(Time.time * 5.2f)) * 11f;
                        Vector3 localTile = _battleStage.transform.InverseTransformPoint(tv.transform.position);
                        _tutorialTileArrowRt.anchoredPosition = new Vector2(localTile.x, localTile.y + 30f + bounce);
                    }
                }
            }

            // Gently bob the attached pointer arrow beneath the `★ Hint! ★` box!
            if (_hintArrowBoxPtrRt != null && _hintArrowBox != null && _hintArrowBox.activeSelf)
            {
                float bob = Mathf.Sin(Time.time * 6.0f) * 4.5f;
                _hintArrowBoxPtrRt.anchoredPosition = new Vector2(0f, bob);
            }

            // While the PopCap Loading / Title Animation is open, let it handle taps/Space/Enter exclusively
            if (_loadingScreen != null && _loadingScreen.IsOpen)
                return;

            // Pulse Battle 4x4 Board Low-Health Red Warning Border when Lex <= 1 Heart!
            if (_gridLowHealthImage != null)
            {
                bool danger = _battleScreen != null && _battleScreen.activeSelf && _lex != null && _lex.CurrentHealth > 0f && _lex.CurrentHealth <= 1.0f;
                _gridLowHealthImage.enabled = danger;
                if (danger)
                    _gridLowHealthImage.color = new Color(1f, 1f, 1f, 0.35f + 0.45f * (0.5f + 0.5f * Mathf.Sin(Time.time * 7f)));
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
            if (Input.GetMouseButtonDown(1) && _tutorialStage != 1)
            {
                OnClearWordClicked();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Alpha4))
            {
                OnAttackClicked();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Alpha1)) { OnPotionClicked(PotionType.Health); return; }
            if (Input.GetKeyDown(KeyCode.Alpha2)) { OnPotionClicked(PotionType.Attack); return; }
            if (Input.GetKeyDown(KeyCode.Alpha3)) { OnPotionClicked(PotionType.Purify); return; }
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

        private string GetBookMapBgm(int bookIdx) => bookIdx == 1 ? "bgm_map_b2" : (bookIdx == 2 ? "bgm_map_b3" : "bgm_map");
        private string GetBookBattleBgm(int bookIdx) => bookIdx == 1 ? "bgm_battle_b2" : (bookIdx == 2 ? "bgm_battle_b3" : "bgm_battle");
        private string GetBookBossBgm(int bookIdx) => bookIdx == 1 ? "bgm_boss_b2" : (bookIdx == 2 ? "bgm_boss_b3" : "bgm_boss");

        private void ShowScreen(GameScreen screen)
        {
            _pauseDialogOverlay.SetActive(false);
            _levelUpOverlay.SetActive(false);
            if (_chapterCompleteOverlay != null) _chapterCompleteOverlay.SetActive(false);
            if (_zoomProgressCard != null) _zoomProgressCard.SetActive(false);
            if (_storyDialog != null) _storyDialog.ForceClose();
            if (_comicCutscene != null) _comicCutscene.ForceClose();
            if (_tome != null) _tome.HideAll();
            if (_hofOverlay != null) _hofOverlay.HideAll();
            if (_optionsOverlay != null) _optionsOverlay.HideAll();
            if (_bossSplashOverlay != null) _bossSplashOverlay.SetActive(false);
            if (_treasureUnlockOverlay != null) _treasureUnlockOverlay.SetActive(false);
            if (_reallyQuitOverlay != null) _reallyQuitOverlay.SetActive(false);
            if (_changeUserOverlay != null) _changeUserOverlay.SetActive(false);
            if (_loadingScreen != null && screen != GameScreen.MainMenu) _loadingScreen.ForceClose();
            if (_mini != null && screen != GameScreen.MainMenu) _mini.gameObject.SendMessage("HideAll", SendMessageOptions.DontRequireReceiver);
            _menuScreen.SetActive(screen == GameScreen.MainMenu);
            _mapScreen.SetActive(screen == GameScreen.BookMap);
            _battleScreen.SetActive(screen == GameScreen.Battle);

            if (screen == GameScreen.MainMenu)
                _audio.PlayBgm("bgm_theme", 0.42f);
            else if (screen == GameScreen.BookMap)
            {
                if (_mapToastGo != null) { _mapToastGo.SetActive(false); _mapToastTimer = 0f; }
                // Snap cleanly to the player's true unlocked Adventure frontier if pointing at a locked Book or Chapter!
                if (!_campaign.IsBookUnlocked(_selectedBookIdx, _completedChapters) ||
                    !_campaign.IsChapterUnlocked(_selectedBookIdx, _selectedChapterIdx, _completedChapters))
                {
                    _campaign.GetAdventureFrontier(_completedChapters, out _selectedBookIdx, out _selectedChapterIdx);
                }
                _audio.PlayBgm(GetBookMapBgm(_selectedBookIdx), 0.40f);
                RefreshMapUI();
                if (_pendingWalkFromCh >= 0 && _pendingWalkToCh >= 0)
                {
                    int fromC = _pendingWalkFromCh;
                    int toC = _pendingWalkToCh;
                    _pendingWalkFromCh = -1;
                    _pendingWalkToCh = -1;
                    StartCoroutine(AnimateOverworldAdvanceCoroutine(fromC, toC));
                }
                else if (_selectedBookIdx == 0 && _storyDialog != null && !_seenMapDialogs.Contains("B0_MAP_INTRO"))
                {
                    _seenMapDialogs.Add("B0_MAP_INTRO");
                    _storyDialog.PlaySequence("B0_MAP_INTRO");
                }
            }
            else if (screen == GameScreen.Battle)
            {
                bool isFirstWaveBoss = !_isArenaMode && _battle?.CurrentEnemy?.Data != null && _battle.CurrentEnemy.Data.isBoss;
                string bgm = _isArenaMode
                    ? "bgm_boss"
                    : (isFirstWaveBoss ? GetBookBossBgm(_campaign.CurrentBookIndex) : GetBookBattleBgm(_campaign.CurrentBookIndex));
                _audio.PlayBgm(bgm, 0.38f);
                RefreshBattleUI();
            }
        }

        public void StartChapterBattle(int bookIdx, int chapterIdx)
        {
            StopAllCoroutines();
            _isArenaMode = false;
            _sphinxRiddleActive = false;
            _isBusyAnimating = false;
            _lexAnimX = _lexAnimY = _enemyAnimX = _enemyAnimY = 0f;
            _chEnemiesDefeated = 0;
            _chWordsSpelled = 0;
            _chXpEarned = 0;
            _chLongestWord = "";
            _isAnimatingXpBar = false;
            if (_xpBarGlowImage != null) _xpBarGlowImage.enabled = false;
            if (_levelUpOverlay != null) _levelUpOverlay.SetActive(false);
            if (_bossIntroOverlay != null) _bossIntroOverlay.SetActive(false);
            HideEndChapterAltar();
            HideAndResetGravestone();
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
            if (_enemySpriteImage != null)
            {
                _enemySpriteImage.enabled = true;
                _enemySpriteImage.color = Color.white;
            }
            if (_lexSpriteImage != null)
            {
                _lexSpriteImage.enabled = true;
                _lexSpriteImage.color = Color.white;
                if (_lexAnim != null) _lexAnim.LoadCharacter("Lex", _db, _db.GetLexPose("idle"), forceResetIdle: true);
            }

            _selectedBookIdx = bookIdx;
            _selectedChapterIdx = chapterIdx;
            _campaign.SelectChapter(bookIdx, chapterIdx);

            // Reset Best Words scroll & tutorial overlays for the new chapter
            _isAnimatingXpBar = false;
            if (_xpBarGlowImage != null) _xpBarGlowImage.enabled = false;
            if (_levelUpOverlay != null) _levelUpOverlay.SetActive(false);
            if (_bossIntroOverlay != null) _bossIntroOverlay.SetActive(false);
            HideEndChapterAltar();
            HideAndResetGravestone();
            _battleBestWords.Clear();
            RefreshBestWordsScroll();
            SetRightBayMode(false);
            if (_howToPlayPanel != null) _howToPlayPanel.SetActive(false);
            if (_hintArrowBox != null) _hintArrowBox.SetActive(false);
            if (_tutorialTileArrowRt != null) _tutorialTileArrowRt.gameObject.SetActive(false);

            bool runIntroTutorial = (bookIdx == 0 && chapterIdx == 0 && !_completedChapters.Contains("0-0"));
            _tutorialStage = runIntroTutorial ? 1 : 0;
            _tutorialStep = 0;
            SetSideCurtainsImmediate(leftOpen: !runIntroTutorial, rightOpen: !runIntroTutorial);

            var enemy = _campaign.GetCurrentWaveEnemy();
            if (enemy != null)
            {
                _battle.StartEncounter(enemy);
                if (runIntroTutorial)
                    _battle.Grid.SetExactLetters("SFAEPFUNRJDYTLIS");
                else
                    _battle.Grid.FillFreshBoard();
                if (_enemyAnim != null)
                    _enemyAnim.LoadCharacter(enemy.id, _db, _db.GetEnemySprite(enemy), forceResetIdle: true);
                SetCombatLog(runIntroTutorial
                    ? "Spell 'P-L-A-Y' to begin!"
                    : $"{_campaign.CurrentChapter.title} - Defeat {enemy.name}!");
            }
            ShowScreen(GameScreen.Battle);
            PlayBoardDropAnimation();
            StartCoroutine(ChapterIntroSequenceCoroutine(bookIdx, chapterIdx));
        }

        private IEnumerator ChapterIntroSequenceCoroutine(int bookIdx, int chapterIdx)
        {
            _isBusyAnimating = true;
            yield return StartCoroutine(SlideEnemyInCoroutine());

            if (_tutorialStage == 1)
            {
                if (_howToPlayPanel != null)
                {
                    _howToPlayPanel.SetActive(true);
                    _howToPlayPanel.transform.SetAsLastSibling();
                }
                if (_tutorialTileArrowRt != null) _tutorialTileArrowRt.transform.SetAsLastSibling();
                _isBusyAnimating = false;
                RefreshBattleUI();
                yield break;
            }

            if (_storyDialog != null)
            {
                string introId = $"B{bookIdx}_C{chapterIdx}_INTRO";
                var seq = _db.GetStoryDialog(introId);
                if (seq != null)
                {
                    yield return StartCoroutine(_storyDialog.PlayCustomSequenceCoroutine(seq));
                }
                else if (_campaign.CurrentChapter != null)
                {
                    var ch = _campaign.CurrentChapter;
                    var fallback = new StoryDialogSequence
                    {
                        id = introId,
                        title = ch.title.ToUpperInvariant(),
                        lines = new[]
                        {
                            new StoryDialogLine { portrait = "portrait_lex_happy", side = "left", text = ch.description }
                        }
                    };
                    yield return StartCoroutine(_storyDialog.PlayCustomSequenceCoroutine(fallback));
                }
            }
            if (_battle.CurrentEnemy != null)
                ShowEnemyBanterBubble(_battle.CurrentEnemy.Data, 3.2f);
            _isBusyAnimating = false;
        }

        public void StartArenaMode()
        {
            StopAllCoroutines();
            _isArenaMode = true;
            _sphinxRiddleActive = false;
            _isBusyAnimating = true;
            _arenaWaveIdx = 0;
            _arenaScore = 0;
            _arenaTimeMax = 120f;
            _arenaTimeLeft = 120f;
            _arenaElapsed = 0f;
            _chEnemiesDefeated = 0;
            _chWordsSpelled = 0;
            _chXpEarned = 0;
            _chLongestWord = "";
            _lexAnimX = _lexAnimY = _enemyAnimX = _enemyAnimY = 0f;
            _lex.CurrentHealth = _lex.MaxHealth;
            _lex.StatusEffects.Clear();

            // Authentic PopCap Timed Mode / Arena Boss Rush Gauntlet (BossList1 + BossList2 + BossList3 + Final Boss Codex!)
            _arenaRoster.Clear();
            string[] championIds =
            {
                // Book 1 Bosses (BossList1.luc)
                "Polydamas", "Polyphemus", "Charybdis", "Circe", "Cerberus", "Minotaur", "NemeanLion", "Nessus", "Medusa",
                // Book 2 Bosses (BossList2.luc)
                "MysteriousAssassin", "Thief12_13_14", "PharoahOfOld", "DreadPirateAlRobarts", "MamaRoc", "MirageLex", "CrazyMurray", "Shaitan", "TwistedVizier",
                // Book 3 Bosses (BossList3.luc + Final Boss Codex)
                "AngryMob", "EternalWanderer", "Frankenstein", "WolfMan", "TheCreature", "Grim", "FallenWizardHero", "TheMummy", "Dracula", "Codex"
            };
            foreach (var cid in championIds)
            {
                var found = _db.Creatures.creatures != null
                    ? System.Array.Find(_db.Creatures.creatures, c => c.id == cid)
                    : null;
                if (found != null) _arenaRoster.Add(found);
            }
            if (_arenaRoster.Count == 0 && _db.Creatures.creatures != null)
            {
                for (int i = 0; i < Mathf.Min(10, _db.Creatures.creatures.Length); i++)
                    _arenaRoster.Add(_db.Creatures.creatures[i]);
            }

            _isAnimatingXpBar = false;
            if (_xpBarGlowImage != null) _xpBarGlowImage.enabled = false;
            if (_levelUpOverlay != null) _levelUpOverlay.SetActive(false);
            if (_bossIntroOverlay != null) _bossIntroOverlay.SetActive(false);
            HideEndChapterAltar();
            HideAndResetGravestone();
            if (_enemySpeechBubble != null) _enemySpeechBubble.SetActive(false);
            if (_lexSpeechBubble != null) _lexSpeechBubble.SetActive(false);
            if (_lexStatsPopup != null) _lexStatsPopup.SetActive(false);
            if (_enemyInfoPopup != null) _enemyInfoPopup.SetActive(false);
            if (_lexHintBanner != null) _lexHintBanner.SetActive(false);
            if (_milestoneBannerImage != null) _milestoneBannerImage.enabled = false;
            if (_zoomProgressCard != null) _zoomProgressCard.SetActive(false);
            if (_chapterCompleteOverlay != null) _chapterCompleteOverlay.SetActive(false);
            if (_arenaBgImage != null) SetRect(_arenaBgImage.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f));
            if (_arenaBgImage2 != null) SetRect(_arenaBgImage2.rectTransform, new Vector2(1f, 0f), new Vector2(2f, 1f));
            if (_enemySpriteImage != null) { _enemySpriteImage.enabled = true; _enemySpriteImage.color = Color.white; }
            if (_lexSpriteImage != null)
            {
                _lexSpriteImage.enabled = true; _lexSpriteImage.color = Color.white;
                if (_lexAnim != null) _lexAnim.LoadCharacter("Lex", _db, _db.GetLexPose("idle"), forceResetIdle: true);
            }

            _campaign.SelectChapter(0, 0);
            _tutorialStage = 0;
            _tutorialStep = 0;
            _battleBestWords.Clear();
            RefreshBestWordsScroll();
            SetSideCurtainsImmediate(leftOpen: true, rightOpen: true);
            if (_howToPlayPanel != null) _howToPlayPanel.SetActive(false);
            if (_hintArrowBox != null) _hintArrowBox.SetActive(false);
            if (_tutorialTileArrowRt != null) _tutorialTileArrowRt.gameObject.SetActive(false);

            var firstFoe = _arenaRoster[0];
            _battle.StartEncounter(firstFoe);
            _battle.Grid.FillFreshBoard();
            if (_enemyAnim != null) _enemyAnim.LoadCharacter(firstFoe.id, _db, _db.GetEnemySprite(firstFoe), forceResetIdle: true);

            ShowScreen(GameScreen.Battle);
            _audio.PlayBgm("bgm_boss", 0.40f);
            PlayBoardDropAnimation();
            StartCoroutine(ArenaIntroCoroutine(firstFoe));
        }

        private IEnumerator ArenaIntroCoroutine(CreatureData firstFoe)
        {
            _isBusyAnimating = true;
            if (_milestoneBannerImage != null)
            {
                var introSp = _db.GetSprite("Root/arenaintro_text");
                if (introSp != null)
                {
                    _milestoneBannerImage.sprite = introSp;
                    _milestoneBannerImage.enabled = true;
                    _audio.PlaySfx("v_arena", 1.0f);
                    yield return new WaitForSeconds(0.95f);
                    _milestoneBannerImage.enabled = false;
                }
            }
            SetCombatLog($"ARENA MODE! Defeat {firstFoe.name} before time runs out!");
            RefreshBattleUI();
            yield return StartCoroutine(SlideEnemyInCoroutine());
            yield return StartCoroutine(CheckSpecialBossSplashCoroutine(firstFoe));
            _isBusyAnimating = false;
        }

        private void EndArenaRun(bool clearedAll)
        {
            if (_isBusyAnimating && !clearedAll) return;
            StopAllCoroutines();
            _isBusyAnimating = false;
            _isAnimatingXpBar = false;
            if (_xpBarGlowImage != null) _xpBarGlowImage.enabled = false;
            if (_levelUpOverlay != null) _levelUpOverlay.SetActive(false);
            _hofStats.RecordArenaRun(_arenaScore, _chEnemiesDefeated, _arenaElapsed, clearedAll);
            SaveProgress();

            _audio.PlaySfx(clearedAll ? "crowdcheer" : "buzzer", 0.95f);
            if (clearedAll) _audio.PlaySfx("firework1", 0.9f);

            _chCompleteTitleText.text = clearedAll ? "ARENA GAUNTLET CONQUERED!" : "TIME UP — ARENA RUN COMPLETE!";
            if (_chCompleteTreasureImg != null)
                _chCompleteTreasureImg.sprite = _db.GetSprite(clearedAll ? "Board/arenamodecompleted" : "LevelUp/levelup_trophy");
            _chCompleteStatsText.text =
                $"Arena Score:  {_arenaScore:N0}\n" +
                $"Champions Defeated:  {_chEnemiesDefeated} / {_arenaRoster.Count}\n" +
                $"Elapsed Time:  {Mathf.FloorToInt(_arenaElapsed / 60f)}m {Mathf.FloorToInt(_arenaElapsed % 60f):00}s\n" +
                $"Words Spelled:  {_chWordsSpelled}  (Longest: {(string.IsNullOrEmpty(_chLongestWord) ? "—" : _chLongestWord)})\n" +
                $"All-Time Best Score:  {_hofStats.ArenaBestScore:N0}";
            _pendingCompletedChAfterVictory = -1;
            _chapterCompleteOverlay.SetActive(true);
        }

        private IEnumerator CheckSpecialBossSplashCoroutine(CreatureData enemy)
        {
            // Full Boss Battle Spotlight Intro (`PlayPopCapBossBattleIntroCoroutine`) already displays the official
            // Hydra / Sphinx / Codex artwork + boss engage animation when `isBoss` arrives, so only show this splash
            // for non-final mid-chapter special encounters (e.g., Sphinx Riddle 1-4 / Hydra Head 1-6)!
            if (enemy == null || enemy.isBoss || _bossSplashOverlay == null) yield break;
            string low = (enemy.id ?? "").ToLowerInvariant();
            string splashPath = null;
            _sphinxRiddleActive = false;
            if (low.Contains("sphinx"))
            {
                splashPath = "Characters/Sphinx_bossbattle";
                _sphinxRiddleActive = true;
            }
            else if (low.Contains("hydra"))
                splashPath = "Characters/hydra_bossbattle";
            else if (low.Contains("codex"))
                splashPath = "Characters/codex_bossbattle";

            if (splashPath == null) yield break;
            var sp = _db.GetSprite(splashPath);
            if (sp == null) yield break;

            _bossSplashImage.sprite = sp;
            if (_sphinxRiddleOverlayImage != null)
                _sphinxRiddleOverlayImage.gameObject.SetActive(_sphinxRiddleActive);
            _bossSplashOverlay.transform.SetAsLastSibling();
            _bossSplashOverlay.SetActive(true);
            _audio.PlaySfx("v_bossbattle", 1.0f);
            _audio.PlayBgm(GetBookBossBgm(_campaign.CurrentBookIndex), 0.42f);
            StartCoroutine(PopBannerSlam(_bossSplashImage.rectTransform));
            yield return new WaitForSeconds(1.45f);
            _bossSplashOverlay.SetActive(false);

            if (_sphinxRiddleActive)
            {
                string clue = _db.GetCreatureBanter(enemy.id, 0);
                SetCombatLog(!string.IsNullOrEmpty(clue)
                    ? clue
                    : "SPHINX RIDDLE ACTIVE! Answer the riddle for 10x damage (or spell a 5+ letter word for +2.5 BONUS)!");
            }
        }

        private IEnumerator ShowTreasureUnlockCoroutine(int bookIdx, int chapterIdx)
        {
            if (_treasureUnlockOverlay == null) yield break;
            int trIdx = bookIdx * 10 + chapterIdx;
            if (_db.Treasures?.treasures == null || trIdx >= _db.Treasures.treasures.Length) yield break;
            var tr = _db.Treasures.treasures[trIdx];
            bool autoEquipped = false;
            if (!_lex.UnlockedTreasures.Contains(tr.id))
                _lex.UnlockedTreasures.Add(tr.id);

            // Exact PopCap Book 1 Ch 1-3 / Lex.luc:AddTreasure rule:
            // Auto-equip newly won Treasures whenever Lex has an open Glass-Dome Alcove (< 3 equipped)!
            if (_lex.EquippedTreasures.Count < 3 && !_lex.EquippedTreasures.Exists(t => t.id == tr.id))
            {
                _campaign.EquipTreasure(tr.id);
                autoEquipped = true;
            }
            SaveProgress();
            RefreshBattleUI();

            _treasureUnlockIcon.sprite = _db.GetTreasureSprite(trIdx);
            var titlePlateSp = _db.GetSprite($"Sliced/treasuretitle_{bookIdx + 1}_{chapterIdx + 1}");
            if (_treasureUnlockTitlePlate != null)
            {
                _treasureUnlockTitlePlate.sprite = titlePlateSp;
                _treasureUnlockTitlePlate.enabled = titlePlateSp != null;
            }
            _treasureUnlockTitle.text = tr.name;
            _treasureUnlockTitle.enabled = titlePlateSp == null;
            string equipNote = autoEquipped
                ? "Auto-equipped to Lex's Treasure Alcove!"
                : "Visit the Treasure Room on the Map to equip your favorite 3 Treasures!";
            _treasureUnlockDesc.text = $"{tr.description}\n\n{equipNote}";
            _treasureUnlockDismissed = false;
            _treasureUnlockOverlay.transform.SetAsLastSibling();
            _treasureUnlockOverlay.SetActive(true);
            _audio.PlaySfx("newtreasure", 1.0f);
            StartCoroutine(SpawnSparkleBurst(_treasureUnlockIcon.rectTransform.position, 14, "blue"));

            var starFrames = _db.GetSlicedSheetFrames("levelup_star", 13);
            var fxFrames = _db.GetSlicedSheetFrames("fx_activetreasure", 16);
            float wait = 0f;
            while (!_treasureUnlockDismissed && wait < 5.0f)
            {
                wait += Time.deltaTime;
                // Spin 20 golden PopCap LevelupEffect radial stars behind the New Treasure dialog (BattleEngine.luc proto 87 mAltarStars!)
                for (int s = 0; s < _treasureUnlockStars.Length; s++)
                {
                    if (_treasureUnlockStars[s] == null) continue;
                    float ang = (s / (float)_treasureUnlockStars.Length) * Mathf.PI * 2f + wait * 0.85f;
                    float rad = 285f + Mathf.Sin(wait * 3.0f + s) * 24f;
                    _treasureUnlockStars[s].rectTransform.anchoredPosition = new Vector2(Mathf.Cos(ang) * rad * 1.38f, Mathf.Sin(ang) * rad * 0.96f);
                    if (starFrames != null && starFrames.Length > 0)
                        _treasureUnlockStars[s].sprite = starFrames[(Mathf.FloorToInt(wait * 15f) + s) % starFrames.Length];
                    _treasureUnlockStars[s].color = new Color(1f, 0.94f, 0.45f, 0.88f);
                }
                // Animate official fx_activetreasure.pam golden shimmer ring around the newly won Treasure!
                if (_treasureUnlockFxImg != null && fxFrames != null && fxFrames.Length > 0)
                {
                    _treasureUnlockFxImg.enabled = true;
                    _treasureUnlockFxImg.sprite = fxFrames[Mathf.FloorToInt(wait * 16f) % fxFrames.Length];
                    _treasureUnlockFxImg.color = Color.white;
                }
                yield return null;
            }
            if (_treasureUnlockFxImg != null) _treasureUnlockFxImg.enabled = false;
            _treasureUnlockOverlay.SetActive(false);
            HideEndChapterAltar();
            if (autoEquipped) _treasureProcFxTimer = 1.15f;
        }

        private void HideEndChapterAltar()
        {
            if (_endAltarRoot != null) _endAltarRoot.gameObject.SetActive(false);
            if (_endAltarWhiteFlash != null)
            {
                _endAltarWhiteFlash.enabled = false;
                _endAltarWhiteFlash.color = new Color(1f, 1f, 1f, 0f);
            }
        }

        /// <summary>
        /// Authentic PopCap BattleEngine.luc (protos 93-95) Full Boss Battle Spotlight Intro!
        /// Dims stage 75%, spins 24 golden radial stars, orbits "BOSS BATTLE!" banner, spotlights the Boss
        /// center-stage playing its hand-drawn `engage` roar animation + roar SFX + golden Boss Name scroll,
        /// then flashes white smoothly back into the live Boss Fight!
        /// </summary>
        private IEnumerator PlayPopCapBossBattleIntroCoroutine(CreatureData boss)
        {
            if (boss == null || _bossIntroOverlay == null) yield break;

            string cleanName = (boss.name ?? boss.id ?? "Boss").Replace("(Boss)", "").Trim();
            string low = (boss.id ?? "").ToLowerInvariant();
            _sphinxRiddleActive = low.Contains("sphinx");

            string specialPortraitPath = null;
            if (low.Contains("sphinx")) specialPortraitPath = "Characters/Sphinx_bossbattle";
            else if (low.Contains("hydra")) specialPortraitPath = "Characters/hydra_bossbattle";
            else if (low.Contains("codex")) specialPortraitPath = "Characters/codex_bossbattle";

            if (_bossIntroSpecialPortrait != null)
            {
                var psp = specialPortraitPath != null ? _db.GetSprite(specialPortraitPath) : null;
                _bossIntroSpecialPortrait.sprite = psp;
                _bossIntroSpecialPortrait.enabled = psp != null;
            }
            if (_bossIntroNameText != null) _bossIntroNameText.text = cleanName;
            if (_bossIntroWhiteFlash != null)
            {
                _bossIntroWhiteFlash.enabled = false;
                _bossIntroWhiteFlash.color = new Color(1f, 1f, 1f, 0f);
            }

            _bossIntroOverlay.transform.SetAsLastSibling();
            _bossIntroOverlay.SetActive(true);

            // Load the Boss into the center-stage spotlight animator (AFTER activating overlay!) and trigger its official `engage` clip!
            if (_bossIntroBossAnim != null && _bossIntroBossImg != null)
            {
                bool showLiveBoss = (_bossIntroSpecialPortrait == null || !_bossIntroSpecialPortrait.enabled);
                _bossIntroBossImg.enabled = showLiveBoss;
                if (showLiveBoss)
                {
                    _bossIntroBossAnim.LoadCharacter(boss.id, _db, _db.GetEnemySprite(boss), forceResetIdle: true);
                    var engClip = _bossIntroBossAnim.GetClipInfo("engage");
                    if (engClip != null)
                        _bossIntroBossAnim.PlayOnce("engage", fps: engClip.fps > 1f ? engClip.fps : 10f, returnToIdle: true);
                    else if (_bossIntroBossAnim.HasClip("attack1"))
                        _bossIntroBossAnim.PlayOnce("attack1", fps: 12f, returnToIdle: true);
                }
            }
            _audio.PlaySfx("firework2", 0.90f);
            _audio.PlaySfx("v_bossbattle", 1.0f);
            _audio.PlayBgm(GetBookBossBgm(_campaign.CurrentBookIndex), 0.44f);
            string roarSfx = GetCreatureAttackSfx(boss, "");
            if (!string.IsNullOrEmpty(roarSfx))
                StartCoroutine(PlayDelayedSfxCoroutine(roarSfx, 0.25f, 0.95f));

            var starFrames = _db.GetSlicedSheetFrames("levelup_star", 13);
            float dur = 2.05f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);

                // Smooth 75% spotlight dim in & out
                float dimA = u < 0.14f ? Mathf.Lerp(0f, 0.76f, u / 0.14f)
                    : (u > 0.84f ? Mathf.Lerp(0.76f, 0f, (u - 0.84f) / 0.16f) : 0.76f);
                if (_bossIntroDim != null) _bossIntroDim.color = new Color(0f, 0f, 0f, dimA);

                // 24 spinning golden radial stars (BattleEngine.luc proto 94 mBossStars!)
                for (int s = 0; s < _bossIntroStars.Length; s++)
                {
                    if (_bossIntroStars[s] == null) continue;
                    float ang = (s / (float)_bossIntroStars.Length) * Mathf.PI * 2f + t * 1.35f;
                    float rad = 148f + (s % 2) * 38f + Mathf.Sin(t * 4f + s) * 14f;
                    _bossIntroStars[s].rectTransform.anchoredPosition = new Vector2(Mathf.Cos(ang) * rad * 1.15f, Mathf.Sin(ang) * rad * 0.85f);
                    if (starFrames != null && starFrames.Length > 0)
                        _bossIntroStars[s].sprite = starFrames[(Mathf.FloorToInt(t * 16f) + s) % starFrames.Length];
                    float sa = u < 0.12f ? (u / 0.12f) : (u > 0.84f ? (1f - u) / 0.16f : 1f);
                    _bossIntroStars[s].color = new Color(1f, 0.92f, 0.36f, sa * 0.92f);
                }

                // Sweeping "BOSS BATTLE!" title arc overhead (BattleEngine.luc proto 94 IMAGE_BOSS_TEXT!)
                if (_bossIntroTextImg != null)
                {
                    float sc = u < 0.18f ? Mathf.Lerp(0.25f, 1.08f, u / 0.18f) : 1.0f + Mathf.Sin(t * 6f) * 0.035f;
                    _bossIntroTextImg.rectTransform.localScale = new Vector3(sc, sc, 1f);
                    _bossIntroTextImg.rectTransform.localEulerAngles = new Vector3(0f, 0f, Mathf.Sin(t * 3.8f) * 4.5f);
                    float ta = u > 0.84f ? (1f - u) / 0.16f : 1f;
                    _bossIntroTextImg.color = new Color(1f, 1f, 1f, ta);
                }

                // Golden Boss Name Scroll beneath spotlit Boss (IMAGE_BOSS_BANNER!)
                if (_bossIntroBannerImg != null)
                {
                    float ba = u < 0.16f ? (u / 0.16f) : (u > 0.84f ? (1f - u) / 0.16f : 1f);
                    _bossIntroBannerImg.color = new Color(1f, 1f, 1f, ba);
                    if (_bossIntroNameText != null) _bossIntroNameText.color = new Color(0.32f, 0.04f, 0.01f, ba);
                }

                // Bright mBossWhiteness transition flash right before returning to the live Boss Arena!
                if (_bossIntroWhiteFlash != null && u >= 0.78f)
                {
                    _bossIntroWhiteFlash.enabled = true;
                    float wu = (u - 0.78f) / 0.22f;
                    float wa = wu < 0.45f ? Mathf.Lerp(0f, 0.85f, wu / 0.45f) : Mathf.Lerp(0.85f, 0f, (wu - 0.45f) / 0.55f);
                    _bossIntroWhiteFlash.color = new Color(1f, 1f, 1f, wa);
                }

                yield return null;
            }

            if (_bossIntroWhiteFlash != null) _bossIntroWhiteFlash.enabled = false;
            _bossIntroOverlay.SetActive(false);

            // Also play the Boss's engage clip once cleanly on the live arena sprite if idle, and show Sphinx clue if active!
            if (_enemyAnim != null && _enemyAnim.HasClip("engage"))
            {
                var ec = _enemyAnim.GetClipInfo("engage");
                _enemyAnim.PlayOnce("engage", fps: ec != null && ec.fps > 1f ? ec.fps : 10f, returnToIdle: true);
            }
            if (_sphinxRiddleActive)
            {
                string clue = _db.GetCreatureBanter(boss.id, 0);
                SetCombatLog(!string.IsNullOrEmpty(clue)
                    ? clue
                    : "SPHINX RIDDLE! Spell 5+ letter words for +2.5 BONUS DAMAGE!");
            }
        }

        private string OnMiniGameFinishedReward(string modeName, int score, bool wonPrize)
        {
            _hofStats.RecordMiniGameScore(modeName, score);
            if (!wonPrize) return "Score 40+ (or guess the word) to win a Bonus Potion!";
            int pick = Random.Range(0, 3);
            string rewardName;
            if (pick == 0) { _lex.HealthPotions++; rewardName = "Health Potion"; }
            else if (pick == 1) { _lex.AttackPotions++; rewardName = "Power Up Potion"; }
            else { _lex.PurifyPotions++; rewardName = "Purify Potion"; }
            SaveProgress();
            _audio.PlaySfx("potionpickup", 0.95f);
            return $"PRIZE WON: +1 {rewardName} added to Adventure Mode!";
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

            // Wave 2 tutorial hint dismisses cleanly on first tile tap
            if (_tutorialStage == 2)
            {
                _tutorialStage = 0;
                if (_hintArrowBox != null) _hintArrowBox.SetActive(false);
            }

            // Guided Wave 1 "Spell P-L-A-Y" tutorial enforces tapping P(1,0) -> L(3,1) -> A(0,2) -> Y(2,3)
            if (_tutorialStage == 1)
            {
                if (_tutorialStep >= TutorialPlayOrder.Length)
                {
                    _audio.PlaySfx("click2", 0.6f);
                    return;
                }
                var (expR, expC) = TutorialPlayOrder[_tutorialStep];
                if (row != expR || col != expC)
                {
                    if (!isDrag)
                    {
                        _audio.PlaySfx("click2", 0.5f);
                        _tileViews[expR, expC].PlayPop(1.22f, 0.16f);
                    }
                    return;
                }
            }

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
                _tileViews[row, col].PlayPop(1.18f, 0.13f);
                _tileViews[row, col].PlaySelectLightUp(new Color(1f, 0.94f, 0.35f, 1f));

                if (_tutorialStage == 1)
                {
                    if (_howToPlayPanel != null) _howToPlayPanel.SetActive(false);
                    _tutorialStep++;
                    if (_tutorialStep >= TutorialPlayOrder.Length)
                    {
                        if (_tutorialTileArrowRt != null) _tutorialTileArrowRt.gameObject.SetActive(false);
                        ShowHintArrowBox(
                            "<color=#FF4A38>Click to attack!</color>\n<size=12><color=#F5ECD8>(tap the glowing Attack button)</color></size>",
                            new Vector2(0.320f, 0.115f), new Vector2(0.680f, 0.285f));
                        SetCombatLog("Great! Tap the green Attack button!");
                    }
                }

                // Refresh UI FIRST so existing tiles begin sliding left to re-center and the new rightmost end slot
                // (`targetSlot`) is placed at its exact final centered-row X before the tile glides into it!
                RefreshBattleUI();

                Vector3 endWorldPos = GetAltarSlotTargetWorldPos(targetSlot);
                StartCoroutine(FlyTileEffect(
                    _tileViews[row, col].transform.position,
                    endWorldPos,
                    tile.DisplayText, tile.Gem, tile.Pips, true, targetSlot));
            }
        }

        private void OnAltarTileClicked(int slotIdx)
        {
            if (_isBusyAnimating || _pauseDialogOverlay.activeSelf) return;
            if (_tutorialStage == 1) return; // Lock guided P-L-A-Y sequence until player clicks Attack!
            int selCount = _battle.Grid.SelectedTiles.Count;
            if (slotIdx < 0 || slotIdx >= selCount) return;

            // Exact PopCap Bookworm Adventures behavior: tapping a letter removes THAT tile and every tile to its right
            // (clearing back toward the left so the prefix stays ready for instant replacement!).
            var fromPositions = new List<Vector3>(selCount - slotIdx);
            for (int i = slotIdx; i < selCount; i++)
            {
                _altarSlotFlyToken[i]++;
                fromPositions.Add(_altarSlotBtns[i] != null ? _altarSlotBtns[i].transform.position : _altarTilesRowRect.position);
            }

            var removed = _battle.Grid.DeselectFrom(slotIdx);
            if (removed.Count == 0) return;

            _audio.PlaySfx("click2", 0.78f);
            for (int k = removed.Count - 1; k >= 0; k--)
            {
                var tile = removed[k];
                Vector3 toPos = _tileViews[tile.Row, tile.Col].transform.position;
                StartCoroutine(FlyTileEffect(fromPositions[k], toPos, tile.DisplayText, tile.Gem, tile.Pips, false, -1));
            }
            RefreshBattleUI();
        }

        private void OnClearWordClicked()
        {
            if (_isBusyAnimating || _pauseDialogOverlay.activeSelf || _tutorialStage == 1) return;
            if (_battle.Grid.SelectedTiles.Count == 0) return;

            _audio.PlaySfx("click2", 0.8f);
            for (int i = _battle.Grid.SelectedTiles.Count - 1; i >= 0; i--)
            {
                var t = _battle.Grid.SelectedTiles[i];
                StartCoroutine(FlyTileEffect(
                    _altarSlotBtns[i].transform.position,
                    _tileViews[t.Row, t.Col].transform.position,
                    t.DisplayText, t.Gem, t.Pips, false, -1));
                _tileViews[t.Row, t.Col].PlayPop(1.15f, 0.12f);
            }
            _battle.Grid.ClearSelection();
            RefreshBattleUI();
        }

        private IEnumerator FlyTileEffect(Vector3 startWorldPos, Vector3 endWorldPos, string letter, GemType gem, int pips, bool selecting, int altarIdx)
        {
            Transform stageTr = _battleStage != null ? _battleStage.transform : _battleScreen.transform;
            int selCount = _battle != null ? _battle.Grid.SelectedTiles.Count : 1;
            float tileSize = GetPopCapAltarTileSize(selCount);
            var ghostGo = CreatePanel("FlyingTile", stageTr, Color.white,
                _db.GetSprite(TileView.GetTileSpritePath(gem, selecting)));
            var ghostRt = ghostGo.GetComponent<RectTransform>();
            ghostRt.anchorMin = new Vector2(0.5f, 0.5f);
            ghostRt.anchorMax = new Vector2(0.5f, 0.5f);
            ghostRt.sizeDelta = new Vector2(tileSize, tileSize);
            ghostRt.localScale = Vector3.one;
            Vector2 localStart = stageTr.InverseTransformPoint(startWorldPos);
            Vector2 localEnd = stageTr.InverseTransformPoint(endWorldPos);
            ghostRt.anchoredPosition = localStart;
            ghostGo.GetComponent<Image>().raycastTarget = false;

            var txt = CreateText("L", ghostGo.transform, 30, TextAnchor.MiddleCenter, Color.white);
            ApplyPopCapFont(txt, _tileFont, tileSize / 60f);
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.text = (letter == "Qu" && _tileFont != null && _tileFont.name.StartsWith("CooperBlack")) ? "Q" : letter;
            txt.raycastTarget = false;
            SetRect(txt.rectTransform, new Vector2(0f, 0.10f), new Vector2(1f, 1.10f));

            var pipSp = _db.GetSprite($"Sliced/pip_{Mathf.Clamp(pips, 1, 3)}");
            if (pipSp != null)
            {
                var pGo = CreatePanel("P", ghostGo.transform, Color.white, pipSp);
                pGo.GetComponent<Image>().preserveAspect = true;
                pGo.GetComponent<Image>().raycastTarget = false;
                SetRect(pGo.GetComponent<RectTransform>(), new Vector2(0.74f, 0.04f), new Vector2(0.95f, 0.25f));
            }

            // Hide destination slot invisibly (without scaling!) until the gliding tile arrives at the rightmost end!
            CanvasGroup destCg = null;
            int myToken = 0;
            if (selecting && altarIdx >= 0 && altarIdx < MaxAltarTiles && _altarSlotBtns[altarIdx] != null)
            {
                myToken = ++_altarSlotFlyToken[altarIdx];
                destCg = _altarSlotBtns[altarIdx].GetComponent<CanvasGroup>();
                if (destCg == null) destCg = _altarSlotBtns[altarIdx].gameObject.AddComponent<CanvasGroup>();
                destCg.alpha = 0f;
            }

            // Authentic PopCap TileEngine smooth straight glide at constant 1.0 scale (NO bouncy scaling!)
            // Dynamically tracks the live end-slot position so rapid multi-taps always land seamlessly at the exact end!
            float dur = 0.12f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                float ease = 1f - Mathf.Pow(1f - u, 2.5f);
                if (selecting && altarIdx >= 0 && altarIdx < MaxAltarTiles)
                {
                    if (_altarSlotFlyToken[altarIdx] != myToken || !_altarSlotWasActive[altarIdx])
                    {
                        Destroy(ghostGo);
                        yield break;
                    }
                    Vector3 liveEndWorld = GetAltarSlotTargetWorldPos(altarIdx);
                    localEnd = stageTr.InverseTransformPoint(liveEndWorld);
                }
                ghostRt.anchoredPosition = Vector2.Lerp(localStart, localEnd, ease);
                yield return null;
            }

            Destroy(ghostGo);
            if (destCg != null && altarIdx >= 0 && altarIdx < MaxAltarTiles && _altarSlotFlyToken[altarIdx] == myToken)
                destCg.alpha = 1f;
        }

        private static float ComputeAltarSlotLocalX(int slotIdx, int wordLen, float tileSize)
        {
            return (slotIdx - (wordLen - 1) * 0.5f) * tileSize;
        }

        private Vector3 GetAltarSlotTargetWorldPos(int slotIdx)
        {
            if (_altarTilesRowRect == null) return Vector3.zero;
            int count = _battle != null ? Mathf.Max(1, _battle.Grid.SelectedTiles.Count) : 1;
            float size = GetPopCapAltarTileSize(count);
            float localX = ComputeAltarSlotLocalX(Mathf.Clamp(slotIdx, 0, MaxAltarTiles - 1), count, size);
            return _altarTilesRowRect.TransformPoint(new Vector3(localX, 0f, 0f));
        }

        // Authentic PopCap TileEngine: selected tiles stay EXACT 1:1 with the 4x4 grid tiles (60x60 in our 960x720 stage
        // = 50x50 in PopCap 800x600, CooperBlack24 scale 1.0) up to 8 letters, scaling proportionally only for 9+ letters!
        private static float GetPopCapAltarTileSize(int wordLen)
        {
            if (wordLen <= 8) return 60f;
            return Mathf.Clamp(480f / wordLen, 38f, 60f);
        }

        // ==================== FULL MULTI-PHASE ATTACK & COUNTER-ATTACK ANIMATIONS ====================

        private void OnAttackClicked()
        {
            if (_isBusyAnimating || _pauseDialogOverlay.activeSelf) return;
            if (_tutorialStage == 1 && _tutorialStep < TutorialPlayOrder.Length)
            {
                _audio.PlaySfx("buzzer", 0.7f);
                var (expR, expC) = TutorialPlayOrder[_tutorialStep];
                _tileViews[expR, expC].PlayPop(1.22f, 0.16f);
                return;
            }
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
            // Dismiss any poke speech bubbles / inspect popups / hint banners immediately when Lex attacks!
            _enemyPopupTimer = 0f;
            _lexPopupTimer = 0f;
            _hintBannerTimer = 0f;
            if (_enemySpeechBubble != null) _enemySpeechBubble.SetActive(false);
            if (_enemyInfoPopup != null) _enemyInfoPopup.SetActive(false);
            if (_lexSpeechBubble != null) _lexSpeechBubble.SetActive(false);
            if (_lexStatsPopup != null) _lexStatsPopup.SetActive(false);
            if (_lexHintBanner != null) _lexHintBanner.SetActive(false);
            if (_howToPlayPanel != null) _howToPlayPanel.SetActive(false);
            if (_hintArrowBox != null) _hintArrowBox.SetActive(false);
            if (_tutorialTileArrowRt != null) _tutorialTileArrowRt.gameObject.SetActive(false);

            var preview = _battle.PreviewCurrentWord();
            var selectedSnap = _battle.Grid.SelectedTiles;
            int usedTileCount = selectedSnap.Count;
            var usedLetters = new char[usedTileCount];
            var usedGems = new GemType[usedTileCount];
            for (int i = 0; i < usedTileCount; i++)
            {
                usedLetters[i] = selectedSnap[i].Letter;
                usedGems[i] = selectedSnap[i].Gem;
            }
            if (_attackBtnFxImage != null) _attackBtnFxImage.enabled = false;
            if (_attackBtnImage != null) _attackBtnImage.sprite = _db.GetSprite("Sliced/btn_attack_disabled");

            // Snapshot enemy HP, lex HP, & XP/Level before resolving turn so XP bar & hearts animate cleanly like PopCap!
            float enemyHpBefore = _battle.CurrentEnemy.CurrentHealth;
            float lexHpBefore = _lex.CurrentHealth;
            float lexMaxHpBefore = _lex.MaxHealth;
            int xpBefore = _lex.XP;
            int levelBefore = _lex.Level;

            // Execute core combat logic (we animate the visual timeline step by step!)
            bool wasWave1Tutorial = (_tutorialStage == 1);
            if (wasWave1Tutorial) _tutorialStage = 0; // Restore full-brightness board immediately upon P-L-A-Y refill!
            var outcome = _battle.SubmitCurrentWord();
            if (!outcome.PlayerActionSucceeded)
            {
                _isBusyAnimating = false;
                yield break;
            }
            if (outcome.EnemyDefeated)
            {
                // Hold the XP bar at its pre-victory value until the Gravestone XP particle stream reaches it!
                _isAnimatingXpBar = true;
                if (_xpBarFillImage != null)
                    _xpBarFillImage.fillAmount = ComputeXpBarFraction(xpBefore, levelBefore);
            }
            // Authentic PopCap IntroTutorial rule: spelling 'P-L-A-Y' ALWAYS vanquishes Wave 1 Trojan Spearman in one strike!
            if (wasWave1Tutorial && _battle.CurrentEnemy != null && !_battle.CurrentEnemy.IsDead)
            {
                _battle.CurrentEnemy.CurrentHealth = 0f;
                outcome.DamageDealtToEnemy = Mathf.Max(outcome.DamageDealtToEnemy, enemyHpBefore);
                outcome.EnemyDefeated = true;
                outcome.DamageDealtToLex = 0f;
                outcome.EnemyAttackName = "";
                _lex.CurrentHealth = lexHpBefore;
                outcome.Message = $"Lex spelled {outcome.WordResult.Word} ({outcome.WordResult.WordPowerLabel}) for {outcome.DamageDealtToEnemy:0.##} Heart! Trojan Spearman vanquished!";
            }
            _chWordsSpelled++;
            if (outcome.WordResult != null && outcome.WordResult.Word != null)
            {
                if (outcome.WordResult.Word.Length > _chLongestWord.Length)
                    _chLongestWord = outcome.WordResult.Word;
                _hofStats.RecordWord(outcome.WordResult.Word, outcome.DamageDealtToEnemy);
                RecordBattleBestWord(outcome.WordResult.Word, outcome.DamageDealtToEnemy, usedLetters, usedGems);

                // Authentic PopCap Sphinx Riddle check (exact riddle answer deals 10x instant solve in DamageCalculator, plus 5+ letter fallback bonus!)
                if (_sphinxRiddleActive && _battle.CurrentEnemy != null)
                {
                    if (DamageCalculator.IsSphinxRiddleAnswer(_battle.CurrentEnemy.Data.id, outcome.WordResult.Word))
                    {
                        _sphinxRiddleActive = false;
                        _audio.PlaySfx("chaching", 1.0f);
                        StartCoroutine(PlayFloatingDamage(_enemySpriteImage.rectTransform.position + new Vector3(0f, 55f, 0f), "RIDDLE SOLVED! 10x!", new Color(0.45f, 1f, 0.95f)));
                    }
                    else if (outcome.WordResult.Word.Length >= 5 && !_battle.CurrentEnemy.IsDead)
                    {
                        _sphinxRiddleActive = false;
                        _battle.CurrentEnemy.CurrentHealth = Mathf.Max(0f, _battle.CurrentEnemy.CurrentHealth - 2.5f);
                        outcome.DamageDealtToEnemy += 2.5f;
                        if (_battle.CurrentEnemy.IsDead) outcome.EnemyDefeated = true;
                        _audio.PlaySfx("chaching", 1.0f);
                        StartCoroutine(PlayFloatingDamage(_enemySpriteImage.rectTransform.position + new Vector3(0f, 55f, 0f), "WISE WORD! +2.5", new Color(0.45f, 1f, 0.95f)));
                    }
                }
            }

            // PHASE 1: Quick PopCap Tile Light-Up Flash -> IMMEDIATELY REMOVE floating spelled word tiles so Attack animation is 100% unobstructed!
            if (_lex.EquippedTreasures.Count > 0)
                _treasureProcFxTimer = 1.05f;
            _audio.PlaySfx("word_power", 0.9f);
            if (outcome.WordResult != null && outcome.WordResult.Word != _lastSpokenWord
                && WordPowerVoices.TryGetValue(outcome.WordResult.WordPowerLabel, out string wpVoice))
                _audio.PlaySfx(wpVoice, 1.0f);

            int nLit = Mathf.Min(usedTileCount, MaxAltarTiles);
            float perTileDelay = Mathf.Clamp(0.14f / Mathf.Max(1, nLit), 0.018f, 0.036f);
            for (int i = 0; i < nLit; i++)
            {
                if (_altarSlotImgs[i] != null) _altarSlotImgs[i].color = new Color(1f, 0.99f, 0.72f);
                if (_altarSlotGlows[i] != null)
                {
                    _altarSlotGlows[i].enabled = true;
                    _altarSlotGlows[i].color = new Color(0.92f, 1f, 0.95f, 1f);
                }
                if (_altarSlotBtns[i] != null)
                {
                    _altarSlotBtns[i].transform.localScale = Vector3.one;
                    StartCoroutine(SpawnSparkleBurst(_altarSlotBtns[i].transform.position, 2, "blue"));
                }
                yield return new WaitForSeconds(perTileDelay);
            }
            yield return new WaitForSeconds(0.05f);

            // Clear all spelled floating word tiles & glows from the arena sky BEFORE Lex launches his attack!
            ClearAltarWordTilesDisplay();

            // PHASE 2: AUTHENTIC POPCAP PAMAttackWrapper 3-PHASE LEX ATTACK (attack1..attack7: Headbutt, Tail-Kick,
            // Leap Chomp, Somersault, TORPEDO SPECIAL, BIG BITE FRENZY SPECIAL, ORBITAL METEOR SLAM ULTIMATE!)
            string lexClip = outcome.WordResult != null && !string.IsNullOrEmpty(outcome.WordResult.LexAttackClip)
                ? outcome.WordResult.LexAttackClip
                : DamageCalculator.SelectLexAttackClip(outcome.WordResult != null ? outcome.WordResult.EffectiveLength : 3, null);
            if (wasWave1Tutorial) lexClip = "attack3";
            bool isSpecialAttack = lexClip == "attack5" || lexClip == "attack6" || lexClip == "attack7";
            bool bigAttack = isSpecialAttack || lexClip == "attack4" || outcome.DamageDealtToEnemy >= 1.5f;

            var lexClipInfo = _lexAnim != null ? _lexAnim.GetClipInfo(lexClip) : null;
            float slideX = lexClipInfo != null ? lexClipInfo.slideX : 0.425f;
            float hitNorm = lexClipInfo != null ? Mathf.Clamp(lexClipInfo.hitNorm, 0.2f, 0.98f) : 0.55f;
            float clipFps = lexClipInfo != null && lexClipInfo.fps > 1f ? lexClipInfo.fps : 16f;
            bool doWhiteScreen = lexClipInfo != null && lexClipInfo.whiteScreen;
            float pamRumble = lexClipInfo != null ? lexClipInfo.rumble : 0f;
            int biteCount = lexClipInfo != null ? lexClipInfo.biteCount : 0;

            // Keep attacking Lex rendered cleanly in front of the enemy!
            if (_lexSpriteImage != null) _lexSpriteImage.transform.SetAsLastSibling();

            // 2A. PRE-ATTACK SLIDE (melee attacks attack1..4 & attack6 slide +340px right up to enemy's face!)
            if (Mathf.Abs(slideX) > 0.01f)
            {
                if (_lexAnim != null && _lexAnim.HasClip("walk")) _lexAnim.PlayLoop("walk", 14f);
                float st = 0f, sDur = 0.22f;
                while (st < sDur)
                {
                    st += Time.deltaTime;
                    float su = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(st / sDur));
                    _lexAnimX = Mathf.Lerp(0f, slideX, su);
                    yield return null;
                }
                _lexAnimX = slideX;
            }

            // 2B. PLAY REAL UNCLIPPED POPCAP LEX PAM ATTACK + AUTHENTIC SOUND_LEX_ATTACK1..7!
            if (_lexAnim != null)
                _lexAnim.PlayOnce(lexClip, fps: clipFps, returnToIdle: true);

            // Launch attack start SFX matching PopCap resources.xml SOUND_LEX_ATTACK1..7!
            if (lexClip == "attack5") _audio.PlaySfx("fire3", 0.95f);       // Torpedo rocket whoosh!
            else if (lexClip == "attack7") _audio.PlaySfx("fire6", 1.0f);   // Orbital Meteor ignition!
            else if (lexClip == "attack6") _audio.PlaySfx("lex_chomp", 0.9f);
            else if (lexClip == "attack4" || lexClip == "attack3") _audio.PlaySfx("BluntImpact_WithWoosh", 0.9f);
            else _audio.PlaySfx("BluntImpact_Dry", 0.9f);

            // Iconic PopCap Double Curved Cyan + Golden Star-Arc Spray on Tutorial Wave 1 & Special Attacks!
            if (wasWave1Tutorial || isSpecialAttack)
            {
                Transform stageTr = _battleStage != null ? _battleStage.transform : _battleScreen.transform;
                Vector2 localLex = stageTr.InverseTransformPoint(_lexSpriteImage.rectTransform.position);
                Vector2 localEnemy = stageTr.InverseTransformPoint(_enemySpriteImage.rectTransform.position);
                StartCoroutine(SpawnStarArcCoroutine(localLex + new Vector2(40f, 16f), localEnemy + new Vector2(-12f, 10f), isSpecialAttack || wasWave1Tutorial));
            }

            // Wait frame-by-frame until exact PAM `causeDamage` impact frame (firing timed multi-bites during attack6!)
            int bitesFired = 0;
            float maxWait = (_lexAnim != null ? _lexAnim.GetClipDuration(lexClip, clipFps) : 0.7f) + 0.15f;
            float wt = 0f;
            while (_lexAnim != null && _lexAnim.IsPlayingOneShot && _lexAnim.NormalizedProgress < hitNorm && wt < maxWait)
            {
                wt += Time.deltaTime;
                if (biteCount > 0 && bitesFired < biteCount)
                {
                    float nextBiteProg = 0.25f + (bitesFired / (float)Mathf.Max(1, biteCount)) * (hitNorm - 0.25f);
                    if (_lexAnim.NormalizedProgress >= nextBiteProg)
                    {
                        bitesFired++;
                        _audio.PlaySfx("lex_chomp", 0.88f);
                        StartCoroutine(PlayArenaShake(5f, 0.10f));
                    }
                }
                yield return null;
            }
            if (_projectileVfxImage != null) _projectileVfxImage.enabled = false;

            // PHASE 3: EXACT `causeDamage` IMPACT FRAME — Enemy Flinch/Death + White Flash + Rumble + Impact Burst + Heart Shards!
            if (outcome.EnemyBlockedShortWord)
            {
                _audio.PlaySfx("buzzer", 1.0f);
                StartCoroutine(PlayFloatingDamage(_enemySpriteImage.rectTransform.position, "IMMUNE! 4+ LETTERS!", new Color(0.95f, 0.72f, 1f)));
                ShowFloatingBanner("IMMUNE TO 3-LETTER WORDS!", false);
            }
            else
            {
                bool heavyHit = isSpecialAttack || outcome.DamageDealtToEnemy >= 1.5f;
                if (doWhiteScreen)
                    StartCoroutine(PlayElementalFlash(new Color(1f, 1f, 1f, 0.92f))); // Authentic attack7 Orbital Meteor whitescreen!
                string hitSfx = (lexClip == "attack7" || lexClip == "attack5" || outcome.DamageDealtToEnemy >= 2.0f)
                    ? "LargeImpact_01"
                    : (lexClip == "attack6" ? "SwordSpearImpact_WithWoosh" : "SmallImpact_01");
                _audio.PlaySfx(hitSfx, 1.0f);
                StartCoroutine(PlayImpactBurst(_enemySpriteImage.rectTransform.position, doWhiteScreen ? 2.35f : (heavyHit ? 1.85f : 1.35f)));
                StartCoroutine(SpawnSparkleBurst(_enemySpriteImage.rectTransform.position, isSpecialAttack ? 14 : (bigAttack ? 10 : 6), bigAttack ? "red" : "blue"));
                if (_enemyHearts[0] != null)
                    StartCoroutine(SpawnHeartShardsBurst(_enemyHearts[0].rectTransform.position, Mathf.Clamp(Mathf.CeilToInt(outcome.DamageDealtToEnemy * 2f), 2, 8)));
                if (pamRumble > 0f || heavyHit)
                    StartCoroutine(PlayArenaShake(pamRumble >= 3.5f ? 18f : (pamRumble > 0f ? 12f : (outcome.DamageDealtToEnemy >= 2.5f ? 14f : 8f)), pamRumble >= 3.5f ? 0.45f : 0.28f));

                StartCoroutine(PlayFloatingDamage(_enemySpriteImage.rectTransform.position,
                    $"-{outcome.DamageDealtToEnemy:0.##}", isSpecialAttack ? new Color(1f, 0.96f, 0.35f) : new Color(1f, 0.92f, 0.25f)));
            }

            // Trigger Unique Per-Gem Side Effect VFX/SFX!
            if (outcome.GemEffectsTriggered != null && outcome.GemEffectsTriggered.Count > 0)
            {
                string gemMsg = string.Join(" • ", outcome.GemEffectsTriggered);
                if (gemMsg.Contains("Emerald") || gemMsg.Contains("Diamond"))
                    _audio.PlaySfx("heal2", 0.9f);
                else if (gemMsg.Contains("Sapphire"))
                    _audio.PlaySfx("BoardFrozen_01", 0.95f);
                else if (gemMsg.Contains("Ruby"))
                    _audio.PlaySfx("fire1", 0.9f);
                else if (gemMsg.Contains("Crystal"))
                    _audio.PlaySfx("purify2", 0.95f);
                else if (gemMsg.Contains("Amethyst"))
                    _audio.PlaySfx("weaken3", 0.9f);
                else if (gemMsg.Contains("Garnet"))
                    _audio.PlaySfx("PowerUpPotion_02", 0.85f);
                StartCoroutine(PlayFloatingDamage(_lexSpriteImage.rectTransform.position + new Vector3(0f, 52f, 0f), gemMsg, new Color(0.55f, 0.95f, 1f)));
                StartCoroutine(SpawnSparkleBurst(_lexSpriteImage.rectTransform.position, 6, "blue"));
            }

            // Select matching PopCap Overkill banner + announcer voice when defeating an enemy!
            int okIdx = Random.Range(0, OverkillPairs.Length);
            if (outcome.EnemyDefeated && _overkillBannerImage != null)
            {
                var okSp = _db.GetSprite(OverkillPairs[okIdx].banner);
                if (okSp != null) _overkillBannerImage.sprite = okSp;
                StartCoroutine(PopBannerSlam(_overkillBannerImage.rectTransform));
            }
            if (!outcome.EnemyBlockedShortWord)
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

            // Update Enemy hearts visually right on impact!
            UpdateHeartRow(_enemyHearts, _battle.CurrentEnemy.CurrentHealth, _battle.CurrentEnemy.MaxHealth);
            _enemyNameLabelText.text = $"{_battle.CurrentEnemy.Data.name} ({_battle.CurrentEnemy.CurrentHealth:0.##}/{_battle.CurrentEnemy.MaxHealth:0.##})";

            // Let Lex finish the follow-through of his attack clip while Enemy flinches, then slide Lex cleanly back!
            if (!outcome.EnemyDefeated && _enemyAnim != null)
                _enemyAnim.PlayOnce("flinch", fps: 12f, returnToIdle: true);

            float remWait = 0f;
            while (_lexAnim != null && _lexAnim.IsPlayingOneShot && remWait < 0.9f)
            {
                remWait += Time.deltaTime;
                yield return null;
            }
            if (Mathf.Abs(slideX) > 0.01f)
            {
                if (_lexAnim != null && _lexAnim.HasClip("walk")) _lexAnim.PlayLoop("walk", 14f);
                float bt = 0f, bDur = 0.20f;
                while (bt < bDur)
                {
                    bt += Time.deltaTime;
                    float bu = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(bt / bDur));
                    _lexAnimX = Mathf.Lerp(slideX, 0f, bu);
                    yield return null;
                }
                _lexAnimX = 0f;
                if (_lexAnim != null) _lexAnim.PlayLoop("idle", 8f);
            }
            _lexAnimX = 0f;
            _lexAnimY = 0f;

            if (!outcome.EnemyDefeated)
            {
                // Enemy survived -> play clean PopCap flinch animation + red flash & knockback shake
                if (_enemyAnim != null)
                    _enemyAnim.PlayOnce("flinch", fps: 12f, returnToIdle: true);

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
            }
            else
            {
                // PHASE 4A: AUTHENTIC FULL POPCAP ENEMY DEATH ANIMATION!
                // 1. Brief white/red impact shock flash (0.14s) so the hit lands with punch
                _enemySpriteImage.color = new Color(1f, 0.55f, 0.45f, 1f);
                _enemyAnimX = 0.022f;
                yield return new WaitForSeconds(0.07f);
                _enemySpriteImage.color = Color.white;
                _enemyAnimX = -0.010f;
                yield return new WaitForSeconds(0.07f);
                _enemyAnimX = 0f;

                // 2. Refill board while enemy plays its FULL UNOBSTRUCTED 5-frame PopCap .pam death collapse!
                RefreshBattleUI();
                // If this defeat grants a Health Level-Up, hold Lex's displayed hearts at pre-level values until the flying Heart Award hits Lex!
                if (outcome.LeveledUp && outcome.LevelUpStatIndex == 0)
                    UpdateHeartRow(_lexHearts, lexHpBefore, lexMaxHpBefore);
                PlayBoardDropAnimation();
                if (outcome.WordResult.SpawnedGem != GemType.None)
                {
                    _audio.PlaySfx("gemspawn", 0.95f);
                    StartCoroutine(SpawnSparkleBurst(_altarTilesRowRect.position, 8, "blue"));
                }
                SetCombatLog(outcome.Message);

                _chEnemiesDefeated++;
                _chXpEarned += outcome.XpGained;
                if (_battle.CurrentEnemy != null && _battle.CurrentEnemy.Data != null)
                {
                    _hofStats.RecordEnemyDefeated(_battle.CurrentEnemy.Data.id);
                    string deathSfx = GetCreatureDeathSfx(_battle.CurrentEnemy.Data);
                    if (!string.IsNullOrEmpty(deathSfx)) _audio.PlaySfx(deathSfx, 0.92f);
                }

                _audio.PlaySfx(OverkillPairs[okIdx].voice, 1.0f);
                if (_lexAnim != null) _lexAnim.PlayOnce("victory", fps: 12f, returnToIdle: true);

                // Play all 5 .pam death frames cleanly at crisp 7.5 FPS with natural backward tumble knockback!
                const float deathFps = 7.5f;
                float deathDur = _enemyAnim != null ? Mathf.Max(0.62f, _enemyAnim.GetClipDuration("death", deathFps)) : 0.65f;
                if (_enemyAnim != null)
                    _enemyAnim.PlayOnce("death", fps: deathFps, returnToIdle: false);

                float elapsed = 0f;
                bool groundThudFired = false;
                while (elapsed < deathDur)
                {
                    elapsed += Time.deltaTime;
                    float u = Mathf.Clamp01(elapsed / deathDur);
                    // Natural backward knockback slide (stays planted on arena floor—never clips underground!)
                    _enemyAnimX = Mathf.Lerp(0f, 0.042f, 1f - Mathf.Pow(1f - u, 2f));
                    _enemyAnimY = Mathf.Sin(u * Mathf.PI) * 0.025f;

                    // At frame 3-4 (~65% through collapse), enemy slams onto ground -> dust thud & sparkles!
                    if (!groundThudFired && u >= 0.64f)
                    {
                        groundThudFired = true;
                        StartCoroutine(PlayArenaShake(5f, 0.16f));
                        StartCoroutine(SpawnSparkleBurst(_enemySpriteImage.rectTransform.position - new Vector3(0f, 40f, 0f), 5, "red"));
                    }
                    yield return null;
                }
                _enemyAnimY = 0f;

                // Brief beat on the fallen pose so player clearly sees the defeated enemy lying on the ground!
                yield return new WaitForSeconds(0.18f);

                // Clean fade-out right on the ground while the 10-frame PopCap Gravestone & smoke rise simultaneously!
                StartCoroutine(PlayGravestoneRiseCoroutine());
                float fadeDur = 0.26f;
                float ft = 0f;
                while (ft < fadeDur)
                {
                    ft += Time.deltaTime;
                    float u = Mathf.Clamp01(ft / fadeDur);
                    _enemySpriteImage.color = new Color(1f, 1f, 1f, 1f - u);
                    yield return null;
                }
                _enemyAnimX = 0f;
                _enemyAnimY = 0f;
                _enemySpriteImage.enabled = false;
                yield return new WaitForSeconds(0.14f);

                // 3. AUTHENTIC POPCAP BATTLEENGINE.LUC + GRAVESTONE.LUC JOINED FLOW:
                // Gravestone XP stream (+N xp countdown, twinkling sparkle stream, pulsing XP bar, bouncing potion,
                // and mid-walk LevelUp pause/resume!) runs SIMULTANEOUSLY with Lex's inchworm walk & arena scroll!
                float finalXpFrac = ComputeXpBarFraction(_lex.XP, _lex.Level);
                var xpWalkPayload = new GravestoneXpWalkPayload
                {
                    HasXp = outcome.XpGained > 0,
                    XpBefore = xpBefore,
                    LevelBefore = levelBefore,
                    Outcome = outcome,
                    FinalXpFrac = finalXpFrac
                };
                if (outcome.DroppedPotion.HasValue)
                    StartCoroutine(AnimateDroppedPotionToPedestalCoroutine(outcome.DroppedPotion.Value));

                if (_isArenaMode)
                {
                    int speedBonus = 150 + Mathf.RoundToInt(_arenaTimeLeft * 5f);
                    _arenaScore += speedBonus;
                    _arenaTimeLeft = Mathf.Min(_arenaTimeMax, _arenaTimeLeft + 18f);
                    _audio.PlaySfx("chaching", 0.95f);
                    StartCoroutine(PlayFloatingDamage(_lexSpriteImage.rectTransform.position, $"+18s  +{speedBonus} PTS!", new Color(1f, 0.92f, 0.25f)));
                    _arenaWaveIdx++;
                    if (_arenaWaveIdx < _arenaRoster.Count)
                    {
                        // Authentic PopCap Boss Rush Checkpoint heal every 5 bosses!
                        if (_arenaWaveIdx % 5 == 0)
                        {
                            _lex.CurrentHealth = _lex.MaxHealth;
                            _lex.StatusEffects.Clear();
                            _audio.PlaySfx("heal2", 0.95f);
                            StartCoroutine(PlayFloatingDamage(_lexSpriteImage.rectTransform.position + new Vector3(0f, 40f, 0f), "CHECKPOINT FULL HEAL!", new Color(0.35f, 1f, 0.55f)));
                        }
                        var nextArena = _arenaRoster[_arenaWaveIdx];
                        // Authentic PopCap BattleEngine:SetupNextStage — Lex walks while gravestone & XP stream scroll left & next Boss scrolls in!
                        yield return StartCoroutine(AnimateMiniMapAndArenaAdvanceCoroutine(_arenaWaveIdx - 1, _arenaWaveIdx, _arenaRoster.Count, nextArena, xpWalkPayload));
                        SetCombatLog($"ARENA BOSS {_arenaWaveIdx + 1}/{_arenaRoster.Count} — Defeat {nextArena.name}!");
                        RefreshBattleUI();
                        yield return StartCoroutine(CheckSpecialBossSplashCoroutine(nextArena));
                        _isBusyAnimating = false;
                        yield break;
                    }
                    else
                    {
                        yield return StartCoroutine(AnimateLexEndChapterWalkCoroutine(xpWalkPayload));
                        EndArenaRun(true);
                        yield break;
                    }
                }

                if (_campaign.AdvanceWave())
                {
                    var next = _campaign.GetCurrentWaveEnemy();
                    int totalW = _campaign.CurrentChapter.enemies != null ? _campaign.CurrentChapter.enemies.Length : 1;
                    int prevWave = Mathf.Max(0, _campaign.CurrentWaveIndex - 1);
                    int currWave = _campaign.CurrentWaveIndex;
                    SaveProgress();

                    if (wasWave1Tutorial)
                    {
                        // IMAGE 5: Authentic PopCap Maroon Cassandra Dialog right after defeating Trojan Spearman!
                        yield return StartCoroutine(PlayCassandraTutorialDialogCoroutine());

                        // Authentic PopCap Lex inchworm walk to Wave 2 (Trojan Warrior scrolls in while gravestone & XP stream scroll off left!)
                        SetCombatLog($"Victory! Lex walks forward toward {next.name}...");
                        yield return StartCoroutine(AnimateTutorialScrollToWave2Coroutine(prevWave, currWave, totalW, next, xpWalkPayload));

                        SetCombatLog($"Wave {currWave + 1}/{totalW} — Defeat {next.name}!");
                        RefreshBattleUI();

                        // Sweep Right Velvet Side Curtain open (`lorecurtain_0 -> 4`) to unveil "Best words" showing P-L-A-Y!
                        StartCoroutine(AnimateSideCurtainCoroutine(_rightTrayCurtain, "lorecurtain", open: true));

                        // Pop Trojan Warrior's exact white comic banter bubble ("BY THE FIST OF ARES! A MONSTER!") + Wave 2 ★ Hint! ★ box!
                        ShowEnemyBanterBubble(next, 5.0f);
                        _tutorialStage = 2;
                        ShowHintArrowBox(
                            "<color=#FF4A38>Keep spelling words to defeat your enemies!</color>",
                            new Vector2(0.275f, 0.495f), new Vector2(0.725f, 0.665f));
                        _isBusyAnimating = false;
                        yield break;
                    }

                    // Reveal Left Potions/Treasures Curtain cleanly once Wave 3 arrives!
                    if (!_leftCurtainOpen && currWave >= 2)
                        StartCoroutine(AnimateSideCurtainCoroutine(_leftTrayCurtain, "treasurecurtain", open: true));

                    // AUTHENTIC POPCAP LEX INCHWORM WALK + SCROLLING ARENA + GRAVESTONE & XP STREAM + NEXT ENEMY SCROLL-IN!
                    SetCombatLog($"Victory! Lex walks forward toward {next.name}...");
                    yield return StartCoroutine(AnimateMiniMapAndArenaAdvanceCoroutine(prevWave, currWave, totalW, next, xpWalkPayload));

                    SetCombatLog($"Wave {currWave + 1}/{totalW} — Defeat {next.name}!");
                    RefreshBattleUI();
                    yield return StartCoroutine(CheckSpecialBossSplashCoroutine(next));

                    // Play Boss Story Dialog if this wave is the Chapter Boss, else show enemy's authentic PopCap comic banter!
                    if (_storyDialog != null && (currWave == totalW - 1 || next.isBoss))
                    {
                        string bossDlgId = $"B{_campaign.CurrentBookIndex}_C{_campaign.CurrentChapterIndex}_BOSS";
                        yield return StartCoroutine(_storyDialog.PlaySequenceCoroutine(bossDlgId));
                    }
                    ShowEnemyBanterBubble(next, 3.4f);
                }
                else
                {
                    // Authentic PopCap BattleEngine:SetupEndChapterState — Lex walks forward past the Boss's gravestone
                    // (streaming final Boss XP) right up to the glowing Stone Treasure Altar + altarfire.pam + bubbled Treasure!
                    int completedBk = _campaign.CurrentBookIndex;
                    int completedCh = _campaign.CurrentChapterIndex;
                    yield return StartCoroutine(AnimateLexEndChapterWalkCoroutine(xpWalkPayload, showChapterAltar: true, altarBookIdx: completedBk, altarChIdx: completedCh));

                    // Mark Chapter Completed & Save Progress!
                    _completedChapters.Add($"{completedBk}-{completedCh}");
                    SaveProgress();

                    // Fill battle mini-map to 100% cleared!
                    SetProgressBarFill(_miniMapProgressFill, 1f);
                    for (int i = 0; i < _miniMapWaveDots.Length; i++)
                        if (_miniMapWaveDots[i].gameObject.activeSelf)
                            _miniMapWaveDots[i].color = new Color(0.30f, 1f, 0.42f);

                    _audio.PlaySfx("bgm_win_boss", 0.95f);
                    _audio.PlayBgm("bgm_win_level", 0.44f);
                    _audio.PlaySfx("crowdcheer", 0.9f);
                    _audio.PlaySfx("firework1", 0.85f);

                    // Play PopCap Chapter Victory Story Dialog & Official "NEW TREASURE!" Celebration (auto-equips into Glass Dome!)
                    if (_storyDialog != null)
                        yield return StartCoroutine(_storyDialog.PlaySequenceCoroutine($"B{completedBk}_C{completedCh}_WIN"));
                    yield return StartCoroutine(ShowTreasureUnlockCoroutine(completedBk, completedCh));

                    // Play Full Comic-Book Cutscene when completing Book 1, Book 2, or Book 3!
                    if (_comicCutscene != null)
                    {
                        if (completedBk == 0 && completedCh == 9)
                            yield return StartCoroutine(_comicCutscene.PlayCutsceneCoroutine("book2"));
                        else if (completedBk == 1 && completedCh == 9)
                            yield return StartCoroutine(_comicCutscene.PlayCutsceneCoroutine("book3"));
                        else if (completedBk == 2 && completedCh == 9)
                            yield return StartCoroutine(_comicCutscene.PlayCutsceneCoroutine("end"));
                    }

                    int nextCh = completedCh + 1;
                    int nextBk = completedBk;
                    if (nextCh >= _campaign.CurrentBook.chapters.Length)
                    {
                        if (completedBk + 1 < _campaign.Books.books.Length)
                        {
                            nextBk = completedBk + 1;
                            nextCh = 0;
                        }
                        else
                        {
                            nextBk = completedBk;
                            nextCh = completedCh;
                        }
                    }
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

            // PHASE 4B: Enemy Counter-Attack Sequence (or Frozen/Stunned Skip + Burn/Regen feedback!)
            if (outcome.EnemySkippedTurnFrozen)
            {
                _audio.PlaySfx("BoardFrozen_01", 0.9f);
                StartCoroutine(PlayFloatingDamage(_enemySpriteImage.rectTransform.position, "STUNNED / FROZEN!", new Color(0.45f, 0.90f, 1f)));
                yield return new WaitForSeconds(0.55f);
            }
            else if (outcome.DamageDealtToLex > 0 || !string.IsNullOrEmpty(outcome.EnemyAttackName))
            {
                yield return StartCoroutine(PlayEnemyCounterAttackCoroutine(outcome));
            }

            if (outcome.EnemyBurnDamageTaken > 0f && _battle.CurrentEnemy != null)
            {
                _audio.PlaySfx("fire1", 0.75f);
                StartCoroutine(SpawnSparkleBurst(_enemySpriteImage.rectTransform.position, 5, "red"));
                StartCoroutine(PlayFloatingDamage(_enemySpriteImage.rectTransform.position, $"-{outcome.EnemyBurnDamageTaken:0.##} BURN!", new Color(1f, 0.50f, 0.15f)));
            }
            if (outcome.EnemyPassiveRegenAmount > 0f && _battle.CurrentEnemy != null && !_battle.CurrentEnemy.IsDead)
            {
                _audio.PlaySfx("heal2", 0.7f);
                StartCoroutine(SpawnSparkleBurst(_enemySpriteImage.rectTransform.position, 5, "blue"));
                StartCoroutine(PlayFloatingDamage(_enemySpriteImage.rectTransform.position, $"+{outcome.EnemyPassiveRegenAmount:0.##} REGEN!", new Color(0.42f, 1f, 0.55f)));
            }

            if (outcome.LexDefeated)
            {
                _audio.StopBgm();
                _audio.PlaySfx("bgm_death", 0.95f);
                _audio.PlaySfx("buzzer", 0.75f);
                if (_lexAnim != null && _lexAnim.HasClip("death"))
                    _lexAnim.PlayOnce("death", fps: 10f, returnToIdle: false);
                SetCombatLog("Lex fell! Returning to Chapter Map (XP preserved).");
                yield return new WaitForSeconds(1.1f);
                if (_storyDialog != null)
                    yield return StartCoroutine(_storyDialog.PlaySequenceCoroutine("LEX_DEFEATED"));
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

            // AUTHENTIC POPCAP PAMAttackWrapper 3-PHASE ENEMY ATTACK (attack1..attack5, exact SLIDE & causeDamage timing!)
            string enemyClip = string.IsNullOrEmpty(outcome.EnemyAttackAnim) ? "attack1" : outcome.EnemyAttackAnim;
            var eClipInfo = _enemyAnim != null ? _enemyAnim.GetClipInfo(enemyClip) : null;
            float eSlideX = eClipInfo != null ? eClipInfo.slideX : 0f;
            float eHitNorm = eClipInfo != null ? Mathf.Clamp(eClipInfo.hitNorm, 0.2f, 0.95f) : 0.50f;
            float eFps = eClipInfo != null && eClipInfo.fps > 1f ? eClipInfo.fps : 14f;
            float eRumble = eClipInfo != null ? eClipInfo.rumble : 0f;

            // Keep attacking enemy rendered cleanly in front of Lex!
            if (_enemySpriteImage != null) _enemySpriteImage.transform.SetAsLastSibling();

            // 1. PRE-ATTACK SLIDE (melee enemies slide -320..-370px right across the arena to Lex's face!)
            if (Mathf.Abs(eSlideX) > 0.01f)
            {
                float st = 0f, sDur = 0.26f;
                while (st < sDur)
                {
                    st += Time.deltaTime;
                    float su = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(st / sDur));
                    _enemyAnimX = Mathf.Lerp(0f, eSlideX, su);
                    yield return null;
                }
                _enemyAnimX = eSlideX;
            }

            // 2. PLAY REAL MULTI-FRAME POPCAP ENEMY ATTACK (attack1..attack5 with full additive VFX!)
            if (_enemyAnim != null)
                _enemyAnim.PlayOnce(enemyClip, fps: eFps, returnToIdle: true);

            // Wait frame-by-frame until exact PAM `causeDamage` impact frame!
            float eMaxWait = (_enemyAnim != null ? _enemyAnim.GetClipDuration(enemyClip, eFps) : 0.65f) + 0.15f;
            float eWt = 0f;
            while (_enemyAnim != null && _enemyAnim.IsPlayingOneShot && _enemyAnim.NormalizedProgress < eHitNorm && eWt < eMaxWait)
            {
                eWt += Time.deltaTime;
                yield return null;
            }
            if (eRumble > 0f)
                StartCoroutine(PlayArenaShake(eRumble >= 3f ? 14f : 9f, 0.28f));

            // Handle Dodged Attack!
            if (outcome.EnemyDodged)
            {
                _audio.PlaySfx("warpout", 0.9f);
                StartCoroutine(PlayFloatingDamage(_lexSpriteImage.rectTransform.position, "DODGED!", new Color(0.55f, 0.95f, 1f)));
                yield return new WaitForSeconds(0.30f);
                if (Mathf.Abs(eSlideX) > 0.01f)
                {
                    float bt = 0f, bDur = 0.20f;
                    while (bt < bDur)
                    {
                        bt += Time.deltaTime;
                        _enemyAnimX = Mathf.Lerp(eSlideX, 0f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(bt / bDur)));
                        yield return null;
                    }
                }
                _enemyAnimX = 0f;
                _enemyAnimY = 0f;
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
                        case "StealTileEffect":
                            _audio.PlaySfx("warpout", 0.95f);
                            StartCoroutine(PlayElementalFlash(new Color(0.75f, 0.25f, 0.95f, 0.36f)));
                            StartCoroutine(PlayFloatingDamage(_altarTilesRowRect.position, "GEM HEIST!", new Color(1f, 0.45f, 0.95f)));
                            break;
                        case "VowelToConsonantEffect":
                            _audio.PlaySfx("weaken3", 0.95f);
                            StartCoroutine(PlayElementalFlash(new Color(0.65f, 0.25f, 0.85f, 0.36f)));
                            StartCoroutine(PlayFloatingDamage(_altarTilesRowRect.position, "CURSED TILE!", new Color(0.95f, 0.55f, 1f)));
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
                _lexHeartBlinkTimer = 0.45f;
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

            // Wait for enemy attack follow-through frames to complete, then slide cleanly back to enemy home spot!
            float eRem = 0f;
            while (_enemyAnim != null && _enemyAnim.IsPlayingOneShot && eRem < 0.85f)
            {
                eRem += Time.deltaTime;
                yield return null;
            }
            if (Mathf.Abs(eSlideX) > 0.01f)
            {
                float bt = 0f, bDur = 0.24f;
                while (bt < bDur)
                {
                    bt += Time.deltaTime;
                    float bu = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(bt / bDur));
                    _enemyAnimX = Mathf.Lerp(eSlideX, 0f, bu);
                    yield return null;
                }
            }
            _enemyAnimX = 0f;
            _enemyAnimY = 0f;

            yield return new WaitForSeconds(0.18f);
            if (_enemySpeechBubble != null) _enemySpeechBubble.SetActive(false);
        }

        private IEnumerator PlayGravestoneRiseCoroutine()
        {
            if (_gravestoneImage == null) yield break;
            SetRect(_gravestoneImage.rectTransform, new Vector2(0.74f, 0.08f), new Vector2(0.88f, 0.56f));
            _gravestoneImage.enabled = true;
            _gravestoneImage.transform.localScale = Vector3.one;
            if (_gravestoneGlowImage != null)
            {
                SetRect(_gravestoneGlowImage.rectTransform, new Vector2(0.72f, 0.05f), new Vector2(0.90f, 0.24f));
                _gravestoneGlowImage.enabled = true;
            }
            if (_gravestoneSmokeImage != null)
            {
                SetRect(_gravestoneSmokeImage.rectTransform, new Vector2(0.73f, 0.05f), new Vector2(0.89f, 0.34f));
                _gravestoneSmokeImage.enabled = true;
            }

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
            // Authentic PopCap Heart.luc: physical quarter/half/full heart pieces arc out, drop to floor, & shatter into heartbits!
            int mainHearts = Mathf.Clamp(Mathf.CeilToInt(count * 0.5f), 1, 3);
            for (int i = 0; i < mainHearts; i++)
                StartCoroutine(SinglePopCapFallingHeartCoroutine(originWorldPos, Random.Range(-75f, 75f), Random.Range(75f, 130f)));
            for (int i = 0; i < count; i++)
                StartCoroutine(SingleParticleArc(originWorldPos, $"Sliced/heartbit_{Random.Range(3, 7)}", 22f, Random.Range(-115f, 115f), Random.Range(55f, 135f), 0.55f, Color.white));
            yield break;
        }

        private IEnumerator SinglePopCapFallingHeartCoroutine(Vector3 startPos, float vx, float vy)
        {
            var sp = _db.GetSprite($"Sliced/heart_{Random.Range(2, 5)}");
            if (sp == null || _battleScreen == null) yield break;
            var go = CreatePanel("FallingHeart", _battleScreen.transform, Color.white, sp);
            var img = go.GetComponent<Image>();
            img.raycastTarget = false;
            img.preserveAspect = true;
            var rt = img.rectTransform;
            rt.sizeDelta = new Vector2(28f, 24f);
            rt.position = startPos;

            float dur = 0.42f;
            float t = 0f;
            Vector3 lastPos = startPos;
            while (t < dur)
            {
                t += Time.deltaTime;
                lastPos = startPos + new Vector3(vx * t, vy * t - 580f * t * t, 0f);
                rt.position = lastPos;
                rt.Rotate(0f, 0f, (vx >= 0 ? -240f : 240f) * Time.deltaTime);
                yield return null;
            }
            Destroy(go);
            // Shatter on arena floor impact into 4 bouncing PopCap heartbits (Heart.luc L42)!
            for (int k = 0; k < 4; k++)
                StartCoroutine(SingleParticleArc(lastPos, $"Sliced/heartbit_{Random.Range(3, 7)}", 18f, Random.Range(-95f, 95f), Random.Range(45f, 105f), 0.42f, Color.white));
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

        // Authentic PopCap Lex.luc:GetIdleFrameName / GetWalkFrameName (Book 3 Ch 6-7 Lex is sad!)
        private bool IsLexSadChapter() => !_isArenaMode && _campaign != null && _campaign.CurrentBookIndex == 2 && (_campaign.CurrentChapterIndex == 5 || _campaign.CurrentChapterIndex == 6);
        private string GetLexIdleClip()
        {
            if (IsLexSadChapter() && _lexAnim != null && _lexAnim.HasClip("idlesad"))
                return "idlesad";
            if (_lex != null && _lex.MaxHealth > 0f && (_lex.CurrentHealth / _lex.MaxHealth) <= 0.25f
                && _lexAnim != null && _lexAnim.HasClip("idlefear"))
                return "idlefear";
            return "idle";
        }
        private string GetLexWalkClip() => (IsLexSadChapter() && _lexAnim != null && _lexAnim.HasClip("walksad")) ? "walksad" : "walk";

        private void HideAndResetGravestone()
        {
            if (_gravestoneImage != null)
            {
                _gravestoneImage.enabled = false;
                SetRect(_gravestoneImage.rectTransform, new Vector2(0.74f, 0.08f), new Vector2(0.88f, 0.56f));
            }
            if (_gravestoneGlowImage != null)
            {
                _gravestoneGlowImage.enabled = false;
                SetRect(_gravestoneGlowImage.rectTransform, new Vector2(0.72f, 0.05f), new Vector2(0.90f, 0.24f));
            }
            if (_gravestoneSmokeImage != null) _gravestoneSmokeImage.enabled = false;
            if (_gravestoneXpText != null)
            {
                _gravestoneXpText.enabled = false;
                SetRect(_gravestoneXpText.rectTransform, new Vector2(0.68f, 0.52f), new Vector2(0.94f, 0.72f));
            }
        }

        // ==================== AUTHENTIC POPCAP GRAVESTONE XP STREAM, BOUNCING POTIONS & FULL LEVELUP EFFECT ====================

        private struct GravestoneXpWalkPayload
        {
            public bool HasXp;
            public int XpBefore;
            public int LevelBefore;
            public TurnOutcome Outcome;
            public float FinalXpFrac;
        }

        private class JoinedWalkXpTracker
        {
            public bool HasXp;
            public float StartFrac;
            public float TargetFrac;
            public float StreamStartPan;
            public float StreamEndPan;
            public int TotalParticles;
            public int SpawnedParticles;
            public bool StreamStarted;
            public bool StreamFinished;
            public bool LevelUpTriggered;
            public float StreamElapsed;
            public Transform StageTransform;
            public GravestoneXpWalkPayload Payload;
        }

        private JoinedWalkXpTracker BeginJoinedWalkXp(GravestoneXpWalkPayload payload, float streamStartPan = 0.16f, float streamEndPan = 0.78f)
        {
            bool active = payload.HasXp && payload.Outcome != null && payload.Outcome.XpGained > 0;
            var tr = new JoinedWalkXpTracker
            {
                HasXp = active,
                StreamStartPan = streamStartPan,
                StreamEndPan = streamEndPan,
                StageTransform = _battleStage != null ? _battleStage.transform : _battleScreen.transform,
                Payload = payload
            };
            if (!active) return tr;

            tr.StartFrac = ComputeXpBarFraction(payload.XpBefore, payload.LevelBefore);
            tr.TargetFrac = payload.Outcome.LeveledUp ? 1.0f : payload.FinalXpFrac;
            tr.TotalParticles = payload.Outcome.LeveledUp ? 44 : 36;
            if (_xpBarFillImage != null) _xpBarFillImage.fillAmount = tr.StartFrac;

            // Show "+<N> xp" right over the gravestone as Lex starts walking toward it (Gravestone.luc mXPStr!)
            if (_gravestoneXpText != null)
            {
                SetRect(_gravestoneXpText.rectTransform, new Vector2(0.68f, 0.52f), new Vector2(0.94f, 0.72f));
                _gravestoneXpText.enabled = true;
                _gravestoneXpText.text = $"+{payload.Outcome.XpGained} xp";
                _gravestoneXpText.color = new Color(0.58f, 0.97f, 1f, 1f);
                _gravestoneXpText.transform.SetAsLastSibling();
            }
            return tr;
        }

        private void ScrollGravestoneWithPan(float pan)
        {
            if (_gravestoneImage != null && _gravestoneImage.enabled)
                SetRect(_gravestoneImage.rectTransform, new Vector2(0.74f - pan, 0.08f), new Vector2(0.88f - pan, 0.56f));
            if (_gravestoneGlowImage != null && _gravestoneGlowImage.enabled)
                SetRect(_gravestoneGlowImage.rectTransform, new Vector2(0.72f - pan, 0.05f), new Vector2(0.90f - pan, 0.24f));
            if (_gravestoneXpText != null && _gravestoneXpText.enabled)
                SetRect(_gravestoneXpText.rectTransform, new Vector2(0.68f - pan, 0.52f), new Vector2(0.94f - pan, 0.72f));
        }

        private IEnumerator TickJoinedWalkXpCoroutine(JoinedWalkXpTracker tr, float pan)
        {
            if (tr == null || !tr.HasXp) yield break;

            if (!tr.StreamFinished && pan >= tr.StreamStartPan)
            {
                if (!tr.StreamStarted)
                {
                    // Exact PopCap Gravestone.luc L281 (mX <= 300): ignite XP stream + XP bar glow + SOUND_XP_STREAM!
                    tr.StreamStarted = true;
                    if (_xpBarGlowImage != null)
                    {
                        _xpBarGlowImage.enabled = true;
                        _xpBarGlowImage.color = new Color(0.65f, 1f, 1f, 0.35f);
                    }
                    _audio.PlaySfx("XPGain4", 0.95f);
                }

                tr.StreamElapsed += Time.deltaTime;
                float xpU = Mathf.Clamp01((pan - tr.StreamStartPan) / Mathf.Max(0.05f, tr.StreamEndPan - tr.StreamStartPan));
                float fillU = Mathf.SmoothStep(0f, 1f, xpU);
                float curFill = Mathf.Lerp(tr.StartFrac, tr.TargetFrac, fillU);
                if (_xpBarFillImage != null) _xpBarFillImage.fillAmount = curFill;

                // Pulse official PopCap xpbar_glow rapidly over the LEVEL UP bar!
                if (_xpBarGlowImage != null)
                {
                    float pulse = 0.32f + 0.68f * Mathf.Abs(Mathf.Sin(tr.StreamElapsed * 16f));
                    _xpBarGlowImage.color = new Color(0.75f, 1f, 1f, pulse);
                }
                if (_gravestoneGlowImage != null && _gravestoneGlowImage.enabled)
                    _gravestoneGlowImage.color = new Color(0.60f, 0.96f, 1f, 0.45f + 0.40f * Mathf.Abs(Mathf.Sin(tr.StreamElapsed * 10f)));

                // Count down "+N xp" -> "+0 xp" riding live above the scrolling gravestone!
                if (_gravestoneXpText != null && _gravestoneXpText.enabled)
                {
                    int remXp = Mathf.Max(0, Mathf.RoundToInt(Mathf.Lerp(tr.Payload.Outcome.XpGained, 0f, xpU)));
                    _gravestoneXpText.text = $"+{remXp} xp";
                    float txtAlpha = xpU < 0.78f ? 1f : Mathf.Lerp(1f, 0f, (xpU - 0.78f) / 0.22f);
                    _gravestoneXpText.color = new Color(0.65f, 0.98f, 1f, txtAlpha);
                }

                // Emit twinkling cyan XP sparkles LIVE from the MOVING gravestone's current position -> live XP bar edge!
                int desiredSpawned = Mathf.FloorToInt(xpU * tr.TotalParticles);
                if (desiredSpawned > tr.SpawnedParticles && tr.StageTransform != null)
                {
                    Vector3 liveGraveWorld = _gravestoneImage != null ? _gravestoneImage.rectTransform.position : Vector3.zero;
                    Vector2 liveStartLocal = (Vector2)tr.StageTransform.InverseTransformPoint(liveGraveWorld) + new Vector2(0f, 18f);
                    liveStartLocal.x = Mathf.Max(liveStartLocal.x, -440f);
                    while (tr.SpawnedParticles < desiredSpawned)
                    {
                        tr.SpawnedParticles++;
                        Vector3 barTargetWorld = GetXpBarLiveFillWorldPos(curFill);
                        Vector2 endLocal = (Vector2)tr.StageTransform.InverseTransformPoint(barTargetWorld);
                        Vector2 jitterStart = liveStartLocal + new Vector2(Random.Range(-18f, 18f), Random.Range(-10f, 20f));
                        StartCoroutine(FlySingleXpParticleCoroutine(tr.StageTransform, jitterStart, endLocal, tr.SpawnedParticles % 3 == 0));
                    }
                }

                if (xpU >= 1.0f)
                {
                    tr.StreamFinished = true;
                    if (_xpBarFillImage != null) _xpBarFillImage.fillAmount = tr.TargetFrac;
                    if (_gravestoneXpText != null) _gravestoneXpText.enabled = false;
                    if (_gravestoneGlowImage != null && _gravestoneGlowImage.enabled)
                        _gravestoneGlowImage.color = new Color(1f, 0.94f, 0.55f, 0.45f);

                    // EXACT POPCAP BATTLEENGINE.LUC DoLevelUp -> OnLevelUpComplete:
                    // Pause the walk & arena scroll right where it is when XP bar hits 100%, run full LevelupEffect,
                    // then resume Lex walking smoothly to finish arriving at the next enemy!
                    if (tr.Payload.Outcome.LeveledUp && !tr.LevelUpTriggered)
                    {
                        tr.LevelUpTriggered = true;
                        float tailT = 0f, tailDur = 0.24f;
                        while (tailT < tailDur)
                        {
                            tailT += Time.deltaTime;
                            if (_xpBarGlowImage != null)
                            {
                                float a = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(tailT * 22f));
                                _xpBarGlowImage.color = new Color(0.78f, 1f, 1f, a);
                            }
                            yield return null;
                        }
                        yield return StartCoroutine(PlayFullPopCapLevelUpCoroutine(tr.Payload.Outcome, tr.Payload.FinalXpFrac));
                        // OnLevelUpComplete: resume Lex's inchworm walk to finish panning into the next encounter!
                        if (_lexAnim != null) _lexAnim.PlayLoop(GetLexWalkClip(), 25f);
                    }
                }
            }
            else if (tr.StreamFinished && !tr.Payload.Outcome.LeveledUp && _xpBarGlowImage != null && _xpBarGlowImage.enabled)
            {
                float tailU = Mathf.Clamp01((pan - tr.StreamEndPan) / Mathf.Max(0.05f, 1f - tr.StreamEndPan));
                _xpBarGlowImage.color = new Color(0.78f, 1f, 1f, Mathf.Lerp(0.85f, 0f, tailU));
                if (tailU >= 0.98f) _xpBarGlowImage.enabled = false;
            }
        }

        private void FinishJoinedWalkXp(JoinedWalkXpTracker tr)
        {
            if (tr != null && tr.HasXp)
            {
                if (_xpBarGlowImage != null) _xpBarGlowImage.enabled = false;
                if (_gravestoneXpText != null) _gravestoneXpText.enabled = false;
            }
            _isAnimatingXpBar = false;
            RefreshXpBar();
        }

        private float ComputeXpBarFraction(int xp, int level)
        {
            if (_db?.Constants?.xpLevels == null || _db.Constants.xpLevels.Length == 0) return 0f;
            int lvIdx = Mathf.Clamp(level - 1, 0, _db.Constants.xpLevels.Length - 1);
            int prevReq = lvIdx > 0 ? _db.Constants.xpLevels[lvIdx - 1] : 0;
            int nextReq = _db.Constants.xpLevels[lvIdx];
            return Mathf.Clamp01((xp - prevReq) / (float)Mathf.Max(1, nextReq - prevReq));
        }

        private int GetXpTargetForLevel(int level)
        {
            if (_db?.Constants?.xpLevels == null || _db.Constants.xpLevels.Length == 0) return 100;
            int lvIdx = Mathf.Clamp(level - 1, 0, _db.Constants.xpLevels.Length - 1);
            return _db.Constants.xpLevels[lvIdx];
        }

        private string GetRankNameForLevel(int level)
        {
            var ranks = _db?.Constants?.rankNames;
            if (ranks == null || ranks.Length == 0) return "Overlord Bookworm!";
            int idx = Mathf.Clamp(level - 1, 0, ranks.Length - 1);
            return ranks[idx];
        }

        private Vector3 GetXpBarLiveFillWorldPos(float fillFrac)
        {
            if (_xpBarEmptyRect == null) return Vector3.zero;
            Vector3[] corners = new Vector3[4];
            _xpBarEmptyRect.GetWorldCorners(corners);
            // corners: 0=BL, 1=TL, 2=TR, 3=BR
            Vector3 leftMid = (corners[0] + corners[1]) * 0.5f;
            Vector3 rightMid = (corners[2] + corners[3]) * 0.5f;
            return Vector3.Lerp(leftMid, rightMid, Mathf.Clamp(fillFrac, 0.06f, 0.96f));
        }

        private IEnumerator FlySingleXpParticleCoroutine(Transform stageTr, Vector2 startLocal, Vector2 endLocal, bool medium)
        {
            if (stageTr == null) yield break;
            string prefix = medium ? "Sliced/xp_sparkle_med_" : "Sliced/xp_sparkle_small_";
            var sp0 = _db.GetSprite($"{prefix}0") ?? _db.GetSprite("Sliced/sparkle_blue_0");
            if (sp0 == null) yield break;

            Color tint = medium ? new Color(0.65f, 0.98f, 1f, 1f) : new Color(0.88f, 1f, 1f, 1f);
            var go = CreatePanel("XpParticle", stageTr, tint, sp0);
            var img = go.GetComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            float sz = medium ? Random.Range(24f, 32f) : Random.Range(17f, 23f);
            rt.sizeDelta = new Vector2(sz, sz);
            rt.anchoredPosition = startLocal;

            // Graceful upward PopCap Gravestone.luc arc curving across the sky straight into the top-left LEVEL UP bar!
            float arcH = Random.Range(42f, 105f);
            float dur = Random.Range(0.36f, 0.50f);
            float t = 0f;
            int startCel = Random.Range(0, 14);
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                float ease = u * u * (3f - 2f * u);
                Vector2 pos = Vector2.Lerp(startLocal, endLocal, ease);
                pos.y += Mathf.Sin(u * Mathf.PI) * arcH;
                rt.anchoredPosition = pos;
                int cel = (startCel + Mathf.FloorToInt(t * 28f)) % 14;
                var sp = _db.GetSprite($"{prefix}{cel}");
                if (sp != null) img.sprite = sp;
                float sc = Mathf.Lerp(0.85f, 1.25f, Mathf.Sin(u * Mathf.PI));
                rt.localScale = new Vector3(sc, sc, 1f);
                yield return null;
            }

            // Arrival splash pop right off the top-left XP bar (Gravestone.luc UpdateXPParticles DegToRad(270 ± 45)!)
            float splashAngle = Random.Range(225f, 315f) * Mathf.Deg2Rad;
            float speed = Random.Range(35f, 80f);
            Vector2 vel = new Vector2(Mathf.Cos(splashAngle) * speed, -Mathf.Sin(splashAngle) * speed * 0.55f);
            float st = 0f, sDur = 0.22f;
            while (st < sDur)
            {
                st += Time.deltaTime;
                float su = Mathf.Clamp01(st / sDur);
                rt.anchoredPosition = endLocal + vel * st + new Vector2(0f, -90f * st * st);
                img.color = new Color(tint.r, tint.g, tint.b, 1f - su);
                float sc = Mathf.Lerp(1.1f, 0.25f, su);
                rt.localScale = new Vector3(sc, sc, 1f);
                yield return null;
            }
            Destroy(go);
        }

        private IEnumerator AnimateDroppedPotionToPedestalCoroutine(PotionType type)
        {
            string spPath = type == PotionType.Health ? "Sliced/potion_health"
                : (type == PotionType.Attack ? "Sliced/potion_attack" : "Sliced/potion_purify");
            var sp = _db.GetSprite(spPath);
            Transform stageTr = _battleStage != null ? _battleStage.transform : _battleScreen.transform;
            if (sp == null || stageTr == null) yield break;

            Vector3 graveWorld = _gravestoneImage != null ? _gravestoneImage.rectTransform.position : Vector3.zero;
            Vector2 startLocal = (Vector2)stageTr.InverseTransformPoint(graveWorld) + new Vector2(-10f, 14f);
            int idx = Mathf.Clamp((int)type, 0, _potionBottleImages.Length - 1);
            Vector3 targetWorld = _potionBottleImages[idx] != null
                ? _potionBottleImages[idx].rectTransform.position
                : (_lexSpriteImage != null ? _lexSpriteImage.rectTransform.position : Vector3.zero);
            Vector2 endLocal = (Vector2)stageTr.InverseTransformPoint(targetWorld);

            var go = CreatePanel("DroppedPotionBottle", stageTr, Color.white, sp);
            var img = go.GetComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(54f, 54f);
            rt.anchoredPosition = startLocal;

            // Phase 1: Bounce twice out of the gravestone on the scrolling arena floor (Gravestone.luc UpdatePotions!)
            float bt = 0f, bDur = 0.52f;
            Vector2 lastGraveLocal = (Vector2)stageTr.InverseTransformPoint(graveWorld);
            Vector2 scrollAccum = Vector2.zero;
            Vector2 bounceEndOffset = new Vector2(-58f, -18f);
            while (bt < bDur)
            {
                bt += Time.deltaTime;
                float u = Mathf.Clamp01(bt / bDur);
                if (_gravestoneImage != null && _gravestoneImage.enabled)
                {
                    Vector2 curGraveLocal = (Vector2)stageTr.InverseTransformPoint(_gravestoneImage.rectTransform.position);
                    scrollAccum.x += curGraveLocal.x - lastGraveLocal.x;
                    lastGraveLocal = curGraveLocal;
                }
                Vector2 p = startLocal + Vector2.Lerp(Vector2.zero, bounceEndOffset, u) + scrollAccum;
                float bounceH = u < 0.62f
                    ? Mathf.Sin((u / 0.62f) * Mathf.PI) * 58f
                    : Mathf.Sin(((u - 0.62f) / 0.38f) * Mathf.PI) * 26f;
                p.y += bounceH;
                rt.anchoredPosition = p;
                rt.localEulerAngles = new Vector3(0f, 0f, Mathf.Sin(u * Mathf.PI * 3f) * 16f);
                yield return null;
            }
            Vector2 bounceEnd = startLocal + bounceEndOffset + scrollAccum;

            // Phase 2: Fly smoothly from arena floor straight onto Lex's matching silver potion pedestal!
            float ft = 0f, fDur = 0.48f;
            while (ft < fDur)
            {
                ft += Time.deltaTime;
                float u = Mathf.Clamp01(ft / fDur);
                float ease = u * u * (3f - 2f * u);
                Vector2 p = Vector2.Lerp(bounceEnd, endLocal, ease);
                p.y += Mathf.Sin(u * Mathf.PI) * 48f;
                rt.anchoredPosition = p;
                rt.localEulerAngles = Vector3.zero;
                float sc = Mathf.Lerp(1.05f, 0.88f, u);
                rt.localScale = new Vector3(sc, sc, 1f);
                yield return null;
            }
            Destroy(go);

            _audio.PlaySfx("potionpickup", 0.95f);
            StartCoroutine(SpawnSparkleBurst(targetWorld, 8, "blue"));
            StartCoroutine(PlayFloatingDamage(targetWorld + new Vector3(0f, 24f, 0f), $"+1 {type} Potion!", new Color(0.45f, 1f, 0.65f)));
            if (_hpPotionCountText != null) _hpPotionCountText.text = _lex.HealthPotions.ToString();
            if (_atkPotionCountText != null) _atkPotionCountText.text = _lex.AttackPotions.ToString();
            if (_purPotionCountText != null) _purPotionCountText.text = _lex.PurifyPotions.ToString();
            if (!_isAnimatingXpBar) RefreshBattleUI();
        }

        private IEnumerator PlayFullPopCapLevelUpCoroutine(TurnOutcome outcome, float overflowFrac)
        {
            if (_levelUpOverlay == null) yield break;
            _levelUpDismissed = false;
            _levelUpCanDismiss = false;
            _levelUpAwardColor = outcome.LevelUpStatIndex == 0
                ? new Color(1f, 0.38f, 0.38f, 1f)   // Health = ruby red
                : (outcome.LevelUpStatIndex == 1
                    ? new Color(1f, 0.82f, 0.25f, 1f) // Attack = radiant gold
                    : new Color(0.38f, 0.84f, 1f, 1f)); // Defense = azure shield

            // Configure banner text, rank name, stat icon, and Next Level XP matching PopCap LevelupEffect.luc!
            string rankName = GetRankNameForLevel(_lex.Level);
            int nextXpReq = GetXpTargetForLevel(_lex.Level);
            int xpRemaining = Mathf.Max(0, nextXpReq - _lex.XP);
            string statBonusLabel = outcome.LevelUpStatIndex == 0
                ? "Health Increased! (+1 Heart)"
                : (outcome.LevelUpStatIndex == 1 ? "Attack Increased! (+12.5%)" : "Defense Increased! (+10%)");
            string statIconPath = outcome.LevelUpStatIndex == 0
                ? "Sliced/levelup_icon_hp"
                : (outcome.LevelUpStatIndex == 1 ? "Sliced/levelup_icon_atk" : "Sliced/levelup_icon_def");

            if (_levelUpRankText != null) _levelUpRankText.text = $"Level {_lex.Level}: {rankName}";
            if (_levelUpDetailText != null) _levelUpDetailText.text = statBonusLabel;
            if (_levelUpNextXpText != null) _levelUpNextXpText.text = $"Next Level: {xpRemaining:N0} XP";
            if (_levelUpStatIconImage != null)
            {
                _levelUpStatIconImage.sprite = _db.GetSprite(statIconPath);
                _levelUpStatIconImage.enabled = true;
            }
            // Authentic PopCap LevelupEffect.luc:DrawParticles — rising trophy rim particles use exact cel `mAwardCel` (Heart / Fist / Shield)!
            var risingParticleSp = _db.GetSprite($"Sliced/levelup_trophy_particle_{Mathf.Clamp(outcome.LevelUpStatIndex, 0, 2)}")
                ?? _db.GetSprite("LevelUp/LevelUp_SparkleSmall");
            for (int i = 0; i < _levelUpSparkles.Length; i++)
            {
                if (_levelUpSparkles[i] == null) continue;
                var spImg = _levelUpSparkles[i].GetComponent<Image>();
                if (spImg != null && risingParticleSp != null)
                {
                    spImg.sprite = risingParticleSp;
                    spImg.color = Color.white;
                }
            }
            if (_levelUpTapPromptText != null) _levelUpTapPromptText.enabled = false;

            // Reset overlay elements for Phase A (UpdateXPZoom)
            if (_levelUpBgDimImage != null) _levelUpBgDimImage.color = new Color(0f, 0f, 0f, 0f);
            if (_levelUpTrophyGroup != null) _levelUpTrophyGroup.alpha = 0f;
            if (_levelUpWhiteFlashImage != null)
            {
                _levelUpWhiteFlashImage.enabled = false;
                _levelUpWhiteFlashImage.color = new Color(1f, 1f, 1f, 0f);
            }
            ClearLevelUpDynamicParticles();

            _levelUpOverlay.SetActive(true);
            _levelUpOverlay.transform.SetAsLastSibling();

            // Lex plays levelupgiggle ("victory") while XP Bar Full zooms out of the top-left bar to center screen!
            if (_lexAnim != null) _lexAnim.PlayLoop("victory", 12f);
            _audio.PlaySfx("lex_levelup", 1.0f);
            _audio.PlaySfx("crowdcheer", 0.88f);
            _audio.PlaySfx("firework1", 0.90f);

            // PHASE A: PopCap UpdateXPZoom ("LEVEL UP BAR FULL!" zooms from top-left XP bar -> screen center + white flash!)
            if (_levelUpXpZoomImage != null && _levelUpFrame43Rect != null)
            {
                _levelUpXpZoomImage.enabled = true;
                _levelUpXpZoomImage.color = Color.white;
                if (_levelUpXpZoomWhiteImage != null)
                {
                    _levelUpXpZoomWhiteImage.enabled = true;
                    _levelUpXpZoomWhiteImage.color = new Color(1f, 1f, 1f, 0f);
                }

                Vector2 startPos = new Vector2(-240f, 260f);
                if (_xpBarEmptyRect != null)
                {
                    Vector3 barCenterWorld = GetXpBarLiveFillWorldPos(0.5f);
                    startPos = (Vector2)_levelUpFrame43Rect.InverseTransformPoint(barCenterWorld);
                }
                Vector2 centerPos = new Vector2(0f, 22f);
                var zRt = _levelUpXpZoomImage.rectTransform;
                zRt.anchoredPosition = startPos;
                zRt.localScale = new Vector3(0.28f, 0.28f, 1f);

                float zDur = 0.62f;
                float zt = 0f;
                while (zt < zDur)
                {
                    zt += Time.deltaTime;
                    float u = Mathf.Clamp01(zt / zDur);
                    float ease = 1f - Mathf.Pow(1f - u, 3f);
                    zRt.anchoredPosition = Vector2.Lerp(startPos, centerPos, ease);
                    float sc = Mathf.Lerp(0.28f, 1.06f, ease);
                    zRt.localScale = new Vector3(sc, sc, 1f);
                    if (_levelUpBgDimImage != null)
                        _levelUpBgDimImage.color = new Color(0f, 0f, 0f, Mathf.Lerp(0f, 0.74f, u));
                    yield return null;
                }

                // Hold briefly at center while xpbar_effect_white flashes bright white -> reveals Trophy!
                float holdDur = 0.42f;
                float ht = 0f;
                while (ht < holdDur)
                {
                    ht += Time.deltaTime;
                    float hu = Mathf.Clamp01(ht / holdDur);
                    float bounce = 1.06f - 0.06f * hu;
                    zRt.localScale = new Vector3(bounce, bounce, 1f);
                    if (_levelUpXpZoomWhiteImage != null)
                        _levelUpXpZoomWhiteImage.color = new Color(1f, 1f, 1f, Mathf.Clamp01(hu * 1.4f));
                    if (_levelUpWhiteFlashImage != null && hu > 0.62f)
                    {
                        _levelUpWhiteFlashImage.enabled = true;
                        float fu = (hu - 0.62f) / 0.38f;
                        _levelUpWhiteFlashImage.color = new Color(1f, 1f, 1f, fu * 0.85f);
                    }
                    yield return null;
                }

                _levelUpXpZoomImage.enabled = false;
                if (_levelUpXpZoomWhiteImage != null) _levelUpXpZoomWhiteImage.enabled = false;
            }

            // PHASE B: PopCap DrawTrophy + 24 Radial Stars + Fireworks + Falling Confetti!
            if (_levelUpTrophyGroup != null) _levelUpTrophyGroup.alpha = 1f;
            if (_levelUpBgDimImage != null) _levelUpBgDimImage.color = new Color(0f, 0f, 0f, 0.75f);
            if (_xpBarGlowImage != null) _xpBarGlowImage.enabled = false;

            // Launch authentic PopCap 24-star 360-degree radial ring (`Sliced/levelup_star_0..12`), fireworks & falling confetti!
            StartCoroutine(SpawnLevelUpRadialStarsCoroutine());
            StartCoroutine(SpawnLevelUpFireworkBurstCoroutine(new Vector2(-210f, 155f), 0.10f));
            StartCoroutine(SpawnLevelUpFireworkBurstCoroutine(new Vector2(215f, 145f), 0.42f));
            StartCoroutine(SpawnLevelUpFireworkBurstCoroutine(new Vector2(0f, 205f), 0.82f));
            StartCoroutine(SpawnLevelUpConfettiCoroutine(28));

            // Fade white transition flash away cleanly over 0.30s
            if (_levelUpWhiteFlashImage != null)
            {
                float ft = 0f, fDur = 0.28f;
                while (ft < fDur)
                {
                    ft += Time.deltaTime;
                    _levelUpWhiteFlashImage.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.85f, 0f, Mathf.Clamp01(ft / fDur)));
                    yield return null;
                }
                _levelUpWhiteFlashImage.enabled = false;
            }

            // Show tap prompt after 0.65s; wait for player tap OR auto-continue at 2.65s!
            float waitT = 0f;
            float autoDur = 2.65f;
            while (waitT < autoDur && !_levelUpDismissed)
            {
                waitT += Time.deltaTime;
                if (waitT >= 0.60f && !_levelUpCanDismiss)
                {
                    _levelUpCanDismiss = true;
                    if (_levelUpTapPromptText != null) _levelUpTapPromptText.enabled = true;
                }
                yield return null;
            }

            // PHASE C: PopCap mAwardIsMoving — Detach Stat Award Icon & fly it straight into Lex with blue sparkle trail!
            Vector3 iconStartWorld = _levelUpStatIconImage != null ? _levelUpStatIconImage.rectTransform.position : Vector3.zero;
            if (_levelUpStatIconImage != null) _levelUpStatIconImage.enabled = false;
            var flyRoutine = StartCoroutine(FlyLevelUpAwardIconToLexCoroutine(statIconPath, iconStartWorld));

            // Smoothly fade trophy & dim overlay while the award icon flies to Lex!
            float outT = 0f, outDur = 0.32f;
            while (outT < outDur)
            {
                outT += Time.deltaTime;
                float u = Mathf.Clamp01(outT / outDur);
                if (_levelUpTrophyGroup != null) _levelUpTrophyGroup.alpha = 1f - u;
                if (_levelUpBgDimImage != null) _levelUpBgDimImage.color = new Color(0f, 0f, 0f, Mathf.Lerp(0.75f, 0f, u));
                yield return null;
            }

            ClearLevelUpDynamicParticles();
            _levelUpOverlay.SetActive(false);
            yield return flyRoutine;

            // Update Lex's hearts & stats immediately as the award icon bursts into Lex!
            UpdateHeartRow(_lexHearts, _lex.CurrentHealth, _lex.MaxHealth);
            if (_lexAnim != null) _lexAnim.PlayLoop(GetLexIdleClip(), 8f);

            // PopCap Lex.luc:LevelUpComplete — reset top-left XP bar 100% -> 0% and smoothly fill any overflow XP!
            if (_xpBarFillImage != null)
            {
                _xpBarFillImage.fillAmount = 0f;
                if (overflowFrac > 0.005f)
                {
                    if (_xpBarGlowImage != null) _xpBarGlowImage.enabled = true;
                    float ovT = 0f, ovDur = 0.45f;
                    while (ovT < ovDur)
                    {
                        ovT += Time.deltaTime;
                        float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(ovT / ovDur));
                        _xpBarFillImage.fillAmount = Mathf.Lerp(0f, overflowFrac, u);
                        if (_xpBarGlowImage != null)
                            _xpBarGlowImage.color = new Color(0.75f, 1f, 1f, Mathf.Sin(u * Mathf.PI) * 0.90f);
                        yield return null;
                    }
                    _xpBarFillImage.fillAmount = overflowFrac;
                    if (_xpBarGlowImage != null) _xpBarGlowImage.enabled = false;
                }
            }
        }

        private void ClearLevelUpDynamicParticles()
        {
            if (_levelUpParticlesRoot == null) return;
            for (int i = _levelUpParticlesRoot.childCount - 1; i >= 0; i--)
                Destroy(_levelUpParticlesRoot.GetChild(i).gameObject);
        }

        private IEnumerator SpawnLevelUpRadialStarsCoroutine()
        {
            if (_levelUpParticlesRoot == null) yield break;
            const int numStars = 24;
            for (int i = 0; i < numStars; i++)
            {
                float angleDeg = i * (360f / numStars);
                StartCoroutine(AnimateSingleLevelUpStarCoroutine(angleDeg));
            }
            yield break;
        }

        private IEnumerator AnimateSingleLevelUpStarCoroutine(float angleDeg)
        {
            if (_levelUpParticlesRoot == null) yield break;
            var sp0 = _db.GetSprite("Sliced/levelup_star_0") ?? _db.GetSprite("Root/star_yellow");
            if (sp0 == null) yield break;

            var go = CreatePanel("LUStar", _levelUpParticlesRoot, Color.white, sp0);
            var img = go.GetComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(46f, 46f);
            rt.anchoredPosition = new Vector2(0f, 10f);

            float rad = angleDeg * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            float speed = 310f;
            float dur = 1.05f;
            float t = 0f;
            while (t < dur && go != null)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                float dist = speed * t * (1f - 0.25f * u);
                rt.anchoredPosition = new Vector2(0f, 10f) + dir * dist;
                rt.Rotate(0f, 0f, 180f * Time.deltaTime);
                int cel = Mathf.Clamp(Mathf.FloorToInt(u * 13f), 0, 12);
                var sp = _db.GetSprite($"Sliced/levelup_star_{cel}");
                if (sp != null) img.sprite = sp;
                img.color = new Color(1f, 0.96f, 0.65f, u < 0.7f ? 1f : Mathf.Lerp(1f, 0f, (u - 0.7f) / 0.3f));
                yield return null;
            }
            if (go != null) Destroy(go);
        }

        private IEnumerator SpawnLevelUpFireworkBurstCoroutine(Vector2 originLocal, float delay)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            if (_levelUpParticlesRoot == null || _levelUpOverlay == null || !_levelUpOverlay.activeSelf) yield break;

            _audio.PlaySfx("firework2", 0.80f);
            Color[] palette =
            {
                new Color(1f, 0.92f, 0.28f),
                new Color(0.35f, 0.95f, 1f),
                new Color(1f, 0.42f, 0.82f),
                new Color(0.45f, 1f, 0.45f),
                new Color(1f, 0.62f, 0.22f)
            };
            Color tint = palette[Random.Range(0, palette.Length)];
            var sp = _db.GetSprite("LevelUp/LevelUp_SparkleSmall") ?? _db.GetSprite("Sliced/sparkle_blue_0");
            if (sp == null) yield break;

            const int rays = 14;
            for (int i = 0; i < rays; i++)
                StartCoroutine(AnimateFireworkSparkCoroutine(originLocal, i * (360f / rays) + Random.Range(-8f, 8f), sp, tint));
        }

        private IEnumerator AnimateFireworkSparkCoroutine(Vector2 origin, float angleDeg, Sprite sp, Color tint)
        {
            if (_levelUpParticlesRoot == null) yield break;
            var go = CreatePanel("LUFireworkSpark", _levelUpParticlesRoot, tint, sp);
            var img = go.GetComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(20f, 20f);
            rt.anchoredPosition = origin;

            float rad = angleDeg * Mathf.Deg2Rad;
            float spd = Random.Range(110f, 195f);
            Vector2 vel = new Vector2(Mathf.Cos(rad) * spd, Mathf.Sin(rad) * spd);
            float dur = Random.Range(0.55f, 0.85f);
            float t = 0f;
            while (t < dur && go != null)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                rt.anchoredPosition = origin + vel * (t * (1f - 0.35f * u)) + new Vector2(0f, -95f * t * t);
                float sc = Mathf.Lerp(1.25f, 0.30f, u);
                rt.localScale = new Vector3(sc, sc, 1f);
                img.color = new Color(tint.r, tint.g, tint.b, 1f - u * u);
                yield return null;
            }
            if (go != null) Destroy(go);
        }

        private IEnumerator SpawnLevelUpConfettiCoroutine(int count)
        {
            if (_levelUpParticlesRoot == null) yield break;
            Color[] colors =
            {
                new Color(1f, 0.88f, 0.22f),
                new Color(0.32f, 0.92f, 1f),
                new Color(1f, 0.38f, 0.48f),
                new Color(0.45f, 1f, 0.45f),
                new Color(0.95f, 0.52f, 1f)
            };
            var sp = _db.GetSprite("LevelUp/LevelUp_SparkleSmall");
            if (sp == null) yield break;

            for (int i = 0; i < count; i++)
                StartCoroutine(AnimateSingleConfettiCoroutine(sp, colors[i % colors.Length], Random.Range(0f, 0.9f)));
            yield break;
        }

        private IEnumerator AnimateSingleConfettiCoroutine(Sprite sp, Color tint, float delay)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            if (_levelUpParticlesRoot == null || _levelUpOverlay == null || !_levelUpOverlay.activeSelf) yield break;

            var go = CreatePanel("LUConfetti", _levelUpParticlesRoot, tint, sp);
            var img = go.GetComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            float sz = Random.Range(14f, 22f);
            rt.sizeDelta = new Vector2(sz, sz);

            float startX = Random.Range(-360f, 360f);
            float fallSpeed = Random.Range(140f, 240f);
            float swayFreq = Random.Range(2.5f, 5.5f);
            float swayAmp = Random.Range(14f, 32f);
            float dur = Random.Range(1.6f, 2.5f);
            float t = 0f;
            while (t < dur && go != null)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                float x = startX + Mathf.Sin(t * swayFreq) * swayAmp;
                float y = 310f - fallSpeed * t;
                rt.anchoredPosition = new Vector2(x, y);
                rt.Rotate(0f, 0f, 260f * Time.deltaTime);
                img.color = new Color(tint.r, tint.g, tint.b, u < 0.75f ? 0.95f : Mathf.Lerp(0.95f, 0f, (u - 0.75f) / 0.25f));
                yield return null;
            }
            if (go != null) Destroy(go);
        }

        private IEnumerator FlyLevelUpAwardIconToLexCoroutine(string iconSpritePath, Vector3 startWorld)
        {
            var sp = _db.GetSprite(iconSpritePath);
            Transform stageTr = _battleStage != null ? _battleStage.transform : _battleScreen.transform;
            if (sp == null || stageTr == null) yield break;

            Vector3 lexWorld = _lexSpriteImage != null ? _lexSpriteImage.rectTransform.position : Vector3.zero;
            Vector2 startLocal = (Vector2)stageTr.InverseTransformPoint(startWorld);
            Vector2 endLocal = (Vector2)stageTr.InverseTransformPoint(lexWorld) + new Vector2(0f, 18f);

            var go = CreatePanel("FlyingLevelAwardIcon", stageTr, Color.white, sp);
            var img = go.GetComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(50f, 44f);
            rt.anchoredPosition = startLocal;

            float dur = 0.56f;
            float t = 0f;
            int trailTick = 0;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                float ease = u * u * (3f - 2f * u);
                Vector2 pos = Vector2.Lerp(startLocal, endLocal, ease);
                pos.y += Mathf.Sin(u * Mathf.PI) * 52f;
                rt.anchoredPosition = pos;
                float sc = Mathf.Lerp(1.25f, 0.90f, u);
                rt.localScale = new Vector3(sc, sc, 1f);
                int desiredTick = Mathf.FloorToInt(u * 10f);
                if (desiredTick > trailTick)
                {
                    trailTick = desiredTick;
                    StartCoroutine(SpawnSparkleBurst(rt.position, 2, "blue"));
                }
                yield return null;
            }
            Destroy(go);

            _audio.PlaySfx("heal2", 0.95f);
            _audio.PlaySfx("chaching", 0.85f);
            StartCoroutine(SpawnSparkleBurst(lexWorld, 12, "blue"));
            StartCoroutine(PlayFloatingDamage(lexWorld + new Vector3(0f, 44f, 0f), $"LEVEL {_lex.Level}!", new Color(1f, 0.95f, 0.30f)));
        }

        private IEnumerator AnimateLexEndChapterWalkCoroutine(GravestoneXpWalkPayload xpPayload = default, bool showChapterAltar = false, int altarBookIdx = 0, int altarChIdx = 0)
        {
            if (_zoomProgressCard != null) _zoomProgressCard.SetActive(false);
            var xpTracker = BeginJoinedWalkXp(xpPayload, streamStartPan: 0.14f, streamEndPan: 0.78f);
            if (_lexAnim != null) _lexAnim.PlayLoop(GetLexWalkClip(), 25f);
            _lexAnimX = 0f;
            _lexAnimY = 0f;

            // Authentic PopCap BattleEngine.luc (protos 88-90) Stone Treasure Altar + altar_glow1..3 + altarfire.pam + bubbled Treasure!
            bool altarActive = showChapterAltar && _endAltarRoot != null;
            var fireFrames = altarActive ? _db.GetSlicedSheetFrames("altarfire", 16) : null;
            if (altarActive)
            {
                int trIdx = altarBookIdx * 10 + altarChIdx;
                if (_endAltarTreasureImg != null)
                {
                    _endAltarTreasureImg.sprite = _db.GetTreasureSprite(trIdx);
                    _endAltarTreasureImg.enabled = _endAltarTreasureImg.sprite != null;
                }
                _endAltarRoot.gameObject.SetActive(true);
                SetRect(_endAltarRoot, new Vector2(1.56f, 0.06f), new Vector2(1.98f, 0.88f));
            }

            float dur = (xpTracker.HasXp || altarActive) ? 2.05f : 1.15f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                float pan = Mathf.SmoothStep(0f, 1f, u);
                if (_arenaBgImage != null && _arenaBgImage2 != null)
                {
                    SetRect(_arenaBgImage.rectTransform, new Vector2(-pan, 0f), new Vector2(1f - pan, 1f));
                    SetRect(_arenaBgImage2.rectTransform, new Vector2(1f - pan, 0f), new Vector2(2f - pan, 1f));
                }
                ScrollGravestoneWithPan(pan);
                if (altarActive)
                    UpdateEndChapterAltarVisuals(pan, t, fireFrames);
                yield return StartCoroutine(TickJoinedWalkXpCoroutine(xpTracker, pan));
                yield return null;
            }

            FinishJoinedWalkXp(xpTracker);
            if (_arenaBgImage != null) SetRect(_arenaBgImage.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f));
            if (_arenaBgImage2 != null) SetRect(_arenaBgImage2.rectTransform, new Vector2(1f, 0f), new Vector2(2f, 1f));
            HideAndResetGravestone();

            if (altarActive)
            {
                // Lex arrives before the gleaming Stone Treasure Altar -> celebrates + radiant white flash into "NEW TREASURE!"
                if (_lexAnim != null) _lexAnim.PlayLoop("victory", 12f);
                _audio.PlaySfx("newtreasure", 0.90f);
                float hold = 0f;
                float holdDur = 0.72f;
                while (hold < holdDur)
                {
                    hold += Time.deltaTime;
                    UpdateEndChapterAltarVisuals(1f, t + hold, fireFrames);
                    if (_endAltarWhiteFlash != null && hold >= 0.40f)
                    {
                        _endAltarWhiteFlash.enabled = true;
                        float wu = Mathf.Clamp01((hold - 0.40f) / 0.32f);
                        _endAltarWhiteFlash.color = new Color(1f, 1f, 1f, Mathf.Sin(wu * Mathf.PI) * 0.85f);
                    }
                    yield return null;
                }
                if (_endAltarWhiteFlash != null) _endAltarWhiteFlash.enabled = false;
            }

            if (_lexAnim != null) _lexAnim.PlayLoop(GetLexIdleClip(), 8f);
        }

        private void UpdateEndChapterAltarVisuals(float pan, float time, Sprite[] fireFrames)
        {
            if (_endAltarRoot == null) return;
            float xOff = 1.0f - pan;
            SetRect(_endAltarRoot, new Vector2(0.56f + xOff, 0.06f), new Vector2(0.98f + xOff, 0.88f));

            // 3 layered pulsing spotlight beams (BattleEngine.luc mAltarLights IMAGE_ALTAR_GLOW1/2/3!)
            for (int g = 0; g < 3; g++)
            {
                if (_endAltarGlows[g] == null) continue;
                float a = 0.42f + 0.46f * (0.5f + 0.5f * Mathf.Sin(time * (3.2f + g * 1.4f) + g * 2.1f));
                _endAltarGlows[g].color = new Color(1f, 0.96f, 0.72f, a);
            }
            // Flickering altarfire.pam torch flames
            if (_endAltarFireImg != null && fireFrames != null && fireFrames.Length > 0)
            {
                _endAltarFireImg.sprite = fireFrames[Mathf.FloorToInt(time * 14f) % fireFrames.Length];
                _endAltarFireImg.color = Color.white;
            }
            // Gently bobbing crystal-bubbled Chapter Treasure directly above the Stone Altar!
            if (_endAltarBubbleImg != null)
            {
                float bob = Mathf.Sin(time * 3.6f) * 0.032f;
                SetRect(_endAltarBubbleImg.rectTransform, new Vector2(0.32f, 0.42f + bob), new Vector2(0.68f, 0.82f + bob));
            }
        }

        private IEnumerator AnimateMiniMapAndArenaAdvanceCoroutine(int fromWave, int toWave, int totalWaves, CreatureData nextEnemy, GravestoneXpWalkPayload xpPayload = default)
        {
            int waves = Mathf.Clamp(totalWaves, 1, _miniMapWaveDots.Length);
            float xStart = waves <= 1 ? 0.12f : Mathf.Lerp(0.09f, 0.91f, Mathf.Clamp01(fromWave / (float)(waves - 1)));
            float xEnd = waves <= 1 ? 0.91f : Mathf.Lerp(0.09f, 0.91f, Mathf.Clamp01(toWave / (float)(waves - 1)));
            bool isBossNext = (toWave == waves - 1) || (nextEnemy != null && nextEnemy.isBoss);
            bool isCheckpoint = (toWave == waves / 2 && waves >= 3 && !isBossNext);

            // Mark previous wave dot as cleared (bright green) on top mini-map & keep arena 100% unobstructed!
            if (fromWave >= 0 && fromWave < _miniMapWaveDots.Length)
                _miniMapWaveDots[fromWave].color = new Color(0.30f, 1f, 0.42f);
            if (_zoomProgressCard != null) _zoomProgressCard.SetActive(false);

            var xpTracker = BeginJoinedWalkXp(xpPayload, streamStartPan: 0.16f, streamEndPan: 0.78f);

            // Authentic PopCap BattleEngine:SetupNextStage + Arena:StartPanning + Gravestone:UpdateArenaScrolling!
            // 1. Spawn next enemy off-screen to the right (+1.00 arena width) so it scrolls naturally into view!
            if (nextEnemy != null)
            {
                _battle.StartEncounter(nextEnemy);
                if (_enemyAnim != null)
                    _enemyAnim.LoadCharacter(nextEnemy.id, _db, _db.GetEnemySprite(nextEnemy), forceResetIdle: true);
                if (_enemySpriteImage != null)
                {
                    _enemySpriteImage.enabled = true;
                    _enemySpriteImage.color = Color.white;
                }
                _enemyAnimX = 1.00f;
                _enemyAnimY = 0f;
            }

            // 2. Start Lex's real 12-frame PopCap inchworm walk (or walksad in Book 3 Ch 6-7!) firmly grounded on floor!
            if (_lexAnim != null) _lexAnim.PlayLoop(GetLexWalkClip(), 25f);
            _lexAnimX = 0f;
            _lexAnimY = 0f;

            // 3. Smoothly pan the entire arena world (background + gravestone + live XP stream + incoming next enemy + top mini-map)!
            float dur = xpTracker.HasXp ? 2.05f : 1.65f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                // Smooth acceleration & settle matching Arena.luc UpdateScrolling
                float pan = Mathf.Clamp01(Mathf.SmoothStep(0f, 1f, u) * 0.35f + u * 0.65f);
                float curX = Mathf.Lerp(xStart, xEnd, pan);

                // Scroll dual arena backgrounds smoothly right-to-left
                if (_arenaBgImage != null && _arenaBgImage2 != null)
                {
                    SetRect(_arenaBgImage.rectTransform, new Vector2(-pan, 0f), new Vector2(1f - pan, 1f));
                    SetRect(_arenaBgImage2.rectTransform, new Vector2(1f - pan, 0f), new Vector2(2f - pan, 1f));
                }

                // Scroll defeated enemy's Gravestone + "+N xp" counter smoothly off-screen to the left past Lex!
                ScrollGravestoneWithPan(pan);

                // Scroll incoming next enemy smoothly into view from the right (+1.0 -> 0.0)!
                if (nextEnemy != null)
                    _enemyAnimX = 1.0f - pan;

                // Top Battle Mini-Map (inside ui_top.png) Lex medallion + golden progress bar!
                if (_miniMapLexPin != null)
                {
                    _miniMapLexPin.anchorMin = new Vector2(curX, 0.52f);
                    _miniMapLexPin.anchorMax = new Vector2(curX, 0.52f);
                    _miniMapLexPin.anchoredPosition = Vector2.zero;
                }
                SetProgressBarFill(_miniMapProgressFill, curX);

                // Live PopCap Gravestone:UpdateXPParticles + Lex:UpdateAnimatingXPBar + mid-walk DoLevelUp interrupt!
                yield return StartCoroutine(TickJoinedWalkXpCoroutine(xpTracker, pan));
                yield return null;
            }

            // 4. OnPanComplete: finalize XP bar, snap clean positions, hide off-screen gravestone, switch Lex back to idle/idlesad!
            FinishJoinedWalkXp(xpTracker);
            _lexAnimX = 0f;
            _lexAnimY = 0f;
            _enemyAnimX = 0f;
            _enemyAnimY = 0f;
            if (_arenaBgImage != null) SetRect(_arenaBgImage.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f));
            if (_arenaBgImage2 != null) SetRect(_arenaBgImage2.rectTransform, new Vector2(1f, 0f), new Vector2(2f, 1f));
            HideAndResetGravestone();
            if (_lexAnim != null) _lexAnim.PlayLoop(GetLexIdleClip(), 8f);

            // Play incoming creature's engage sound!
            if (nextEnemy != null)
            {
                string engageSfx = GetCreatureAttackSfx(nextEnemy, "");
                if (!string.IsNullOrEmpty(engageSfx)) _audio.PlaySfx(engageSfx, 0.65f);
            }

            // PopCap Milestone Sequences: FULL BOSS BATTLE SPOTLIGHT INTRO (BattleEngine.luc protos 93-95) or CHECKPOINT REACHED!
            if (isBossNext && nextEnemy != null)
            {
                yield return StartCoroutine(PlayPopCapBossBattleIntroCoroutine(nextEnemy));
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
            if (_isArenaMode)
            {
                _isArenaMode = false;
                ShowScreen(GameScreen.MainMenu);
                if (_hofOverlay != null) _hofOverlay.Open();
                return;
            }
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

        // ==================== IMAGE 4 STAR-ARC VFX, SIDE CURTAINS, TUTORIAL DIALOG & BEST WORDS SCROLL ====================

        private IEnumerator SpawnStarArcCoroutine(Vector2 localStart, Vector2 localEnd, bool bigAttack)
        {
            int countPerArc = bigAttack ? 9 : 7;
            Color cyanTint = new Color(0.85f, 0.98f, 1f, 1f);
            Color goldTint = new Color(1f, 0.86f, 0.35f, 1f);

            for (int i = 0; i < countPerArc; i++)
            {
                float frac = i / (float)Mathf.Max(1, countPerArc - 1);
                // Upper electric-cyan star arc (`sparkle_blue_0..5`) sweeping gracefully across the arena sky -> enemy!
                StartCoroutine(FlyArcStarCoroutine(localStart, localEnd, 72f + frac * 18f, 0.40f, i * 0.026f, "Sliced/sparkle_blue_", cyanTint, bigAttack ? 40f : 34f));
                // Lower warm golden star arc (`star_spin_0..5`) sweeping underneath -> enemy!
                StartCoroutine(FlyArcStarCoroutine(localStart, localEnd, -48f - frac * 14f, 0.42f, i * 0.028f + 0.012f, "Sliced/star_spin_", goldTint, bigAttack ? 32f : 26f));
            }
            yield break;
        }

        private IEnumerator FlyArcStarCoroutine(Vector2 localStart, Vector2 localEnd, float arcHeight, float dur, float delay, string spritePrefix, Color tint, float size)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            Transform stageTr = _battleStage != null ? _battleStage.transform : _battleScreen.transform;
            if (stageTr == null) yield break;

            var go = CreatePanel("ArcStar", stageTr, tint, _db.GetSprite($"{spritePrefix}0"));
            var img = go.GetComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = localStart;

            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                Vector2 pos = Vector2.Lerp(localStart, localEnd, u);
                pos.y += Mathf.Sin(u * Mathf.PI) * arcHeight;
                rt.anchoredPosition = pos;
                rt.Rotate(0f, 0f, 420f * Time.deltaTime);
                int f = Mathf.FloorToInt(t * 22f) % 6;
                var sp = _db.GetSprite($"{spritePrefix}{f}");
                if (sp != null) img.sprite = sp;
                float alpha = u < 0.80f ? 1f : Mathf.Lerp(1f, 0f, (u - 0.80f) / 0.20f);
                float sc = Mathf.Lerp(0.85f, 1.32f, Mathf.Sin(u * Mathf.PI));
                rt.localScale = new Vector3(sc, sc, 1f);
                img.color = new Color(tint.r, tint.g, tint.b, alpha);
                yield return null;
            }
            Destroy(go);
        }

        private IEnumerator PlayCassandraTutorialDialogCoroutine()
        {
            if (_storyDialog == null) yield break;
            var seq = new StoryDialogSequence
            {
                id = "TUT_CASSANDRA_WAVE1",
                title = "CASSANDRA",
                lines = new[]
                {
                    new StoryDialogLine
                    {
                        portrait = "portrait_cass_happy",
                        side = "right",
                        text = "Wow! Good job! It's me, Cassandra!"
                    },
                    new StoryDialogLine
                    {
                        portrait = "portrait_cass_worried",
                        side = "right",
                        text = "I am being held far away in a locked chamber. Please find me!"
                    }
                }
            };
            yield return StartCoroutine(_storyDialog.PlayCustomSequenceCoroutine(seq));
        }

        private IEnumerator AnimateTutorialScrollToWave2Coroutine(int fromWave, int toWave, int totalWaves, CreatureData nextEnemy, GravestoneXpWalkPayload xpPayload = default)
        {
            int waves = Mathf.Clamp(totalWaves, 1, _miniMapWaveDots.Length);
            float xStart = waves <= 1 ? 0.12f : Mathf.Lerp(0.09f, 0.91f, Mathf.Clamp01(fromWave / (float)(waves - 1)));
            float xEnd = waves <= 1 ? 0.91f : Mathf.Lerp(0.09f, 0.91f, Mathf.Clamp01(toWave / (float)(waves - 1)));
            if (fromWave >= 0 && fromWave < _miniMapWaveDots.Length)
                _miniMapWaveDots[fromWave].color = new Color(0.30f, 1f, 0.42f);

            var xpTracker = BeginJoinedWalkXp(xpPayload, streamStartPan: 0.16f, streamEndPan: 0.78f);

            // Spawn Wave 2 Trojan Warrior off-screen right (+1.0) so it scrolls smoothly into view while Lex inchworm-walks!
            if (nextEnemy != null)
            {
                _battle.StartEncounter(nextEnemy);
                if (_enemyAnim != null)
                    _enemyAnim.LoadCharacter(nextEnemy.id, _db, _db.GetEnemySprite(nextEnemy), forceResetIdle: true);
                if (_enemySpriteImage != null)
                {
                    _enemySpriteImage.enabled = true;
                    _enemySpriteImage.color = Color.white;
                }
                _enemyAnimX = 1.00f;
                _enemyAnimY = 0f;
            }
            if (_lexAnim != null) _lexAnim.PlayLoop(GetLexWalkClip(), 25f);
            _lexAnimX = 0f;
            _lexAnimY = 0f;

            float dur = xpTracker.HasXp ? 1.85f : 1.40f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                float pan = Mathf.Clamp01(Mathf.SmoothStep(0f, 1f, u) * 0.35f + u * 0.65f);
                float curX = Mathf.Lerp(xStart, xEnd, pan);
                if (_arenaBgImage != null && _arenaBgImage2 != null)
                {
                    SetRect(_arenaBgImage.rectTransform, new Vector2(-pan, 0f), new Vector2(1f - pan, 1f));
                    SetRect(_arenaBgImage2.rectTransform, new Vector2(1f - pan, 0f), new Vector2(2f - pan, 1f));
                }
                ScrollGravestoneWithPan(pan);
                if (nextEnemy != null)
                    _enemyAnimX = 1.0f - pan;
                if (_miniMapLexPin != null)
                {
                    _miniMapLexPin.anchorMin = new Vector2(curX, 0.52f);
                    _miniMapLexPin.anchorMax = new Vector2(curX, 0.52f);
                    _miniMapLexPin.anchoredPosition = Vector2.zero;
                }
                SetProgressBarFill(_miniMapProgressFill, curX);
                yield return StartCoroutine(TickJoinedWalkXpCoroutine(xpTracker, pan));
                yield return null;
            }
            FinishJoinedWalkXp(xpTracker);
            _lexAnimX = 0f;
            _lexAnimY = 0f;
            _enemyAnimX = 0f;
            _enemyAnimY = 0f;
            if (_arenaBgImage != null) SetRect(_arenaBgImage.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f));
            if (_arenaBgImage2 != null) SetRect(_arenaBgImage2.rectTransform, new Vector2(1f, 0f), new Vector2(2f, 1f));
            HideAndResetGravestone();
            if (_lexAnim != null) _lexAnim.PlayLoop(GetLexIdleClip(), 8f);
        }

        private void SetSideCurtainsImmediate(bool leftOpen, bool rightOpen)
        {
            _leftCurtainOpen = leftOpen;
            _rightCurtainOpen = rightOpen;
            if (_leftTrayCurtain != null)
            {
                _leftTrayCurtain.gameObject.SetActive(!leftOpen);
                _leftTrayCurtain.sprite = _db.GetSprite("Sliced/treasurecurtain_0");
            }
            if (_rightTrayCurtain != null)
            {
                _rightTrayCurtain.gameObject.SetActive(!rightOpen);
                _rightTrayCurtain.sprite = _db.GetSprite("Sliced/lorecurtain_0");
            }
        }

        private IEnumerator AnimateSideCurtainCoroutine(Image curtainImg, string prefix, bool open)
        {
            if (curtainImg == null) yield break;
            if (prefix == "treasurecurtain") _leftCurtainOpen = open;
            else _rightCurtainOpen = open;

            curtainImg.gameObject.SetActive(true);
            _audio?.PlaySfx("warpin", 0.55f);
            for (int step = 0; step < 5; step++)
            {
                int frame = open ? step : (4 - step);
                var sp = _db.GetSprite($"Sliced/{prefix}_{frame}");
                if (sp != null) curtainImg.sprite = sp;
                yield return new WaitForSeconds(0.068f);
            }
            if (open) curtainImg.gameObject.SetActive(false);
        }

        private void ShowHintArrowBox(string richMessage, Vector2 anchorMin, Vector2 anchorMax)
        {
            if (_hintArrowBox == null || _hintArrowBoxRt == null) return;
            SetRect(_hintArrowBoxRt, anchorMin, anchorMax);
            if (_hintArrowBoxText != null) _hintArrowBoxText.text = richMessage;
            _hintArrowBox.SetActive(true);
            _hintArrowBox.transform.SetAsLastSibling();
        }

        private void ShowEnemyBanterBubble(CreatureData enemy, float duration = 3.5f)
        {
            if (_enemySpeechBubble == null || _enemySpeechText == null || enemy == null) return;
            string line = _db.GetCreatureBanter(enemy.id, 0);
            if (string.IsNullOrEmpty(line)) return;
            _enemySpeechText.text = line.ToUpperInvariant();
            _enemySpeechBubble.SetActive(true);
            _enemySpeechBubble.transform.SetAsLastSibling();
            StartCoroutine(PopBannerSlam(_enemySpeechBubble.GetComponent<RectTransform>()));
            _enemyPopupTimer = duration;
        }

        private void ClearAltarWordTilesDisplay()
        {
            for (int i = 0; i < MaxAltarTiles; i++)
            {
                _altarSlotWasActive[i] = false;
                _altarSlotFlyToken[i]++;
                if (_altarSlotBtns[i] != null)
                {
                    _altarSlotBtns[i].transform.localScale = Vector3.one;
                    var cg = _altarSlotBtns[i].GetComponent<CanvasGroup>();
                    if (cg != null) cg.alpha = 1f;
                    _altarSlotBtns[i].gameObject.SetActive(false);
                }
                if (_altarSlotGlows[i] != null) _altarSlotGlows[i].enabled = false;
                if (_altarSlotInnerGlows[i] != null) _altarSlotInnerGlows[i].enabled = false;
                if (_altarSlotGemGlows[i] != null) _altarSlotGemGlows[i].enabled = false;
                if (_altarSlotPips[i] != null) _altarSlotPips[i].enabled = false;
            }
            if (_altarGlowBeamImage != null) _altarGlowBeamImage.enabled = false;
            if (_altarBubbleLeft != null) _altarBubbleLeft.enabled = false;
            if (_altarBubbleRight != null) _altarBubbleRight.enabled = false;
            if (_wordPowerSubText != null) _wordPowerSubText.text = "";
            if (_lexSpeechBubble != null) _lexSpeechBubble.SetActive(false);
            if (_attackBtnFxImage != null) _attackBtnFxImage.enabled = false;
        }

        private void RecordBattleBestWord(string word, float damage, char[] letters = null, GemType[] gems = null)
        {
            if (string.IsNullOrEmpty(word)) return;
            string upper = word.ToUpperInvariant();
            if (letters == null || letters.Length == 0)
            {
                letters = upper.ToCharArray();
                gems = new GemType[letters.Length];
            }
            _battleBestWords.Add((upper, damage, letters, gems ?? new GemType[letters.Length]));
            _battleBestWords.Sort((a, b) =>
            {
                int cmp = b.dmg.CompareTo(a.dmg);
                return cmp != 0 ? cmp : b.word.Length.CompareTo(a.word.Length);
            });
            if (_battleBestWords.Count > _bestWordRowContainers.Length)
                _battleBestWords.RemoveRange(_bestWordRowContainers.Length, _battleBestWords.Count - _bestWordRowContainers.Length);
            RefreshBestWordsScroll();
        }

        private void RefreshBestWordsScroll()
        {
            bool usesMiniPopCap = _miniTileFont != null && _miniTileFont.name.StartsWith("CooperBlack");
            for (int r = 0; r < _bestWordRowContainers.Length; r++)
            {
                var rowTr = _bestWordRowContainers[r];
                if (rowTr == null) continue;
                for (int c = rowTr.childCount - 1; c >= 0; c--)
                    Destroy(rowTr.GetChild(c).gameObject);

                if (r >= _battleBestWords.Count) continue;
                var entry = _battleBestWords[r];
                int tileCount = Mathf.Min(entry.letters != null ? entry.letters.Length : entry.word.Length, 10);
                float tileSize = tileCount >= 9 ? 21f : (tileCount >= 7 ? 24f : 27f);
                for (int i = 0; i < tileCount; i++)
                {
                    char ch = (entry.letters != null && i < entry.letters.Length) ? entry.letters[i] : entry.word[i];
                    GemType gem = (entry.gems != null && i < entry.gems.Length) ? entry.gems[i] : GemType.None;
                    var tileSp = _db.GetSprite(TileView.GetTileSpritePath(gem, false)) ?? _db.GetSprite("Sliced/tile_basic_normal");

                    var tGo = CreatePanel($"BW_{r}_{i}", rowTr, Color.white, tileSp);
                    var le = tGo.AddComponent<LayoutElement>();
                    le.preferredWidth = tileSize;
                    le.preferredHeight = tileSize;
                    tGo.GetComponent<Image>().raycastTarget = false;

                    var chTxt = CreateText("C", tGo.transform, tileCount >= 8 ? 13 : 15, TextAnchor.MiddleCenter, Color.white);
                    ApplyPopCapFont(chTxt, _miniTileFont, tileSize / 32f);
                    chTxt.horizontalOverflow = HorizontalWrapMode.Overflow;
                    chTxt.text = (ch == 'Q' && !usesMiniPopCap) ? "Qu" : ch.ToString();
                    chTxt.raycastTarget = false;
                    SetRect(chTxt.rectTransform, new Vector2(0f, 0.10f), new Vector2(1f, 1.10f));
                }
            }
        }

        private IEnumerator PlayFloatingDamage(Vector3 worldPos, string text, Color color)
        {
            if (_floatingDamageText == null) yield break;
            Transform stageTr = _battleStage != null ? _battleStage.transform : _battleScreen.transform;
            _floatingDamageText.enabled = true;
            _floatingDamageText.text = text;
            _floatingDamageText.color = color;
            var rt = _floatingDamageText.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            Vector2 localStart = (Vector2)stageTr.InverseTransformPoint(worldPos) + new Vector2(0f, 30f);
            rt.anchoredPosition = localStart;

            float t = 0f;
            float dur = 0.95f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                rt.anchoredPosition = localStart + new Vector2(0f, u * 64f);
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
            if (_isBusyAnimating || _pauseDialogOverlay.activeSelf || _tutorialStage == 1) return;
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
                _audio.StopBgm();
                _audio.PlaySfx("bgm_death", 0.95f);
                _audio.PlaySfx("buzzer", 0.75f);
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
            float hpBefore = _lex.CurrentHealth;
            var outcome = _battle.UsePotion(type);
            if (!outcome.PlayerActionSucceeded)
            {
                _audio.PlaySfx("buzzer", 0.8f);
                SetCombatLog(outcome.Message);
                return;
            }

            SetCombatLog(outcome.Message);
            RefreshBattleUI();
            if (type == PotionType.Health)
                UpdateHeartRow(_lexHearts, hpBefore, _lex.MaxHealth);
            StartCoroutine(PlayPotionPowerUpVfx(type, hpBefore));
        }

        private IEnumerator PlayPotionPowerUpVfx(PotionType type, float hpBefore = -1f)
        {
            if (type == PotionType.Health)
            {
                _audio.PlaySfx("HealPotionUsed_02", 1.0f);
                _audio.PlaySfx("heal2", 0.8f);
                if (_lexAnim != null) _lexAnim.PlayOnce(_lexAnim.HasClip("eat") ? "eat" : "victory", fps: 14f, returnToIdle: true);
                StartCoroutine(PlayOverlayPamSheetCoroutine(_lexPotionFxImage, "fx_potion_heal", 16, 18f));
                StartCoroutine(SpawnSparkleBurst(_lexSpriteImage.rectTransform.position, 10, "blue"));
                StartCoroutine(PlayFloatingDamage(_lexSpriteImage.rectTransform.position, "+2 HP!", new Color(0.35f, 1f, 0.45f)));

                // Authentic PopCap HealthBar.luc gradual +0.25 heart fill + official heart_blink flash!
                if (hpBefore >= 0f && _lex.CurrentHealth > hpBefore)
                {
                    _isAnimatingHealHearts = true;
                    float cur = hpBefore;
                    while (cur < _lex.CurrentHealth - 0.001f)
                    {
                        cur = Mathf.Min(_lex.CurrentHealth, cur + 0.25f);
                        UpdateHeartRow(_lexHearts, cur, _lex.MaxHealth);
                        yield return new WaitForSeconds(0.065f);
                    }
                    _isAnimatingHealHearts = false;
                    _lexHeartBlinkTimer = 0.45f;
                    UpdateHeartRow(_lexHearts, _lex.CurrentHealth, _lex.MaxHealth);
                }
                else
                {
                    yield return new WaitForSeconds(0.55f);
                }
            }
            else if (type == PotionType.Attack)
            {
                _audio.PlaySfx("PowerUpPotion_02", 1.0f);
                _audio.PlaySfx("powerup3", 0.85f);
                ShowStatusBanner(AilmentType.PowerUp);
                StartCoroutine(PlayOverlayPamSheetCoroutine(_lexPotionFxImage, "fx_potion_powerup", 16, 18f));
                StartCoroutine(SpawnSparkleBurst(_lexSpriteImage.rectTransform.position, 10, "red"));
                StartCoroutine(PlayFloatingDamage(_lexSpriteImage.rectTransform.position, "POWER UP x2!", new Color(0.45f, 1f, 0.45f)));
                if (_lexAnim != null) _lexAnim.PlayOnce("victory", fps: 14f, returnToIdle: true);
                yield return new WaitForSeconds(0.65f);
            }
            else if (type == PotionType.Purify)
            {
                _audio.PlaySfx("purify2", 1.0f);
                StartCoroutine(PlayOverlayPamSheetCoroutine(_lexPotionFxImage, "fx_potion_purify", 16, 18f));
                StartCoroutine(PlayOverlayPamSheetCoroutine(_boardPurifyFxImage, "fx_purify", 14, 16f));
                StartCoroutine(SpawnSparkleBurst(_lexSpriteImage.rectTransform.position, 12, "blue"));
                StartCoroutine(PlayFloatingDamage(_lexSpriteImage.rectTransform.position, "PURIFIED!", new Color(0.45f, 0.92f, 1f)));
                yield return StartCoroutine(PlayElementalFlash(new Color(0.35f, 0.88f, 1f, 0.36f)));
            }
        }

        private IEnumerator PlayOverlayPamSheetCoroutine(Image targetImg, string sheetName, int frameCount, float fps)
        {
            if (targetImg == null) yield break;
            var frames = _db.GetSlicedSheetFrames(sheetName, frameCount);
            if (frames == null || frames.Length == 0) yield break;
            targetImg.enabled = true;
            targetImg.color = Color.white;
            targetImg.transform.SetAsLastSibling();
            float step = 1f / Mathf.Max(1f, fps);
            for (int i = 0; i < frames.Length; i++)
            {
                targetImg.sprite = frames[i];
                yield return new WaitForSeconds(step);
            }
            targetImg.enabled = false;
        }

        private void ApplyPopCapFont(Text txt, Font popcapFont, float scale = 1f)
        {
            if (txt == null || popcapFont == null) return;
            txt.font = popcapFont;
            // Unity Custom Bitmap Fonts do not support FontStyle.Bold/Italic (avoids warnings & preserves exact PopCap glyphs!)
            txt.fontStyle = FontStyle.Normal;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            if (Mathf.Abs(scale - 1f) > 0.01f)
                txt.rectTransform.localScale = new Vector3(scale, scale, 1f);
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

            // EXACT PopCap Lex.luc:ClickedLex (L1595-L1634) + PAMAnimator.luc (L370-L377) secret click sequence:
            //  Clicks 1, 2, 3, 5, 6 -> clickgiggle (v_giggle1 / v_giggle2)
            //  Clicks 4 & 7         -> clicksneeze ("ACCHUU!!" full 20-frame sneeze + puff + bowtie spin + v_sneeze!)
            //  Click 8              -> clickburp   ("BUUUUUURP!" full 20-frame burp + lex_burp at t=0.60s!) -> resets to 0
            _lexPokeIndex++;
            string quip;
            if (_lexPokeIndex == 4 || _lexPokeIndex == 7)
            {
                quip = "Ah... ah... ACHOO!";
                _audio.PlaySfx("v_sneeze", 1.0f);
                if (_lexAnim != null && _lexAnim.HasClip("clicksneeze"))
                    _lexAnim.PlayOnce("clicksneeze", fps: 11.2f, returnToIdle: true);
                else if (_lexAnim != null)
                    _lexAnim.PlayOnce("victory", fps: 13f, returnToIdle: true);
                StartCoroutine(PlayDelayedLexSneezePuffCoroutine(1.18f));
            }
            else if (_lexPokeIndex >= 8)
            {
                _lexPokeIndex = 0;
                quip = "BUUUUUURP!";
                if (_lexAnim != null && _lexAnim.HasClip("clickburp"))
                    _lexAnim.PlayOnce("clickburp", fps: 7.6f, returnToIdle: true);
                else if (_lexAnim != null)
                    _lexAnim.PlayOnce("victory", fps: 13f, returnToIdle: true);
                StartCoroutine(PlayDelayedSfxCoroutine("lex_burp", 0.60f, 1.0f));
            }
            else
            {
                bool g2 = (_lexPokeIndex % 2 == 0);
                quip = g2 ? "Teehee!" : "Hehehe!";
                StartCoroutine(PlayDelayedSfxCoroutine(g2 ? "v_giggle2" : "v_giggle1", 0.03f, 1.0f));
                if (_lexAnim != null && _lexAnim.HasClip("clickgiggle"))
                    _lexAnim.PlayOnce("clickgiggle", fps: 16.5f, returnToIdle: true);
                else if (_lexAnim != null)
                    _lexAnim.PlayOnce("victory", fps: 13f, returnToIdle: true);
                StartCoroutine(SpawnSparkleBurst(_lexSpriteImage.rectTransform.position, 5, "blue"));
            }

            // Pop cute Lex comic speech bubble above Lex's head!
            if (_lexSpeechBubble != null)
            {
                _lexSpeechText.text = quip;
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

            // Also flip the Right Velvet Bay smoothly to Enemy Lore & Attacks (matching PopCap PC layout!)
            if (_rightCurtainOpen)
                SetRightBayMode(showEnemyLore: true);

            // Show authentic PopCap Enemy Inspection Card (HP, XP, Traits, & Full Attack List with Effects)!
            if (_enemyInfoPopup != null)
            {
                string tags = d.isBoss ? "  [BOSS]" : "";
                if (e.IsArmored) tags += "  [ARMORED]";
                _enemyInfoTitleText.text = $"{d.name}{tags}";

                var sb = new System.Text.StringBuilder();
                sb.AppendLine($"HP: {e.CurrentHealth:0.##} / {e.MaxHealth:0.##}   |   Reward: +{Mathf.Max(1, d.xp)} XP");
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

        private IEnumerator PlayDelayedSfxCoroutine(string sfx, float delay, float volume)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            _audio?.PlaySfx(sfx, volume);
        }

        private IEnumerator PlayDelayedLexSneezePuffCoroutine(float delay)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            if (_lexSpeechBubble != null && _lexSpeechBubble.activeSelf && _lexSpeechText != null)
                _lexSpeechText.text = "ACHOO!!";
            if (_lexSpriteImage != null)
                StartCoroutine(SpawnSparkleBurst(_lexSpriteImage.rectTransform.position + new Vector3(44f, 4f, 0f), 6, "blue"));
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
                    $"HP: {_battle.CurrentEnemy.CurrentHealth:0.##}/{e.maxHealth:0.##}   |   XP Reward: {Mathf.Max(1, e.xp)}\n" +
                    $"Attacks: {atkNames}";
                if (_pauseAudioBtnText != null) _pauseAudioBtnText.text = "OPTIONS & VOLUME";
            }
        }

        private void ToggleEquipTreasure(string treasureId)
        {
            if (_lex.EquippedTreasures.Exists(t => t.id == treasureId))
            {
                _campaign.UnequipTreasure(treasureId);
                _audio.PlaySfx("click1", 0.85f);
            }
            else if (!_lex.UnlockedTreasures.Contains(treasureId))
            {
                _audio.PlaySfx("word_invalid", 0.85f);
                int idx = _db.Treasures?.treasures != null ? System.Array.FindIndex(_db.Treasures.treasures, t => t.id == treasureId) : -1;
                string hint = idx >= 0
                    ? $"Locked Treasure! Complete Book {idx / 10 + 1}, Chapter {idx % 10 + 1} to unlock."
                    : "Locked Treasure! Defeat more chapters to unlock.";
                ShowMapToast(hint);
                return;
            }
            else if (_lex.EquippedTreasures.Count >= 3)
            {
                _audio.PlaySfx("word_invalid", 0.85f);
                ShowMapToast("All 3 Treasure slots full! Tap an equipped Treasure to unequip it first.");
                return;
            }
            else
            {
                _campaign.EquipTreasure(treasureId);
                _audio.PlaySfx("click1", 0.85f);
            }
            RefreshMapUI();
        }

        private void ShowMapToast(string msg, float duration = 2.6f)
        {
            if (_mapToastGo == null || _mapToastText == null) return;
            _mapToastText.text = msg;
            _mapToastGo.SetActive(true);
            _mapToastGo.transform.SetAsLastSibling();
            _mapToastTimer = duration;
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
            BuildBossSplashOverlay(_safeAreaRoot);
            BuildBossIntroOverlay(_safeAreaRoot);
            BuildTreasureUnlockOverlay(_safeAreaRoot);
            BuildTreasureRoomOverlay(_safeAreaRoot);

            _mini = gameObject.AddComponent<MiniGames>();
            _mini.Build(_safeAreaRoot, _db, _audio, _font, () =>
            {
                if (_mapScreen != null && _mapScreen.activeSelf)
                {
                    _audio.PlayBgm(GetBookMapBgm(_selectedBookIdx), 0.36f);
                    RefreshMapUI();
                }
                else ShowScreen(GameScreen.MainMenu);
            }, OnMiniGameFinishedReward);

            _storyDialog = gameObject.AddComponent<StoryDialogOverlay>();
            _storyDialog.Build(_safeAreaRoot, _db, _audio, _font);

            _comicCutscene = gameObject.AddComponent<ComicCutsceneOverlay>();
            _comicCutscene.Build(_safeAreaRoot, _db, _audio, _font);

            _tome = gameObject.AddComponent<TomeOfKnowledgeOverlay>();
            _tome.Build(_safeAreaRoot, _db, _audio, _font, _lex, _campaign, _hofStats, _storyDialog, _comicCutscene,
                () => _completedChapters.Count, () => ShowScreen(GameScreen.MainMenu));

            _hofOverlay = gameObject.AddComponent<HallOfFameOverlay>();
            _hofOverlay.Build(_safeAreaRoot, _db, _audio, _font, _lex, _hofStats,
                () => _completedChapters.Count,
                () => ShowScreen(GameScreen.MainMenu),
                StartArenaMode,
                () => _mini.Open());

            _optionsOverlay = gameObject.AddComponent<OptionsAndHelpOverlay>();
            _optionsOverlay.Build(_safeAreaRoot, _db, _audio, _font);

            var curtainHost = new GameObject("CurtainTransitionController");
            curtainHost.transform.SetParent(transform, false);
            _curtains = curtainHost.AddComponent<CurtainTransitionOverlay>();
            _curtains.Build(_safeAreaRoot, _db, _font);

            _loadingScreen = gameObject.AddComponent<LoadingScreenOverlay>();
            _loadingScreen.Build(_safeAreaRoot, _db, _audio, _font, _curtains, () => { });
            BuildReallyQuitOverlay(_safeAreaRoot);
            BuildChangeUserOverlay(_safeAreaRoot);
        }

        private void DismissTitleSplash()
        {
            if (_loadingScreen != null) _loadingScreen.ForceClose();
        }

        private GameObject CreateCentered43Frame(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var arf = go.AddComponent<AspectRatioFitter>();
            arf.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
            arf.aspectRatio = 800f / 600f;
            return go;
        }

        private void BuildReallyQuitOverlay(Transform root)
        {
            _reallyQuitOverlay = CreatePanel("ReallyQuitOverlay", root, new Color(0f, 0f, 0f, 0.72f));
            StretchFull(_reallyQuitOverlay.GetComponent<RectTransform>());
            var frame = CreateCentered43Frame(_reallyQuitOverlay.transform, "QuitFrame43");

            var box = CreatePanel("QuitBox", frame.transform, Color.white, _db.GetSprite("Root/dialogbox"));
            SetRect(box.GetComponent<RectTransform>(), new Vector2(0.10f, 0.10f), new Vector2(0.90f, 0.90f));

            var qBanner = CreatePanel("QuitBanner", frame.transform, Color.white, _db.GetSprite("MainMenu/reallyquit_banner"));
            qBanner.GetComponent<Image>().preserveAspect = true;
            SetRect(qBanner.GetComponent<RectTransform>(), new Vector2(0.22f, 0.74f), new Vector2(0.78f, 0.92f));

            var weepy = CreatePanel("WeepyLex", box.transform, Color.white, _db.GetSprite("MainMenu/reallyquit_weepy"));
            weepy.GetComponent<Image>().preserveAspect = true;
            SetRect(weepy.GetComponent<RectTransform>(), new Vector2(0.14f, 0.30f), new Vector2(0.46f, 0.76f));

            var msg = CreateText("QuitMsg", box.transform, 19, TextAnchor.MiddleLeft, new Color(0.18f, 0.07f, 0.02f));
            msg.fontStyle = FontStyle.Bold;
            msg.text = "Are you sure you want to leave the Great Library?\n\nLex will miss you!";
            SetRect(msg.rectTransform, new Vector2(0.48f, 0.32f), new Vector2(0.86f, 0.74f));

            var btnSp = _db.GetSprite("Sliced/dialog_btn_normal");
            var stayBtn = CreateStyledButton("StayBtn", box.transform, "KEEP PLAYING!", () =>
            {
                _audio.PlaySfx("v_giggle1", 0.9f);
                _reallyQuitOverlay.SetActive(false);
            }, btnSp, new Color(0.20f, 0.58f, 0.22f), 18);
            SetRect(stayBtn.GetComponent<RectTransform>(), new Vector2(0.15f, 0.14f), new Vector2(0.49f, 0.26f));

            var quitBtn = CreateStyledButton("ConfirmQuitBtn", box.transform, "QUIT GAME", () =>
            {
                _audio.PlaySfx("v_quit", 0.9f);
                SaveProgress();
                Application.Quit();
                _reallyQuitOverlay.SetActive(false);
            }, btnSp, new Color(0.58f, 0.18f, 0.16f), 18);
            SetRect(quitBtn.GetComponent<RectTransform>(), new Vector2(0.51f, 0.14f), new Vector2(0.85f, 0.26f));

            _reallyQuitOverlay.SetActive(false);
        }

        private void BuildChangeUserOverlay(Transform root)
        {
            _changeUserOverlay = CreatePanel("ChangeUserOverlay", root, new Color(0f, 0f, 0f, 0.72f));
            StretchFull(_changeUserOverlay.GetComponent<RectTransform>());
            var frame = CreateCentered43Frame(_changeUserOverlay.transform, "UserFrame43");

            var box = CreatePanel("UserBox", frame.transform, Color.white, _db.GetSprite("Root/dialogbox"));
            SetRect(box.GetComponent<RectTransform>(), new Vector2(0.14f, 0.18f), new Vector2(0.86f, 0.82f));

            var hdr = CreateText("UserHdr", box.transform, 20, TextAnchor.MiddleCenter, new Color(0.22f, 0.08f, 0.02f));
            hdr.fontStyle = FontStyle.Bold;
            hdr.text = "WHO ARE YOU?";
            SetRect(hdr.rectTransform, new Vector2(0.18f, 0.80f), new Vector2(0.82f, 0.95f));

            var prompt = CreateText("UserPrompt", box.transform, 17, TextAnchor.MiddleCenter, new Color(0.18f, 0.07f, 0.02f));
            prompt.fontStyle = FontStyle.Bold;
            prompt.text = "Enter your Adventurer Name:";
            SetRect(prompt.rectTransform, new Vector2(0.16f, 0.58f), new Vector2(0.84f, 0.72f));

            var entryGo = CreatePanel("UserEntry", box.transform, Color.white, _db.GetSprite("Root/dialog_userentry"));
            SetRect(entryGo.GetComponent<RectTransform>(), new Vector2(0.18f, 0.38f), new Vector2(0.82f, 0.54f));
            var entryTxt = CreateText("EntryText", entryGo.transform, 22, TextAnchor.MiddleCenter, new Color(0.12f, 0.05f, 0.02f));
            entryTxt.fontStyle = FontStyle.Bold;
            SetRect(entryTxt.rectTransform, new Vector2(0.06f, 0.10f), new Vector2(0.94f, 0.90f));
            _userNameInput = entryGo.AddComponent<InputField>();
            _userNameInput.textComponent = entryTxt;
            _userNameInput.characterLimit = 16;
            _userNameInput.text = PlayerPrefs.GetString("BWA_PlayerName", "Player");

            var btnSp = _db.GetSprite("Sliced/dialog_btn_normal");
            var okBtn = CreateStyledButton("UserOkBtn", box.transform, "SAVE NAME", () =>
            {
                string nm = string.IsNullOrWhiteSpace(_userNameInput.text) ? "Player" : _userNameInput.text.Trim();
                PlayerPrefs.SetString("BWA_PlayerName", nm);
                PlayerPrefs.Save();
                if (_menuPlayerNameText != null) _menuPlayerNameText.text = nm;
                _audio.PlaySfx("click1", 0.85f);
                _changeUserOverlay.SetActive(false);
            }, btnSp, new Color(0.18f, 0.56f, 0.22f), 17);
            SetRect(okBtn.GetComponent<RectTransform>(), new Vector2(0.18f, 0.15f), new Vector2(0.49f, 0.29f));

            var cancelBtn = CreateStyledButton("UserCancelBtn", box.transform, "CANCEL", () =>
            {
                _audio.PlaySfx("click2", 0.8f);
                _changeUserOverlay.SetActive(false);
            }, btnSp, new Color(0.54f, 0.22f, 0.16f), 17);
            SetRect(cancelBtn.GetComponent<RectTransform>(), new Vector2(0.51f, 0.15f), new Vector2(0.82f, 0.29f));

            _changeUserOverlay.SetActive(false);
        }

        private void BuildMainMenuScreen(Transform root)
        {
            _menuScreen = CreatePanel("MainMenuScreen", root, new Color(0.14f, 0.03f, 0.03f));
            StretchFull(_menuScreen.GetComponent<RectTransform>());

            // Official PopCap Widescreen Crimson Velvet Side Curtains seamlessly meeting the 4:3 village across 16:9 & 20:9!
            var curtainL = CreatePanel("MenuCurtainL", _menuScreen.transform, Color.white, _db.GetSprite("Root/widescreen_left"));
            SetRect(curtainL.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(0.28f, 1f));
            var curtainR = CreatePanel("MenuCurtainR", _menuScreen.transform, Color.white, _db.GetSprite("Root/widescreen_right"));
            SetRect(curtainR.GetComponent<RectTransform>(), new Vector2(0.72f, 0f), new Vector2(1f, 1f));

            // Authentic 4:3 PopCap Starting Screen Village Stage (`MainMenu/mainmenu_bg`, 800x600!)
            var village = CreatePanel("MainMenuVillage", _menuScreen.transform, Color.white, _db.GetSprite("MainMenu/mainmenu_bg"));
            var vRt = village.GetComponent<RectTransform>();
            vRt.anchorMin = new Vector2(0.5f, 0f);
            vRt.anchorMax = new Vector2(0.5f, 1f);
            vRt.pivot = new Vector2(0.5f, 0.5f);
            vRt.offsetMin = Vector2.zero;
            vRt.offsetMax = Vector2.zero;
            var arf = village.AddComponent<AspectRatioFitter>();
            arf.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
            arf.aspectRatio = 800f / 600f;

            // Official PopCap "BOOKWORM ADVENTURES" Title Logo + "Deluxe" Badge!
            var titleArt = CreatePanel("MainTitleArt", village.transform, Color.white, _db.GetSprite("MainMenu/mainmenu_title"));
            titleArt.GetComponent<Image>().preserveAspect = true;
            titleArt.GetComponent<Image>().raycastTarget = false;
            SetRect(titleArt.GetComponent<RectTransform>(), new Vector2(0.11f, 0.72f), new Vector2(0.89f, 0.99f));

            var deluxe = CreatePanel("DeluxeBadge", village.transform, Color.white, _db.GetSprite("MainMenu/deluxe"));
            deluxe.GetComponent<Image>().preserveAspect = true;
            deluxe.GetComponent<Image>().raycastTarget = false;
            SetRect(deluxe.GetComponent<RectTransform>(), new Vector2(0.67f, 0.695f), new Vector2(0.87f, 0.785f));

            // Player Name inside the painted "Welcome Back," speech bubble + "If this is not you, click here." button!
            _menuPlayerNameText = CreateText("PlayerNameText", village.transform, 19, TextAnchor.MiddleCenter, new Color(0.10f, 0.22f, 0.52f));
            _menuPlayerNameText.fontStyle = FontStyle.Bold;
            _menuPlayerNameText.text = PlayerPrefs.GetString("BWA_PlayerName", "Player");
            _menuPlayerNameText.raycastTarget = false;
            SetRect(_menuPlayerNameText.rectTransform, new Vector2(0.36f, 0.635f), new Vector2(0.64f, 0.698f));

            var clickHereGo = CreatePanel("ChangeUserBtn", village.transform, Color.white, _db.GetSprite("Sliced/mm_clickhere_0"));
            var chImg = clickHereGo.GetComponent<Image>();
            chImg.preserveAspect = true;
            SetRect(chImg.rectTransform, new Vector2(0.365f, 0.598f), new Vector2(0.635f, 0.635f));
            var chBtn = clickHereGo.AddComponent<Button>();
            chBtn.targetGraphic = chImg;
            chBtn.transition = Selectable.Transition.SpriteSwap;
            chBtn.spriteState = new SpriteState { highlightedSprite = _db.GetSprite("Sliced/mm_clickhere_1"), pressedSprite = _db.GetSprite("Sliced/mm_clickhere_2") };
            chBtn.onClick.AddListener(() =>
            {
                _audio.PlaySfx("click1", 0.8f);
                if (_userNameInput != null) _userNameInput.text = PlayerPrefs.GetString("BWA_PlayerName", "Player");
                if (_changeUserOverlay != null) { _changeUserOverlay.transform.SetAsLastSibling(); _changeUserOverlay.SetActive(true); }
            });

            // Animated Lex standing center lawn right below the Welcome Back speech bubble!
            var lexMenu = CreatePanel("LexMascot", village.transform, Color.white, _db.GetLexPose("idle"));
            lexMenu.GetComponent<Image>().preserveAspect = true;
            SetRect(lexMenu.GetComponent<RectTransform>(), new Vector2(0.415f, 0.32f), new Vector2(0.585f, 0.56f));
            var menuLexAnim = lexMenu.AddComponent<PopCapSpriteAnimator>();
            menuLexAnim.Initialize(lexMenu.GetComponent<Image>());
            menuLexAnim.LoadCharacter("Lex", _db, _db.GetLexPose("idle"), forceResetIdle: true);
            var lexMenuBtn = lexMenu.AddComponent<Button>();
            lexMenuBtn.transition = Selectable.Transition.None;
            lexMenuBtn.onClick.AddListener(() =>
            {
                _audio.PlaySfx("v_giggle1", 0.95f);
                menuLexAnim.PlayOnce("victory", 12f, true);
            });

            // === ALL 8 AUTHENTIC POPCAP VILLAGE LANDMARKS (PIXEL-EXACT COORDINATES ON 800x600!) ===
            // 1. ADVENTURE (Great Library, upper-left)
            CreateVillageLandmark(village.transform, "AdventureBtn",
                "MainMenu/mainmenu_adv_over", new Vector2(0.1663f, 0.3533f), new Vector2(0.4062f, 0.6200f),
                "MainMenu/mainmenu_adventure", new Vector2(0.195f, 0.335f), new Vector2(0.390f, 0.382f),
                () =>
                {
                    if (_curtains != null && _curtains.IsTransitioning) return;
                    _audio.PlaySfx("v_adventure", 1.0f);
                    if (_completedChapters.Count == 0 && !_seenIntroCutscene && _comicCutscene != null)
                    {
                        _seenIntroCutscene = true;
                        SaveProgress();
                        System.Action launchIntro = () =>
                        {
                            _comicCutscene.PlayCutscene("intro", () =>
                            {
                                if (_curtains != null)
                                    _curtains.PlayTransition(() => StartChapterBattle(0, 0), true,
                                        $"Book 1, Chapter 1: Ancient Greece\n\n{CurtainTransitionOverlay.GetRandomTip()}", 0.42f);
                                else
                                    StartChapterBattle(0, 0);
                            });
                        };
                        if (_curtains != null) _curtains.PlayTransition(launchIntro, false);
                        else launchIntro();
                    }
                    else
                    {
                        if (_curtains != null) _curtains.PlayTransition(() => ShowScreen(GameScreen.BookMap), false);
                        else ShowScreen(GameScreen.BookMap);
                    }
                });

            // 2. ARENA (Golden Colosseum, upper-right)
            CreateVillageLandmark(village.transform, "ArenaModeBtn",
                "MainMenu/mainmenu_arena_over", new Vector2(0.6050f, 0.3600f), new Vector2(0.8438f, 0.6200f),
                "MainMenu/mainmenu_arena", new Vector2(0.655f, 0.338f), new Vector2(0.790f, 0.385f),
                () =>
                {
                    if (_curtains != null && _curtains.IsTransitioning) return;
                    _audio.PlaySfx("v_arena", 1.0f);
                    if (_curtains != null)
                        _curtains.PlayTransition(StartArenaMode, true, $"Entering the Timed Arena...\n\n{CurtainTransitionOverlay.GetRandomTip()}", 0.42f);
                    else StartArenaMode();
                });

            // 3. MINI-GAMES (Moxie's Purple Tent, mid-left)
            CreateVillageLandmark(village.transform, "MiniGamesBtn",
                "MainMenu/mainmenu_mini_over", new Vector2(0.0563f, 0.2067f), new Vector2(0.2288f, 0.4783f),
                "MainMenu/mainmenu_minigames", new Vector2(0.045f, 0.192f), new Vector2(0.240f, 0.242f),
                () =>
                {
                    if (_curtains != null && _curtains.IsTransitioning) return;
                    _audio.PlaySfx("click1", 0.9f);
                    if (_curtains != null)
                        _curtains.PlayTransition(() => _mini.Open(), true, "Entering Moxie's Tent...\n\nPlay Word Master, Letter Rip & Link 'n Spell to earn bonus potions!", 0.38f);
                    else _mini.Open();
                });

            // 4. HALL OF FAME (Golden Trophy Podium, mid-right)
            CreateVillageLandmark(village.transform, "HallOfFameBtn",
                "MainMenu/mainmenu_hs_over", new Vector2(0.7262f, 0.1750f), new Vector2(0.9663f, 0.4067f),
                "MainMenu/mainmenu_highscores", new Vector2(0.725f, 0.170f), new Vector2(0.965f, 0.225f),
                () => { _hofOverlay.Open(); });

            // 5. OPTIONS (Wooden Toolbox, bottom-left)
            CreateVillageLandmark(village.transform, "OptionsBtn",
                "MainMenu/mainmenu_options_over", new Vector2(0.0325f, 0.0133f), new Vector2(0.2263f, 0.2050f),
                "MainMenu/mainmenu_options", new Vector2(0.055f, 0.015f), new Vector2(0.205f, 0.065f),
                () => { _optionsOverlay.OpenOptions(); });

            // 6. QUIT GAME (Old Boot, bottom-right -> opens Weepy Lex "Really Quit?" modal!)
            CreateVillageLandmark(village.transform, "QuitBtn",
                "MainMenu/mainmenu_quit_over", new Vector2(0.7863f, 0.0033f), new Vector2(0.9938f, 0.2050f),
                "MainMenu/mainmenu_quitgame", new Vector2(0.790f, 0.015f), new Vector2(0.985f, 0.065f),
                () =>
                {
                    _audio.PlaySfx("v_dontleaveme", 0.95f);
                    if (_reallyQuitOverlay != null) { _reallyQuitOverlay.transform.SetAsLastSibling(); _reallyQuitOverlay.SetActive(true); }
                });

            // 7. TOME OF KNOWLEDGE (Glowing Open Golden Book — bottom center on cobblestone path!)
            var tomeGo = CreatePanel("TomeBtn", village.transform, Color.white, _db.GetSprite("MainMenu/mainmenu_tome"));
            var tomeImg = tomeGo.GetComponent<Image>();
            tomeImg.preserveAspect = true;
            SetRect(tomeImg.rectTransform, new Vector2(0.395f, 0.055f), new Vector2(0.605f, 0.295f));
            var tomeBtn = tomeGo.AddComponent<Button>();
            tomeBtn.targetGraphic = tomeImg;
            tomeBtn.transition = Selectable.Transition.SpriteSwap;
            tomeBtn.spriteState = new SpriteState
            {
                highlightedSprite = _db.GetSprite("MainMenu/mainmenu_tome_over"),
                pressedSprite = _db.GetSprite("MainMenu/mainmenu_tome_over")
            };
            tomeBtn.onClick.AddListener(() => _tome.Open());
            var tomeLbl = CreatePanel("TomeLbl", village.transform, Color.white, _db.GetSprite("MainMenu/mainmenu_tomeofknowledge"));
            tomeLbl.GetComponent<Image>().preserveAspect = true;
            tomeLbl.GetComponent<Image>().raycastTarget = false;
            SetRect(tomeLbl.GetComponent<RectTransform>(), new Vector2(0.415f, 0.012f), new Vector2(0.585f, 0.075f));

            // 8. CLIPS & GIGGLES (Official PopCap Film Reel beside Tome -> jumps directly to Story Cutscene Theater!)
            var reelGo = CreatePanel("ClipsReelBtn", village.transform, Color.white, _db.GetSprite("MainMenu/mm_filmreel_idle"));
            var reelImg = reelGo.GetComponent<Image>();
            reelImg.preserveAspect = true;
            SetRect(reelImg.rectTransform, new Vector2(0.245f, 0.065f), new Vector2(0.380f, 0.220f));
            var reelBtn = reelGo.AddComponent<Button>();
            reelBtn.targetGraphic = reelImg;
            reelBtn.transition = Selectable.Transition.SpriteSwap;
            reelBtn.spriteState = new SpriteState
            {
                highlightedSprite = _db.GetSprite("MainMenu/mm_filmreel_over"),
                pressedSprite = _db.GetSprite("MainMenu/mm_filmreel_down")
            };
            reelBtn.onClick.AddListener(() => _tome.OpenToTab(4));
            var reelLbl = CreatePanel("ClipsLbl", village.transform, Color.white, _db.GetSprite("MainMenu/clipsandgiggles"));
            reelLbl.GetComponent<Image>().preserveAspect = true;
            reelLbl.GetComponent<Image>().raycastTarget = false;
            SetRect(reelLbl.GetComponent<RectTransform>(), new Vector2(0.240f, 0.014f), new Vector2(0.385f, 0.078f));
        }

        private void CreateVillageLandmark(Transform parent, string name, string overSprite, Vector2 ovMin, Vector2 ovMax,
            string labelSprite, Vector2 lblMin, Vector2 lblMax, UnityEngine.Events.UnityAction onClick)
        {
            var go = CreatePanel(name, parent, Color.white, _db.GetSprite(overSprite));
            var img = go.GetComponent<Image>();
            SetRect(img.rectTransform, ovMin, ovMax);
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.ColorTint;
            btn.colors = new ColorBlock
            {
                normalColor = new Color(1f, 1f, 1f, 0.0f),
                highlightedColor = new Color(1f, 1f, 1f, 1f),
                pressedColor = new Color(1f, 0.94f, 0.72f, 1f),
                selectedColor = new Color(1f, 1f, 1f, 0.85f),
                disabledColor = new Color(1f, 1f, 1f, 0f),
                colorMultiplier = 1f,
                fadeDuration = 0.08f
            };
            btn.onClick.AddListener(onClick);

            var lbl = CreatePanel(name + "_Lbl", parent, Color.white, _db.GetSprite(labelSprite));
            lbl.GetComponent<Image>().preserveAspect = true;
            lbl.GetComponent<Image>().raycastTarget = false;
            SetRect(lbl.GetComponent<RectTransform>(), lblMin, lblMax);
        }

        private void BuildBookMapScreen(Transform root)
        {
            _mapScreen = CreatePanel("BookMapScreen", root, new Color(0.10f, 0.02f, 0.02f));
            StretchFull(_mapScreen.GetComponent<RectTransform>());

            // Official PopCap Widescreen Crimson Velvet Side Curtains flanking the 4:3 (800x600) Map Stage!
            var wcL = CreatePanel("MapCurtainL", _mapScreen.transform, Color.white, _db.GetSprite("Root/widescreen_left"));
            wcL.GetComponent<Image>().raycastTarget = false;
            SetRect(wcL.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(0.28f, 1f));
            var wcR = CreatePanel("MapCurtainR", _mapScreen.transform, Color.white, _db.GetSprite("Root/widescreen_right"));
            wcR.GetComponent<Image>().raycastTarget = false;
            SetRect(wcR.GetComponent<RectTransform>(), new Vector2(0.72f, 0f), new Vector2(1f, 1f));

            var mapStage = CreatePanel("MapStage800x600", _mapScreen.transform, new Color(0.09f, 0.06f, 0.04f));
            var msRt = mapStage.GetComponent<RectTransform>();
            msRt.anchorMin = new Vector2(0.5f, 0f);
            msRt.anchorMax = new Vector2(0.5f, 1f);
            msRt.pivot = new Vector2(0.5f, 0.5f);
            msRt.offsetMin = Vector2.zero;
            msRt.offsetMax = Vector2.zero;
            var msArf = mapStage.AddComponent<AspectRatioFitter>();
            msArf.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
            msArf.aspectRatio = 800f / 600f;

            // Top Bar: Menu Back + Book 1 / Book 2 / Book 3 Switcher
            var topBar = CreatePanel("MapTopBar", mapStage.transform, new Color(0.12f, 0.07f, 0.04f, 0.96f));
            SetRect(topBar.GetComponent<RectTransform>(), new Vector2(0f, 0.875f), new Vector2(1f, 1f));

            var backBtn = CreateImageButton("BackToMenu", topBar.transform, _db.GetSprite("Sliced/btn_back_normal"), () =>
            {
                if (_curtains != null && _curtains.IsTransitioning) return;
                _audio.PlaySfx("click1", 0.8f);
                if (_curtains != null) _curtains.PlayTransition(() => ShowScreen(GameScreen.MainMenu), false);
                else ShowScreen(GameScreen.MainMenu);
            });
            SetRect(backBtn.GetComponent<RectTransform>(), new Vector2(0.015f, 0.14f), new Vector2(0.155f, 0.86f));

            string[] bookLabels = { "Book 1: Oedipus Lex", "Book 2: Arabian Knight", "Book 3: Lexonomicon" };
            var lockSp = _db.GetSprite("MainMenu/locked_left");
            for (int b = 0; b < 3; b++)
            {
                int idx = b;
                var btn = CreateStyledButton($"BookTab_{b}", topBar.transform, bookLabels[b], () =>
                {
                    if (!_campaign.IsBookUnlocked(idx, _completedChapters))
                    {
                        _audio.PlaySfx("word_invalid", 0.9f);
                        ShowMapToast($"Locked! Complete Book {idx} (Chapter 10) first to unlock {bookLabels[idx]}.");
                        return;
                    }
                    _selectedBookIdx = idx;
                    _selectedChapterIdx = _campaign.GetFrontierChapter(idx, _completedChapters);
                    _audio.PlaySfx("click1", 0.85f);
                    _audio.PlayBgm(GetBookMapBgm(_selectedBookIdx), 0.40f);
                    RefreshMapUI();
                }, _db.GetSprite("Board/lore_plate"), new Color(0.45f, 0.26f, 0.11f), 13);
                SetRect(btn.GetComponent<RectTransform>(), new Vector2(0.17f + b * 0.275f, 0.14f), new Vector2(0.435f + b * 0.275f, 0.86f));

                var lockGo = CreatePanel("BookLock", btn.transform, Color.white, lockSp);
                var lockImg = lockGo.GetComponent<Image>();
                lockImg.preserveAspect = true;
                lockImg.raycastTarget = false;
                SetRect(lockImg.rectTransform, new Vector2(0.01f, 0.08f), new Vector2(0.16f, 0.92f));
                lockImg.enabled = false;

                _bookTabBtns[b] = btn;
                _bookTabImgs[b] = btn.GetComponent<Image>();
                _bookTabLocks[b] = lockImg;
                _bookTabTexts[b] = btn.GetComponentInChildren<Text>();
            }

            // LEFT/CENTER: COMPLETE ILLUSTRATED POPCAP OVERWORLD MAP (`638 x 526` native 1.21:1 ratio inside 4:3!)
            var mapCanvasGo = CreatePanel("OverworldMapCanvas", mapStage.transform, Color.white, _db.GetBookMapSprite(0));
            _mapBgImage = mapCanvasGo.GetComponent<Image>();
            SetRect(mapCanvasGo.GetComponent<RectTransform>(), new Vector2(0.012f, 0.025f), new Vector2(0.640f, 0.860f));

            // PopCap Book Title Banner at top of map + Moxie's Bonus Mini-Game Tent (`MiniGames/bonustent.png`)!
            var bannerGo = CreatePanel("MapBanner", mapCanvasGo.transform, Color.white, _db.GetBookBannerSprite(0));
            _mapBannerImage = bannerGo.GetComponent<Image>();
            _mapBannerImage.preserveAspect = true;
            _mapBannerImage.raycastTarget = false;
            SetRect(_mapBannerImage.rectTransform, new Vector2(0.24f, 0.89f), new Vector2(0.76f, 0.99f));

            var tentBtn = CreatePanel("MoxieTentBtn", mapCanvasGo.transform, new Color(0.26f, 0.10f, 0.32f, 0.92f));
            SetRect(tentBtn.GetComponent<RectTransform>(), new Vector2(0.79f, 0.87f), new Vector2(0.985f, 0.985f));
            AddOutline(tentBtn, new Color(1f, 0.86f, 0.25f, 0.95f));
            tentBtn.AddComponent<Button>().onClick.AddListener(() => { _audio.PlaySfx("click1", 0.9f); _mini.Open(); });
            var tentIcon = CreatePanel("TentIc", tentBtn.transform, Color.white, _db.GetSprite("MiniGames/bonustent"));
            tentIcon.GetComponent<Image>().preserveAspect = true;
            tentIcon.GetComponent<Image>().raycastTarget = false;
            SetRect(tentIcon.GetComponent<RectTransform>(), new Vector2(0.05f, 0.12f), new Vector2(0.36f, 0.88f));
            var tentLbl = CreateText("TentLbl", tentBtn.transform, 12, TextAnchor.MiddleCenter, new Color(1f, 0.94f, 0.45f));
            tentLbl.fontStyle = FontStyle.Bold;
            tentLbl.text = "MOXIE\nPRIZES!";
            tentLbl.raycastTarget = false;
            SetRect(tentLbl.rectTransform, new Vector2(0.36f, 0.05f), new Vector2(0.96f, 0.95f));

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
                    if (!_campaign.IsChapterUnlocked(_selectedBookIdx, cIdx, _completedChapters))
                    {
                        _audio.PlaySfx("word_invalid", 0.9f);
                        ShowMapToast($"Locked! Complete Chapter {cIdx} first to unlock Chapter {cIdx + 1}.");
                        return;
                    }
                    if (_campaign.IsChapterCompleted(_selectedBookIdx, cIdx, _completedChapters))
                    {
                        _audio.PlaySfx("click2", 0.85f);
                        int frontier = _campaign.GetFrontierChapter(_selectedBookIdx, _completedChapters);
                        if (_campaign.IsChapterPlayable(_selectedBookIdx, frontier, _completedChapters))
                            ShowMapToast($"Chapter {cIdx + 1} already completed! Head to Chapter {frontier + 1} to continue.");
                        else if (_selectedBookIdx + 1 < _db.Books.books.Length)
                            ShowMapToast($"Book {_selectedBookIdx + 1} completed! Switch to Book {_selectedBookIdx + 2} above.");
                        else
                            ShowMapToast("All 3 Books completed! Challenge the Arena or Mini-Games!");
                        return;
                    }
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

                // Locked Future Episode PopCap Golden Padlock badge (centered on locked landmarks!)
                var nLockGo = CreatePanel("NodeLock", nodeGo.transform, Color.white, lockSp);
                SetRect(nLockGo.GetComponent<RectTransform>(), new Vector2(0.14f, 0.14f), new Vector2(0.86f, 0.90f));
                var nLockImg = nLockGo.GetComponent<Image>();
                nLockImg.preserveAspect = true;
                nLockImg.raycastTarget = false;
                nLockImg.enabled = false;

                _mapNodeBtns[ch] = btn;
                _mapNodeIcons[ch] = img;
                _mapNodeChecks[ch] = chkImg;
                _mapNodeLocks[ch] = nLockImg;
                _mapNodeNums[ch] = numTxt;
            }

            // Crisp PopCap Lock / Progression Feedback Banner along bottom of Overworld Map
            _mapToastGo = CreatePanel("MapToastBanner", mapCanvasGo.transform, new Color(0.16f, 0.07f, 0.03f, 0.94f));
            SetRect(_mapToastGo.GetComponent<RectTransform>(), new Vector2(0.05f, 0.025f), new Vector2(0.95f, 0.12f));
            AddOutline(_mapToastGo, new Color(0.96f, 0.78f, 0.25f, 0.95f));
            _mapToastGo.GetComponent<Image>().raycastTarget = false;
            _mapToastText = CreateText("MapToastTxt", _mapToastGo.transform, 15, TextAnchor.MiddleCenter, new Color(1f, 0.94f, 0.45f));
            _mapToastText.fontStyle = FontStyle.Bold;
            _mapToastText.raycastTarget = false;
            AddOutline(_mapToastText.gameObject, Color.black);
            SetRect(_mapToastText.rectTransform, new Vector2(0.03f, 0.05f), new Vector2(0.97f, 0.95f));
            _mapToastGo.SetActive(false);

            // Tiny Lex Standing Marker on selected Chapter!
            var lexPinGo = CreatePanel("MapLexPin", mapCanvasGo.transform, Color.white, _db.GetLexPose("victory"));
            lexPinGo.GetComponent<Image>().preserveAspect = true;
            lexPinGo.GetComponent<Image>().raycastTarget = false;
            _mapLexMarker = lexPinGo.GetComponent<RectTransform>();
            _mapLexMarker.sizeDelta = new Vector2(44, 48);

            // RIGHT PANEL: Warm crisp PopCap parchment dialogbox + high-contrast text (parented inside 4:3 mapStage!)
            var rightPanel = CreatePanel("MapRightPanel", mapStage.transform, Color.white, _db.GetSprite("Root/dialogbox"));
            SetRect(rightPanel.GetComponent<RectTransform>(), new Vector2(0.648f, 0.025f), new Vector2(0.988f, 0.860f));

            _mapChapterTitleText = CreateText("MapChTitle", rightPanel.transform, 14, TextAnchor.MiddleCenter, new Color(0.16f, 0.06f, 0.01f));
            _mapChapterTitleText.fontStyle = FontStyle.Bold;
            SetRect(_mapChapterTitleText.rectTransform, new Vector2(0.14f, 0.812f), new Vector2(0.86f, 0.925f));

            // Animated Boss Preview cleanly below top scroll ribbon of dialogbox!
            var bossPrevGo = CreatePanel("MapBossPreview", rightPanel.transform, Color.white);
            _mapBossPreviewImage = bossPrevGo.GetComponent<Image>();
            _mapBossPreviewImage.preserveAspect = true;
            SetRect(_mapBossPreviewImage.rectTransform, new Vector2(0.62f, 0.50f), new Vector2(0.88f, 0.77f));
            _mapBossAnim = bossPrevGo.AddComponent<PopCapSpriteAnimator>();
            _mapBossAnim.Initialize(_mapBossPreviewImage);

            _mapChapterInfoText = CreateText("ChapterInfo", rightPanel.transform, 11, TextAnchor.UpperLeft, new Color(0.16f, 0.07f, 0.02f));
            _mapChapterInfoText.fontStyle = FontStyle.Bold;
            SetRect(_mapChapterInfoText.rectTransform, new Vector2(0.14f, 0.485f), new Vector2(0.62f, 0.775f));

            // Treasure Armory Header + Full PopCap Treasure Room Button + Page Controls
            _mapTreasuresText = CreateText("EquippedTreasures", rightPanel.transform, 11, TextAnchor.MiddleLeft, new Color(0.16f, 0.07f, 0.02f));
            _mapTreasuresText.fontStyle = FontStyle.Bold;
            SetRect(_mapTreasuresText.rectTransform, new Vector2(0.12f, 0.40f), new Vector2(0.56f, 0.49f));

            var openTrRoomBtn = CreateStyledButton("OpenTreasureRoomBtn", rightPanel.transform, "ROOM", () =>
            {
                _audio.PlaySfx("click1", 0.85f);
                OpenTreasureRoom(null);
            }, null, new Color(0.52f, 0.30f, 0.08f), 11);
            SetRect(openTrRoomBtn.GetComponent<RectTransform>(), new Vector2(0.57f, 0.41f), new Vector2(0.75f, 0.485f));

            var prevTrBtn = CreateStyledButton("PrevTr", rightPanel.transform, "<", () =>
            {
                _treasurePage = (_treasurePage + 2) % 3;
                _audio.PlaySfx("click2", 0.7f);
                RefreshMapUI();
            }, null, new Color(0.38f, 0.24f, 0.12f), 14);
            SetRect(prevTrBtn.GetComponent<RectTransform>(), new Vector2(0.76f, 0.41f), new Vector2(0.84f, 0.485f));

            var nextTrBtn = CreateStyledButton("NextTr", rightPanel.transform, ">", () =>
            {
                _treasurePage = (_treasurePage + 1) % 3;
                _audio.PlaySfx("click2", 0.7f);
                RefreshMapUI();
            }, null, new Color(0.38f, 0.24f, 0.12f), 14);
            SetRect(nextTrBtn.GetComponent<RectTransform>(), new Vector2(0.85f, 0.41f), new Vector2(0.93f, 0.485f));

            // 10 Treasure Icons per page (2 rows x 5 cols, sized cleanly for 4:3 stage!)
            var trGridGo = CreatePanel("MapTreasureGrid", rightPanel.transform, new Color(0.12f, 0.07f, 0.03f, 0.75f));
            SetRect(trGridGo.GetComponent<RectTransform>(), new Vector2(0.12f, 0.175f), new Vector2(0.88f, 0.40f));
            var tglg = trGridGo.AddComponent<GridLayoutGroup>();
            tglg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            tglg.constraintCount = 5;
            tglg.cellSize = new Vector2(40, 38);
            tglg.spacing = new Vector2(4, 4);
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
                if (_curtains != null && _curtains.IsTransitioning) return;
                if (!_campaign.IsChapterPlayable(_selectedBookIdx, _selectedChapterIdx, _completedChapters))
                {
                    _audio.PlaySfx("word_invalid", 0.9f);
                    if (_campaign.IsAdventureCompleted(_completedChapters))
                        ShowMapToast("Adventure Mode completed! Challenge the Arena or Mini-Games!");
                    else if (_campaign.IsChapterCompleted(_selectedBookIdx, _selectedChapterIdx, _completedChapters))
                        ShowMapToast($"Book {_selectedBookIdx + 1} completed! Switch to Book {_selectedBookIdx + 2} above.");
                    else
                        ShowMapToast($"Locked! Complete Chapter {_selectedChapterIdx} first.");
                    return;
                }
                _audio.PlaySfx("v_go", 1.0f);
                int b = _selectedBookIdx;
                int c = _selectedChapterIdx;
                System.Action launchBattle = () =>
                {
                    if (_curtains != null)
                    {
                        string chTitle = (_db.Books.books != null && b < _db.Books.books.Length && c < _db.Books.books[b].chapters.Length)
                            ? $"Book {b + 1}, Chapter {c + 1}: {_db.Books.books[b].chapters[c].title}"
                            : $"Book {b + 1}, Chapter {c + 1}";
                        _curtains.PlayTransition(() => StartChapterBattle(b, c), true,
                            $"{chTitle}\n\n{CurtainTransitionOverlay.GetRandomTip()}", 0.48f);
                    }
                    else
                    {
                        StartChapterBattle(b, c);
                    }
                };

                // Exact PopCap readme.html line 139: once Lex owns 4+ Treasures, enter the Treasure Room before battle!
                if (_lex.UnlockedTreasures.Count >= 4 && _treasureRoomOverlay != null)
                    OpenTreasureRoom(launchBattle);
                else
                    launchBattle();
            });
            _mapEnterBtn = enterBtn;
            _mapEnterBtnImg = enterBtn.GetComponent<Image>();
            SetRect(enterBtn.GetComponent<RectTransform>(), new Vector2(0.12f, 0.04f), new Vector2(0.88f, 0.15f));
        }

        private void BuildBattleScreen(Transform root)
        {
            _battleScreen = CreatePanel("BattleScreen", root, new Color(0.10f, 0.02f, 0.02f));
            StretchFull(_battleScreen.GetComponent<RectTransform>());

            // Official PopCap Widescreen Crimson Velvet Side Curtains flanking the authentic 4:3 (800x600) Battle Stage!
            var wcL = CreatePanel("BattleCurtainL", _battleScreen.transform, Color.white, _db.GetSprite("Root/widescreen_left"));
            wcL.GetComponent<Image>().raycastTarget = false;
            SetRect(wcL.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(0.28f, 1f));
            var wcR = CreatePanel("BattleCurtainR", _battleScreen.transform, Color.white, _db.GetSprite("Root/widescreen_right"));
            wcR.GetComponent<Image>().raycastTarget = false;
            SetRect(wcR.GetComponent<RectTransform>(), new Vector2(0.72f, 0f), new Vector2(1f, 1f));

            // Discreet Mobile Touch Utility Dock on the outer right crimson curtain (outside the 800x600 PopCap stage!)
            var utilClr = CreateStyledButton("CurtainClearBtn", _battleScreen.transform, "CLEAR\nWORD", OnClearWordClicked,
                _db.GetSprite("Board/lore_plate"), new Color(0.32f, 0.22f, 0.14f), 13);
            SetRect(utilClr.GetComponent<RectTransform>(), new Vector2(0.845f, 0.65f), new Vector2(0.975f, 0.76f));

            var utilHint = CreateStyledButton("CurtainHintBtn", _battleScreen.transform, "WORD\nHINT", OnHintClicked,
                _db.GetSprite("Board/lore_plate_lit"), new Color(0.18f, 0.48f, 0.28f), 13);
            SetRect(utilHint.GetComponent<RectTransform>(), new Vector2(0.845f, 0.51f), new Vector2(0.975f, 0.62f));

            var utilBay = CreateStyledButton("CurtainBayToggle", _battleScreen.transform, "ENEMY\nLORE", () =>
            {
                _audio.PlaySfx("click1", 0.8f);
                SetRightBayMode(!_showEnemyLoreInRightBay);
            }, _db.GetSprite("Board/lore_plate"), new Color(0.38f, 0.14f, 0.14f), 13);
            _rightBayToggleText = utilBay.GetComponentInChildren<Text>();
            SetRect(utilBay.GetComponent<RectTransform>(), new Vector2(0.845f, 0.37f), new Vector2(0.975f, 0.48f));

            var muteBtn = CreateStyledButton("MuteBtn", _battleScreen.transform, "SFX: ON", () =>
            {
                _audio.ToggleMute();
                _muteBtnText.text = _audio.IsMuted ? "SFX: OFF" : "SFX: ON";
            }, _db.GetSprite("Board/lore_plate"), new Color(0.28f, 0.18f, 0.10f), 13);
            _muteBtnText = muteBtn.GetComponentInChildren<Text>();
            SetRect(muteBtn.GetComponent<RectTransform>(), new Vector2(0.845f, 0.25f), new Vector2(0.975f, 0.34f));

            // Compact Combat Log parchment scroll on the outer left crimson curtain (hidden when empty!)
            var logBar = CreatePanel("CombatLogBar", _battleScreen.transform, Color.white, _db.GetSprite("Root/sharedui_descripbox"));
            _combatLogBarGo = logBar;
            logBar.GetComponent<Image>().raycastTarget = false;
            SetRect(logBar.GetComponent<RectTransform>(), new Vector2(0.012f, 0.24f), new Vector2(0.172f, 0.56f));
            _combatLogText = CreateText("CombatLog", logBar.transform, 12, TextAnchor.MiddleCenter, new Color(0.16f, 0.07f, 0.02f));
            _combatLogText.fontStyle = FontStyle.Bold;
            _combatLogText.raycastTarget = false;
            SetRect(_combatLogText.rectTransform, new Vector2(0.10f, 0.12f), new Vector2(0.90f, 0.88f));

            // AUTHENTIC 4:3 (800x600) POPCAP BATTLE STAGE — pixel-exact proportions matching original PC Bookworm Adventures Deluxe!
            _battleStage = CreatePanel("BattleStage800x600", _battleScreen.transform, Color.black);
            var stageRt = _battleStage.GetComponent<RectTransform>();
            stageRt.anchorMin = new Vector2(0.5f, 0f);
            stageRt.anchorMax = new Vector2(0.5f, 1f);
            stageRt.pivot = new Vector2(0.5f, 0.5f);
            stageRt.offsetMin = Vector2.zero;
            stageRt.offsetMax = Vector2.zero;
            var stageArf = _battleStage.AddComponent<AspectRatioFitter>();
            stageArf.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
            stageArf.aspectRatio = 800f / 600f;

            // 1. SCROLLING ARENA STAGE (`y: 0.505 .. 0.992` inside 800x600 stage, behind ui_top & ui_bottom1!)
            var arenaContainer = CreatePanel("ArenaStage", _battleStage.transform, new Color(0.10f, 0.07f, 0.04f));
            arenaContainer.AddComponent<RectMask2D>();
            _arenaStageRect = arenaContainer.GetComponent<RectTransform>();
            SetRect(_arenaStageRect, new Vector2(0f, 0.505f), new Vector2(1f, 0.992f));

            var bg1 = CreatePanel("ArenaBg1", arenaContainer.transform, Color.white);
            _arenaBgImage = bg1.GetComponent<Image>();
            _arenaBgImage.raycastTarget = false;
            SetRect(_arenaBgImage.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f));

            var bg2 = CreatePanel("ArenaBg2", arenaContainer.transform, Color.white);
            _arenaBgImage2 = bg2.GetComponent<Image>();
            _arenaBgImage2.raycastTarget = false;
            SetRect(_arenaBgImage2.rectTransform, new Vector2(1f, 0f), new Vector2(2f, 1f));

            // Official PopCap fx_powerup.pam effectloop ("Powered Up!" radiant green up-arrow + rising green energy orbs behind Lex!)
            var auraGo = CreatePanel("LexPowerAura", arenaContainer.transform, Color.white);
            _lexPowerAuraImage = auraGo.GetComponent<Image>();
            _lexPowerAuraImage.preserveAspect = true;
            _lexPowerAuraImage.raycastTarget = false;
            _lexPowerAuraImage.enabled = false;
            SetRect(_lexPowerAuraImage.rectTransform, new Vector2(0.05f, 0.04f), new Vector2(0.35f, 0.82f));

            // Full-Body Animated Lex standing on left arena ground
            var lexGo = CreatePanel("LexSprite", arenaContainer.transform, Color.white, _db.GetLexPose("idle"));
            _lexSpriteImage = lexGo.GetComponent<Image>();
            _lexSpriteImage.preserveAspect = true;
            _lexBaseMin = new Vector2(0.08f, 0.06f);
            _lexBaseMax = new Vector2(0.32f, 0.72f);
            SetRect(_lexSpriteImage.rectTransform, _lexBaseMin, _lexBaseMax);
            var lexBtn = lexGo.AddComponent<Button>();
            lexBtn.transition = Selectable.Transition.None;
            lexBtn.onClick.AddListener(OnLexTouched);
            _lexAnim = lexGo.AddComponent<PopCapSpriteAnimator>();
            _lexAnim.Initialize(_lexSpriteImage);
            _lexAnim.LoadCharacter("Lex", _db, _db.GetLexPose("idle"));

            // Official PopCap Potion Drink PAM Overlay right over Lex (potion_heal, potion_powerup, potion_purify!)
            var lexPotFxGo = CreatePanel("LexPotionFx", arenaContainer.transform, Color.white);
            _lexPotionFxImage = lexPotFxGo.GetComponent<Image>();
            _lexPotionFxImage.preserveAspect = true;
            _lexPotionFxImage.raycastTarget = false;
            _lexPotionFxImage.enabled = false;
            SetRect(_lexPotionFxImage.rectTransform, new Vector2(0.04f, 0.06f), new Vector2(0.36f, 0.86f));

            // Full-Body Animated Enemy standing on right arena ground
            var enemyGo = CreatePanel("EnemySprite", arenaContainer.transform, Color.white);
            _enemySpriteImage = enemyGo.GetComponent<Image>();
            _enemySpriteImage.preserveAspect = true;
            _enemyBaseMin = new Vector2(0.65f, 0.06f);
            _enemyBaseMax = new Vector2(0.96f, 0.78f);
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
            SetRect(_gravestoneGlowImage.rectTransform, new Vector2(0.72f, 0.05f), new Vector2(0.90f, 0.24f));

            var graveGo = CreatePanel("Gravestone", arenaContainer.transform, Color.white, _db.GetSprite("Sliced/gravestone_9"));
            _gravestoneImage = graveGo.GetComponent<Image>();
            _gravestoneImage.preserveAspect = true;
            _gravestoneImage.raycastTarget = false;
            _gravestoneImage.enabled = false;
            SetRect(_gravestoneImage.rectTransform, new Vector2(0.74f, 0.08f), new Vector2(0.88f, 0.56f));

            var graveSmokeGo = CreatePanel("GravestoneSmoke", arenaContainer.transform, Color.white, _db.GetSprite("Sliced/gravestone_smoke_4"));
            _gravestoneSmokeImage = graveSmokeGo.GetComponent<Image>();
            _gravestoneSmokeImage.preserveAspect = true;
            _gravestoneSmokeImage.raycastTarget = false;
            _gravestoneSmokeImage.enabled = false;
            SetRect(_gravestoneSmokeImage.rectTransform, new Vector2(0.73f, 0.05f), new Vector2(0.89f, 0.34f));

            // Authentic PopCap Gravestone.luc "+<N> xp" floating counter directly above the gravestone!
            _gravestoneXpText = CreateText("GravestoneXpText", arenaContainer.transform, 22, TextAnchor.MiddleCenter, new Color(0.58f, 0.97f, 1f));
            _gravestoneXpText.fontStyle = FontStyle.Bold;
            _gravestoneXpText.raycastTarget = false;
            AddOutline(_gravestoneXpText.gameObject, Color.black);
            _gravestoneXpText.enabled = false;
            SetRect(_gravestoneXpText.rectTransform, new Vector2(0.68f, 0.52f), new Vector2(0.94f, 0.72f));

            // Authentic PopCap Pure-White Comic Enemy Speech Bubble (matches Image 6 "BY THE FIST OF ARES! A MONSTER!")
            _enemySpeechBubble = CreatePanel("EnemySpeechBubble", arenaContainer.transform, Color.white);
            SetRect(_enemySpeechBubble.GetComponent<RectTransform>(), new Vector2(0.35f, 0.56f), new Vector2(0.65f, 0.80f));
            _enemySpeechBubble.GetComponent<Image>().raycastTarget = false;
            AddOutline(_enemySpeechBubble, Color.black);
            var sbArrow = CreatePanel("BubbleArrow", _enemySpeechBubble.transform, Color.white, _db.GetSprite("Characters/wordbubble_downarrow"));
            sbArrow.GetComponent<Image>().raycastTarget = false;
            var sbRt = sbArrow.GetComponent<RectTransform>();
            SetRect(sbRt, new Vector2(0.96f, 0.34f), new Vector2(1.08f, 0.54f));
            sbRt.localEulerAngles = new Vector3(0f, 0f, 90f);
            _enemySpeechText = CreateText("BubbleText", _enemySpeechBubble.transform, 14, TextAnchor.MiddleCenter, Color.black);
            ApplyPopCapFont(_enemySpeechText, _comicFont, 0.92f);
            _enemySpeechText.raycastTarget = false;
            SetRect(_enemySpeechText.rectTransform, new Vector2(0.05f, 0.06f), new Vector2(0.95f, 0.94f));
            _enemySpeechBubble.SetActive(false);

            // Real PopCap Status Icon Badges beneath Lex's & Enemy's hearts!
            BuildStatusIconRow(arenaContainer.transform, "LexStatusIcons", new Vector2(0.02f, 0.62f), new Vector2(0.28f, 0.74f), TextAnchor.MiddleLeft, _lexStatusIcons, _lexStatusCounts);
            BuildStatusIconRow(arenaContainer.transform, "EnemyStatusIcons", new Vector2(0.72f, 0.62f), new Vector2(0.98f, 0.74f), TextAnchor.MiddleRight, _enemyStatusIcons, _enemyStatusCounts);

            // Authentic PopCap Pure-White Lex Comic Speech Bubble directly above Lex's glasses (cleanly BELOW Lex's red hearts!)
            _lexSpeechBubble = CreatePanel("LexSpeechBubble", arenaContainer.transform, Color.white);
            SetRect(_lexSpeechBubble.GetComponent<RectTransform>(), new Vector2(0.08f, 0.60f), new Vector2(0.30f, 0.74f));
            _lexSpeechBubble.GetComponent<Image>().raycastTarget = false;
            AddOutline(_lexSpeechBubble, Color.black);
            var lbArrow = CreatePanel("LexBubbleArrow", _lexSpeechBubble.transform, Color.white, _db.GetSprite("Characters/wordbubble_downarrow"));
            lbArrow.GetComponent<Image>().raycastTarget = false;
            SetRect(lbArrow.GetComponent<RectTransform>(), new Vector2(0.45f, -0.24f), new Vector2(0.55f, 0.03f));
            _lexSpeechText = CreateText("LexBubbleText", _lexSpeechBubble.transform, 13, TextAnchor.MiddleCenter, Color.black);
            ApplyPopCapFont(_lexSpeechText, _comicFont, 0.92f);
            _lexSpeechText.raycastTarget = false;
            SetRect(_lexSpeechText.rectTransform, new Vector2(0.05f, 0.06f), new Vector2(0.95f, 0.94f));
            _lexSpeechBubble.SetActive(false);

            // Real PopCap Lex Stats Inspection Box (`Board/statsbox.png`)
            _lexStatsPopup = CreatePanel("LexStatsPopup", arenaContainer.transform, Color.white, _db.GetSprite("Board/statsbox"));
            SetRect(_lexStatsPopup.GetComponent<RectTransform>(), new Vector2(0.28f, 0.10f), new Vector2(0.68f, 0.80f));
            var lexStatsClose = _lexStatsPopup.AddComponent<Button>();
            lexStatsClose.transition = Selectable.Transition.None;
            lexStatsClose.onClick.AddListener(() => _lexStatsPopup.SetActive(false));

            _lexStatsHpVal = CreateText("StatHP", _lexStatsPopup.transform, 13, TextAnchor.MiddleLeft, new Color(1f, 0.65f, 0.65f));
            _lexStatsHpVal.fontStyle = FontStyle.Bold; _lexStatsHpVal.raycastTarget = false;
            SetRect(_lexStatsHpVal.rectTransform, new Vector2(0.16f, 0.76f), new Vector2(0.35f, 0.96f));

            _lexStatsAtkVal = CreateText("StatATK", _lexStatsPopup.transform, 13, TextAnchor.MiddleLeft, new Color(0.55f, 1f, 0.55f));
            _lexStatsAtkVal.fontStyle = FontStyle.Bold; _lexStatsAtkVal.raycastTarget = false;
            SetRect(_lexStatsAtkVal.rectTransform, new Vector2(0.39f, 0.76f), new Vector2(0.65f, 0.96f));

            _lexStatsDefVal = CreateText("StatDEF", _lexStatsPopup.transform, 13, TextAnchor.MiddleLeft, new Color(0.55f, 0.88f, 1f));
            _lexStatsDefVal.fontStyle = FontStyle.Bold; _lexStatsDefVal.raycastTarget = false;
            SetRect(_lexStatsDefVal.rectTransform, new Vector2(0.76f, 0.76f), new Vector2(0.98f, 0.96f));

            _lexStatsBodyText = CreateText("StatBody", _lexStatsPopup.transform, 12, TextAnchor.UpperLeft, new Color(1f, 0.95f, 0.82f));
            _lexStatsBodyText.fontStyle = FontStyle.Bold; _lexStatsBodyText.raycastTarget = false;
            SetRect(_lexStatsBodyText.rectTransform, new Vector2(0.06f, 0.06f), new Vector2(0.94f, 0.72f));
            _lexStatsPopup.SetActive(false);

            // Compact Enemy Quick-Inspect Card (shown when tapping enemy, while right velvet bay also flips to Enemy Lore!)
            _enemyInfoPopup = CreatePanel("EnemyInfoPopup", arenaContainer.transform, new Color(0.10f, 0.06f, 0.03f, 0.94f));
            SetRect(_enemyInfoPopup.GetComponent<RectTransform>(), new Vector2(0.30f, 0.10f), new Vector2(0.68f, 0.80f));
            AddOutline(_enemyInfoPopup, new Color(0.95f, 0.74f, 0.22f, 1f));
            var enemyInfoClose = _enemyInfoPopup.AddComponent<Button>();
            enemyInfoClose.transition = Selectable.Transition.None;
            enemyInfoClose.onClick.AddListener(() => _enemyInfoPopup.SetActive(false));

            _enemyInfoTitleText = CreateText("EnemyInfoTitle", _enemyInfoPopup.transform, 15, TextAnchor.MiddleCenter, new Color(1f, 0.88f, 0.30f));
            _enemyInfoTitleText.fontStyle = FontStyle.Bold; _enemyInfoTitleText.raycastTarget = false;
            AddOutline(_enemyInfoTitleText.gameObject, Color.black);
            SetRect(_enemyInfoTitleText.rectTransform, new Vector2(0.05f, 0.76f), new Vector2(0.95f, 0.96f));

            _enemyInfoBodyText = CreateText("EnemyInfoBody", _enemyInfoPopup.transform, 12, TextAnchor.UpperLeft, new Color(1f, 0.94f, 0.82f));
            _enemyInfoBodyText.fontStyle = FontStyle.Bold; _enemyInfoBodyText.raycastTarget = false;
            SetRect(_enemyInfoBodyText.rectTransform, new Vector2(0.06f, 0.06f), new Vector2(0.94f, 0.75f));
            _enemyInfoPopup.SetActive(false);

            // Boss Banner
            var bossGo = CreatePanel("BossBanner", arenaContainer.transform, Color.white, _db.GetSprite("Board/bossbanner"));
            _bossBannerImage = bossGo.GetComponent<Image>();
            _bossBannerImage.preserveAspect = true;
            _bossBannerImage.raycastTarget = false;
            SetRect(_bossBannerImage.rectTransform, new Vector2(0.34f, 0.68f), new Vector2(0.66f, 0.86f));
            var bossLbl = CreateText("BossLbl", bossGo.transform, 13, TextAnchor.MiddleCenter, new Color(0.45f, 0.04f, 0.02f));
            bossLbl.fontStyle = FontStyle.Bold;
            bossLbl.text = "★ BOSS BATTLE ★";
            bossLbl.raycastTarget = false;
            SetRect(bossLbl.rectTransform, new Vector2(0.14f, 0.24f), new Vector2(0.86f, 0.80f));
            bossGo.SetActive(false);

            // Authentic PopCap BattleEngine.luc (protos 88-90) End-of-Chapter Carved Stone Treasure Altar + altar_glow1..3 + altarfire.pam + crystal bubbled Treasure!
            var endAltarGo = new GameObject("EndChapterTreasureAltar");
            endAltarGo.transform.SetParent(arenaContainer.transform, false);
            _endAltarRoot = endAltarGo.AddComponent<RectTransform>();
            SetRect(_endAltarRoot, new Vector2(0.56f, 0.06f), new Vector2(0.98f, 0.88f));

            for (int g = 0; g < 3; g++)
            {
                var agGo = CreatePanel($"AltarGlow_{g}", endAltarGo.transform, Color.white, _db.GetSprite($"Board/altar_glow{g + 1}"));
                _endAltarGlows[g] = agGo.GetComponent<Image>();
                _endAltarGlows[g].preserveAspect = true;
                _endAltarGlows[g].raycastTarget = false;
                SetRect(_endAltarGlows[g].rectTransform, new Vector2(0.18f, 0.16f), new Vector2(0.82f, 1.00f));
            }
            var afGo = CreatePanel("AltarFireFx", endAltarGo.transform, Color.white);
            _endAltarFireImg = afGo.GetComponent<Image>();
            _endAltarFireImg.preserveAspect = true;
            _endAltarFireImg.raycastTarget = false;
            SetRect(_endAltarFireImg.rectTransform, new Vector2(0.26f, 0.18f), new Vector2(0.74f, 0.78f));

            var aStoneGo = CreatePanel("AltarStone", endAltarGo.transform, Color.white, _db.GetSprite("Board/altar"));
            _endAltarStoneImg = aStoneGo.GetComponent<Image>();
            _endAltarStoneImg.preserveAspect = true;
            _endAltarStoneImg.raycastTarget = false;
            SetRect(_endAltarStoneImg.rectTransform, new Vector2(0.02f, 0.00f), new Vector2(0.98f, 0.34f));

            var aBubGo = CreatePanel("AltarTreasureBubble", endAltarGo.transform, Color.white, _db.GetSprite("Board/altar_bubble"));
            _endAltarBubbleImg = aBubGo.GetComponent<Image>();
            _endAltarBubbleImg.preserveAspect = true;
            _endAltarBubbleImg.raycastTarget = false;
            SetRect(_endAltarBubbleImg.rectTransform, new Vector2(0.32f, 0.42f), new Vector2(0.68f, 0.82f));

            var aTrGo = CreatePanel("AltarFloatingTreasure", aBubGo.transform, Color.white, _db.GetTreasureSprite(0));
            _endAltarTreasureImg = aTrGo.GetComponent<Image>();
            _endAltarTreasureImg.preserveAspect = true;
            _endAltarTreasureImg.raycastTarget = false;
            SetRect(_endAltarTreasureImg.rectTransform, new Vector2(0.18f, 0.18f), new Vector2(0.82f, 0.82f));
            endAltarGo.SetActive(false);

            var aFlashGo = CreatePanel("EndAltarWhiteFlash", _battleStage.transform, new Color(1f, 1f, 1f, 0f));
            _endAltarWhiteFlash = aFlashGo.GetComponent<Image>();
            _endAltarWhiteFlash.raycastTarget = false;
            _endAltarWhiteFlash.enabled = false;
            StretchFull(_endAltarWhiteFlash.rectTransform);

            _lexStatusText = CreateText("LexStatus", arenaContainer.transform, 11, TextAnchor.MiddleLeft, new Color(0.65f, 1f, 0.65f));
            _lexStatusText.raycastTarget = false;
            AddOutline(_lexStatusText.gameObject, Color.black);
            SetRect(_lexStatusText.rectTransform, new Vector2(0.02f, 0.56f), new Vector2(0.34f, 0.64f));

            _enemyStatusText = CreateText("EnemyStatus", arenaContainer.transform, 11, TextAnchor.MiddleRight, new Color(1f, 0.78f, 0.45f));
            _enemyStatusText.raycastTarget = false;
            AddOutline(_enemyStatusText.gameObject, Color.black);
            SetRect(_enemyStatusText.rectTransform, new Vector2(0.66f, 0.56f), new Vector2(0.98f, 0.64f));

            // Authentic PopCap Lex Peeking Hint Banner (`Root/lexhint.png`)
            _lexHintBanner = CreatePanel("LexHintBanner", arenaContainer.transform, Color.white, _db.GetSprite("Root/lexhint"));
            _lexHintBanner.GetComponent<Image>().preserveAspect = true;
            _lexHintBanner.GetComponent<Image>().raycastTarget = false;
            SetRect(_lexHintBanner.GetComponent<RectTransform>(), new Vector2(0.24f, 0.50f), new Vector2(0.76f, 0.88f));
            _lexHintBannerText = CreateText("LexHintText", _lexHintBanner.transform, 14, TextAnchor.MiddleCenter, new Color(0.18f, 0.08f, 0.02f));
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
            SetRect(_overkillBannerImage.rectTransform, new Vector2(0.22f, 0.44f), new Vector2(0.78f, 0.76f));

            var stGo = CreatePanel("StatusBanner", arenaContainer.transform, Color.white);
            _statusBannerImage = stGo.GetComponent<Image>();
            _statusBannerImage.preserveAspect = true;
            _statusBannerImage.raycastTarget = false;
            _statusBannerImage.enabled = false;
            SetRect(_statusBannerImage.rectTransform, new Vector2(0.24f, 0.34f), new Vector2(0.76f, 0.60f));

            var msGo = CreatePanel("MilestoneBanner", arenaContainer.transform, Color.white);
            _milestoneBannerImage = msGo.GetComponent<Image>();
            _milestoneBannerImage.preserveAspect = true;
            _milestoneBannerImage.raycastTarget = false;
            _milestoneBannerImage.enabled = false;
            SetRect(_milestoneBannerImage.rectTransform, new Vector2(0.20f, 0.22f), new Vector2(0.80f, 0.80f));

            _floatingBannerText = CreateText("FloatingBanner", arenaContainer.transform, 30, TextAnchor.MiddleCenter, new Color(1f, 0.94f, 0.22f));
            _floatingBannerText.fontStyle = FontStyle.Bold;
            _floatingBannerText.raycastTarget = false;
            AddOutline(_floatingBannerText.gameObject, Color.black);
            _floatingBannerText.enabled = false;
            SetRect(_floatingBannerText.rectTransform, new Vector2(0.22f, 0.12f), new Vector2(0.78f, 0.52f));

            // 2. TOP POPCAP HEADER BAR (`ui_top.png` 800x52 -> exact top 8.7% of 800x600 stage!)
            var topHeader = CreatePanel("UITopHeader", _battleStage.transform, Color.white, _db.GetSprite("Board/ui_top"));
            _topHeaderBgImage = topHeader.GetComponent<Image>();
            SetRect(topHeader.GetComponent<RectTransform>(), new Vector2(0f, 0.913f), new Vector2(1f, 1.000f));

            // Cyan XP Progress Bar nested PIXEL-EXACTLY inside ui_top's dark left bevel slot (Lex.luc: mXPBarX=79, mXPBarY=1, 112x22 on 800x52)!
            var xpEmptyGo = CreatePanel("XPBarEmpty", topHeader.transform, Color.white, _db.GetSprite("Root/XPBar_empty"));
            xpEmptyGo.GetComponent<Image>().raycastTarget = false;
            _xpBarEmptyRect = xpEmptyGo.GetComponent<RectTransform>();
            SetRect(_xpBarEmptyRect, new Vector2(0.0988f, 0.558f), new Vector2(0.2388f, 0.981f));

            var xpFillGo = CreatePanel("XPBarFill", xpEmptyGo.transform, Color.white, _db.GetSprite("Root/XPBar_filled"));
            _xpBarFillImage = xpFillGo.GetComponent<Image>();
            _xpBarFillImage.type = Image.Type.Filled;
            _xpBarFillImage.fillMethod = Image.FillMethod.Horizontal;
            _xpBarFillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
            _xpBarFillImage.raycastTarget = false;
            SetRect(_xpBarFillImage.rectTransform, Vector2.zero, Vector2.one);

            // Authentic PopCap Gravestone.luc:DrawXPBarPulsing (`Board/xpbar_glow` luminance-keyed alpha!)
            var xpGlowGo = CreatePanel("XPBarGlow", xpEmptyGo.transform, new Color(0.75f, 1f, 1f, 0f), _db.GetSprite("Sliced/xpbar_glow_alpha"));
            _xpBarGlowImage = xpGlowGo.GetComponent<Image>();
            _xpBarGlowImage.raycastTarget = false;
            _xpBarGlowImage.enabled = false;
            SetRect(_xpBarGlowImage.rectTransform, new Vector2(0.015f, 0.04f), new Vector2(0.985f, 0.96f));

            var xpFlashGo = CreatePanel("XPBarFlash", xpEmptyGo.transform, new Color(0.6f, 1f, 1f, 0f), _db.GetSprite("Root/xpbar_effect"));
            _xpBarFlashImage = xpFlashGo.GetComponent<Image>();
            _xpBarFlashImage.raycastTarget = false;
            _xpBarFlashImage.enabled = false;
            SetRect(_xpBarFlashImage.rectTransform, new Vector2(-0.35f, -0.8f), new Vector2(1.35f, 1.8f));

            // Lex's Red Hearts Row directly BELOW ui_top's left bevel (exact match to original PC screenshot!)
            var lexHeartsRow = new GameObject("LexHearts");
            lexHeartsRow.transform.SetParent(_battleStage.transform, false);
            SetRect(lexHeartsRow.AddComponent<RectTransform>(), new Vector2(0.014f, 0.870f), new Vector2(0.30f, 0.912f));
            var lhl = lexHeartsRow.AddComponent<HorizontalLayoutGroup>();
            lhl.spacing = 2; lhl.childForceExpandWidth = false; lhl.childForceExpandHeight = false;
            lhl.childAlignment = TextAnchor.MiddleLeft;
            for (int i = 0; i < MaxHeartIcons; i++)
            {
                var h = CreatePanel($"LexH_{i}", lexHeartsRow.transform, Color.white, _db.GetSprite("Sliced/heart_4"));
                var le = h.AddComponent<LayoutElement>();
                le.preferredWidth = 22; le.preferredHeight = 20;
                _lexHearts[i] = h.GetComponent<Image>();
                _lexHearts[i].preserveAspect = true;
                _lexHearts[i].raycastTarget = false;
            }

            _lexHpLabelText = CreateText("LexHpNum", _battleStage.transform, 10, TextAnchor.MiddleLeft, new Color(1f, 0.96f, 0.85f, 0f));
            _lexHpLabelText.fontStyle = FontStyle.Bold;
            _lexHpLabelText.raycastTarget = false;
            _lexHpLabelText.enabled = false;
            SetRect(_lexHpLabelText.rectTransform, new Vector2(0.015f, 0.844f), new Vector2(0.24f, 0.872f));

            // Chapter Title inside top center golden ribbon of ui_top.png
            _battleHeaderText = CreateText("BattleHeader", topHeader.transform, 14, TextAnchor.MiddleCenter, new Color(0.14f, 0.06f, 0.01f));
            ApplyPopCapFont(_battleHeaderText, _uiBoldFont, 0.90f);
            _battleHeaderText.raycastTarget = false;
            SetRect(_battleHeaderText.rectTransform, new Vector2(0.31f, 0.48f), new Vector2(0.69f, 0.96f));

            // REAL POPCAP BATTLE MINI-MAP inside the exact center cutout of ui_top.png!
            var mmGo = CreatePanel("BattleMiniMap", topHeader.transform, Color.white, _db.GetMiniMapSprite(0, 0));
            _battleMiniMapImage = mmGo.GetComponent<Image>();
            _battleMiniMapImage.raycastTarget = false;
            SetRect(_battleMiniMapImage.rectTransform, new Vector2(0.354f, 0.06f), new Vector2(0.648f, 0.44f));

            var mmTrackGo = CreatePanel("MMTrack", mmGo.transform, new Color(0.10f, 0.06f, 0.02f, 0.85f));
            mmTrackGo.GetComponent<Image>().raycastTarget = false;
            SetRect(mmTrackGo.GetComponent<RectTransform>(), new Vector2(0.04f, 0.0f), new Vector2(0.96f, 0.24f));

            var mmProgGo = CreatePanel("MMProgressBar", mmGo.transform, new Color(1f, 0.88f, 0.16f, 0.98f));
            _miniMapProgressFill = mmProgGo.GetComponent<Image>();
            _miniMapProgressFill.raycastTarget = false;
            SetRect(_miniMapProgressFill.rectTransform, new Vector2(0.04f, 0.02f), new Vector2(0.10f, 0.22f));

            var mmDotSp = _db.GetSprite("Sliced/map_dot_0");
            for (int i = 0; i < _miniMapWaveDots.Length; i++)
            {
                var d = CreatePanel($"MMDot_{i}", mmGo.transform, Color.white, mmDotSp);
                var drt = d.GetComponent<RectTransform>();
                drt.sizeDelta = new Vector2(9, 9);
                _miniMapWaveDots[i] = d.GetComponent<Image>();
                _miniMapWaveDots[i].raycastTarget = false;
            }

            var bossMini = CreatePanel("MMBossPin", mmGo.transform, Color.white, _db.GetMiniMapBossIcon(0, 0));
            _miniMapBossPin = bossMini.GetComponent<Image>();
            _miniMapBossPin.preserveAspect = true;
            _miniMapBossPin.raycastTarget = false;
            var bossMiniRt = _miniMapBossPin.rectTransform;
            bossMiniRt.anchorMin = new Vector2(0.91f, 0.52f);
            bossMiniRt.anchorMax = new Vector2(0.91f, 0.52f);
            bossMiniRt.anchoredPosition = Vector2.zero;
            bossMiniRt.sizeDelta = new Vector2(22, 22);

            var lexMini = CreatePanel("MMLexPin", mmGo.transform, Color.white, _db.GetMiniMapLexIcon());
            lexMini.GetComponent<Image>().preserveAspect = true;
            lexMini.GetComponent<Image>().raycastTarget = false;
            _miniMapLexPin = lexMini.GetComponent<RectTransform>();
            _miniMapLexPin.sizeDelta = new Vector2(24, 24);

            // Timed Arena Mode Countdown Bar
            _arenaTimerContainer = CreatePanel("ArenaTimerBar", topHeader.transform, Color.white, _db.GetSprite("Board/timerbar_arena"));
            _arenaTimerContainer.GetComponent<Image>().raycastTarget = false;
            SetRect(_arenaTimerContainer.GetComponent<RectTransform>(), new Vector2(0.354f, 0.05f), new Vector2(0.648f, 0.45f));

            var tFillGo = CreatePanel("ArenaTimerFill", _arenaTimerContainer.transform, Color.white, _db.GetSprite("Board/timerbarfill_arena"));
            _arenaTimerFillImage = tFillGo.GetComponent<Image>();
            _arenaTimerFillImage.type = Image.Type.Filled;
            _arenaTimerFillImage.fillMethod = Image.FillMethod.Horizontal;
            _arenaTimerFillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
            _arenaTimerFillImage.raycastTarget = false;
            SetRect(_arenaTimerFillImage.rectTransform, new Vector2(0.05f, 0.22f), new Vector2(0.95f, 0.78f));

            _arenaTimerText = CreateText("ArenaTimerTxt", _arenaTimerContainer.transform, 11, TextAnchor.MiddleCenter, Color.white);
            _arenaTimerText.fontStyle = FontStyle.Bold;
            _arenaTimerText.raycastTarget = false;
            AddOutline(_arenaTimerText.gameObject, Color.black);
            StretchFull(_arenaTimerText.rectTransform);
            _arenaTimerContainer.SetActive(false);

            // Enemy Name centered inside ui_top's right dark bevel box!
            _enemyNameLabelText = CreateText("EnemyName", topHeader.transform, 14, TextAnchor.MiddleCenter, new Color(1f, 0.94f, 0.80f));
            ApplyPopCapFont(_enemyNameLabelText, _uiBoldFont, 0.90f);
            _enemyNameLabelText.raycastTarget = false;
            AddOutline(_enemyNameLabelText.gameObject, Color.black);
            SetRect(_enemyNameLabelText.rectTransform, new Vector2(0.775f, 0.46f), new Vector2(0.985f, 0.92f));

            // Enemy's Red Hearts Row directly BELOW ui_top's right bevel (exact match to original PC screenshot!)
            var enemyHeartsRow = new GameObject("EnemyHearts");
            enemyHeartsRow.transform.SetParent(_battleStage.transform, false);
            SetRect(enemyHeartsRow.AddComponent<RectTransform>(), new Vector2(0.70f, 0.870f), new Vector2(0.986f, 0.912f));
            var ehl = enemyHeartsRow.AddComponent<HorizontalLayoutGroup>();
            ehl.spacing = 2; ehl.childForceExpandWidth = false; ehl.childForceExpandHeight = false;
            ehl.childAlignment = TextAnchor.MiddleRight;
            for (int i = 0; i < MaxHeartIcons; i++)
            {
                var h = CreatePanel($"EnemyH_{i}", enemyHeartsRow.transform, Color.white, _db.GetSprite("Sliced/heart_4"));
                var le = h.AddComponent<LayoutElement>();
                le.preferredWidth = 22; le.preferredHeight = 20;
                _enemyHearts[i] = h.GetComponent<Image>();
                _enemyHearts[i].preserveAspect = true;
                _enemyHearts[i].raycastTarget = false;
            }

            // 3. FLOATING ARENA SPELLED WORD TILES (high center sky between Lex & Enemy — NO stone altar blocking rail!)
            var altarGlowGo = CreatePanel("AltarGlowBeam", _battleStage.transform, new Color(0.55f, 0.88f, 1f, 0.72f), _db.GetSprite("Board/altar_glow2"));
            _altarGlowBeamImage = altarGlowGo.GetComponent<Image>();
            _altarGlowBeamImage.raycastTarget = false;
            _altarGlowBeamImage.enabled = false;
            SetRect(_altarGlowBeamImage.rectTransform, new Vector2(0.24f, 0.63f), new Vector2(0.76f, 0.89f));

            var bubL = CreatePanel("AltarBubbleL", _battleStage.transform, Color.white, _db.GetSprite("Board/altar_bubble"));
            _altarBubbleLeft = bubL.GetComponent<Image>();
            _altarBubbleLeft.preserveAspect = true;
            _altarBubbleLeft.raycastTarget = false;
            _altarBubbleLeft.enabled = false;
            SetRect(_altarBubbleLeft.rectTransform, new Vector2(0.32f, 0.68f), new Vector2(0.38f, 0.78f));

            var bubR = CreatePanel("AltarBubbleR", _battleStage.transform, Color.white, _db.GetSprite("Board/altar_bubble"));
            _altarBubbleRight = bubR.GetComponent<Image>();
            _altarBubbleRight.preserveAspect = true;
            _altarBubbleRight.raycastTarget = false;
            _altarBubbleRight.enabled = false;
            SetRect(_altarBubbleRight.rectTransform, new Vector2(0.62f, 0.68f), new Vector2(0.68f, 0.78f));

            var altarRow = new GameObject("AltarTilesRow");
            altarRow.transform.SetParent(_battleStage.transform, false);
            _altarTilesRowRect = altarRow.AddComponent<RectTransform>();
            SetRect(_altarTilesRowRect, new Vector2(0.14f, 0.675f), new Vector2(0.86f, 0.835f));

            for (int i = 0; i < MaxAltarTiles; i++)
            {
                int slotIdx = i;
                var st = CreatePanel($"AltarTile_{i}", altarRow.transform, Color.white, _db.GetSprite("Sliced/tile_basic_selected"));
                var stRt = st.GetComponent<RectTransform>();
                stRt.anchorMin = new Vector2(0.5f, 0.5f);
                stRt.anchorMax = new Vector2(0.5f, 0.5f);
                stRt.pivot = new Vector2(0.5f, 0.5f);
                stRt.sizeDelta = new Vector2(60, 60);
                stRt.anchoredPosition = Vector2.zero;
                _altarSlotRects[i] = stRt;
                var btn = st.AddComponent<Button>();
                btn.onClick.AddListener(() => OnAltarTileClicked(slotIdx));

                // Official PopCap Tile.luc outer wordpower_glow (150x150 with exact 50x50 cutout -> -1.0..2.0 wraps seamlessly!)
                var wpGlowGo = CreatePanel("WordGlow", st.transform, Color.white, _db.GetSprite("Sliced/wp_glow_mid_sml"));
                var wpGlowImg = wpGlowGo.GetComponent<Image>();
                wpGlowImg.raycastTarget = false;
                wpGlowImg.enabled = false;
                SetRect(wpGlowGo.GetComponent<RectTransform>(), new Vector2(-1.0f, -1.0f), new Vector2(2.0f, 2.0f));

                // Official PopCap Gem outer glow when a power/gem tile sits in the spelled word!
                var gemGlowGo = CreatePanel("AltarGemGlow", st.transform, Color.white);
                var gemGlowImg = gemGlowGo.GetComponent<Image>();
                gemGlowImg.raycastTarget = false;
                gemGlowImg.enabled = false;
                SetRect(gemGlowGo.GetComponent<RectTransform>(), new Vector2(-0.46f, -0.46f), new Vector2(1.46f, 1.46f));

                // Official PopCap Tile.luc inner bevel highlight (50x50 wp_glow_in_left/mid/right!)
                var inGlowGo = CreatePanel("InnerGlow", st.transform, Color.white, _db.GetSprite("Sliced/wp_glow_in_mid"));
                var inGlowImg = inGlowGo.GetComponent<Image>();
                inGlowImg.raycastTarget = false;
                inGlowImg.enabled = false;
                StretchFull(inGlowGo.GetComponent<RectTransform>());

                var txt = CreateText("Char", st.transform, 30, TextAnchor.MiddleCenter, Color.white);
                ApplyPopCapFont(txt, _tileFont, 1.0f);
                txt.horizontalOverflow = HorizontalWrapMode.Overflow;
                txt.verticalOverflow = VerticalWrapMode.Overflow;
                txt.raycastTarget = false;
                // Offset +10% upward to compensate for CooperBlack24 descender space so capital letters sit dead-center!
                SetRect(txt.rectTransform, new Vector2(0f, 0.10f), new Vector2(1f, 1.10f));

                // Official PopCap Pip rivet in the bottom-right bevel of every spelled tile (matches B E D S!)
                var aPipGo = CreatePanel("AltarPip", st.transform, Color.white);
                var aPipImg = aPipGo.GetComponent<Image>();
                aPipImg.preserveAspect = true;
                aPipImg.raycastTarget = false;
                aPipImg.enabled = false;
                SetRect(aPipGo.GetComponent<RectTransform>(), new Vector2(0.74f, 0.04f), new Vector2(0.95f, 0.25f));

                _altarSlotBtns[i] = btn;
                _altarSlotImgs[i] = st.GetComponent<Image>();
                _altarSlotGlows[i] = wpGlowImg;
                _altarSlotInnerGlows[i] = inGlowImg;
                _altarSlotGemGlows[i] = gemGlowImg;
                _altarSlotPips[i] = aPipImg;
                _altarSlotTexts[i] = txt;
                st.SetActive(false);
            }

            // Crisp floating damage readout directly beneath the floating word tiles (hidden when empty so arena stays spotless!)
            _wordPowerSubText = CreateText("WordPowerSub", _battleStage.transform, 13, TextAnchor.MiddleCenter, Color.white);
            _wordPowerSubText.fontStyle = FontStyle.Bold;
            _wordPowerSubText.raycastTarget = false;
            AddOutline(_wordPowerSubText.gameObject, Color.black);
            SetRect(_wordPowerSubText.rectTransform, new Vector2(0.24f, 0.648f), new Vector2(0.76f, 0.692f));

            // 4. SLEEK DIVIDER RAIL (`ui_bottom1.png` 800x43) + ICONIC POPCAP BOTTOM CONSOLE (`ui_bottom2.png` 800x291!)
            var rail = CreatePanel("UIBottomRail", _battleStage.transform, Color.white, _db.GetSprite("Board/ui_bottom1"));
            rail.GetComponent<Image>().raycastTarget = false;
            SetRect(rail.GetComponent<RectTransform>(), new Vector2(0f, 0.478f), new Vector2(1f, 0.550f));

            var boardBg = CreatePanel("BoardBottom", _battleStage.transform, Color.white, _db.GetSprite("Board/ui_bottom2"));
            SetRect(boardBg.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(1f, 0.485f));

            // TOP-LEFT SHELF: OFFICIAL POPCAP SILHOUETTE POTION BOTTLES WITH BUILT-IN ROUND COLORED COUNT BUBBLES!
            _hpPotionCountText = CreatePotionPedestalButton(boardBg.transform, 0, PotionType.Health, "Sliced/item_health_1",
                new Vector2(0.044f, 0.772f), new Vector2(0.140f, 1.022f), new Color(0.78f, 0.10f, 0.10f), out _healthPotionRect);
            _atkPotionCountText = CreatePotionPedestalButton(boardBg.transform, 1, PotionType.Attack, "Sliced/item_attack_1",
                new Vector2(0.140f, 0.772f), new Vector2(0.242f, 1.024f), new Color(0.14f, 0.56f, 0.16f), out _);
            _purPotionCountText = CreatePotionPedestalButton(boardBg.transform, 2, PotionType.Purify, "Sliced/item_purify_1",
                new Vector2(0.238f, 0.772f), new Vector2(0.326f, 1.020f), new Color(0.14f, 0.36f, 0.76f), out _);

            // Official PopCap bouncing golden low-health arrow pointing straight onto the Health Potion bottle!
            var lowArrGo = CreatePanel("LowHealthPotionArrow", _healthPotionRect, Color.white, _db.GetSprite("Root/hintarrow_down"));
            lowArrGo.GetComponent<Image>().preserveAspect = true;
            lowArrGo.GetComponent<Image>().raycastTarget = false;
            _lowHealthArrowRt = lowArrGo.GetComponent<RectTransform>();
            SetRect(_lowHealthArrowRt, new Vector2(0.14f, 0.88f), new Vector2(0.80f, 1.56f));
            lowArrGo.SetActive(false);

            // LOWER-LEFT BAY: THE 3 ORNATE GLASS-DOME TREASURE ALCOVES (`Treasures/TreasureBox` + `Treasures/TreasureBulb`!)
            var trBoxSp = _db.GetSprite("Treasures/TreasureBox");
            var trBulbSp = _db.GetSprite("Treasures/TreasureBulb");
            for (int i = 0; i < 3; i++)
            {
                int slotIdx = i;
                float x0 = 0.024f + i * 0.105f;
                var alcoveGo = CreatePanel($"TreasureAlcove_{i}", boardBg.transform, new Color(0.36f, 0.18f, 0.14f, 0.92f), trBoxSp);
                SetRect(alcoveGo.GetComponent<RectTransform>(), new Vector2(x0, 0.148f), new Vector2(x0 + 0.100f, 0.718f));
                var alcBtn = alcoveGo.AddComponent<Button>();
                alcBtn.onClick.AddListener(() =>
                {
                    if (slotIdx < _lex.EquippedTreasures.Count)
                    {
                        var tr = _lex.EquippedTreasures[slotIdx];
                        _audio.PlaySfx("click1", 0.8f);
                        SetCombatLog($"{tr.name}:\n{tr.description}");
                    }
                });

                // Glass Bell-Jar Dome + Brass Pedestal
                var domeGo = CreatePanel("GlassDome", alcoveGo.transform, new Color(1f, 1f, 1f, 0.88f), trBulbSp);
                domeGo.GetComponent<Image>().preserveAspect = true;
                domeGo.GetComponent<Image>().raycastTarget = false;
                SetRect(domeGo.GetComponent<RectTransform>(), new Vector2(0.12f, 0.42f), new Vector2(0.88f, 0.94f));
                _treasureDomeGos[i] = domeGo;

                // Equipped Relic Icon inside the Glass Dome
                var relicGo = CreatePanel($"TrSlot_{i}", alcoveGo.transform, Color.white);
                _equippedTreasureIcons[i] = relicGo.GetComponent<Image>();
                _equippedTreasureIcons[i].preserveAspect = true;
                _equippedTreasureIcons[i].raycastTarget = false;
                _equippedTreasureIcons[i].enabled = false;
                SetRect(_equippedTreasureIcons[i].rectTransform, new Vector2(0.20f, 0.56f), new Vector2(0.80f, 0.88f));

                // Official PopCap fx_activetreasure.pam Glass-Dome sparkle shimmer overlay when Treasure procs!
                var trFxGo = CreatePanel($"TrActiveFx_{i}", alcoveGo.transform, Color.white);
                _treasureAlcoveFxImages[i] = trFxGo.GetComponent<Image>();
                _treasureAlcoveFxImages[i].preserveAspect = true;
                _treasureAlcoveFxImages[i].raycastTarget = false;
                _treasureAlcoveFxImages[i].enabled = false;
                SetRect(_treasureAlcoveFxImages[i].rectTransform, new Vector2(-0.08f, 0.34f), new Vector2(1.08f, 1.04f));

                // Golden Treasure Name + subtle "(more info)" underneath (official PopCap Humanst521BT11!)
                var tName = CreateText("TrName", alcoveGo.transform, 10, TextAnchor.MiddleCenter, new Color(1f, 0.90f, 0.62f));
                ApplyPopCapFont(tName, _uiBodyFont, 0.88f);
                tName.raycastTarget = false;
                AddOutline(tName.gameObject, Color.black);
                SetRect(tName.rectTransform, new Vector2(0.04f, 0.16f), new Vector2(0.96f, 0.42f));
                _treasureAlcoveNames[i] = tName;

                var tMore = CreateText("TrMore", alcoveGo.transform, 8, TextAnchor.MiddleCenter, new Color(0.75f, 0.25f, 0.22f));
                ApplyPopCapFont(tMore, _uiBodyFont, 0.74f);
                tMore.text = "(more info)";
                tMore.raycastTarget = false;
                SetRect(tMore.rectTransform, new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.17f));
                tMore.enabled = false;
                _treasureAlcoveMore[i] = tMore;
            }

            // CENTER 4x4 WOODEN BOOKCASE TILE GRID — EXACT MEASURED CAVITY OF ui_bottom2.jpg (x=300..500/800, y=2..203/291)!
            // Each tile anchors flush edge-to-edge (0.25 x 0.25, 0px gap!) so tiles fit the wooden container pixel-perfect at every resolution!
            var gridContainer = new GameObject("TileGrid");
            gridContainer.transform.SetParent(boardBg.transform, false);
            SetRect(gridContainer.AddComponent<RectTransform>(), new Vector2(0.375f, 0.302f), new Vector2(0.625f, 0.993f));

            for (int r = 0; r < TileGrid.Rows; r++)
            {
                for (int c = 0; c < TileGrid.Cols; c++)
                {
                    var tv = CreateTileView(gridContainer.transform, r, c);
                    SetRect(tv.GetComponent<RectTransform>(),
                        new Vector2(c * 0.25f, 1f - (r + 1) * 0.25f),
                        new Vector2((c + 1) * 0.25f, 1f - r * 0.25f));
                    _tileViews[r, c] = tv;
                }
            }

            // Official PopCap fx_purify.pam board cleanse overlay!
            var boardPurGo = CreatePanel("BoardPurifyFx", boardBg.transform, Color.white);
            _boardPurifyFxImage = boardPurGo.GetComponent<Image>();
            _boardPurifyFxImage.preserveAspect = true;
            _boardPurifyFxImage.raycastTarget = false;
            _boardPurifyFxImage.enabled = false;
            SetRect(_boardPurifyFxImage.rectTransform, new Vector2(0.34f, 0.26f), new Vector2(0.66f, 1.04f));

            var lowHpGo = CreatePanel("GridLowHealth", boardBg.transform, Color.white, _db.GetSprite("Board/grid_lowhealth"));
            _gridLowHealthImage = lowHpGo.GetComponent<Image>();
            _gridLowHealthImage.raycastTarget = false;
            _gridLowHealthImage.enabled = false;
            SetRect(_gridLowHealthImage.rectTransform, new Vector2(0.356f, 0.284f), new Vector2(0.644f, 1.006f));

            // RIGHT VELVET BAY: Mode A — Full-Height Authentic PopCap "Best words" Parchment Scroll (matches Image 6!)
            _bestWordsScrollRoot = new GameObject("BestWordsScrollRoot");
            _bestWordsScrollRoot.transform.SetParent(boardBg.transform, false);
            SetRect(_bestWordsScrollRoot.AddComponent<RectTransform>(), new Vector2(0.665f, 0.155f), new Vector2(0.975f, 0.965f));

            var bwScroll = CreatePanel("BestWordsScroll", _bestWordsScrollRoot.transform, Color.white, _db.GetSprite("WordScroll/bestword_paper"));
            SetRect(bwScroll.GetComponent<RectTransform>(), new Vector2(0.06f, 0.05f), new Vector2(0.94f, 0.95f));
            var bwToggleBtn = bwScroll.AddComponent<Button>();
            bwToggleBtn.transition = Selectable.Transition.None;
            bwToggleBtn.onClick.AddListener(() => { _audio.PlaySfx("click1", 0.7f); SetRightBayMode(true); });

            var bwRollerTop = CreatePanel("BWScrollTop", _bestWordsScrollRoot.transform, Color.white, _db.GetSprite("WordScroll/bestword_scroll"));
            bwRollerTop.GetComponent<Image>().raycastTarget = false;
            SetRect(bwRollerTop.GetComponent<RectTransform>(), new Vector2(0.01f, 0.905f), new Vector2(0.99f, 1.005f));

            var bwRollerBot = CreatePanel("BWScrollBot", _bestWordsScrollRoot.transform, Color.white, _db.GetSprite("WordScroll/bestword_scroll"));
            bwRollerBot.GetComponent<Image>().raycastTarget = false;
            SetRect(bwRollerBot.GetComponent<RectTransform>(), new Vector2(0.01f, -0.005f), new Vector2(0.99f, 0.095f));

            var bwTitle = CreatePanel("BWTitle", bwScroll.transform, Color.white, _db.GetSprite("WordScroll/bestword_title"));
            bwTitle.GetComponent<Image>().preserveAspect = true;
            bwTitle.GetComponent<Image>().raycastTarget = false;
            SetRect(bwTitle.GetComponent<RectTransform>(), new Vector2(-0.04f, 0.76f), new Vector2(1.04f, 0.96f));

            for (int r = 0; r < _bestWordRowContainers.Length; r++)
            {
                var rowGo = new GameObject($"BestWordRow_{r}");
                rowGo.transform.SetParent(bwScroll.transform, false);
                float yTop = 0.74f - r * 0.135f;
                SetRect(rowGo.AddComponent<RectTransform>(), new Vector2(0.05f, yTop - 0.125f), new Vector2(0.95f, yTop));
                var rhl = rowGo.AddComponent<HorizontalLayoutGroup>();
                rhl.spacing = 0f; // Flush PopCap Best Words mini tiles!
                rhl.childForceExpandWidth = false;
                rhl.childForceExpandHeight = false;
                rhl.childAlignment = TextAnchor.MiddleCenter;
                _bestWordRowContainers[r] = rowGo.transform;
            }

            // RIGHT VELVET BAY: Mode B — Authentic PopCap Enemy Attacks & Lore View (matches Harpy screenshot!)
            _rightEnemyLorePanel = CreatePanel("RightEnemyLorePanel", boardBg.transform, new Color(0.18f, 0.02f, 0.02f, 0.55f));
            SetRect(_rightEnemyLorePanel.GetComponent<RectTransform>(), new Vector2(0.665f, 0.155f), new Vector2(0.975f, 0.965f));
            var loreCloseBtn = _rightEnemyLorePanel.AddComponent<Button>();
            loreCloseBtn.transition = Selectable.Transition.None;
            loreCloseBtn.onClick.AddListener(() => { _audio.PlaySfx("click1", 0.7f); SetRightBayMode(false); });

            for (int i = 0; i < 3; i++)
            {
                var rowGo = new GameObject($"LoreAtkRow_{i}");
                rowGo.transform.SetParent(_rightEnemyLorePanel.transform, false);
                float yTop = 0.95f - i * 0.165f;
                SetRect(rowGo.AddComponent<RectTransform>(), new Vector2(0.05f, yTop - 0.155f), new Vector2(0.95f, yTop));

                var icGo = CreatePanel("AtkIc", rowGo.transform, Color.white, _db.GetSprite("Sliced/status_icon_0"));
                icGo.GetComponent<Image>().preserveAspect = true;
                icGo.GetComponent<Image>().raycastTarget = false;
                SetRect(icGo.GetComponent<RectTransform>(), new Vector2(0.02f, 0.08f), new Vector2(0.24f, 0.92f));
                _rightLoreAtkIcons[i] = icGo.GetComponent<Image>();

                var nmTxt = CreateText("AtkNm", rowGo.transform, 12, TextAnchor.MiddleCenter, new Color(0.88f, 0.24f, 0.18f));
                ApplyPopCapFont(nmTxt, _uiBoldFont, 0.85f);
                nmTxt.raycastTarget = false;
                AddOutline(nmTxt.gameObject, Color.black);
                SetRect(nmTxt.rectTransform, new Vector2(0.24f, 0.05f), new Vector2(0.96f, 0.95f));
                _rightLoreAtkNames[i] = nmTxt;
                _rightLoreAtkRows[i] = rowGo;
            }

            _rightLoreDescText = CreateText("EnemyLoreDesc", _rightEnemyLorePanel.transform, 11, TextAnchor.UpperLeft, new Color(0.92f, 0.68f, 0.42f));
            ApplyPopCapFont(_rightLoreDescText, _uiBodyFont, 0.80f);
            _rightLoreDescText.raycastTarget = false;
            AddOutline(_rightLoreDescText.gameObject, new Color(0.08f, 0.02f, 0.01f));
            SetRect(_rightLoreDescText.rectTransform, new Vector2(0.06f, 0.06f), new Vector2(0.94f, 0.56f));
            _rightEnemyLorePanel.SetActive(false);

            // Authentic PopCap Side Velvet Curtains (`treasurecurtain` hangs BELOW the 3 silver potion pedestals; `lorecurtain` covers right bay!)
            var leftCurtGo = CreatePanel("LeftTrayCurtain", boardBg.transform, Color.white, _db.GetSprite("Sliced/treasurecurtain_0"));
            _leftTrayCurtain = leftCurtGo.GetComponent<Image>();
            SetRect(_leftTrayCurtain.rectTransform, new Vector2(0.008f, 0.00f), new Vector2(0.352f, 0.728f));
            leftCurtGo.SetActive(false);

            var rightCurtGo = CreatePanel("RightTrayCurtain", boardBg.transform, Color.white, _db.GetSprite("Sliced/lorecurtain_0"));
            _rightTrayCurtain = rightCurtGo.GetComponent<Image>();
            SetRect(_rightTrayCurtain.rectTransform, new Vector2(0.650f, 0.00f), new Vector2(0.992f, 1.00f));
            rightCurtGo.SetActive(false);

            // BOTTOM MARBLE STEP BUTTONS (placed AFTER side curtains so Scramble / Attack / Menu sit cleanly IN FRONT ON THE MARBLE STEPS!)
            var scrBtn = CreateImageButton("ScrambleBtn", boardBg.transform, _db.GetSprite("Sliced/btn_scramble_normal"), OnScrambleClicked);
            _scrambleBtnImage = scrBtn.GetComponent<Image>();
            SetRect(scrBtn.GetComponent<RectTransform>(), new Vector2(0.088f, 0.010f), new Vector2(0.312f, 0.140f));

            var atkBtn = CreateImageButton("AttackBtn", boardBg.transform, _db.GetSprite("Sliced/btn_attack_normal"), OnAttackClicked);
            _attackBtnImage = atkBtn.GetComponent<Image>();
            _attackBtnRect = atkBtn.GetComponent<RectTransform>();
            SetRect(_attackBtnRect, new Vector2(0.348f, 0.008f), new Vector2(0.652f, 0.205f));

            // Official PopCap fx_attackbutton.pam shimmering border glow + sparkles hugging the green Attack button's gold bevel!
            var atkFxGo = CreatePanel("AttackBtnFx", atkBtn.transform, Color.white);
            _attackBtnFxImage = atkFxGo.GetComponent<Image>();
            _attackBtnFxImage.preserveAspect = false;
            _attackBtnFxImage.raycastTarget = false;
            _attackBtnFxImage.enabled = false;
            SetRect(_attackBtnFxImage.rectTransform, new Vector2(-0.02f, -0.08f), new Vector2(1.02f, 1.08f));

            var menuBtn = CreateImageButton("BattleMenuBtn", boardBg.transform, _db.GetSprite("Sliced/btn_menu_normal"), TogglePauseMenu);
            SetRect(menuBtn.GetComponent<RectTransform>(), new Vector2(0.688f, 0.010f), new Vector2(0.912f, 0.140f));

            // 5. TOP-LAYER BATTLE VFX (parented inside 800x600 stage for exact pixel alignment on every aspect ratio!)
            var projGo = CreatePanel("ProjectileVfx", _battleStage.transform, Color.white, _db.GetSprite("Sliced/star_spin_0"));
            _projectileVfxImage = projGo.GetComponent<Image>();
            _projectileVfxImage.preserveAspect = true;
            _projectileVfxImage.rectTransform.sizeDelta = new Vector2(56, 56);
            _projectileVfxImage.raycastTarget = false;
            _projectileVfxImage.enabled = false;

            var impGo = CreatePanel("ImpactVfx", _battleStage.transform, Color.white, _db.GetSprite("Characters/impact_lrg"));
            _impactVfxImage = impGo.GetComponent<Image>();
            _impactVfxImage.rectTransform.sizeDelta = new Vector2(128, 128);
            _impactVfxImage.raycastTarget = false;
            _impactVfxImage.enabled = false;

            _floatingDamageText = CreateText("FloatingDamage", _battleStage.transform, 32, TextAnchor.MiddleCenter, Color.yellow);
            _floatingDamageText.fontStyle = FontStyle.Bold;
            _floatingDamageText.raycastTarget = false;
            _floatingDamageText.rectTransform.sizeDelta = new Vector2(240, 64);
            AddOutline(_floatingDamageText.gameObject, Color.black);
            _floatingDamageText.enabled = false;

            var purGo = CreatePanel("PurifyWave", _battleStage.transform, new Color(0.35f, 0.9f, 1f, 0f));
            _purifyWaveOverlay = purGo.GetComponent<Image>();
            _purifyWaveOverlay.raycastTarget = false;
            _purifyWaveOverlay.enabled = false;
            StretchFull(_purifyWaveOverlay.rectTransform);

            // 6. ZOOMED POPCAP CHAPTER PROGRESS MINI-MAP CARD
            _zoomProgressCard = CreatePanel("ZoomProgressCard", _battleStage.transform, new Color(0.14f, 0.08f, 0.03f, 0.95f), _db.GetSprite("Board/lore_plate"));
            SetRect(_zoomProgressCard.GetComponent<RectTransform>(), new Vector2(0.10f, 0.59f), new Vector2(0.90f, 0.855f));
            _zoomProgressCard.GetComponent<Image>().raycastTarget = false;
            AddOutline(_zoomProgressCard, new Color(1f, 0.84f, 0.22f, 0.95f));

            _zoomProgressHeaderText = CreateText("ZoomProgHdr", _zoomProgressCard.transform, 16, TextAnchor.MiddleCenter, new Color(1f, 0.94f, 0.35f));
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
                d.GetComponent<RectTransform>().sizeDelta = new Vector2(16, 16);
                _zoomMiniMapDots[i] = d.GetComponent<Image>();
                _zoomMiniMapDots[i].raycastTarget = false;

                var chk = CreatePanel($"ZmChk_{i}", zmBgGo.transform, Color.white, zmChkSp);
                chk.GetComponent<RectTransform>().sizeDelta = new Vector2(22, 20);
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
            zmBossRt.sizeDelta = new Vector2(44, 44);

            var zmLexGo = CreatePanel("ZmLexPin", zmBgGo.transform, Color.white, _db.GetMiniMapLexIcon());
            zmLexGo.GetComponent<Image>().preserveAspect = true;
            zmLexGo.GetComponent<Image>().raycastTarget = false;
            _zoomMiniMapLexPin = zmLexGo.GetComponent<RectTransform>();
            _zoomMiniMapLexPin.sizeDelta = new Vector2(48, 48);

            _zoomProgressFooterText = CreateText("ZoomProgFtr", _zoomProgressCard.transform, 14, TextAnchor.MiddleCenter, Color.white);
            _zoomProgressFooterText.fontStyle = FontStyle.Bold;
            _zoomProgressFooterText.raycastTarget = false;
            AddOutline(_zoomProgressFooterText.gameObject, Color.black);
            SetRect(_zoomProgressFooterText.rectTransform, new Vector2(0.04f, 0.02f), new Vector2(0.96f, 0.24f));
            _zoomProgressCard.SetActive(false);

            // 7. INTERACTIVE FIRST-BATTLE "HOW TO PLAY" TUTORIAL BOX + BOUNCING GOLDEN TILE ARROW + "★ Hint! ★" BOX
            _howToPlayPanel = CreatePanel("HowToPlayTutorialBox", _battleStage.transform, Color.white, _db.GetSprite("Root/dialogbox"));
            _howToPlayPanel.GetComponent<Image>().raycastTarget = false;
            SetRect(_howToPlayPanel.GetComponent<RectTransform>(), new Vector2(0.265f, 0.485f), new Vector2(0.735f, 0.895f));

            var htpTitle = CreateText("HTPTitle", _howToPlayPanel.transform, 21, TextAnchor.MiddleCenter, new Color(0.08f, 0.04f, 0.01f));
            htpTitle.fontStyle = FontStyle.Bold;
            htpTitle.text = "How to Play";
            htpTitle.raycastTarget = false;
            SetRect(htpTitle.rectTransform, new Vector2(0.16f, 0.815f), new Vector2(0.84f, 0.960f));

            var htpBody = CreateText("HTPBody", _howToPlayPanel.transform, 14, TextAnchor.MiddleCenter, new Color(0.10f, 0.05f, 0.02f));
            htpBody.fontStyle = FontStyle.Bold;
            htpBody.supportRichText = true;
            htpBody.text = "Defeat enemies by spelling\nwords using the tiles below.\n<color=#CC1410>The tiles do not need to connect!</color>";
            htpBody.raycastTarget = false;
            SetRect(htpBody.rectTransform, new Vector2(0.11f, 0.535f), new Vector2(0.89f, 0.785f));

            var htpDiag = CreatePanel("HTPDiagram", _howToPlayPanel.transform, Color.white, _db.GetSprite("Tutorial/playdiagram"));
            htpDiag.GetComponent<Image>().preserveAspect = true;
            htpDiag.GetComponent<Image>().raycastTarget = false;
            SetRect(htpDiag.GetComponent<RectTransform>(), new Vector2(0.14f, 0.305f), new Vector2(0.86f, 0.525f));

            var htpFoot = CreateText("HTPFoot", _howToPlayPanel.transform, 15, TextAnchor.MiddleCenter, new Color(0.10f, 0.05f, 0.02f));
            htpFoot.fontStyle = FontStyle.Bold;
            htpFoot.supportRichText = true;
            htpFoot.text = "Spell '<color=#CC1410>P-L-A-Y</color>' to begin!";
            htpFoot.raycastTarget = false;
            SetRect(htpFoot.rectTransform, new Vector2(0.11f, 0.145f), new Vector2(0.89f, 0.285f));
            _howToPlayPanel.SetActive(false);

            // PopCap `★ Hint! ★` Box with attached downward golden arrow (Images 3 & 6!)
            _hintArrowBox = CreatePanel("PopCapHintBox", _battleStage.transform, Color.white, _db.GetSprite("Root/hintarrow_box"));
            _hintArrowBox.GetComponent<Image>().raycastTarget = false;
            _hintArrowBoxRt = _hintArrowBox.GetComponent<RectTransform>();
            SetRect(_hintArrowBoxRt, new Vector2(0.320f, 0.115f), new Vector2(0.680f, 0.285f));

            var hintTitle = CreatePanel("HintTitleImg", _hintArrowBox.transform, Color.white, _db.GetSprite("Root/hintarrow_title"));
            hintTitle.GetComponent<Image>().preserveAspect = true;
            hintTitle.GetComponent<Image>().raycastTarget = false;
            SetRect(hintTitle.GetComponent<RectTransform>(), new Vector2(0.18f, 0.67f), new Vector2(0.82f, 0.99f));

            _hintArrowBoxText = CreateText("HintBodyText", _hintArrowBox.transform, 14, TextAnchor.MiddleCenter, new Color(1f, 0.42f, 0.30f));
            _hintArrowBoxText.fontStyle = FontStyle.Bold;
            _hintArrowBoxText.supportRichText = true;
            _hintArrowBoxText.raycastTarget = false;
            AddOutline(_hintArrowBoxText.gameObject, Color.black);
            SetRect(_hintArrowBoxText.rectTransform, new Vector2(0.08f, 0.14f), new Vector2(0.92f, 0.66f));

            var ptrHost = new GameObject("HintPtrHost");
            ptrHost.transform.SetParent(_hintArrowBox.transform, false);
            SetRect(ptrHost.AddComponent<RectTransform>(), new Vector2(0.41f, -0.34f), new Vector2(0.59f, 0.08f));
            var hintPtr = CreatePanel("HintDownArrow", ptrHost.transform, Color.white, _db.GetSprite("Root/hintarrow_down"));
            hintPtr.GetComponent<Image>().preserveAspect = true;
            hintPtr.GetComponent<Image>().raycastTarget = false;
            _hintArrowBoxPtrRt = hintPtr.GetComponent<RectTransform>();
            StretchFull(_hintArrowBoxPtrRt);
            _hintArrowBox.SetActive(false);

            // Bouncing PopCap Golden Arrow hovering directly over the next guided `P -> L -> A -> Y` tile (Image 2!)
            var tileArrGo = CreatePanel("TutorialTileArrow", _battleStage.transform, Color.white, _db.GetSprite("Tutorial/howtoplay_arrow"));
            tileArrGo.GetComponent<Image>().preserveAspect = true;
            tileArrGo.GetComponent<Image>().raycastTarget = false;
            _tutorialTileArrowRt = tileArrGo.GetComponent<RectTransform>();
            _tutorialTileArrowRt.anchorMin = new Vector2(0.5f, 0.5f);
            _tutorialTileArrowRt.anchorMax = new Vector2(0.5f, 0.5f);
            _tutorialTileArrowRt.sizeDelta = new Vector2(52f, 46f);
            tileArrGo.SetActive(false);
        }

        private Text CreatePotionPedestalButton(Transform parent, int index, PotionType type, string spritePath,
            Vector2 min, Vector2 max, Color badgeColor, out RectTransform rtOut)
        {
            var go = CreatePanel($"PotionPedestal_{type}", parent, new Color(1f, 1f, 1f, 0f));
            rtOut = go.GetComponent<RectTransform>();
            SetRect(rtOut, min, max);
            var btn = go.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => OnPotionClicked(type));

            // Official PopCap potion bottle sprite WITH built-in colored silhouette glow & round count bubble!
            var bottleGo = CreatePanel("Bottle", go.transform, Color.white, _db.GetSprite(spritePath));
            var bottleImg = bottleGo.GetComponent<Image>();
            bottleImg.preserveAspect = true;
            bottleImg.raycastTarget = false;
            SetRect(bottleImg.rectTransform, new Vector2(0.02f, 0.02f), new Vector2(0.98f, 0.98f));
            _potionBottleImages[index] = bottleImg;

            // Official PopCap fx_potionhint_*.pam sparkling silhouette ring overlay!
            var hintFxGo = CreatePanel("PotionHintFx", go.transform, Color.white);
            var hintFxImg = hintFxGo.GetComponent<Image>();
            hintFxImg.preserveAspect = true;
            hintFxImg.raycastTarget = false;
            hintFxImg.enabled = false;
            SetRect(hintFxImg.rectTransform, new Vector2(-0.18f, -0.14f), new Vector2(1.12f, 1.18f));
            _potionHintFxImages[index] = hintFxImg;

            // Transparent count text holder positioned BULLSEYE over PopCap's built-in round colored bubble (no ugly square box!)
            var badgeGo = CreatePanel("CountBadge", go.transform, new Color(0f, 0f, 0f, 0f));
            badgeGo.GetComponent<Image>().raycastTarget = false;
            float bx0 = index == 2 ? 0.55f : 0.62f;
            float bx1 = index == 2 ? 0.89f : 0.94f;
            SetRect(badgeGo.GetComponent<RectTransform>(), new Vector2(bx0, 0.08f), new Vector2(bx1, 0.39f));
            _potionBadgeGos[index] = badgeGo;

            var txt = CreateText("CountTxt", badgeGo.transform, 14, TextAnchor.MiddleCenter, Color.white);
            ApplyPopCapFont(txt, _uiBoldFont, 0.95f);
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.raycastTarget = false;
            StretchFull(txt.rectTransform);
            txt.text = "0";
            return txt;
        }

        private void SetRightBayMode(bool showEnemyLore)
        {
            _showEnemyLoreInRightBay = showEnemyLore;
            if (_bestWordsScrollRoot != null) _bestWordsScrollRoot.SetActive(!showEnemyLore);
            if (_rightEnemyLorePanel != null) _rightEnemyLorePanel.SetActive(showEnemyLore);
            if (_rightBayToggleText != null)
                _rightBayToggleText.text = showEnemyLore ? "BEST\nWORDS" : "ENEMY\nLORE";
            if (showEnemyLore) RefreshRightBayEnemyLore();
        }

        private void RefreshRightBayEnemyLore()
        {
            if (_rightEnemyLorePanel == null || _battle.CurrentEnemy == null || _battle.CurrentEnemy.Data == null) return;
            var d = _battle.CurrentEnemy.Data;
            int atkCount = d.attacks != null ? d.attacks.Length : 0;
            for (int i = 0; i < 3; i++)
            {
                if (i < atkCount)
                {
                    var a = d.attacks[i];
                    _rightLoreAtkRows[i].SetActive(true);
                    _rightLoreAtkNames[i].text = a.name;
                    int iconIdx = 9; // 9 = Silver Dagger (physical attack like Claw / Spear / Bite!)
                    if (a.effects != null && a.effects.Length > 0)
                    {
                        string e0 = a.effects[0].ToLowerInvariant();
                        if (e0.Contains("poisonailment")) iconIdx = 1;       // Purple Poison Skull!
                        else if (e0.Contains("poisontile")) iconIdx = 12;    // Green Plagued Tile!
                        else if (e0.Contains("fire") || e0.Contains("burn")) iconIdx = 0;  // Flame!
                        else if (e0.Contains("damageailment") || e0.Contains("bleed")) iconIdx = 2; // Blood Drops!
                        else if (e0.Contains("damagemultiplier") || e0.Contains("weak")) iconIdx = 3; // Weaken Fist!
                        else if (e0.Contains("stun")) iconIdx = 4;           // Yellow Stun Stars!
                        else if (e0.Contains("freeze")) iconIdx = 5;         // Blue Snowflake!
                        else if (e0.Contains("petrif")) iconIdx = 6;         // Gray Spiral!
                        else if (e0.Contains("destroy") || e0.Contains("smash")) iconIdx = 10; // Cracked Stone!
                        else if (e0.Contains("lock")) iconIdx = 11;          // Chained Tile!
                        else if (e0.Contains("regen") || e0.Contains("heal")) iconIdx = 14; // Rising Hearts!
                        else if (e0.Contains("steal")) iconIdx = 16;         // Hand Stealing Gem!
                        else if (e0.Contains("vowel")) iconIdx = 17;         // A->Z Curse!
                        else if (e0.Contains("armor") || e0.Contains("shield")) iconIdx = 8; // Shield!
                    }
                    var sp = _db.GetSprite($"Sliced/status_icon_{iconIdx}");
                    if (sp != null) _rightLoreAtkIcons[i].sprite = sp;
                }
                else
                {
                    _rightLoreAtkRows[i].SetActive(false);
                }
            }
            if (_rightLoreDescText != null)
            {
                string lore = _db.GetCreatureLore(d.id);
                if (!string.IsNullOrEmpty(lore))
                {
                    _rightLoreDescText.text = lore;
                }
                else
                {
                    string traits = (d.traits != null && d.traits.Length > 0) ? $"Traits: {string.Join(", ", d.traits)}\n" : "";
                    _rightLoreDescText.text = $"{traits}{d.name} stands guard in {_campaign.CurrentChapter?.title ?? "the realm"} ({d.maxHealth:0.#} Hearts, +{Mathf.Max(1, d.xp)} XP).";
                }
            }
        }

        private void BuildPauseMenuDialog(Transform root)
        {
            _pauseDialogOverlay = CreatePanel("PauseOverlay", root, new Color(0f, 0f, 0f, 0.68f));
            StretchFull(_pauseDialogOverlay.GetComponent<RectTransform>());
            var frame = CreateCentered43Frame(_pauseDialogOverlay.transform, "PauseFrame43");

            var box = CreatePanel("DialogBox", frame.transform, Color.white, _db.GetSprite("Root/dialogbox"));
            SetRect(box.GetComponent<RectTransform>(), new Vector2(0.14f, 0.06f), new Vector2(0.86f, 0.94f));

            var titleBanner = CreatePanel("DialogTitle", box.transform, Color.white, _db.GetSprite("Root/dialogtitle_menu"));
            titleBanner.GetComponent<Image>().preserveAspect = true;
            SetRect(titleBanner.GetComponent<RectTransform>(), new Vector2(0.25f, 0.84f), new Vector2(0.75f, 0.96f));

            _pauseEnemyInfoText = CreateText("EnemyInfoBox", box.transform, 15, TextAnchor.MiddleCenter, new Color(1f, 0.95f, 0.80f));
            AddOutline(_pauseEnemyInfoText.gameObject, Color.black);
            SetRect(_pauseEnemyInfoText.rectTransform, new Vector2(0.08f, 0.65f), new Vector2(0.92f, 0.83f));

            var btnSp = _db.GetSprite("Sliced/dialog_btn_normal");
            var resumeBtn = CreateStyledButton("ResumeBtn", box.transform, "RESUME GAME", TogglePauseMenu, btnSp, new Color(0.2f, 0.55f, 0.25f), 18);
            SetRect(resumeBtn.GetComponent<RectTransform>(), new Vector2(0.16f, 0.55f), new Vector2(0.84f, 0.638f));

            var audioBtn = CreateStyledButton("PauseAudioBtn", box.transform, "OPTIONS & VOLUME", () =>
            {
                _pauseDialogOverlay.SetActive(false);
                _optionsOverlay.OpenOptions();
            }, btnSp, new Color(0.32f, 0.25f, 0.45f), 17);
            _pauseAudioBtnText = audioBtn.GetComponentInChildren<Text>();
            SetRect(audioBtn.GetComponent<RectTransform>(), new Vector2(0.16f, 0.448f), new Vector2(0.84f, 0.536f));

            var restartBtn = CreateStyledButton("RestartChBtn", box.transform, "RESTART BATTLE", () =>
            {
                _audio.PlaySfx("click1", 0.85f);
                if (_isArenaMode) StartArenaMode();
                else StartChapterBattle(_selectedBookIdx, _selectedChapterIdx);
            }, btnSp, new Color(0.55f, 0.35f, 0.14f), 17);
            SetRect(restartBtn.GetComponent<RectTransform>(), new Vector2(0.16f, 0.346f), new Vector2(0.84f, 0.434f));

            var mapBtn = CreateStyledButton("MapMenuBtn", box.transform, "CHAPTER MAP", () =>
            {
                if (_curtains != null && _curtains.IsTransitioning) return;
                _audio.PlaySfx("click1", 0.85f);
                _pauseDialogOverlay.SetActive(false);
                if (_curtains != null) _curtains.PlayTransition(() => ShowScreen(GameScreen.BookMap), false);
                else ShowScreen(GameScreen.BookMap);
            }, btnSp, new Color(0.28f, 0.38f, 0.55f), 17);
            SetRect(mapBtn.GetComponent<RectTransform>(), new Vector2(0.16f, 0.244f), new Vector2(0.84f, 0.332f));

            var mainBtn = CreateStyledButton("QuitMainBtn", box.transform, "MAIN MENU", () =>
            {
                if (_curtains != null && _curtains.IsTransitioning) return;
                _audio.PlaySfx("click2", 0.85f);
                _pauseDialogOverlay.SetActive(false);
                if (_curtains != null) _curtains.PlayTransition(() => ShowScreen(GameScreen.MainMenu), false);
                else ShowScreen(GameScreen.MainMenu);
            }, btnSp, new Color(0.58f, 0.18f, 0.18f), 17);
            SetRect(mainBtn.GetComponent<RectTransform>(), new Vector2(0.22f, 0.142f), new Vector2(0.78f, 0.230f));

            _pauseDialogOverlay.SetActive(false);
        }

        private void BuildLevelUpOverlay(Transform root)
        {
            _levelUpOverlay = CreatePanel("LevelUpOverlay", root, new Color(0f, 0f, 0f, 0.75f));
            _levelUpBgDimImage = _levelUpOverlay.GetComponent<Image>();
            StretchFull(_levelUpOverlay.GetComponent<RectTransform>());
            var bgBtn = _levelUpOverlay.AddComponent<Button>();
            bgBtn.transition = Selectable.Transition.None;
            bgBtn.onClick.AddListener(() => { if (_levelUpCanDismiss) _levelUpDismissed = true; });

            // Centered 4:3 (800x600) PopCap LevelupEffect.luc stage so every coordinate matches main.pak pixel-for-pixel!
            var frame = CreateCentered43Frame(_levelUpOverlay.transform, "LevelUpFrame43");
            _levelUpFrame43Rect = frame.GetComponent<RectTransform>();

            // Dynamic particle layer (24 radial stars, radial fireworks, falling confetti)
            var pRoot = new GameObject("LUParticles");
            pRoot.transform.SetParent(frame.transform, false);
            _levelUpParticlesRoot = pRoot.AddComponent<RectTransform>();
            StretchFull(_levelUpParticlesRoot);

            // Trophy showcase CanvasGroup (Watermark -> Rim Glow -> Rising Sparkles -> Trophy -> "Level Up!" -> Golden Banner!)
            var trophyGroupGo = new GameObject("LUTrophyGroup");
            trophyGroupGo.transform.SetParent(frame.transform, false);
            StretchFull(trophyGroupGo.AddComponent<RectTransform>());
            _levelUpTrophyGroup = trophyGroupGo.AddComponent<CanvasGroup>();
            _levelUpTrophyGroup.blocksRaycasts = false;

            // 1. Dark embossed Trophy Watermark (`levelup_watermark` 633x358 at x=83..716, y=146..504 -> ay: 0.160..0.757)
            var wmGo = CreatePanel("LUWatermark", trophyGroupGo.transform, new Color(1f, 1f, 1f, 0.45f), _db.GetSprite("LevelUp/levelup_watermark"));
            _levelUpWatermarkImage = wmGo.GetComponent<Image>();
            _levelUpWatermarkImage.preserveAspect = true;
            _levelUpWatermarkImage.raycastTarget = false;
            SetRect(_levelUpWatermarkImage.rectTransform, new Vector2(0.104f, 0.160f), new Vector2(0.896f, 0.757f));

            // 2. Radiant horizontal Rim Glow (`levelup_trophy_glow` 331x73 at mTrophyY-45 = y=175..248 -> ay: 0.587..0.708)
            var glow = CreatePanel("TrophyGlow", trophyGroupGo.transform, Color.white, _db.GetSprite("LevelUp/levelup_trophy_glow"));
            _levelUpTrophyGlowImage = glow.GetComponent<Image>();
            _levelUpTrophyGlowImage.preserveAspect = true;
            _levelUpTrophyGlowImage.raycastTarget = false;
            _levelUpTrophyGlowRect = glow.GetComponent<RectTransform>();
            SetRect(_levelUpTrophyGlowRect, new Vector2(0.285f, 0.585f), new Vector2(0.715f, 0.715f));

            // 3. Rising Trophy Cup Particles (`Sliced/levelup_trophy_particle_0..2` floating gently out of trophy rim!)
            for (int i = 0; i < _levelUpSparkles.Length; i++)
            {
                var tpSp = _db.GetSprite($"Sliced/levelup_trophy_particle_{i % 3}") ?? _db.GetSprite("LevelUp/LevelUp_SparkleSmall");
                var spGo = CreatePanel($"LUSparkle_{i}", trophyGroupGo.transform, new Color(1f, 0.96f, 0.65f, 0.95f), tpSp);
                spGo.GetComponent<Image>().preserveAspect = true;
                spGo.GetComponent<Image>().raycastTarget = false;
                var rt = spGo.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(22, 22);
                _levelUpSparkles[i] = rt;
            }

            // 4. Giant Golden Trophy (`levelup_trophy` 440x262 at x=180..620, y=220..482 -> ay: 0.197..0.633)
            var trophy = CreatePanel("Trophy", trophyGroupGo.transform, Color.white, _db.GetSprite("LevelUp/levelup_trophy"));
            _levelUpTrophyImage = trophy.GetComponent<Image>();
            _levelUpTrophyImage.preserveAspect = true;
            _levelUpTrophyImage.raycastTarget = false;
            SetRect(_levelUpTrophyImage.rectTransform, new Vector2(0.225f, 0.197f), new Vector2(0.775f, 0.633f));

            // 5. Iconic Curved Comic "Level Up!" Title (`levelup_text` 559x113 at x=120..680, y=250..363 -> ay: 0.415..0.610)
            var titleGo = CreatePanel("LUTitleText", trophyGroupGo.transform, Color.white, _db.GetSprite("LevelUp/levelup_text"));
            _levelUpTitleTextImage = titleGo.GetComponent<Image>();
            _levelUpTitleTextImage.preserveAspect = true;
            _levelUpTitleTextImage.raycastTarget = false;
            SetRect(_levelUpTitleTextImage.rectTransform, new Vector2(0.151f, 0.425f), new Vector2(0.849f, 0.615f));

            // 6. Golden Scroll Ribbon Banner (`levelup_banner` 426x123 at x=187..613, y=345..468 -> ay: 0.185..0.415)
            var banner = CreatePanel("LUBanner", trophyGroupGo.transform, Color.white, _db.GetSprite("LevelUp/levelup_banner"));
            banner.GetComponent<Image>().preserveAspect = false;
            banner.GetComponent<Image>().raycastTarget = false;
            SetRect(banner.GetComponent<RectTransform>(), new Vector2(0.215f, 0.175f), new Vector2(0.785f, 0.415f));

            // Inside Banner Line 1: "Level N: <RankName>" (PopCap mRankText)
            _levelUpRankText = CreateText("LURank", banner.transform, 19, TextAnchor.MiddleCenter, new Color(0.24f, 0.10f, 0.02f));
            _levelUpRankText.fontStyle = FontStyle.Bold;
            _levelUpRankText.raycastTarget = false;
            SetRect(_levelUpRankText.rectTransform, new Vector2(0.15f, 0.66f), new Vector2(0.85f, 0.88f));

            // Inside Banner Line 2: Stat Award Icon (`levelup_icon_hp/atk/def`) + Stat Bonus Text!
            var statIconGo = CreatePanel("LUStatIcon", banner.transform, Color.white, _db.GetSprite("Sliced/levelup_icon_hp"));
            _levelUpStatIconImage = statIconGo.GetComponent<Image>();
            _levelUpStatIconImage.preserveAspect = true;
            _levelUpStatIconImage.raycastTarget = false;
            SetRect(_levelUpStatIconImage.rectTransform, new Vector2(0.17f, 0.39f), new Vector2(0.28f, 0.66f));

            _levelUpDetailText = CreateText("LUDetail", banner.transform, 17, TextAnchor.MiddleLeft, new Color(0.56f, 0.06f, 0.02f));
            _levelUpDetailText.fontStyle = FontStyle.Bold;
            _levelUpDetailText.raycastTarget = false;
            SetRect(_levelUpDetailText.rectTransform, new Vector2(0.29f, 0.39f), new Vector2(0.86f, 0.66f));

            // Inside Banner Line 3: "Next Level: <XP> XP" (PopCap mNextLevelText)
            _levelUpNextXpText = CreateText("LUNextXP", banner.transform, 15, TextAnchor.MiddleCenter, new Color(0.26f, 0.14f, 0.04f));
            _levelUpNextXpText.fontStyle = FontStyle.Bold;
            _levelUpNextXpText.raycastTarget = false;
            SetRect(_levelUpNextXpText.rectTransform, new Vector2(0.16f, 0.18f), new Vector2(0.84f, 0.39f));

            // Subtle Tap Prompt below trophy
            _levelUpTapPromptText = CreateText("LUTapPrompt", trophyGroupGo.transform, 16, TextAnchor.MiddleCenter, new Color(1f, 0.94f, 0.58f, 0.92f));
            _levelUpTapPromptText.fontStyle = FontStyle.Bold;
            _levelUpTapPromptText.text = "(Tap anywhere to continue)";
            _levelUpTapPromptText.raycastTarget = false;
            AddOutline(_levelUpTapPromptText.gameObject, Color.black);
            SetRect(_levelUpTapPromptText.rectTransform, new Vector2(0.22f, 0.07f), new Vector2(0.78f, 0.14f));

            // 7. Phase A Zooming "LEVEL UP BAR FULL!" (`Root/xpbar_effect` 419x136 + `xpbar_effect_white` flash overlay!)
            var zoomGo = CreatePanel("LUXpZoom", frame.transform, Color.white, _db.GetSprite("Root/xpbar_effect"));
            _levelUpXpZoomImage = zoomGo.GetComponent<Image>();
            _levelUpXpZoomImage.preserveAspect = true;
            _levelUpXpZoomImage.raycastTarget = false;
            var zRt = _levelUpXpZoomImage.rectTransform;
            zRt.anchorMin = new Vector2(0.5f, 0.5f);
            zRt.anchorMax = new Vector2(0.5f, 0.5f);
            zRt.sizeDelta = new Vector2(440f, 144f);
            _levelUpXpZoomImage.enabled = false;

            var zoomWGo = CreatePanel("LUXpZoomWhite", zoomGo.transform, new Color(1f, 1f, 1f, 0f), _db.GetSprite("Root/xpbar_effect_white"));
            _levelUpXpZoomWhiteImage = zoomWGo.GetComponent<Image>();
            _levelUpXpZoomWhiteImage.preserveAspect = true;
            _levelUpXpZoomWhiteImage.raycastTarget = false;
            StretchFull(_levelUpXpZoomWhiteImage.rectTransform);
            _levelUpXpZoomWhiteImage.enabled = false;

            // 8. PopCap mWhiteAmt bright screen flash transition between Bar Full Zoom & Trophy Reveal!
            var wfGo = CreatePanel("LUWhiteFlash", _levelUpOverlay.transform, new Color(1f, 1f, 1f, 0f));
            _levelUpWhiteFlashImage = wfGo.GetComponent<Image>();
            _levelUpWhiteFlashImage.raycastTarget = false;
            StretchFull(_levelUpWhiteFlashImage.rectTransform);
            _levelUpWhiteFlashImage.enabled = false;

            _levelUpOverlay.SetActive(false);
        }

        private void BuildChapterCompleteOverlay(Transform root)
        {
            _chapterCompleteOverlay = CreatePanel("ChapterCompleteOverlay", root, new Color(0f, 0f, 0f, 0.72f));
            StretchFull(_chapterCompleteOverlay.GetComponent<RectTransform>());
            var frame = CreateCentered43Frame(_chapterCompleteOverlay.transform, "VictoryFrame43");

            var card = CreatePanel("VictoryCard", frame.transform, Color.white, _db.GetSprite("Root/dialogbox"));
            SetRect(card.GetComponent<RectTransform>(), new Vector2(0.08f, 0.06f), new Vector2(0.92f, 0.94f));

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

        private void BuildBossSplashOverlay(Transform root)
        {
            _bossSplashOverlay = CreatePanel("BossSplashOverlay", root, new Color(0f, 0f, 0f, 0.68f));
            StretchFull(_bossSplashOverlay.GetComponent<RectTransform>());

            var imgGo = CreatePanel("BossSplashImg", _bossSplashOverlay.transform, Color.white);
            _bossSplashImage = imgGo.GetComponent<Image>();
            _bossSplashImage.preserveAspect = true;
            _bossSplashImage.raycastTarget = false;
            SetRect(_bossSplashImage.rectTransform, new Vector2(0.22f, 0.20f), new Vector2(0.78f, 0.88f));

            var ridGo = CreatePanel("SphinxRiddleBanner", _bossSplashOverlay.transform, Color.white, _db.GetSprite("Board/bossbanner"));
            _sphinxRiddleOverlayImage = ridGo.GetComponent<Image>();
            _sphinxRiddleOverlayImage.preserveAspect = true;
            _sphinxRiddleOverlayImage.raycastTarget = false;
            SetRect(_sphinxRiddleOverlayImage.rectTransform, new Vector2(0.18f, 0.05f), new Vector2(0.82f, 0.24f));
            var ridTxt = CreateText("SphinxRiddleTxt", ridGo.transform, 18, TextAnchor.MiddleCenter, new Color(0.32f, 0.05f, 0.02f));
            ridTxt.fontStyle = FontStyle.Bold;
            ridTxt.text = "SPHINX RIDDLE! Spell 5+ letters for +2.5 BONUS DMG!";
            ridTxt.raycastTarget = false;
            SetRect(ridTxt.rectTransform, new Vector2(0.12f, 0.20f), new Vector2(0.88f, 0.82f));
            ridGo.SetActive(false);

            _bossSplashOverlay.SetActive(false);
        }

        private void BuildBossIntroOverlay(Transform root)
        {
            _bossIntroOverlay = CreatePanel("BossBattleIntroOverlay", root, new Color(0f, 0f, 0f, 0f));
            StretchFull(_bossIntroOverlay.GetComponent<RectTransform>());
            _bossIntroDim = _bossIntroOverlay.GetComponent<Image>();
            _bossIntroDim.raycastTarget = false;

            var frame = CreateCentered43Frame(_bossIntroOverlay.transform, "BossIntroFrame43");

            // 24 spinning golden radial stars behind the spotlit Boss (BattleEngine.luc proto 94 mBossStars!)
            var starSp = _db.GetSprite("Sliced/levelup_star_0");
            for (int s = 0; s < _bossIntroStars.Length; s++)
            {
                var stGo = CreatePanel($"BossStar_{s}", frame.transform, Color.white, starSp);
                var stImg = stGo.GetComponent<Image>();
                stImg.preserveAspect = true;
                stImg.raycastTarget = false;
                var rt = stImg.rectTransform;
                rt.anchorMin = new Vector2(0.5f, 0.52f);
                rt.anchorMax = new Vector2(0.5f, 0.52f);
                rt.sizeDelta = new Vector2(36f, 36f);
                _bossIntroStars[s] = stImg;
            }

            // Special Boss Portrait (Hydra / Sphinx / Codex) when applicable
            var spGo = CreatePanel("BossIntroSpecialPortrait", frame.transform, Color.white);
            _bossIntroSpecialPortrait = spGo.GetComponent<Image>();
            _bossIntroSpecialPortrait.preserveAspect = true;
            _bossIntroSpecialPortrait.raycastTarget = false;
            _bossIntroSpecialPortrait.enabled = false;
            SetRect(_bossIntroSpecialPortrait.rectTransform, new Vector2(0.24f, 0.24f), new Vector2(0.76f, 0.74f));

            // Center-stage live animated Boss playing its hand-drawn `engage` roar clip!
            var bossImgGo = CreatePanel("BossIntroLiveBoss", frame.transform, Color.white);
            _bossIntroBossImg = bossImgGo.GetComponent<Image>();
            _bossIntroBossImg.preserveAspect = true;
            _bossIntroBossImg.raycastTarget = false;
            SetRect(_bossIntroBossImg.rectTransform, new Vector2(0.24f, 0.22f), new Vector2(0.76f, 0.74f));
            _bossIntroBossAnim = bossImgGo.AddComponent<PopCapSpriteAnimator>();
            _bossIntroBossAnim.Initialize(_bossIntroBossImg);

            // Official PopCap "BOSS BATTLE!" banner arcing overhead (Board/bossbattle_text!)
            var txtGo = CreatePanel("BossIntroText", frame.transform, Color.white, _db.GetSprite("Board/bossbattle_text"));
            _bossIntroTextImg = txtGo.GetComponent<Image>();
            _bossIntroTextImg.preserveAspect = true;
            _bossIntroTextImg.raycastTarget = false;
            SetRect(_bossIntroTextImg.rectTransform, new Vector2(0.20f, 0.72f), new Vector2(0.80f, 0.94f));

            // Official PopCap Golden Boss Scroll beneath the Boss (Board/bossbanner!)
            var banGo = CreatePanel("BossIntroBanner", frame.transform, Color.white, _db.GetSprite("Board/bossbanner"));
            _bossIntroBannerImg = banGo.GetComponent<Image>();
            _bossIntroBannerImg.preserveAspect = true;
            _bossIntroBannerImg.raycastTarget = false;
            SetRect(_bossIntroBannerImg.rectTransform, new Vector2(0.20f, 0.08f), new Vector2(0.80f, 0.24f));

            _bossIntroNameText = CreateText("BossIntroName", banGo.transform, 24, TextAnchor.MiddleCenter, new Color(0.32f, 0.04f, 0.01f));
            ApplyPopCapFont(_bossIntroNameText, _uiBoldFont, 1.35f);
            _bossIntroNameText.raycastTarget = false;
            SetRect(_bossIntroNameText.rectTransform, new Vector2(0.14f, 0.22f), new Vector2(0.86f, 0.80f));

            // Bright white transition flash (mBossWhiteness!)
            var wfGo = CreatePanel("BossIntroWhiteFlash", _bossIntroOverlay.transform, new Color(1f, 1f, 1f, 0f));
            _bossIntroWhiteFlash = wfGo.GetComponent<Image>();
            _bossIntroWhiteFlash.raycastTarget = false;
            _bossIntroWhiteFlash.enabled = false;
            StretchFull(_bossIntroWhiteFlash.rectTransform);

            _bossIntroOverlay.SetActive(false);
        }

        private void BuildTreasureUnlockOverlay(Transform root)
        {
            _treasureUnlockOverlay = CreatePanel("TreasureUnlockOverlay", root, new Color(0f, 0f, 0f, 0.76f));
            StretchFull(_treasureUnlockOverlay.GetComponent<RectTransform>());
            var bgBtn = _treasureUnlockOverlay.AddComponent<Button>();
            bgBtn.transition = Selectable.Transition.None;
            bgBtn.onClick.AddListener(() => _treasureUnlockDismissed = true);
            var frame = CreateCentered43Frame(_treasureUnlockOverlay.transform, "TrUnlockFrame43");

            // 20 spinning radial golden stars behind the New Treasure dialog (BattleEngine.luc proto 87 mAltarStars!)
            var starSp = _db.GetSprite("Sliced/levelup_star_0");
            for (int s = 0; s < _treasureUnlockStars.Length; s++)
            {
                var stGo = CreatePanel($"TrUnlockStar_{s}", frame.transform, Color.white, starSp);
                var stImg = stGo.GetComponent<Image>();
                stImg.preserveAspect = true;
                stImg.raycastTarget = false;
                var rt = stImg.rectTransform;
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(32f, 32f);
                _treasureUnlockStars[s] = stImg;
            }

            var card = CreatePanel("TrUnlockCard", frame.transform, Color.white, _db.GetSprite("Root/dialogbox"));
            SetRect(card.GetComponent<RectTransform>(), new Vector2(0.12f, 0.10f), new Vector2(0.88f, 0.90f));

            // Official PopCap "NEW TREASURE!" title header (Treasures/newtreasure_title!)
            var titleImg = CreatePanel("NewTreasureTitle", card.transform, Color.white, _db.GetSprite("Treasures/newtreasure_title"));
            titleImg.GetComponent<Image>().preserveAspect = true;
            titleImg.GetComponent<Image>().raycastTarget = false;
            SetRect(titleImg.GetComponent<RectTransform>(), new Vector2(0.16f, 0.80f), new Vector2(0.84f, 0.94f));

            // Official PopCap Glass-Dome Pedestal framing the newly won Treasure + animated fx_activetreasure.pam shimmer!
            var pedGo = CreatePanel("TrUnlockPedestal", card.transform, Color.white, _db.GetSprite("Treasures/TreasureBulb"));
            pedGo.GetComponent<Image>().preserveAspect = true;
            pedGo.GetComponent<Image>().raycastTarget = false;
            SetRect(pedGo.GetComponent<RectTransform>(), new Vector2(0.36f, 0.48f), new Vector2(0.64f, 0.79f));

            var relicGo = CreatePanel("TrRelic", card.transform, Color.white, _db.GetTreasureSprite(0));
            _treasureUnlockIcon = relicGo.GetComponent<Image>();
            _treasureUnlockIcon.preserveAspect = true;
            _treasureUnlockIcon.raycastTarget = false;
            SetRect(_treasureUnlockIcon.rectTransform, new Vector2(0.41f, 0.55f), new Vector2(0.59f, 0.75f));

            var fxGo = CreatePanel("TrUnlockActiveFx", card.transform, Color.white);
            _treasureUnlockFxImg = fxGo.GetComponent<Image>();
            _treasureUnlockFxImg.preserveAspect = true;
            _treasureUnlockFxImg.raycastTarget = false;
            _treasureUnlockFxImg.enabled = false;
            SetRect(_treasureUnlockFxImg.rectTransform, new Vector2(0.33f, 0.45f), new Vector2(0.67f, 0.83f));

            // Official PopCap Calligraphy Treasure Title Plate (Sliced/treasuretitle_{bk}_{ch}!)
            var plateGo = CreatePanel("TrUnlockTitlePlate", card.transform, Color.white);
            _treasureUnlockTitlePlate = plateGo.GetComponent<Image>();
            _treasureUnlockTitlePlate.preserveAspect = true;
            _treasureUnlockTitlePlate.raycastTarget = false;
            SetRect(_treasureUnlockTitlePlate.rectTransform, new Vector2(0.24f, 0.37f), new Vector2(0.76f, 0.49f));

            _treasureUnlockTitle = CreateText("TrUTitle", card.transform, 21, TextAnchor.MiddleCenter, new Color(0.24f, 0.08f, 0.02f));
            _treasureUnlockTitle.fontStyle = FontStyle.Bold;
            _treasureUnlockTitle.raycastTarget = false;
            SetRect(_treasureUnlockTitle.rectTransform, new Vector2(0.14f, 0.37f), new Vector2(0.86f, 0.48f));

            _treasureUnlockDesc = CreateText("TrUDesc", card.transform, 14, TextAnchor.MiddleCenter, new Color(0.18f, 0.08f, 0.02f));
            ApplyPopCapFont(_treasureUnlockDesc, _uiBodyFont, 1.05f);
            _treasureUnlockDesc.raycastTarget = false;
            SetRect(_treasureUnlockDesc.rectTransform, new Vector2(0.14f, 0.21f), new Vector2(0.86f, 0.37f));

            var okBtn = CreateStyledButton("TrOkBtn", card.transform, "CLAIM TREASURE!", () => _treasureUnlockDismissed = true,
                _db.GetSprite("Sliced/dialog_btn_normal"), new Color(0.18f, 0.55f, 0.24f), 17);
            SetRect(okBtn.GetComponent<RectTransform>(), new Vector2(0.28f, 0.10f), new Vector2(0.72f, 0.19f));

            _treasureUnlockOverlay.SetActive(false);
        }

        /// <summary>
        /// Authentic PopCap TreasureScreen.luc Full Treasure Room Selection Screen!
        /// Uses sharedui_bg_treasure, treasureroomtitle, selectyourtreasures, TreasureBox, treasure_hilight & 30 calligraphy titles!
        /// </summary>
        private void BuildTreasureRoomOverlay(Transform root)
        {
            _treasureRoomOverlay = CreatePanel("TreasureRoomOverlay", root, new Color(0.06f, 0.02f, 0.01f, 0.94f));
            StretchFull(_treasureRoomOverlay.GetComponent<RectTransform>());
            var frame = CreateCentered43Frame(_treasureRoomOverlay.transform, "TreasureRoomFrame43");

            var bgGo = CreatePanel("TrRoomBg", frame.transform, Color.white, _db.GetSprite("Root/sharedui_bg_treasure"));
            bgGo.GetComponent<Image>().raycastTarget = false;
            StretchFull(bgGo.GetComponent<RectTransform>());

            var titleGo = CreatePanel("TrRoomBannerTitle", frame.transform, Color.white, _db.GetSprite("Root/treasureroomtitle"));
            titleGo.GetComponent<Image>().preserveAspect = true;
            titleGo.GetComponent<Image>().raycastTarget = false;
            SetRect(titleGo.GetComponent<RectTransform>(), new Vector2(0.26f, 0.89f), new Vector2(0.74f, 0.98f));

            var subGo = CreatePanel("TrRoomSelectSub", frame.transform, Color.white, _db.GetSprite("Treasures/selectyourtreasures"));
            subGo.GetComponent<Image>().preserveAspect = true;
            subGo.GetComponent<Image>().raycastTarget = false;
            SetRect(subGo.GetComponent<RectTransform>(), new Vector2(0.28f, 0.82f), new Vector2(0.72f, 0.885f));

            _trRoomCountText = CreateText("TrRoomCount", frame.transform, 13, TextAnchor.MiddleRight, new Color(1f, 0.90f, 0.45f));
            ApplyPopCapFont(_trRoomCountText, _uiBoldFont, 0.95f);
            AddOutline(_trRoomCountText.gameObject, Color.black);
            SetRect(_trRoomCountText.rectTransform, new Vector2(0.70f, 0.82f), new Vector2(0.95f, 0.885f));

            // 30-Slot Treasure Gallery (3 Book rows x 10 Chapter columns!)
            var shelfGo = CreatePanel("TrRoomShelf", frame.transform, new Color(0.08f, 0.03f, 0.01f, 0.55f));
            SetRect(shelfGo.GetComponent<RectTransform>(), new Vector2(0.05f, 0.34f), new Vector2(0.95f, 0.81f));
            var glg = shelfGo.AddComponent<GridLayoutGroup>();
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 10;
            glg.cellSize = new Vector2(76f, 88f);
            glg.spacing = new Vector2(8f, 10f);
            glg.childAlignment = TextAnchor.MiddleCenter;

            var hiSp = _db.GetSprite("Treasures/treasure_hilight");
            var boxSp = _db.GetSprite("Treasures/TreasureBox");
            for (int i = 0; i < 30; i++)
            {
                int idx = i;
                var slotGo = CreatePanel($"TrRoomSlot_{i}", shelfGo.transform, new Color(0.32f, 0.18f, 0.10f, 0.88f), boxSp);
                var btn = slotGo.AddComponent<Button>();
                btn.onClick.AddListener(() => OnTreasureRoomSlotClicked(idx));
                _trRoomSlotBtns[i] = btn;

                var hiGo = CreatePanel("Hilight", slotGo.transform, Color.white, hiSp);
                var hiImg = hiGo.GetComponent<Image>();
                hiImg.raycastTarget = false;
                hiImg.enabled = false;
                SetRect(hiImg.rectTransform, new Vector2(-0.12f, -0.10f), new Vector2(1.12f, 1.10f));
                _trRoomSlotHilights[i] = hiImg;

                var icoGo = CreatePanel("Icon", slotGo.transform, Color.white, _db.GetTreasureSprite(i));
                var icoImg = icoGo.GetComponent<Image>();
                icoImg.preserveAspect = true;
                icoImg.raycastTarget = false;
                SetRect(icoImg.rectTransform, new Vector2(0.14f, 0.14f), new Vector2(0.86f, 0.86f));
                _trRoomSlotIcons[i] = icoImg;
            }

            // Bottom Ornate Treasure Description Panel (sharedui_treasurebox!)
            var descBox = CreatePanel("TrRoomDescBox", frame.transform, Color.white, _db.GetSprite("Root/sharedui_treasurebox"));
            SetRect(descBox.GetComponent<RectTransform>(), new Vector2(0.06f, 0.04f), new Vector2(0.68f, 0.32f));

            var dIcoGo = CreatePanel("DescIcon", descBox.transform, Color.white, _db.GetTreasureSprite(0));
            _trRoomDescIcon = dIcoGo.GetComponent<Image>();
            _trRoomDescIcon.preserveAspect = true;
            _trRoomDescIcon.raycastTarget = false;
            SetRect(_trRoomDescIcon.rectTransform, new Vector2(0.05f, 0.16f), new Vector2(0.24f, 0.84f));

            var dPlateGo = CreatePanel("DescTitlePlate", descBox.transform, Color.white);
            _trRoomDescTitlePlate = dPlateGo.GetComponent<Image>();
            _trRoomDescTitlePlate.preserveAspect = true;
            _trRoomDescTitlePlate.raycastTarget = false;
            SetRect(_trRoomDescTitlePlate.rectTransform, new Vector2(0.26f, 0.56f), new Vector2(0.76f, 0.90f));

            _trRoomDescName = CreateText("DescName", descBox.transform, 16, TextAnchor.MiddleLeft, new Color(1f, 0.92f, 0.45f));
            _trRoomDescName.fontStyle = FontStyle.Bold;
            _trRoomDescName.raycastTarget = false;
            AddOutline(_trRoomDescName.gameObject, Color.black);
            SetRect(_trRoomDescName.rectTransform, new Vector2(0.26f, 0.60f), new Vector2(0.95f, 0.88f));

            _trRoomDescBody = CreateText("DescBody", descBox.transform, 13, TextAnchor.UpperLeft, new Color(0.20f, 0.08f, 0.02f));
            ApplyPopCapFont(_trRoomDescBody, _uiBodyFont, 0.98f);
            _trRoomDescBody.raycastTarget = false;
            SetRect(_trRoomDescBody.rectTransform, new Vector2(0.26f, 0.14f), new Vector2(0.95f, 0.56f));

            var contBtn = CreateImageButton("TrRoomContinueBtn", frame.transform, _db.GetSprite("Sliced/btn_continue_normal"), () =>
            {
                _audio.PlaySfx("click1", 0.9f);
                _treasureRoomOverlay.SetActive(false);
                var cb = _trRoomOnContinue;
                _trRoomOnContinue = null;
                RefreshMapUI();
                cb?.Invoke();
            });
            SetRect(contBtn.GetComponent<RectTransform>(), new Vector2(0.71f, 0.15f), new Vector2(0.95f, 0.29f));

            var backBtn = CreateStyledButton("TrRoomBackBtn", frame.transform, "BACK", () =>
            {
                _audio.PlaySfx("click2", 0.85f);
                _trRoomOnContinue = null;
                _treasureRoomOverlay.SetActive(false);
                RefreshMapUI();
            }, _db.GetSprite("Sliced/dialog_btn_normal"), new Color(0.45f, 0.22f, 0.10f), 14);
            SetRect(backBtn.GetComponent<RectTransform>(), new Vector2(0.73f, 0.04f), new Vector2(0.93f, 0.13f));

            _treasureRoomOverlay.SetActive(false);
        }

        private void OpenTreasureRoom(System.Action onContinue)
        {
            if (_treasureRoomOverlay == null) { onContinue?.Invoke(); return; }
            _trRoomOnContinue = onContinue;
            // Inspect first equipped or unlocked treasure by default
            _trRoomInspectedIdx = 0;
            if (_db.Treasures?.treasures != null && _lex.EquippedTreasures.Count > 0)
            {
                int idx = System.Array.FindIndex(_db.Treasures.treasures, t => t.id == _lex.EquippedTreasures[0].id);
                if (idx >= 0) _trRoomInspectedIdx = idx;
            }
            RefreshTreasureRoomUI();
            _treasureRoomOverlay.transform.SetAsLastSibling();
            _treasureRoomOverlay.SetActive(true);
        }

        private void OnTreasureRoomSlotClicked(int idx)
        {
            if (_db.Treasures?.treasures == null || idx < 0 || idx >= _db.Treasures.treasures.Length) return;
            _trRoomInspectedIdx = idx;
            var tr = _db.Treasures.treasures[idx];
            if (_lex.UnlockedTreasures.Contains(tr.id))
                ToggleEquipTreasure(tr.id);
            else
                _audio.PlaySfx("word_invalid", 0.8f);
            RefreshTreasureRoomUI();
        }

        private void RefreshTreasureRoomUI()
        {
            if (_db.Treasures?.treasures == null) return;
            if (_trRoomCountText != null)
                _trRoomCountText.text = $"Equipped: {_lex.EquippedTreasures.Count} / 3";

            for (int i = 0; i < 30 && i < _db.Treasures.treasures.Length; i++)
            {
                var tr = _db.Treasures.treasures[i];
                bool unlocked = _lex.UnlockedTreasures.Contains(tr.id);
                bool equipped = _lex.EquippedTreasures.Exists(e => e.id == tr.id);
                if (_trRoomSlotIcons[i] != null)
                    _trRoomSlotIcons[i].color = unlocked ? Color.white : new Color(0.12f, 0.12f, 0.12f, 0.65f);
                if (_trRoomSlotHilights[i] != null)
                {
                    _trRoomSlotHilights[i].enabled = equipped;
                    _trRoomSlotHilights[i].color = new Color(1f, 0.94f, 0.45f, 0.95f);
                }
            }

            if (_trRoomInspectedIdx >= 0 && _trRoomInspectedIdx < _db.Treasures.treasures.Length)
            {
                var sel = _db.Treasures.treasures[_trRoomInspectedIdx];
                bool unlocked = _lex.UnlockedTreasures.Contains(sel.id);
                bool equipped = _lex.EquippedTreasures.Exists(e => e.id == sel.id);
                if (_trRoomDescIcon != null)
                {
                    _trRoomDescIcon.sprite = _db.GetTreasureSprite(_trRoomInspectedIdx);
                    _trRoomDescIcon.color = unlocked ? Color.white : new Color(0.15f, 0.15f, 0.15f, 0.75f);
                }
                int bk = (_trRoomInspectedIdx / 10) + 1;
                int ch = (_trRoomInspectedIdx % 10) + 1;
                var plateSp = unlocked ? _db.GetSprite($"Sliced/treasuretitle_{bk}_{ch}") : null;
                if (_trRoomDescTitlePlate != null)
                {
                    _trRoomDescTitlePlate.sprite = plateSp;
                    _trRoomDescTitlePlate.enabled = plateSp != null;
                }
                if (_trRoomDescName != null)
                {
                    _trRoomDescName.text = unlocked ? sel.name : $"Locked (Book {bk}, Ch. {ch})";
                    _trRoomDescName.enabled = plateSp == null;
                }
                if (_trRoomDescBody != null)
                {
                    _trRoomDescBody.text = unlocked
                        ? $"{sel.description}\n{(equipped ? "[EQUIPPED - tap to unequip]" : "[Tap to equip - up to 3 active]")}"
                        : $"Defeat the Book {bk}, Chapter {ch} Boss to claim this relic from the Stone Altar!";
                }
            }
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
            // PopCap glow_*.gif is 100x100 (2.0x tile size) radiating jewel light softly onto neighboring tiles!
            SetRect(glowGo.GetComponent<RectTransform>(), new Vector2(-0.46f, -0.46f), new Vector2(1.46f, 1.46f));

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

            var selGlowGo = CreatePanel("SelectGlow", visGo.transform, new Color(1f, 0.88f, 0.28f, 0.75f), _db.GetSprite("Root/hintarrow_glow_add"));
            var selGlowImg = selGlowGo.GetComponent<Image>();
            selGlowImg.raycastTarget = false;
            selGlowImg.enabled = false;
            SetRect(selGlowGo.GetComponent<RectTransform>(), new Vector2(-0.18f, -0.22f), new Vector2(1.18f, 1.22f));

            var letterText = CreateText("Letter", visGo.transform, 30, TextAnchor.MiddleCenter, Color.white);
            ApplyPopCapFont(letterText, _tileFont, 1.0f);
            letterText.horizontalOverflow = HorizontalWrapMode.Overflow;
            letterText.verticalOverflow = VerticalWrapMode.Overflow;
            letterText.raycastTarget = false;
            // Offset +10% upward to compensate for CooperBlack24 descender space so capital letters & Qu sit dead-center!
            SetRect(letterText.rectTransform, new Vector2(0f, 0.10f), new Vector2(1f, 1.10f));

            var pipGo = CreatePanel("Pip", visGo.transform, Color.white);
            var pipImg = pipGo.GetComponent<Image>();
            pipImg.preserveAspect = true;
            pipImg.raycastTarget = false;
            SetRect(pipGo.GetComponent<RectTransform>(), new Vector2(0.74f, 0.04f), new Vector2(0.95f, 0.25f));

            // Official PopCap red turn countdown digit on Locked (chained) tiles (matches chained 'T' with red '5'!)
            var hazCntTxt = CreateText("HazardCnt", visGo.transform, 16, TextAnchor.LowerRight, new Color(0.96f, 0.14f, 0.10f));
            ApplyPopCapFont(hazCntTxt, _uiBoldFont, 1.05f);
            hazCntTxt.raycastTarget = false;
            AddOutline(hazCntTxt.gameObject, Color.black);
            hazCntTxt.enabled = false;
            SetRect(hazCntTxt.rectTransform, new Vector2(0.45f, 0.02f), new Vector2(0.94f, 0.48f));

            var tv = go.AddComponent<TileView>();
            tv.VisualRoot = visRt;
            tv.GemGlowImage = glowImg;
            tv.GemGlintImage = glintImg;
            tv.HintGlowImage = hintImg;
            tv.SelectGlowImage = selGlowImg;
            tv.BackgroundImage = bg;
            tv.HazardOverlayImage = hazImg;
            tv.LetterText = letterText;
            tv.PipImage = pipImg;
            tv.HazardTurnsText = hazCntTxt;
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
            if (_isAnimatingXpBar || _xpBarFillImage == null || _db.Constants.xpLevels == null || _db.Constants.xpLevels.Length == 0) return;
            _xpBarFillImage.fillAmount = ComputeXpBarFraction(_lex.XP, _lex.Level);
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

            // Update Book 1 / Book 2 / Book 3 Tabs with PopCap golden padlock for locked books!
            string[] bookLabels = { "Book 1: Oedipus Lex", "Book 2: Arabian Knight", "Book 3: Lexonomicon" };
            for (int b = 0; b < 3; b++)
            {
                bool bUnlocked = _campaign.IsBookUnlocked(b, _completedChapters);
                bool bDone = _campaign.IsChapterCompleted(b, 9, _completedChapters);
                bool bSelected = (b == _selectedBookIdx);
                if (_bookTabLocks[b] != null) _bookTabLocks[b].enabled = !bUnlocked;
                if (_bookTabImgs[b] != null)
                {
                    _bookTabImgs[b].color = !bUnlocked
                        ? new Color(0.42f, 0.40f, 0.40f, 0.85f)
                        : (bSelected ? new Color(1f, 0.96f, 0.72f) : new Color(0.76f, 0.68f, 0.56f));
                }
                if (_bookTabTexts[b] != null)
                {
                    _bookTabTexts[b].text = bDone ? $"✓ {bookLabels[b]}" : bookLabels[b];
                    _bookTabTexts[b].color = !bUnlocked
                        ? new Color(0.72f, 0.70f, 0.68f, 0.85f)
                        : (bSelected ? new Color(1f, 0.95f, 0.35f) : Color.white);
                }
            }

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

                bool isUnlocked = _campaign.IsChapterUnlocked(_selectedBookIdx, i, _completedChapters);
                bool isDone = _campaign.IsChapterCompleted(_selectedBookIdx, i, _completedChapters);
                bool isPlayable = isUnlocked && !isDone;
                bool isSel = (i == _selectedChapterIdx) && isPlayable;

                if (_mapNodeChecks[i] != null) _mapNodeChecks[i].enabled = isDone;
                if (_mapNodeLocks[i] != null) _mapNodeLocks[i].enabled = !isUnlocked;

                if (!isUnlocked)
                {
                    _mapNodeIcons[i].color = new Color(0.26f, 0.26f, 0.30f, 0.72f);
                    if (_mapNodeNums[i] != null) _mapNodeNums[i].color = new Color(0.65f, 0.62f, 0.56f, 0.75f);
                    nrt.localScale = new Vector3(0.92f, 0.92f, 1f);
                }
                else if (isDone)
                {
                    _mapNodeIcons[i].color = new Color(0.92f, 1f, 0.88f, 0.96f);
                    if (_mapNodeNums[i] != null) _mapNodeNums[i].color = new Color(0.45f, 1f, 0.52f);
                    nrt.localScale = Vector3.one;
                }
                else
                {
                    _mapNodeIcons[i].color = Color.white;
                    if (_mapNodeNums[i] != null) _mapNodeNums[i].color = new Color(1f, 0.92f, 0.30f);
                    nrt.localScale = isSel ? new Vector3(1.22f, 1.22f, 1f) : new Vector3(1.08f, 1.08f, 1f);
                }
            }

            // Dotted Adventure Trail (PopCap Book:Draw rule: ONLY show trails up to unlocked chapters!)
            var completedDotSp = _db.GetSprite("Sliced/map_dot_2") ?? _db.GetSprite("Sliced/map_dot_0");
            int dotIdx = 0;
            for (int seg = 0; seg < 9; seg++)
            {
                Vector2 p0 = anchors[seg];
                Vector2 p1 = anchors[seg + 1];
                bool segDone = _campaign.IsChapterCompleted(_selectedBookIdx, seg, _completedChapters);
                for (int k = 1; k <= 6 && dotIdx < _mapTrailDots.Count; k++)
                {
                    Vector2 p = Vector2.Lerp(p0, p1, k / 7f);
                    var drt = _mapTrailDots[dotIdx];
                    drt.anchorMin = p;
                    drt.anchorMax = p;
                    drt.anchoredPosition = Vector2.zero;
                    drt.gameObject.SetActive(segDone);
                    if (segDone && dotIdx < _mapTrailDotImgs.Count)
                    {
                        if (completedDotSp != null) _mapTrailDotImgs[dotIdx].sprite = completedDotSp;
                        _mapTrailDotImgs[dotIdx].color = Color.white;
                    }
                    dotIdx++;
                }
            }

            // Place spinning Golden Starburst & Lex standing marker on current active chapter!
            bool isSelectedPlayable = _campaign.IsChapterPlayable(_selectedBookIdx, _selectedChapterIdx, _completedChapters);
            Vector2 selA = anchors[_selectedChapterIdx];
            if (_mapHighlightRing != null)
            {
                _mapHighlightRing.enabled = isSelectedPlayable;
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
            if (_mapEnterBtnImg != null)
                _mapEnterBtnImg.color = isSelectedPlayable ? Color.white : new Color(0.55f, 0.55f, 0.55f, 0.72f);

            // Right Panel: Chapter Title, Lore, Boss Preview, & 30-Treasure Armory
            string statusTag = "";
            if (_campaign.IsAdventureCompleted(_completedChapters))
                statusTag = "\n\n★ ADVENTURE COMPLETE! ★";
            else if (_campaign.IsChapterCompleted(_selectedBookIdx, _selectedChapterIdx, _completedChapters))
                statusTag = $"\n\n✓ BOOK {_selectedBookIdx + 1} COMPLETE! Switch to Book {_selectedBookIdx + 2} above.";

            _mapChapterTitleText.text = ch.title;
            int enemyCount = ch.enemies != null ? ch.enemies.Length : 0;
            string bossId = enemyCount > 0 ? ch.enemies[enemyCount - 1] : "Medusa";
            if (_mapBossAnim != null)
                _mapBossAnim.LoadCharacter(bossId, _db, _db.GetSprite($"AssembledCharacters/{bossId}"));

            string bossName = _campaign.CreaturesById.TryGetValue(bossId, out var bossData) ? bossData.name : bossId;
            _mapChapterInfoText.text = $"{ch.description}\n\nWaves: {enemyCount}  •  Boss: {bossName}{statusTag}";

            string eqNames = _lex.EquippedTreasures.Count == 0
                ? (_lex.UnlockedTreasures.Count == 0 ? "Unlock by beating chapters!" : "None (tap unlocked icons)")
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
                    bool unlocked = _lex.UnlockedTreasures.Contains(tr.id);
                    bool eq = _lex.EquippedTreasures.Exists(e => e.id == tr.id);
                    img.color = !unlocked
                        ? new Color(0.20f, 0.20f, 0.24f, 0.58f)
                        : (eq ? new Color(1f, 0.96f, 0.35f) : Color.white);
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

            if (_topHeaderBgImage != null)
                _topHeaderBgImage.sprite = _db.GetSprite(_isArenaMode ? "Board/ui_top_arena" : "Board/ui_top");
            if (_arenaTimerContainer != null) _arenaTimerContainer.SetActive(_isArenaMode);
            if (_battleMiniMapImage != null) _battleMiniMapImage.gameObject.SetActive(!_isArenaMode);

            if (_isArenaMode)
            {
                _battleHeaderText.text = $"ARENA MODE  |  Champion {_arenaWaveIdx + 1}/{Mathf.Max(1, _arenaRoster.Count)}";
                if (_arenaTimerText != null)
                    _arenaTimerText.text = $"TIME: {Mathf.CeilToInt(Mathf.Max(0f, _arenaTimeLeft))}s  |  SCORE: {_arenaScore:N0}";
                if (_arenaTimerFillImage != null)
                    _arenaTimerFillImage.fillAmount = Mathf.Clamp01(_arenaTimeLeft / Mathf.Max(1f, _arenaTimeMax));
            }
            else
            {
                _battleHeaderText.text = ch.title.StartsWith("Chapter", System.StringComparison.OrdinalIgnoreCase)
                    ? ch.title
                    : $"Chapter {ch.chapterNumber}: {ch.title}";
            }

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
            _lexStatusText.text = "";

            if (_battle.CurrentEnemy != null)
            {
                var e = _battle.CurrentEnemy;
                UpdateHeartRow(_enemyHearts, e.CurrentHealth, e.MaxHealth);
                _enemyNameLabelText.text = e.Data.name;
                if (_enemyAnim != null)
                    _enemyAnim.LoadCharacter(e.Data.id, _db, _db.GetEnemySprite(e.Data));
                else
                    _enemySpriteImage.sprite = _db.GetEnemySprite(e.Data);
                _bossBannerImage.gameObject.SetActive(e.Data.isBoss);
                RefreshStatusIcons(e.StatusEffects, e.IsArmored, _enemyStatusIcons, _enemyStatusCounts);
                _enemyStatusText.text = "";
                if (_showEnemyLoreInRightBay) RefreshRightBayEnemyLore();
            }

            // Refresh Floating Arena Word Tiles — EXACT PopCap 1:1 size (60x60 in 960x720 stage, CooperBlack24 scale 1.0) matching the 4x4 grid!
            var sel = _battle.Grid.SelectedTiles;
            if (sel.Count > 0 && _enemySpeechBubble != null && _enemySpeechBubble.activeSelf)
                _enemySpeechBubble.SetActive(false);
            float floatingTileSize = GetPopCapAltarTileSize(sel.Count);
            float tileTextScale = floatingTileSize / 60f;
            bool usesPopCapAltarFont = _tileFont != null && _tileFont.name.StartsWith("CooperBlack");
            for (int i = 0; i < MaxAltarTiles; i++)
            {
                if (i < sel.Count)
                {
                    _altarSlotBtns[i].gameObject.SetActive(true);
                    _altarSlotBtns[i].transform.localScale = Vector3.one;
                    float targetX = ComputeAltarSlotLocalX(i, sel.Count, floatingTileSize);
                    _altarSlotTargetX[i] = targetX;
                    if (_altarSlotRects[i] != null)
                    {
                        _altarSlotRects[i].sizeDelta = new Vector2(floatingTileSize, floatingTileSize);
                        if (!_altarSlotWasActive[i])
                        {
                            // Newly added tile at the rightmost end snaps straight to its exact final slot so FlyTileEffect lands dead-on!
                            _altarSlotRects[i].anchoredPosition = new Vector2(targetX, 0f);
                            _altarSlotWasActive[i] = true;
                        }
                    }
                    _altarSlotImgs[i].sprite = _db.GetSprite(TileView.GetTileSpritePath(sel[i].Gem, true));
                    _altarSlotImgs[i].color = Color.white;
                    _altarSlotTexts[i].text = usesPopCapAltarFont ? sel[i].Letter.ToString() : sel[i].DisplayText;
                    _altarSlotTexts[i].rectTransform.localScale = new Vector3(tileTextScale, tileTextScale, 1f);
                    _altarSlotTexts[i].color = usesPopCapAltarFont ? Color.white : Color.black;
                    if (_altarSlotPips[i] != null)
                    {
                        var pipSp = _db.GetSprite($"Sliced/pip_{Mathf.Clamp(sel[i].Pips, 1, 3)}");
                        _altarSlotPips[i].sprite = pipSp;
                        _altarSlotPips[i].enabled = pipSp != null;
                    }
                    if (_altarSlotGemGlows[i] != null)
                    {
                        bool hasGem = sel[i].Gem != GemType.None;
                        _altarSlotGemGlows[i].enabled = hasGem;
                        if (hasGem)
                        {
                            _altarSlotGemGlows[i].sprite = _db.GetSprite(TileView.GetGemGlowPath(sel[i].Gem));
                            _altarSlotGemGlows[i].color = new Color(1f, 1f, 1f, 0.82f);
                        }
                    }
                }
                else
                {
                    _altarSlotWasActive[i] = false;
                    var cg = _altarSlotBtns[i].GetComponent<CanvasGroup>();
                    if (cg != null) cg.alpha = 1f;
                    _altarSlotBtns[i].gameObject.SetActive(false);
                }
            }

            var preview = _battle.PreviewCurrentWord();
            _isWordValid = preview.IsValid;
            _currentValidWordLen = preview.IsValid ? preview.Word.Length : 0;

            // Official PopCap Tile.luc tight white-mint/pale-cyan/warm-gold wordpower_glow ONLY (no huge spotlight cone!)
            bool useLargeWpGlow = _currentValidWordLen >= 5;
            _currentWordGlowColor = _currentValidWordLen switch
            {
                >= 8 => new Color(1f, 0.82f, 1f, 1f),
                >= 6 => new Color(1f, 0.94f, 0.65f, 1f),
                5 => new Color(0.75f, 1f, 0.92f, 1f),
                _ => new Color(0.82f, 1f, 0.94f, 1f)
            };
            int activeAltarCount = Mathf.Min(sel.Count, MaxAltarTiles);
            for (int i = 0; i < MaxAltarTiles; i++)
            {
                if (_altarSlotGlows[i] == null) continue;
                bool lightUp = _isWordValid && i < activeAltarCount;
                _altarSlotGlows[i].enabled = lightUp;
                if (_altarSlotInnerGlows[i] != null) _altarSlotInnerGlows[i].enabled = lightUp;
                if (lightUp)
                {
                    string suf = useLargeWpGlow ? "" : "_sml";
                    string gp = (i == 0)
                        ? $"Sliced/wp_glow_left{suf}"
                        : (i == activeAltarCount - 1 ? $"Sliced/wp_glow_right{suf}" : $"Sliced/wp_glow_mid{suf}");
                    _altarSlotGlows[i].sprite = _db.GetSprite(gp);
                    _altarSlotGlows[i].color = _currentWordGlowColor;
                    if (_altarSlotInnerGlows[i] != null)
                    {
                        string ip = (i == 0)
                            ? "Sliced/wp_glow_in_left"
                            : (i == activeAltarCount - 1 ? "Sliced/wp_glow_in_right" : "Sliced/wp_glow_in_mid");
                        _altarSlotInnerGlows[i].sprite = _db.GetSprite(ip);
                        _altarSlotInnerGlows[i].color = new Color(_currentWordGlowColor.r, _currentWordGlowColor.g, _currentWordGlowColor.b, 0.50f);
                    }
                }
            }

            if (string.IsNullOrEmpty(preview.Word))
            {
                _wordPowerSubText.text = "";
                _attackBtnImage.sprite = _db.GetSprite("Sliced/btn_attack_disabled");
                _lastSpokenWord = "";
                if (_lexPopupTimer <= 0f && _lexSpeechBubble != null)
                    _lexSpeechBubble.SetActive(false);
            }
            else if (preview.IsValid)
            {
                // PopCap TileEngine.luc (L791-L818): keep arena clean beneath spelled tiles, show Lex's white comic Word-Power
                // bubble ("GOOD!", "WOW!", "NICE!", ..., or PopCap secret words!) AND immediately play pitch-shifted
                // SOUND_WORD_POWER + Lex's official voice clip (lex_good, lex_wow, lex_nice, etc.)!
                _wordPowerSubText.text = "";
                _attackBtnImage.sprite = _db.GetSprite("Sliced/btn_attack_normal");

                bool isSecret = PopCapSecretWords.TryGetValue(preview.Word, out var secretEgg);
                string bubbleLabel = isSecret ? secretEgg.text : preview.WordPowerLabel;
                bool showLexBubble = preview.Word.Length >= 3 && (_tutorialStage == 0 || isSecret);

                if (_lexPopupTimer <= 0f && _lexSpeechBubble != null)
                {
                    if (showLexBubble && !string.IsNullOrEmpty(bubbleLabel))
                    {
                        _lexSpeechText.text = bubbleLabel;
                        _lexSpeechBubble.SetActive(true);
                    }
                    else
                    {
                        _lexSpeechBubble.SetActive(false);
                    }
                }

                if (preview.Word != _lastSpokenWord && showLexBubble)
                {
                    _lastSpokenWord = preview.Word;
                    float wpPitch = 0.88f + Mathf.Clamp(preview.EffectiveLength - 3, 0, 10) * 0.055f;
                    _audio.PlaySfxPitched("word_power", wpPitch, 0.68f);

                    if (isSecret)
                    {
                        _audio.PlaySfx(secretEgg.sfx, 1.0f);
                        if (preview.Word == "SUKHBIR" && _lexAnim != null && _lexAnim.HasClip("clickburp"))
                            _lexAnim.PlayOnce("clickburp", fps: 7.6f, returnToIdle: true);
                    }
                    else if (!string.IsNullOrEmpty(preview.WordPowerLabel)
                        && WordPowerVoices.TryGetValue(preview.WordPowerLabel, out string liveVoice))
                    {
                        _audio.PlaySfx(liveVoice, 1.0f);
                    }
                }
            }
            else
            {
                _wordPowerSubText.text = "";
                _attackBtnImage.sprite = _db.GetSprite("Sliced/btn_attack_disabled");
                _lastSpokenWord = "";
                if (_lexPopupTimer <= 0f && _lexSpeechBubble != null)
                    _lexSpeechBubble.SetActive(false);
            }

            // Keep Treasure-Altar spotlight beams & bubbles OFF during normal spelling (PopCap uses tight wordpower_glow ONLY!)
            if (_altarGlowBeamImage != null) _altarGlowBeamImage.enabled = false;
            if (_altarBubbleLeft != null) _altarBubbleLeft.enabled = false;
            if (_altarBubbleRight != null) _altarBubbleRight.enabled = false;

            // Refresh 3 Potions standing on the 3 Silver Pedestals (hidden during Wave 1-2 tutorial or when count == 0!)
            int[] potCounts = { _lex.HealthPotions, _lex.AttackPotions, _lex.PurifyPotions };
            Text[] potTexts = { _hpPotionCountText, _atkPotionCountText, _purPotionCountText };
            bool hidePotionsForTutorial = (_tutorialStage >= 1 || !_leftCurtainOpen);
            for (int p = 0; p < 3; p++)
            {
                bool showBottle = !hidePotionsForTutorial && potCounts[p] > 0;
                if (_potionBottleImages[p] != null) _potionBottleImages[p].enabled = showBottle;
                if (_potionBadgeGos[p] != null) _potionBadgeGos[p].SetActive(showBottle);
                if (potTexts[p] != null) potTexts[p].text = potCounts[p].ToString();
            }

            // Refresh 3 Ornate Glass-Dome Treasure Alcoves below the potion shelf!
            for (int i = 0; i < 3; i++)
            {
                if (i < _lex.EquippedTreasures.Count)
                {
                    var tr = _lex.EquippedTreasures[i];
                    int idx = System.Array.FindIndex(_db.Treasures.treasures, t => t.id == tr.id);
                    _equippedTreasureIcons[i].sprite = _db.GetTreasureSprite(Mathf.Max(0, idx));
                    _equippedTreasureIcons[i].enabled = true;
                    if (_treasureAlcoveNames[i] != null) _treasureAlcoveNames[i].text = tr.name;
                    if (_treasureAlcoveMore[i] != null) _treasureAlcoveMore[i].enabled = true;
                }
                else
                {
                    _equippedTreasureIcons[i].enabled = false;
                    if (_treasureAlcoveNames[i] != null) _treasureAlcoveNames[i].text = "";
                    if (_treasureAlcoveMore[i] != null) _treasureAlcoveMore[i].enabled = false;
                }
            }

            // Scramble button disabled look during Wave 1 tutorial (matches Images 2-6!)
            if (_scrambleBtnImage != null)
                _scrambleBtnImage.sprite = _db.GetSprite(_tutorialStage == 1 ? "Sliced/btn_scramble_disabled" : "Sliced/btn_scramble_normal");

            for (int r = 0; r < TileGrid.Rows; r++)
            {
                for (int c = 0; c < TileGrid.Cols; c++)
                {
                    var ts = _battle.Grid.GetTile(r, c);
                    _tileViews[r, c].Refresh(ts, _db);
                    if (_tutorialStage == 1)
                    {
                        bool isPlayTile = false;
                        for (int k = 0; k < TutorialPlayOrder.Length; k++)
                        {
                            if (TutorialPlayOrder[k].r == r && TutorialPlayOrder[k].c == c)
                            {
                                isPlayTile = true;
                                break;
                            }
                        }
                        _tileViews[r, c].SetTutorialVisual(dim: !isPlayTile, brightTarget: isPlayTile && !ts.IsSelected);
                    }
                }
            }
            if (_tutorialStage == 1 && _tutorialStep < TutorialPlayOrder.Length)
            {
                _isWordValid = false;
                if (_attackBtnImage != null)
                    _attackBtnImage.sprite = _db.GetSprite("Sliced/btn_attack_disabled");
            }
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
