using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace BookwormAdventures.Unity
{
    /// <summary>
    /// Authentic PopCap `Sexy::TitleScreen` Curtain Loading Screen (reverse-engineered from BookwormAdventures.exe 0x49e240..0x49fa96):
    /// 1. Solid black screen with official circular `MainMenu/mainmenu_popcap` (250x264) fading in, holding, and fading out.
    /// 2. 4-Quadrant Crimson Velvet Theater Curtains (`CurtainTransitionOverlay`: `Sliced/curtain_frame_10 -> 0`) sweep shut,
    ///    forming the full crimson brocade velvet backdrop with the golden horizontal cord across center.
    /// 3. Directly over the closed crimson curtains (`800x600` stage):
    ///    - `MainMenu/mainmenu_title` + `MainMenu/deluxe` drop smoothly from above the top into center-upper position.
    ///    - 7 official golden `MainMenu/mainmenu_tile` tiles spelling L-O-A-D-I-N-G bob in a wave near the bottom
    ///      (exact PopCap Y positions 475, 469, 479, 473, 469, 460, 468).
    ///    - Animated Lex (`LexLoading` from `images/pam/lex.pam` "eat" clip) marches left-to-right across the 7 tiles,
    ///      literally chomping/eating each golden tile pixel-by-pixel via `RectMask2D.padding` with `lex_chomp` (`SOUND_CHOMP`)!
    /// 4. At 100% loaded: final chomp, Lex switches to his `lex.pam` "walk" clip and walks off the right edge as the
    ///    logo fades out; then all 4 quadrants of the crimson velvet curtains sweep OPEN (`0 -> 10`) revealing the Village Main Menu!
    /// </summary>
    public class LoadingScreenOverlay : MonoBehaviour
    {
        private GameDatabase _db;
        private AudioManager _audio;
        private Font _font;
        private CurtainTransitionOverlay _curtains;
        private Action _onEnterMainMenu;

        private GameObject _root;
        private Image _blackBg;
        private RectTransform _stageRt;

        // Phase 1: PopCap Logo
        private Image _popcapImg;
        private RectTransform _popcapRt;

        // Phase 3: Curtain Loading Stage (in front of closed 4-quadrant velvet curtains!)
        private GameObject _titleContentGroup;
        private Image _logoImg;
        private RectTransform _logoRt;
        private Image _deluxeImg;
        private RectTransform _deluxeRt;

        // 7 Bobbing Golden L-O-A-D-I-N-G Tiles with pixel-accurate left-to-right chomp masks
        private readonly RectTransform[] _tileMaskRts = new RectTransform[7];
        private readonly RectMask2D[] _tileMasks = new RectMask2D[7];
        private readonly float[] _tileBaseY0 = new float[7];
        private readonly float[] _tileBaseY1 = new float[7];
        private readonly float[] _tileX0 = new float[7];
        private readonly float[] _tileX1 = new float[7];
        private readonly int[] _tileBobDir = new int[7];
        private readonly float[] _tileBobOff = new float[7];
        private float _bobTickAccum;

        // Animated Lex ("eat" -> "walk")
        private GameObject _lexGo;
        private Image _lexImg;
        private RectTransform _lexRt;
        private PopCapSpriteAnimator _lexAnim;

        // Exact PopCap initial wavy Y coordinates (top-down in 600px space, from TitleScreen::LoadingInit 0x49ead9)
        private static readonly float[] PopCapTileTopY = { 475f, 469f, 479f, 473f, 469f, 460f, 468f };
        private const string LoadingWord = "LOADING";
        private const float TileW = 65f / 800f;
        private const float TileH = 67f / 600f;
        private const float TileStepX = 60f / 800f;
        private const float TileStartX = 172.5f / 800f;
        private const float LexW = 186f / 800f;
        private const float LexH = 190f / 600f;
        private const float LexY0 = 56f / 600f;

        private bool _isLoadingDone;
        private bool _fastForward;
        private float _progress;
        private string _phaseName = "idle";

        public bool IsOpen => _root != null && _root.activeSelf;
        public bool IsLoadingDone => _isLoadingDone;
        public float Progress => _progress;
        public string PhaseName => _phaseName;

        public void Build(Transform parent, GameDatabase db, AudioManager audio, Font font,
            CurtainTransitionOverlay curtains, Action onEnterMainMenu)
        {
            _db = db;
            _audio = audio;
            _font = font;
            _curtains = curtains;
            _onEnterMainMenu = onEnterMainMenu;

            // Black intro backdrop container (sits BEHIND curtains during curtain close, then turns transparent!)
            _root = new GameObject("PopCapTitleLoadingScreen");
            _root.transform.SetParent(parent, false);
            Stretch(_root.AddComponent<RectTransform>());

            _blackBg = _root.AddComponent<Image>();
            _blackBg.color = Color.black;
            _blackBg.raycastTarget = true;

            // Centered 4:3 PopCap 800x600 coordinate stage
            var stageGo = new GameObject("TitleLoadingStage");
            stageGo.transform.SetParent(_root.transform, false);
            _stageRt = stageGo.AddComponent<RectTransform>();
            _stageRt.anchorMin = new Vector2(0.5f, 0f);
            _stageRt.anchorMax = new Vector2(0.5f, 1f);
            _stageRt.pivot = new Vector2(0.5f, 0.5f);
            _stageRt.offsetMin = Vector2.zero;
            _stageRt.offsetMax = Vector2.zero;
            var arf = stageGo.AddComponent<AspectRatioFitter>();
            arf.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
            arf.aspectRatio = 800f / 600f;

            // === PHASE 1: Official PopCap Circular Logo (250x264 centered on 800x600) ===
            var pcGo = Panel("PopCapLogo", stageGo.transform, new Color(1f, 1f, 1f, 0f), _db.GetSprite("MainMenu/mainmenu_popcap"));
            _popcapImg = pcGo.GetComponent<Image>();
            _popcapImg.preserveAspect = true;
            _popcapRt = _popcapImg.rectTransform;
            Rect(_popcapRt, 275f / 800f, 168f / 600f, 525f / 800f, 432f / 600f);

            // === PHASE 3: Logo + 7 Bobbing L-O-A-D-I-N-G Tiles + Chomping Lex (drawn ON TOP OF closed curtains!) ===
            _titleContentGroup = new GameObject("CurtainLoadingContent");
            _titleContentGroup.transform.SetParent(stageGo.transform, false);
            Stretch(_titleContentGroup.AddComponent<RectTransform>());

            // Official PopCap "BOOKWORM ADVENTURES" Logo (623x189, target y_top=165.5 -> Unity y=0.409..0.724)
            var logoGo = Panel("LoadingLogo", _titleContentGroup.transform, Color.white, _db.GetSprite("MainMenu/mainmenu_title"));
            _logoImg = logoGo.GetComponent<Image>();
            _logoImg.preserveAspect = true;
            _logoRt = _logoImg.rectTransform;
            Rect(_logoRt, 88.5f / 800f, 1.02f, 711.5f / 800f, 1.02f + 189f / 600f);

            // Official "Deluxe" Badge (139x51, exact PopCap x=330..469, directly below ADVENTURES!)
            var delGo = Panel("LoadingDeluxe", _titleContentGroup.transform, Color.white, _db.GetSprite("MainMenu/deluxe"));
            _deluxeImg = delGo.GetComponent<Image>();
            _deluxeImg.preserveAspect = true;
            _deluxeRt = _deluxeImg.rectTransform;
            Rect(_deluxeRt, 330f / 800f, 1.00f, 469f / 800f, 1.00f + 51f / 600f);

            // 7 Official Golden PopCap Letter Tiles (`MainMenu/mainmenu_tile`) spelling L-O-A-D-I-N-G
            var tileSp = _db.GetSprite("MainMenu/mainmenu_tile");
            for (int i = 0; i < 7; i++)
            {
                float x0 = TileStartX + i * TileStepX;
                float x1 = x0 + TileW;
                float topY = PopCapTileTopY[i];
                float y1 = (600f - topY) / 600f;
                float y0 = y1 - TileH;

                _tileX0[i] = x0;
                _tileX1[i] = x1;
                _tileBaseY0[i] = y0;
                _tileBaseY1[i] = y1;
                _tileBobDir[i] = (i % 2 == 0) ? 1 : -1;
                _tileBobOff[i] = (topY - 470f) / 600f;

                var maskGo = new GameObject($"LoadTileMask_{i}");
                maskGo.transform.SetParent(_titleContentGroup.transform, false);
                var mRt = maskGo.AddComponent<RectTransform>();
                Rect(mRt, x0, y0, x1, y1);
                var mask = maskGo.AddComponent<RectMask2D>();
                mask.padding = Vector4.zero;

                var tileGo = Panel($"LoadTile_{i}", maskGo.transform, Color.white, tileSp);
                var tImg = tileGo.GetComponent<Image>();
                tImg.preserveAspect = false;
                Stretch(tImg.rectTransform);

                var ch = Txt("Ch", tileGo.transform, 34, TextAnchor.MiddleCenter, new Color(0.24f, 0.10f, 0.02f));
                ch.fontStyle = FontStyle.Bold;
                ch.text = LoadingWord[i].ToString();
                // Slight PopCap shadow/crispness on tile letter
                var sh = ch.gameObject.AddComponent<Shadow>();
                sh.effectColor = new Color(1f, 0.94f, 0.72f, 0.75f);
                sh.effectDistance = new Vector2(1f, -1f);
                Rect(ch.rectTransform, 0f, 0.12f, 1f, 0.96f);

                _tileMaskRts[i] = mRt;
                _tileMasks[i] = mask;
            }

            // Animated Lex (`LexLoading` from `images/pam/lex.pam`: real "eat" & "walk" clips!)
            _lexGo = Panel("LoadingLex", _titleContentGroup.transform, Color.white, _db.GetLexPose("idle"));
            _lexImg = _lexGo.GetComponent<Image>();
            _lexImg.preserveAspect = true;
            _lexRt = _lexImg.rectTransform;
            Rect(_lexRt, -0.05f, LexY0, -0.05f + LexW, LexY0 + LexH);
            _lexAnim = _lexGo.AddComponent<PopCapSpriteAnimator>();
            _lexAnim.Initialize(_lexImg);
            _lexAnim.LoadCharacter("LexLoading", _db, _db.GetLexPose("idle"), forceResetIdle: false);

            // Tap anywhere during loading to fast-forward gracefully
            var tapBtn = _root.AddComponent<Button>();
            tapBtn.transition = Selectable.Transition.None;
            tapBtn.onClick.AddListener(OnAnyTap);

            _titleContentGroup.SetActive(false);
            _root.SetActive(false);
        }

        public void BeginSequence()
        {
            StopAllCoroutines();
            _isLoadingDone = false;
            _fastForward = false;
            _progress = 0f;
            _phaseName = "popcap";
            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
            StartCoroutine(RunPopCapCurtainLoadingCoroutine());
        }

        public void ForceClose()
        {
            bool wasOpen = _root != null && _root.activeSelf;
            StopAllCoroutines();
            _isLoadingDone = true;
            _phaseName = "done";
            if (wasOpen && _curtains != null) _curtains.ForceHide();
            if (_root != null) _root.SetActive(false);
        }

        private void OnAnyTap()
        {
            _fastForward = true;
        }

        private void Update()
        {
            if (_root == null || !_root.activeSelf) return;
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Escape))
                _fastForward = true;
        }

        private IEnumerator RunPopCapCurtainLoadingCoroutine()
        {
            // Reset all visual elements
            _blackBg.color = Color.black;
            _popcapImg.gameObject.SetActive(true);
            _popcapImg.color = new Color(1f, 1f, 1f, 0f);
            _titleContentGroup.SetActive(false);
            _logoImg.color = Color.white;
            _deluxeImg.color = Color.white;
            for (int i = 0; i < 7; i++)
            {
                _tileMasks[i].padding = Vector4.zero;
                _tileBobDir[i] = (i % 2 == 0) ? 1 : -1;
                _tileBobOff[i] = (PopCapTileTopY[i] - 470f) / 600f;
                Rect(_tileMaskRts[i], _tileX0[i], _tileBaseY0[i], _tileX1[i], _tileBaseY1[i]);
            }
            if (_curtains != null) _curtains.ForceHide();

            // =========================================================================
            // PHASE 1: PopCap Logo Fade In -> Hold -> Fade Out on Black (State 0)
            // =========================================================================
            _phaseName = "popcap";
            float fadeInDur = 0.35f;
            float t = 0f;
            while (t < fadeInDur && !_fastForward)
            {
                t += Time.unscaledDeltaTime;
                _popcapImg.color = new Color(1f, 1f, 1f, Mathf.Clamp01(t / fadeInDur));
                yield return null;
            }
            _popcapImg.color = Color.white;

            float holdDur = 0.55f;
            t = 0f;
            while (t < holdDur && !_fastForward) { t += Time.unscaledDeltaTime; yield return null; }

            float fadeOutDur = _fastForward ? 0.08f : 0.30f;
            t = 0f;
            while (t < fadeOutDur)
            {
                t += Time.unscaledDeltaTime;
                _popcapImg.color = new Color(1f, 1f, 1f, 1f - Mathf.Clamp01(t / fadeOutDur));
                yield return null;
            }
            _popcapImg.gameObject.SetActive(false);

            // =========================================================================
            // PHASE 2: 4-Quadrant Crimson Velvet Theater Curtains Sweep SHUT (10 -> 0)!
            // =========================================================================
            _phaseName = "curtains_closing";
            if (_curtains != null)
            {
                yield return _curtains.CloseCurtainsCoroutine(_fastForward ? 0.018f : 0.042f, bringToTop: true);
            }

            // Now curtains are completely closed (`frame 0`) — make our root transparent and bring TitleContent IN FRONT of curtains!
            _blackBg.color = new Color(0f, 0f, 0f, 0f);
            _root.transform.SetAsLastSibling();
            _titleContentGroup.SetActive(true);

            // =========================================================================
            // PHASE 3: Logo Drops + Lex Chomps L-O-A-D-I-N-G Tiles Over Closed Curtains (State 2)!
            // =========================================================================
            _phaseName = "eating_loading";
            _lexAnim.PlayLoop("eat", 18f);

            // Exact PopCap TitleScreen target positions on 800x600:
            // Logo: y_top = (600 - 189)/2 - 40 = 165.5 -> Unity y0 = 0.4092, y1 = 0.7242
            // Deluxe: x = 330..469, y_top = logoY + 189 - 40 -> Unity y0 = logoY0 - 0.018, y1 = logoY0 + 0.067
            const float logoStartY0 = 1.02f;
            const float logoEndY0 = 0.435f;
            const float logoH = 189f / 600f;
            const float deluxeH = 51f / 600f;

            // Lex's teeth sit ~66% from left edge of his 186px sprite cell; line mouth up cleanly with left of 'L' -> right of 'G'!
            const float mouthOffsetInLex = LexW * 0.64f;
            float startLexX = TileStartX - mouthOffsetInLex - 0.01f;
            float endLexX = (TileStartX + 6f * TileStepX + TileW) - mouthOffsetInLex + 0.01f;
            PositionLex(startLexX);

            float loadDur = _fastForward ? 0.45f : 2.35f;
            float chompCooldown = 0.08f; // fire first chomp promptly when Lex bites 'L'
            _bobTickAccum = 0f;
            t = 0f;

            while (t < loadDur)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                if (_fastForward) loadDur = Mathf.Min(loadDur, t + 0.22f);

                // Drop BOOKWORM ADVENTURES Deluxe logo briskly from top (`~0.38s`, matches PopCap +10px/tick!)
                float logoU = Mathf.Clamp01(t / (_fastForward ? 0.12f : 0.36f));
                float logoEase = 1f - Mathf.Pow(1f - logoU, 3f);
                float curLogoY0 = Mathf.Lerp(logoStartY0, logoEndY0, logoEase);
                Rect(_logoRt, 88.5f / 800f, curLogoY0, 711.5f / 800f, curLogoY0 + logoH);
                Rect(_deluxeRt, 330f / 800f, curLogoY0 - 0.020f, 469f / 800f, curLogoY0 - 0.020f + deluxeH);

                // Loading progress 0 -> 1 drives Lex left-to-right across L-O-A-D-I-N-G!
                _progress = Mathf.Clamp01(t / loadDur);
                float lexX = Mathf.Lerp(startLexX, endLexX, _progress);
                PositionLex(lexX);

                // Bob the 7 L-O-A-D-I-N-G tiles in PopCap's exact +/-5px alternating wave!
                UpdateTileBob(dt);

                // Bite away every tile pixel-by-pixel from the left right at Lex's chomping mouth!
                float mouthStageX = lexX + mouthOffsetInLex;
                ApplyTileChompMasks(mouthStageX);

                // Play authentic PopCap `SOUND_CHOMP` (`lex_chomp`) in rhythm with Lex's chomping animation!
                chompCooldown -= dt;
                if (chompCooldown <= 0f)
                {
                    _audio.PlaySfx("lex_chomp", 0.90f);
                    chompCooldown = _fastForward ? 0.16f : 0.36f;
                }

                yield return null;
            }

            // Ensure all 7 L-O-A-D-I-N-G tiles are 100% eaten & logo is locked in place
            _progress = 1f;
            Rect(_logoRt, 88.5f / 800f, logoEndY0, 711.5f / 800f, logoEndY0 + logoH);
            Rect(_deluxeRt, 330f / 800f, logoEndY0 - 0.020f, 469f / 800f, logoEndY0 - 0.020f + deluxeH);
            ApplyTileChompMasks(1.2f);
            _audio.PlaySfx("lex_chomp", 0.95f);

            // =========================================================================
            // PHASE 4: Final Chomp -> Lex Walks Off Right + Logo Fades Out -> 4-Quadrant Curtains OPEN!
            // =========================================================================
            _phaseName = "walk_off";
            _lexAnim.PlayLoop("walk", 14f);
            float walkDur = _fastForward ? 0.16f : 0.58f;
            float walkEndX = 0.98f;
            t = 0f;
            while (t < walkDur)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / walkDur);
                PositionLex(Mathf.Lerp(endLexX, walkEndX, u));
                float a = 1f - u;
                _logoImg.color = new Color(1f, 1f, 1f, a);
                _deluxeImg.color = new Color(1f, 1f, 1f, a);
                yield return null;
            }

            // Hide title content so ONLY the closed 4-quadrant velvet curtains cover the Main Menu!
            _titleContentGroup.SetActive(false);

            // Activate Main Menu underneath & start theme music right before parting the curtains!
            _onEnterMainMenu?.Invoke();
            _audio.PlayBgm("bgm_theme", 0.42f);

            // Sweep all 4 quadrants of the crimson velvet curtains OPEN (`0 -> 10`) revealing the sunlit Village Main Menu!
            _phaseName = "curtains_opening";
            if (_curtains != null)
            {
                yield return _curtains.OpenCurtainsCoroutine(_fastForward ? 0.022f : 0.048f, hideWhenDone: true, bringToTop: true);
            }

            _audio.PlaySfx("v_welcometobookwormadventures", 1.0f);
            _isLoadingDone = true;
            _phaseName = "done";
            _root.SetActive(false);
        }

        private void PositionLex(float x0)
        {
            if (_lexRt == null) return;
            Rect(_lexRt, x0, LexY0, x0 + LexW, LexY0 + LexH);
        }

        private void UpdateTileBob(float dt)
        {
            // PopCap ticks every 40ms moving each tile +/-1px between -5px and +5px around y=470!
            _bobTickAccum += dt;
            const float tick = 0.04f;
            while (_bobTickAccum >= tick)
            {
                _bobTickAccum -= tick;
                float step = 1.2f / 600f;
                float limit = 5.5f / 600f;
                for (int i = 0; i < 7; i++)
                {
                    _tileBobOff[i] += _tileBobDir[i] * step;
                    if (_tileBobOff[i] >= limit) { _tileBobOff[i] = limit; _tileBobDir[i] = -1; }
                    else if (_tileBobOff[i] <= -limit) { _tileBobOff[i] = -limit; _tileBobDir[i] = 1; }

                    float baseY1 = (600f - 470f) / 600f + _tileBobOff[i];
                    Rect(_tileMaskRts[i], _tileX0[i], baseY1 - TileH, _tileX1[i], baseY1);
                }
            }
        }

        private void ApplyTileChompMasks(float mouthStageX)
        {
            for (int i = 0; i < 7; i++)
            {
                float eatenFrac = Mathf.Clamp01((mouthStageX - _tileX0[i]) / (_tileX1[i] - _tileX0[i]));
                float pxWidth = _tileMaskRts[i].rect.width;
                if (pxWidth <= 1f) pxWidth = 65f;
                _tileMasks[i].padding = new Vector4(eatenFrac * pxWidth, 0f, 0f, 0f);
            }
        }

        private GameObject Panel(string n, Transform p, Color c, Sprite s = null)
        {
            var go = new GameObject(n);
            go.transform.SetParent(p, false);
            var img = go.AddComponent<Image>();
            img.color = c;
            img.raycastTarget = false;
            if (s != null) img.sprite = s;
            return go;
        }

        private Text Txt(string n, Transform p, int sz, TextAnchor a, Color c)
        {
            var go = new GameObject(n);
            go.transform.SetParent(p, false);
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.fontSize = sz;
            t.alignment = a;
            t.color = c;
            t.raycastTarget = false;
            return t;
        }

        private static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
        private static void Rect(RectTransform r, float x0, float y0, float x1, float y1) { r.anchorMin = new Vector2(x0, y0); r.anchorMax = new Vector2(x1, y1); r.offsetMin = r.offsetMax = Vector2.zero; }
    }
}
