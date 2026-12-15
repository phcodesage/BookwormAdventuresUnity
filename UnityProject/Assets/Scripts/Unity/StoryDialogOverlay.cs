using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using BookwormAdventures.Core;

namespace BookwormAdventures.Unity
{
    /// <summary>
    /// Authentic PopCap Bookworm Adventures Deluxe Story & Tutorial Dialog overlay.
    /// Renders cinematic letterbox bars (`Story/cinematic_top` & `cinematic_bot`),
    /// PopCap parchment dialog frame (`Root/dialogbox`), sliding 200x200 framed character portraits
    /// (`Story/portrait_*`), typewriter text with `textreadblip` SFX, tap-anywhere advance, and Skip.
    /// </summary>
    public class StoryDialogOverlay : MonoBehaviour
    {
        private GameDatabase _db;
        private AudioManager _audio;
        private Font _font;

        private GameObject _root;
        private Text _bannerTitleText;
        private Text _boxHeaderText;
        private Image _leftPortraitImg;
        private Image _rightPortraitImg;
        private RectTransform _leftPortraitRt;
        private RectTransform _rightPortraitRt;
        private Text _bodyText;
        private Text _progressText;
        private RectTransform _nextBtnRt;
        private Text _nextBtnText;

        private bool _isOpen;
        private bool _isTyping;
        private bool _advanceRequested;
        private bool _skipRequested;
        private string _fullCurrentLine = "";

        public bool IsOpen => _isOpen;

        public void Build(Transform parent, GameDatabase db, AudioManager audio, Font font)
        {
            _db = db;
            _audio = audio;
            _font = font;

            // Dimmed backdrop that captures clicks anywhere to advance text
            _root = CreatePanel("StoryDialogOverlay", parent, new Color(0f, 0f, 0f, 0.42f));
            StretchFull(_root.GetComponent<RectTransform>());
            var bgBtn = _root.AddComponent<Button>();
            bgBtn.transition = Selectable.Transition.None;
            bgBtn.onClick.AddListener(OnTapAdvance);

            // Top PopCap Cinematic Letterbox Bar (`Story/cinematic_top.png`) + Golden Ribbon Title
            var topBar = CreatePanel("CinematicTop", _root.transform, Color.white, _db.GetSprite("Story/cinematic_top"));
            topBar.GetComponent<Image>().raycastTarget = false;
            SetRect(topBar.GetComponent<RectTransform>(), new Vector2(0f, 0.885f), new Vector2(1f, 1f));

            _bannerTitleText = CreateText("StoryTitle", topBar.transform, 18, TextAnchor.MiddleCenter, new Color(0.22f, 0.09f, 0.02f));
            _bannerTitleText.fontStyle = FontStyle.Bold;
            _bannerTitleText.raycastTarget = false;
            SetRect(_bannerTitleText.rectTransform, new Vector2(0.32f, 0.28f), new Vector2(0.68f, 0.86f));

            // Sleek compact Skip pill cleanly inside top-right of cinematic bar
            var skipGo = CreatePanel("SkipBtn", topBar.transform, new Color(0.22f, 0.11f, 0.04f, 0.94f));
            SetRect(skipGo.GetComponent<RectTransform>(), new Vector2(0.875f, 0.42f), new Vector2(0.975f, 0.82f));
            AddOutline(skipGo, new Color(1f, 0.84f, 0.25f, 0.95f));
            var skipBtn = skipGo.AddComponent<Button>();
            skipBtn.onClick.AddListener(OnSkipClicked);
            var skipTxt = CreateText("SkipTxt", skipGo.transform, 13, TextAnchor.MiddleCenter, new Color(1f, 0.94f, 0.55f));
            skipTxt.fontStyle = FontStyle.Bold;
            skipTxt.text = "SKIP >>";
            skipTxt.raycastTarget = false;
            StretchFull(skipTxt.rectTransform);

            // Bottom PopCap Cinematic Letterbox Bar (`Story/cinematic_bot.png`)
            var botBar = CreatePanel("CinematicBot", _root.transform, Color.white, _db.GetSprite("Story/cinematic_bot"));
            botBar.GetComponent<Image>().raycastTarget = false;
            SetRect(botBar.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(1f, 0.085f));

            // Center-Lower PopCap Parchment Dialog Panel (`Root/dialogbox.png`) with generous height so nothing crowds borders!
            var box = CreatePanel("StoryDialogBox", _root.transform, Color.white, _db.GetSprite("Root/dialogbox"));
            SetRect(box.GetComponent<RectTransform>(), new Vector2(0.11f, 0.11f), new Vector2(0.89f, 0.58f));
            var boxBtn = box.AddComponent<Button>();
            boxBtn.transition = Selectable.Transition.None;
            boxBtn.onClick.AddListener(OnTapAdvance);

            // Speaker name cleanly inside the top golden scroll ribbon of `Root/dialogbox.png`!
            _boxHeaderText = CreateText("BoxHeader", box.transform, 19, TextAnchor.MiddleCenter, new Color(0.22f, 0.08f, 0.02f));
            _boxHeaderText.fontStyle = FontStyle.Bold;
            _boxHeaderText.raycastTarget = false;
            SetRect(_boxHeaderText.rectTransform, new Vector2(0.20f, 0.79f), new Vector2(0.80f, 0.95f));

            // Left Character Portrait cleanly INSIDE the parchment (`x: 0.125..0.305, y: 0.16..0.74`)
            var leftGo = CreatePanel("PortraitLeft", box.transform, Color.white);
            _leftPortraitImg = leftGo.GetComponent<Image>();
            _leftPortraitImg.preserveAspect = true;
            _leftPortraitImg.raycastTarget = false;
            _leftPortraitRt = _leftPortraitImg.rectTransform;
            SetRect(_leftPortraitRt, new Vector2(0.125f, 0.16f), new Vector2(0.305f, 0.74f));
            leftGo.SetActive(false);

            // Right Character Portrait cleanly INSIDE the parchment (`x: 0.695..0.875, y: 0.16..0.74`)
            var rightGo = CreatePanel("PortraitRight", box.transform, Color.white);
            _rightPortraitImg = rightGo.GetComponent<Image>();
            _rightPortraitImg.preserveAspect = true;
            _rightPortraitImg.raycastTarget = false;
            _rightPortraitRt = _rightPortraitImg.rectTransform;
            SetRect(_rightPortraitRt, new Vector2(0.695f, 0.16f), new Vector2(0.875f, 0.74f));
            rightGo.SetActive(false);

            // Dialog Body Text cleanly inside the inner cream parchment (never touches wood borders or top ribbon!)
            _bodyText = CreateText("StoryBodyText", box.transform, 21, TextAnchor.MiddleLeft, new Color(0.16f, 0.07f, 0.02f));
            _bodyText.fontStyle = FontStyle.Bold;
            _bodyText.raycastTarget = false;
            SetRect(_bodyText.rectTransform, new Vector2(0.145f, 0.29f), new Vector2(0.68f, 0.74f));

            // Line counter hint cleanly above the bottom wood border
            _progressText = CreateText("ProgressHint", box.transform, 14, TextAnchor.MiddleLeft, new Color(0.38f, 0.20f, 0.06f));
            _progressText.fontStyle = FontStyle.Bold;
            _progressText.raycastTarget = false;
            SetRect(_progressText.rectTransform, new Vector2(0.145f, 0.155f), new Vector2(0.46f, 0.275f));

            // Crisp PopCap Continue / Next Button (`Sliced/dialog_btn_normal`) neatly inside lower parchment!
            var nextGo = CreatePanel("NextDialogBtn", box.transform, Color.white, _db.GetSprite("Sliced/dialog_btn_normal"));
            _nextBtnRt = nextGo.GetComponent<RectTransform>();
            SetRect(_nextBtnRt, new Vector2(0.48f, 0.155f), new Vector2(0.68f, 0.285f));
            var nextBtn = nextGo.AddComponent<Button>();
            nextBtn.onClick.AddListener(OnTapAdvance);
            _nextBtnText = CreateText("NextLabel", nextGo.transform, 16, TextAnchor.MiddleCenter, Color.white);
            _nextBtnText.fontStyle = FontStyle.Bold;
            _nextBtnText.text = "NEXT >";
            _nextBtnText.raycastTarget = false;
            AddOutline(_nextBtnText.gameObject, Color.black);
            StretchFull(_nextBtnText.rectTransform);

            _root.SetActive(false);
        }

        private void Update()
        {
            if (!_isOpen) return;
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                OnTapAdvance();
            else if (Input.GetKeyDown(KeyCode.Escape))
                OnSkipClicked();
        }

        private void OnTapAdvance()
        {
            if (!_isOpen) return;
            if (_isTyping)
            {
                _isTyping = false;
                _bodyText.text = _fullCurrentLine;
                return;
            }
            _audio?.PlaySfx("click1", 0.85f);
            _advanceRequested = true;
        }

        private void OnSkipClicked()
        {
            if (!_isOpen) return;
            _audio?.PlaySfx("click2", 0.8f);
            _isTyping = false;
            _skipRequested = true;
            _advanceRequested = true;
        }

        public void PlaySequence(string dialogId, Action onComplete = null)
        {
            var seq = _db?.GetStoryDialog(dialogId);
            if (seq == null || seq.lines == null || seq.lines.Length == 0)
            {
                onComplete?.Invoke();
                return;
            }
            StartCoroutine(RunSequence(seq, onComplete));
        }

        public IEnumerator PlaySequenceCoroutine(string dialogId)
        {
            var seq = _db?.GetStoryDialog(dialogId);
            if (seq == null || seq.lines == null || seq.lines.Length == 0)
                yield break;
            yield return StartCoroutine(RunSequence(seq, null));
        }

        public IEnumerator PlayCustomSequenceCoroutine(StoryDialogSequence seq)
        {
            if (seq == null || seq.lines == null || seq.lines.Length == 0)
                yield break;
            yield return StartCoroutine(RunSequence(seq, null));
        }

        public void ForceClose()
        {
            StopAllCoroutines();
            _isOpen = false;
            _isTyping = false;
            if (_root != null) _root.SetActive(false);
        }

        private IEnumerator RunSequence(StoryDialogSequence seq, Action onComplete)
        {
            _isOpen = true;
            _skipRequested = false;
            _root.transform.SetAsLastSibling();
            _root.SetActive(true);
            _bannerTitleText.text = string.IsNullOrEmpty(seq.title) ? "BOOKWORM ADVENTURES" : seq.title;
            _leftPortraitImg.gameObject.SetActive(false);
            _rightPortraitImg.gameObject.SetActive(false);

            for (int i = 0; i < seq.lines.Length; i++)
            {
                if (_skipRequested) break;
                var line = seq.lines[i];
                bool isLeft = string.Equals(line.side, "left", StringComparison.OrdinalIgnoreCase);

                var sp = _db.GetStoryPortrait(line.portrait);
                if (isLeft)
                {
                    if (sp != null) _leftPortraitImg.sprite = sp;
                    _leftPortraitImg.gameObject.SetActive(sp != null);
                    _leftPortraitImg.color = Color.white;
                    if (_rightPortraitImg.gameObject.activeSelf)
                        _rightPortraitImg.color = new Color(0.55f, 0.55f, 0.55f, 0.85f);
                    StartCoroutine(PopPortrait(_leftPortraitRt));
                }
                else
                {
                    if (sp != null) _rightPortraitImg.sprite = sp;
                    _rightPortraitImg.gameObject.SetActive(sp != null);
                    _rightPortraitImg.color = Color.white;
                    if (_leftPortraitImg.gameObject.activeSelf)
                        _leftPortraitImg.color = new Color(0.55f, 0.55f, 0.55f, 0.85f);
                    StartCoroutine(PopPortrait(_rightPortraitRt));
                }

                // Set speaker display name cleanly inside the dialog box's top golden scroll ribbon!
                if (_boxHeaderText != null)
                    _boxHeaderText.text = FormatSpeakerName(line.portrait);

                // Adjust text & footer margins cleanly inside the inner parchment (0.145 .. 0.855) avoiding portraits & borders!
                bool hasL = _leftPortraitImg.gameObject.activeSelf;
                bool hasR = _rightPortraitImg.gameObject.activeSelf;
                float txMin = hasL ? 0.32f : 0.145f;
                float txMax = hasR ? 0.68f : 0.855f;
                SetRect(_bodyText.rectTransform, new Vector2(txMin, 0.30f), new Vector2(txMax, 0.74f));
                _bodyText.alignment = TextAnchor.MiddleLeft;

                float btnWidth = 0.18f;
                float btnMax = txMax;
                float btnMin = Mathf.Max(txMin + 0.14f, btnMax - btnWidth);
                SetRect(_progressText.rectTransform, new Vector2(txMin, 0.155f), new Vector2(btnMin - 0.02f, 0.275f));
                if (_nextBtnRt != null)
                    SetRect(_nextBtnRt, new Vector2(btnMin, 0.155f), new Vector2(btnMax, 0.285f));

                _progressText.text = $"{i + 1} / {seq.lines.Length}  •  Tap to continue";
                _nextBtnText.text = (i == seq.lines.Length - 1) ? "BEGIN!" : "NEXT >";

                // Smooth typewriter reveal with original PopCap `textreadblip` SFX!
                _fullCurrentLine = line.text ?? "";
                _bodyText.text = "";
                _isTyping = true;
                _advanceRequested = false;

                int charsShown = 0;
                float charTimer = 0f;
                const float charsPerSec = 52f;
                while (_isTyping && charsShown < _fullCurrentLine.Length)
                {
                    charTimer += Time.deltaTime * charsPerSec;
                    int nextCount = Mathf.Min(_fullCurrentLine.Length, Mathf.FloorToInt(charTimer));
                    if (nextCount > charsShown)
                    {
                        charsShown = nextCount;
                        _bodyText.text = _fullCurrentLine.Substring(0, charsShown);
                        if (charsShown % 4 == 1 && !char.IsWhiteSpace(_fullCurrentLine[charsShown - 1]))
                            _audio?.PlaySfxPitched("textreadblip", isLeft ? 1.15f : 0.92f, 0.35f);
                    }
                    yield return null;
                }
                _isTyping = false;
                _bodyText.text = _fullCurrentLine;

                while (!_advanceRequested && !_skipRequested)
                    yield return null;
            }

            _root.SetActive(false);
            _isOpen = false;
            onComplete?.Invoke();
        }

        private IEnumerator PopPortrait(RectTransform rt)
        {
            if (rt == null) yield break;
            float t = 0f;
            float dur = 0.18f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                float s = u < 0.7f ? Mathf.Lerp(0.75f, 1.08f, u / 0.7f) : Mathf.Lerp(1.08f, 1f, (u - 0.7f) / 0.3f);
                rt.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            rt.localScale = Vector3.one;
        }

        private static string FormatSpeakerName(string portrait)
        {
            if (string.IsNullOrEmpty(portrait)) return "STORY";
            string p = portrait.ToLowerInvariant();
            if (p.Contains("lex")) return "LEX THE BOOKWORM";
            if (p.Contains("cass")) return "ORACLE CASSANDRA";
            if (p.Contains("evilcodex")) return "EVIL PROFESSOR CODEX";
            if (p.Contains("codex")) return "PROFESSOR CODEX";
            if (p.Contains("circe")) return "CIRCE";
            if (p.Contains("hephaestus")) return "HEPHAESTUS";
            if (p.Contains("moxie")) return "MOXIE THE FOX";
            if (p.Contains("maladin")) return "MALADIN";
            if (p.Contains("sinbad")) return "SINBAD";
            if (p.Contains("scheherazade")) return "QUEEN SCHEHERAZADE";
            if (p.Contains("crazymurray")) return "CRAZY MURRAY";
            if (p.Contains("vizier")) return "THE VIZIER";
            if (p.Contains("magistrate")) return "MAGISTRATE";
            if (p.Contains("drfrank")) return "DR. FRANKENSTEIN";
            if (p.Contains("wolfman")) return "WOLFMAN";
            if (p.Contains("grim")) return "GRIM";
            if (p.Contains("dracula")) return "COUNT DRACULA";
            if (p.Contains("warriorhero")) return "FALLEN WARRIOR";
            if (p.Contains("wizardhero")) return "FALLEN WIZARD";
            return "STORY";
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

        private static void SetRect(RectTransform rt, Vector2 min, Vector2 max)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
