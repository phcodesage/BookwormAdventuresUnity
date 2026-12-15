using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using BookwormAdventures.Core;

namespace BookwormAdventures.Unity
{
    /// <summary>
    /// Authentic PopCap Bookworm Adventures Deluxe In-Battle & Story Dialog Overlay (matching original Image 5):
    /// - Translucent dark cinematic framing across the arena
    /// - Full-width rich PopCap Burgundy/Maroon horizontal dialog ribbon with black letterbox top/bottom edges
    /// - Bold white drop-shadowed speech text + "(Click anywhere to continue.)" prompt
    /// - Crisp PopCap framed character portrait (`Story/portrait_*` with baked golden nameplate) anchored on Left or Right
    /// - Typewriter text with `textreadblip` SFX, tap-anywhere advance, and compact Skip button.
    /// </summary>
    public class StoryDialogOverlay : MonoBehaviour
    {
        private GameDatabase _db;
        private AudioManager _audio;
        private Font _font;

        private GameObject _root;
        private Image _leftPortraitImg;
        private Image _rightPortraitImg;
        private RectTransform _leftPortraitRt;
        private RectTransform _rightPortraitRt;
        private Text _bodyText;
        private Text _continueHintText;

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

            // Translucent backdrop capturing tap-anywhere to advance
            _root = CreatePanel("StoryDialogOverlay", parent, new Color(0f, 0f, 0f, 0.34f));
            StretchFull(_root.GetComponent<RectTransform>());
            var bgBtn = _root.AddComponent<Button>();
            bgBtn.transition = Selectable.Transition.None;
            bgBtn.onClick.AddListener(OnTapAdvance);

            // Exact PopCap Horizontal Maroon Dialog Strip (`y: 0.34 .. 0.65`) across full viewport!
            // Black letterbox top edge (`0.618..0.655`) & bottom edge (`0.342..0.388`)
            var blackOuter = CreatePanel("MaroonBlackFrame", _root.transform, new Color(0.02f, 0.01f, 0.02f, 0.96f));
            blackOuter.GetComponent<Image>().raycastTarget = false;
            SetRect(blackOuter.GetComponent<RectTransform>(), new Vector2(0f, 0.342f), new Vector2(1f, 0.652f));

            // Rich PopCap Burgundy/Maroon Speech Ribbon (`#661736`)
            var maroonBar = CreatePanel("MaroonSpeechBar", blackOuter.transform, new Color(0.41f, 0.10f, 0.22f, 0.98f));
            maroonBar.GetComponent<Image>().raycastTarget = false;
            SetRect(maroonBar.GetComponent<RectTransform>(), new Vector2(0f, 0.14f), new Vector2(1f, 0.89f));

            // Centered 4:3 stage inside the band so portraits & text keep exact PopCap 800x600 proportions on 20:9!
            var stageGo = new GameObject("DialogBandStage");
            stageGo.transform.SetParent(_root.transform, false);
            var stRt = stageGo.AddComponent<RectTransform>();
            stRt.anchorMin = new Vector2(0.5f, 0f);
            stRt.anchorMax = new Vector2(0.5f, 1f);
            stRt.pivot = new Vector2(0.5f, 0.5f);
            stRt.offsetMin = Vector2.zero;
            stRt.offsetMax = Vector2.zero;
            var arf = stageGo.AddComponent<AspectRatioFitter>();
            arf.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
            arf.aspectRatio = 800f / 600f;

            // Bold crisp white PopCap dialog text inside the maroon ribbon!
            _bodyText = CreateText("StoryBodyText", stageGo.transform, 24, TextAnchor.MiddleCenter, Color.white);
            _bodyText.fontStyle = FontStyle.Bold;
            _bodyText.raycastTarget = false;
            AddOutline(_bodyText.gameObject, Color.black);
            SetRect(_bodyText.rectTransform, new Vector2(0.05f, 0.395f), new Vector2(0.68f, 0.610f));

            // Subtle "(Click anywhere to continue.)" right in the bottom black strip!
            _continueHintText = CreateText("ContinuePrompt", stageGo.transform, 14, TextAnchor.MiddleCenter, new Color(0.76f, 0.72f, 0.72f));
            _continueHintText.raycastTarget = false;
            _continueHintText.text = "(Click anywhere to continue.)";
            SetRect(_continueHintText.rectTransform, new Vector2(0.15f, 0.342f), new Vector2(0.68f, 0.388f));

            // Framed Character Portrait LEFT (Lex / Codex / Hero — already includes golden PopCap nameplate!)
            var leftGo = CreatePanel("PortraitLeft", stageGo.transform, Color.white);
            _leftPortraitImg = leftGo.GetComponent<Image>();
            _leftPortraitImg.preserveAspect = true;
            _leftPortraitImg.raycastTarget = false;
            _leftPortraitRt = _leftPortraitImg.rectTransform;
            SetRect(_leftPortraitRt, new Vector2(0.04f, 0.305f), new Vector2(0.31f, 0.695f));
            leftGo.SetActive(false);

            // Framed Character Portrait RIGHT (Cassandra / Boss / Moxie — matches Image 5!)
            var rightGo = CreatePanel("PortraitRight", stageGo.transform, Color.white);
            _rightPortraitImg = rightGo.GetComponent<Image>();
            _rightPortraitImg.preserveAspect = true;
            _rightPortraitImg.raycastTarget = false;
            _rightPortraitRt = _rightPortraitImg.rectTransform;
            SetRect(_rightPortraitRt, new Vector2(0.69f, 0.305f), new Vector2(0.96f, 0.695f));
            rightGo.SetActive(false);

            // Compact unobtrusive SKIP pill at top-right
            var skipGo = CreatePanel("SkipBtn", _root.transform, new Color(0.18f, 0.06f, 0.10f, 0.88f));
            SetRect(skipGo.GetComponent<RectTransform>(), new Vector2(0.89f, 0.915f), new Vector2(0.985f, 0.975f));
            AddOutline(skipGo, new Color(0.95f, 0.78f, 0.25f, 0.9f));
            var skipBtn = skipGo.AddComponent<Button>();
            skipBtn.onClick.AddListener(OnSkipClicked);
            var skipTxt = CreateText("SkipTxt", skipGo.transform, 13, TextAnchor.MiddleCenter, new Color(1f, 0.94f, 0.55f));
            skipTxt.fontStyle = FontStyle.Bold;
            skipTxt.text = "SKIP >>";
            skipTxt.raycastTarget = false;
            StretchFull(skipTxt.rectTransform);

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
                    _rightPortraitImg.gameObject.SetActive(false);
                    _leftPortraitImg.color = Color.white;
                    StartCoroutine(PopPortrait(_leftPortraitRt));
                }
                else
                {
                    if (sp != null) _rightPortraitImg.sprite = sp;
                    _rightPortraitImg.gameObject.SetActive(sp != null);
                    _leftPortraitImg.gameObject.SetActive(false);
                    _rightPortraitImg.color = Color.white;
                    StartCoroutine(PopPortrait(_rightPortraitRt));
                }

                // Frame text cleanly opposite the active character portrait (matching Image 5!)
                float txMin = isLeft ? 0.32f : 0.04f;
                float txMax = isLeft ? 0.96f : 0.68f;
                SetRect(_bodyText.rectTransform, new Vector2(txMin, 0.395f), new Vector2(txMax, 0.610f));
                SetRect(_continueHintText.rectTransform, new Vector2(txMin, 0.342f), new Vector2(txMax, 0.388f));
                _continueHintText.text = seq.lines.Length > 1
                    ? $"(Click anywhere to continue.  {i + 1}/{seq.lines.Length})"
                    : "(Click anywhere to continue.)";

                // Typewriter reveal with authentic PopCap `textreadblip` SFX!
                _fullCurrentLine = line.text ?? "";
                _isTyping = true;
                _advanceRequested = false;
                _bodyText.text = "";

                int blipCounter = 0;
                for (int c = 0; c < _fullCurrentLine.Length && _isTyping && !_skipRequested; c++)
                {
                    _bodyText.text = _fullCurrentLine.Substring(0, c + 1);
                    if (_fullCurrentLine[c] != ' ' && (blipCounter++ % 4 == 0))
                        _audio?.PlaySfxPitched("textreadblip", isLeft ? 1.08f : 0.92f, 0.40f);
                    yield return new WaitForSecondsRealtime(0.016f);
                }

                _isTyping = false;
                _bodyText.text = _fullCurrentLine;

                while (!_advanceRequested && !_skipRequested)
                    yield return null;
            }

            _isOpen = false;
            _root.SetActive(false);
            onComplete?.Invoke();
        }

        private IEnumerator PopPortrait(RectTransform rt)
        {
            if (rt == null) yield break;
            float t = 0f;
            const float dur = 0.16f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / dur);
                float sc = Mathf.Lerp(0.84f, 1f, u * (2f - u));
                rt.localScale = new Vector3(sc, sc, 1f);
                yield return null;
            }
            rt.localScale = Vector3.one;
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

        private Text CreateText(string name, Transform parent, int fontSize, TextAnchor align, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var txt = go.AddComponent<Text>();
            txt.font = _font;
            txt.fontSize = fontSize;
            txt.alignment = align;
            txt.color = color;
            return txt;
        }

        private static void AddOutline(GameObject go, Color c)
        {
            var o = go.AddComponent<Outline>();
            o.effectColor = c;
            o.effectDistance = new Vector2(1.5f, -1.5f);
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
