using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace BookwormAdventures.Unity
{
    /// <summary>
    /// Authentic PopCap Comic-Book Cinematic Cutscene Player (matching original intro.swf, Book2Intro.swf, Book3Intro.swf, Book3End.swf):
    /// - Framed by Crimson Velvet Side Curtains (`Root/widescreen_left` & `widescreen_right`) +
    ///   `Story/cinematic_top` golden scroll banner ("Introduction", "Book 2: Arabian Knight", etc.) +
    ///   `Story/cinematic_bot` with red "(Click anywhere to skip.)" prompt.
    /// - Plays all 24 original Flash comic-book panel reveals (`Cutscenes/intro_1..7`, `book2_1..6`, `book3_1..5`, `end_1..6`)
    ///   with authentic pacing, panel crossfades, SFX cues, and tap-anywhere skip.
    /// </summary>
    public class ComicCutsceneOverlay : MonoBehaviour
    {
        public struct CutsceneSlide
        {
            public string SpritePath;
            public float HoldSeconds;
            public string Sfx;
            public bool NewPage;
        }

        private GameDatabase _db;
        private AudioManager _audio;
        private Font _font;

        private GameObject _root;
        private Text _titleText;
        private Image _prevPanelImg;
        private Image _curPanelImg;
        private Text _skipPromptText;

        private bool _isOpen;
        private bool _skipRequested;

        public bool IsOpen => _isOpen;

        public void Build(Transform parent, GameDatabase db, AudioManager audio, Font font)
        {
            _db = db;
            _audio = audio;
            _font = font;

            _root = new GameObject("PopCapComicCutscene");
            _root.transform.SetParent(parent, false);
            Stretch(_root.AddComponent<RectTransform>());
            var bg = _root.AddComponent<Image>();
            bg.color = Color.black;
            bg.raycastTarget = true;

            // Tap anywhere to skip (matches PopCap "(Click anywhere to skip.)")
            var skipBtn = _root.AddComponent<Button>();
            skipBtn.transition = Selectable.Transition.None;
            skipBtn.onClick.AddListener(RequestSkip);

            // Seamless Crimson Velvet Side Curtains framing the 4:3 comic theater!
            var wcL = Panel("CutsceneCurtainL", _root.transform, Color.white, _db.GetSprite("Root/widescreen_left"));
            Rect(wcL.GetComponent<RectTransform>(), 0f, 0f, 0.24f, 1f);
            var wcR = Panel("CutsceneCurtainR", _root.transform, Color.white, _db.GetSprite("Root/widescreen_right"));
            Rect(wcR.GetComponent<RectTransform>(), 0.76f, 0f, 1f, 1f);

            // Centered 4:3 PopCap Comic Stage (800x600 exact proportions!)
            var stageGo = Panel("ComicStage", _root.transform, Color.black);
            var stRt = stageGo.GetComponent<RectTransform>();
            stRt.anchorMin = new Vector2(0.5f, 0f);
            stRt.anchorMax = new Vector2(0.5f, 1f);
            stRt.pivot = new Vector2(0.5f, 0.5f);
            stRt.offsetMin = Vector2.zero;
            stRt.offsetMax = Vector2.zero;
            var arf = stageGo.AddComponent<AspectRatioFitter>();
            arf.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
            arf.aspectRatio = 800f / 600f;

            // Comic page images (640x480 panels cleanly framed inside the velvet & gold theater bars!)
            var prevGo = Panel("ComicPrev", stageGo.transform, new Color(1f, 1f, 1f, 0f));
            _prevPanelImg = prevGo.GetComponent<Image>();
            _prevPanelImg.preserveAspect = true;
            Rect(_prevPanelImg.rectTransform, 0.06f, 0.095f, 0.94f, 0.895f);

            var curGo = Panel("ComicCur", stageGo.transform, Color.white);
            _curPanelImg = curGo.GetComponent<Image>();
            _curPanelImg.preserveAspect = true;
            Rect(_curPanelImg.rectTransform, 0.06f, 0.095f, 0.94f, 0.895f);

            // Narrow velvet stage drapes overlapping the inner left/right edges of the 4:3 comic frame (exact match to Image 1!)
            var drL = Panel("StageDrapeL", stageGo.transform, Color.white, _db.GetSprite("Root/widescreen_left"));
            Rect(drL.GetComponent<RectTransform>(), -0.02f, 0f, 0.075f, 1f);
            var drR = Panel("StageDrapeR", stageGo.transform, Color.white, _db.GetSprite("Root/widescreen_right"));
            Rect(drR.GetComponent<RectTransform>(), 0.925f, 0f, 1.02f, 1f);

            // Top Golden Theater Frame + Scroll Ribbon (`Story/cinematic_top`)
            var topBar = Panel("ComicTopFrame", stageGo.transform, Color.white, _db.GetSprite("Story/cinematic_top"));
            Rect(topBar.GetComponent<RectTransform>(), 0f, 0.875f, 1f, 1.005f);

            _titleText = Txt("ComicTitle", topBar.transform, 22, TextAnchor.MiddleCenter, Color.white);
            _titleText.fontStyle = FontStyle.Bold;
            _titleText.text = "Introduction";
            AddOutline(_titleText.gameObject, new Color(0.24f, 0.09f, 0.02f));
            Rect(_titleText.rectTransform, 0.28f, 0.24f, 0.72f, 0.88f);

            // Bottom Golden Theater Frame (`Story/cinematic_bot`) + Red "(Click anywhere to skip.)"
            var botBar = Panel("ComicBotFrame", stageGo.transform, Color.white, _db.GetSprite("Story/cinematic_bot"));
            Rect(botBar.GetComponent<RectTransform>(), 0f, -0.005f, 1f, 0.095f);

            _skipPromptText = Txt("ComicSkipTxt", botBar.transform, 14, TextAnchor.MiddleCenter, new Color(0.86f, 0.16f, 0.12f));
            _skipPromptText.fontStyle = FontStyle.Bold;
            _skipPromptText.text = "(Click anywhere to skip.)";
            Rect(_skipPromptText.rectTransform, 0.15f, 0.08f, 0.85f, 0.62f);

            _root.SetActive(false);
        }

        private void Update()
        {
            if (!_isOpen) return;
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))
                RequestSkip();
        }

        public void RequestSkip()
        {
            if (!_isOpen) return;
            _audio?.PlaySfx("click1", 0.8f);
            _skipRequested = true;
        }

        public void ForceClose()
        {
            StopAllCoroutines();
            _isOpen = false;
            _skipRequested = false;
            if (_root != null) _root.SetActive(false);
        }

        public void PlayCutscene(string cutsceneId, Action onFinished = null)
        {
            StopAllCoroutines();
            StartCoroutine(PlayCutsceneCoroutine(cutsceneId, onFinished));
        }

        public IEnumerator PlayCutsceneCoroutine(string cutsceneId, Action onFinished = null)
        {
            GetSlides(cutsceneId, out string title, out CutsceneSlide[] slides);
            if (slides == null || slides.Length == 0)
            {
                onFinished?.Invoke();
                yield break;
            }

            _isOpen = true;
            _skipRequested = false;
            _titleText.text = title;
            _prevPanelImg.sprite = null;
            _prevPanelImg.color = new Color(1f, 1f, 1f, 0f);
            _curPanelImg.sprite = null;
            _curPanelImg.color = new Color(1f, 1f, 1f, 0f);
            _root.SetActive(true);
            _root.transform.SetAsLastSibling();

            _audio?.PlayBgm("bgm_theme", 0.38f);

            for (int i = 0; i < slides.Length; i++)
            {
                if (_skipRequested) break;
                var sl = slides[i];
                var sp = _db.GetSprite(sl.SpritePath);
                if (sp == null) continue;

                if (sl.NewPage || i == 0)
                {
                    // Fade out previous comic page cleanly to black before starting new page!
                    if (i > 0 && _curPanelImg.sprite != null)
                    {
                        float fOut = 0.25f;
                        float tf = 0f;
                        while (tf < fOut && !_skipRequested)
                        {
                            tf += Time.unscaledDeltaTime;
                            float a = 1f - Mathf.Clamp01(tf / fOut);
                            _curPanelImg.color = new Color(1f, 1f, 1f, a);
                            _prevPanelImg.color = new Color(1f, 1f, 1f, 0f);
                            yield return null;
                        }
                    }
                    _prevPanelImg.sprite = null;
                    _prevPanelImg.color = new Color(1f, 1f, 1f, 0f);
                }
                else
                {
                    _prevPanelImg.sprite = _curPanelImg.sprite;
                    _prevPanelImg.color = Color.white;
                }

                _curPanelImg.sprite = sp;
                _curPanelImg.color = new Color(1f, 1f, 1f, 0f);
                if (!string.IsNullOrEmpty(sl.Sfx))
                    _audio?.PlaySfx(sl.Sfx, 0.85f);

                // Smooth PopCap panel reveal fade-in (~0.40s)
                float fadeIn = 0.38f;
                float t = 0f;
                while (t < fadeIn && !_skipRequested)
                {
                    t += Time.unscaledDeltaTime;
                    _curPanelImg.color = new Color(1f, 1f, 1f, Mathf.Clamp01(t / fadeIn));
                    yield return null;
                }
                _curPanelImg.color = Color.white;

                // Hold for reading
                t = 0f;
                while (t < sl.HoldSeconds && !_skipRequested)
                {
                    t += Time.unscaledDeltaTime;
                    yield return null;
                }
            }

            _isOpen = false;
            _root.SetActive(false);
            onFinished?.Invoke();
        }

        /// <summary>
        /// Jump directly to a specific slide for headless visual verification.
        /// </summary>
        public void ShowSlideForPreview(string title, string spritePath)
        {
            _isOpen = true;
            _titleText.text = title;
            _prevPanelImg.color = new Color(1f, 1f, 1f, 0f);
            _curPanelImg.sprite = _db.GetSprite(spritePath);
            _curPanelImg.color = Color.white;
            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
        }

        private static void GetSlides(string id, out string title, out CutsceneSlide[] slides)
        {
            switch (id)
            {
                case "book2":
                    title = "Book 2: Arabian Knight";
                    slides = new[]
                    {
                        new CutsceneSlide { SpritePath = "Cutscenes/book2_1", HoldSeconds = 2.0f, Sfx = "warpin", NewPage = true },
                        new CutsceneSlide { SpritePath = "Cutscenes/book2_2", HoldSeconds = 3.2f, Sfx = "click1" },
                        new CutsceneSlide { SpritePath = "Cutscenes/book2_3", HoldSeconds = 3.2f, Sfx = "click1" },
                        new CutsceneSlide { SpritePath = "Cutscenes/book2_4", HoldSeconds = 3.4f, Sfx = "click1" },
                        new CutsceneSlide { SpritePath = "Cutscenes/book2_5", HoldSeconds = 3.2f, Sfx = "click1" },
                        new CutsceneSlide { SpritePath = "Cutscenes/book2_6", HoldSeconds = 3.5f, Sfx = "word_power" },
                    };
                    break;
                case "book3":
                    title = "Book 3: Lexonomicon";
                    slides = new[]
                    {
                        new CutsceneSlide { SpritePath = "Cutscenes/book3_1", HoldSeconds = 2.8f, Sfx = "warpin", NewPage = true },
                        new CutsceneSlide { SpritePath = "Cutscenes/book3_2", HoldSeconds = 3.2f, Sfx = "click1" },
                        new CutsceneSlide { SpritePath = "Cutscenes/book3_3", HoldSeconds = 3.2f, Sfx = "warpout" },
                        new CutsceneSlide { SpritePath = "Cutscenes/book3_4", HoldSeconds = 2.6f, Sfx = "v_go" },
                        new CutsceneSlide { SpritePath = "Cutscenes/book3_5", HoldSeconds = 3.5f, Sfx = "word_power" },
                    };
                    break;
                case "end":
                    title = "The Grand Finale";
                    slides = new[]
                    {
                        new CutsceneSlide { SpritePath = "Cutscenes/end_1", HoldSeconds = 3.0f, Sfx = "crowdcheer", NewPage = true },
                        new CutsceneSlide { SpritePath = "Cutscenes/end_2", HoldSeconds = 3.6f, Sfx = "click1" },
                        new CutsceneSlide { SpritePath = "Cutscenes/end_3", HoldSeconds = 3.2f, Sfx = "click1" },
                        new CutsceneSlide { SpritePath = "Cutscenes/end_4", HoldSeconds = 3.2f, Sfx = "click1" },
                        new CutsceneSlide { SpritePath = "Cutscenes/end_5", HoldSeconds = 3.2f, Sfx = "click1" },
                        new CutsceneSlide { SpritePath = "Cutscenes/end_6", HoldSeconds = 4.0f, Sfx = "newtreasure" },
                    };
                    break;
                default: // "intro" (Book 1 Introduction!)
                    title = "Introduction";
                    slides = new[]
                    {
                        new CutsceneSlide { SpritePath = "Cutscenes/intro_1", HoldSeconds = 2.6f, Sfx = "click1", NewPage = true },
                        new CutsceneSlide { SpritePath = "Cutscenes/intro_2", HoldSeconds = 2.6f, Sfx = "click1" },
                        new CutsceneSlide { SpritePath = "Cutscenes/intro_3", HoldSeconds = 3.6f, Sfx = "word_power" },
                        new CutsceneSlide { SpritePath = "Cutscenes/intro_4", HoldSeconds = 3.2f, Sfx = "click1", NewPage = true },
                        new CutsceneSlide { SpritePath = "Cutscenes/intro_5", HoldSeconds = 3.0f, Sfx = "click1" },
                        new CutsceneSlide { SpritePath = "Cutscenes/intro_6", HoldSeconds = 2.4f, Sfx = "word_power" },
                        new CutsceneSlide { SpritePath = "Cutscenes/intro_7", HoldSeconds = 3.2f, Sfx = "warpout" },
                    };
                    break;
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

        private static void AddOutline(GameObject go, Color c)
        {
            var o = go.AddComponent<Outline>();
            o.effectColor = c;
            o.effectDistance = new Vector2(1.5f, -1.5f);
        }

        private static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
        private static void Rect(RectTransform r, float x0, float y0, float x1, float y1) { r.anchorMin = new Vector2(x0, y0); r.anchorMax = new Vector2(x1, y1); r.offsetMin = r.offsetMax = Vector2.zero; }
    }
}
