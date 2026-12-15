using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace BookwormAdventures.Unity
{
    /// <summary>
    /// Authentic PopCap `Sexy::CurtainTransition` port (reverse-engineered from BookwormAdventures.exe 0x440e80..0x44158a):
    /// - 4-quadrant Crimson Velvet Theater Curtains built from `Sliced/curtain_frame_0..10` (402x302 x 11 frames):
    ///   Top-Left (normal), Top-Right (mirrored X), Bottom-Left (mirrored Y), Bottom-Right (mirrored X+Y).
    ///   Closed (`frame 0`) forms the full crimson brocade velvet curtain with horizontal golden cord across center;
    ///   Opening (`frame 0 -> 10`) / Closing (`frame 10 -> 0`) parts/closes all 4 drapes symmetrically like a stage iris.
    /// - When closed with `showLoadingDialog = true`, renders the exact PopCap `IMAGE_DIALOG` (350x200 @ 800x600),
    ///   `IMAGE_DIALOG_BANNER_LOADING` ("Loading"), and centered chapter/tip text right over the closed velvet curtains.
    /// </summary>
    public class CurtainTransitionOverlay : MonoBehaviour
    {
        private GameDatabase _db;
        private Font _font;

        private GameObject _root;
        private Image _quadTL;
        private Image _quadTR;
        private Image _quadBL;
        private Image _quadBR;
        private GameObject _loadingBoxGroup;
        private Text _loadingTipText;

        private Sprite[] _frames;
        private int _currentFrame = 10; // 0 = fully closed, 10 = fully open
        private bool _isTransitioning;

        public bool IsTransitioning => _isTransitioning;
        public bool IsVisible => _root != null && _root.activeSelf;
        public int CurrentFrame => _currentFrame;

        private static readonly string[] LoadingTips =
        {
            "Longer words deal dramatically more damage and forge powerful Gem Tiles!",
            "Use Emerald, Ruby, Sapphire, and Diamond tiles for bonus healing, burn, freeze, and stun effects!",
            "Tap Lex or an enemy during battle to inspect stats, resistances, and special abilities.",
            "Click the Scramble button when stuck—it refreshes all 16 tiles with fresh vowels!",
            "Equip up to three Treasures before battle to tailor your strategy to each boss!",
            "Visit Moxie's Tent to play Word Master, Letter Rip, and Link 'n Spell for bonus potions!",
            "Spotted a Bonus Word? Spelling it grants a massive bonus attack and extra points!",
            "Purify Potions cleanse Poison, Burn, Bleed, Stun, and Cursed Tiles all at once!"
        };

        public void Build(Transform parent, GameDatabase db, Font font)
        {
            _db = db;
            _font = font;

            _frames = new Sprite[11];
            for (int i = 0; i < 11; i++)
                _frames[i] = _db.GetSprite($"Sliced/curtain_frame_{i}");

            _root = new GameObject("PopCapCurtainTransition");
            _root.transform.SetParent(parent, false);
            var rootRt = _root.AddComponent<RectTransform>();
            Stretch(rootRt);

            // Raycast blocker while active so clicks don't leak through during curtain sweep
            var blocker = _root.AddComponent<Image>();
            blocker.color = new Color(0f, 0f, 0f, 0f);
            blocker.raycastTarget = true;

            // === 4-QUADRANT CRIMSON VELVET CURTAINS (exact PopCap CurtainTransition::Draw mirroring) ===
            // Slight 0.002 overlap along the center seams guarantees zero 1px subpixel gaps at any resolution.
            _quadTL = CreateQuadrant("CurtainTL", _root.transform, 0f, 0.499f, 0.501f, 1f, 1f, 1f);
            _quadTR = CreateQuadrant("CurtainTR", _root.transform, 0.499f, 0.499f, 1f, 1f, -1f, 1f);
            _quadBL = CreateQuadrant("CurtainBL", _root.transform, 0f, 0f, 0.501f, 0.501f, 1f, -1f);
            _quadBR = CreateQuadrant("CurtainBR", _root.transform, 0.499f, 0f, 1f, 0.501f, -1f, -1f);

            // === 4:3 HUD STAGE FOR POPCAP "LOADING" DIALOG CARD (exact 800x600 proportions: x=225..575, y=200..400) ===
            _loadingBoxGroup = new GameObject("CurtainLoadingBoxStage");
            _loadingBoxGroup.transform.SetParent(_root.transform, false);
            var stRt = _loadingBoxGroup.AddComponent<RectTransform>();
            stRt.anchorMin = new Vector2(0.5f, 0f);
            stRt.anchorMax = new Vector2(0.5f, 1f);
            stRt.pivot = new Vector2(0.5f, 0.5f);
            stRt.offsetMin = Vector2.zero;
            stRt.offsetMax = Vector2.zero;
            var arf = _loadingBoxGroup.AddComponent<AspectRatioFitter>();
            arf.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
            arf.aspectRatio = 800f / 600f;

            // IMAGE_DIALOG at x=225..575 (0.28125..0.71875), y_top=200..400 (Unity y=0.3333..0.6667)
            var dlg = Panel("LoadingDialog", _loadingBoxGroup.transform, Color.white, _db.GetSprite("Root/dialogbox"));
            Rect(dlg.GetComponent<RectTransform>(), 0.255f, 0.305f, 0.745f, 0.695f);

            // IMAGE_DIALOG_BANNER_LOADING ("Loading") centered inside top golden ribbon scroll of dialog
            var banner = Panel("LoadingBanner", dlg.transform, Color.white, _db.GetSprite("Root/title_loading"));
            var bImg = banner.GetComponent<Image>();
            bImg.preserveAspect = true;
            Rect(bImg.rectTransform, 0.24f, 0.775f, 0.76f, 0.945f);

            // Loading Tip / Chapter Message centered inside parchment body
            _loadingTipText = Txt("LoadingTipText", dlg.transform, 18, TextAnchor.MiddleCenter, new Color(0.20f, 0.08f, 0.02f));
            _loadingTipText.fontStyle = FontStyle.Bold;
            _loadingTipText.text = "Now Loading...";
            Rect(_loadingTipText.rectTransform, 0.13f, 0.16f, 0.87f, 0.68f);

            _loadingBoxGroup.SetActive(false);
            ApplyFrame(10);
            _root.SetActive(false);
        }

        public void SetFrame(int frameIndex, bool visible = true)
        {
            if (_root == null) return;
            _root.SetActive(visible);
            if (visible) _root.transform.SetAsLastSibling();
            ApplyFrame(Mathf.Clamp(frameIndex, 0, 10));
        }

        public void SetLoadingCardVisible(bool visible, string message = null)
        {
            if (_loadingBoxGroup == null) return;
            if (!string.IsNullOrEmpty(message) && _loadingTipText != null)
                _loadingTipText.text = message;
            _loadingBoxGroup.SetActive(visible);
        }

        public void ForceHide()
        {
            StopAllCoroutines();
            _isTransitioning = false;
            if (_loadingBoxGroup != null) _loadingBoxGroup.SetActive(false);
            if (_root != null) _root.SetActive(false);
            _currentFrame = 10;
        }

        /// <summary>
        /// Closes all 4 velvet curtain quadrants (`10 -> 0`). PopCap speed: 5 ticks @ 100Hz = 0.05s/frame (~0.50s total).
        /// </summary>
        public IEnumerator CloseCurtainsCoroutine(float frameDuration = 0.045f, bool bringToTop = true)
        {
            if (_root == null) yield break;
            _root.SetActive(true);
            if (bringToTop) _root.transform.SetAsLastSibling();
            _loadingBoxGroup.SetActive(false);

            for (int f = 10; f >= 0; f--)
            {
                ApplyFrame(f);
                if (f > 0) yield return WaitUnscaled(frameDuration);
            }
        }

        /// <summary>
        /// Opens all 4 velvet curtain quadrants (`0 -> 10`), parting symmetrically into all 4 corners.
        /// </summary>
        public IEnumerator OpenCurtainsCoroutine(float frameDuration = 0.048f, bool hideWhenDone = true, bool bringToTop = true)
        {
            if (_root == null) yield break;
            _root.SetActive(true);
            if (bringToTop) _root.transform.SetAsLastSibling();
            _loadingBoxGroup.SetActive(false);

            for (int f = 0; f <= 10; f++)
            {
                ApplyFrame(f);
                if (f < 10) yield return WaitUnscaled(frameDuration);
            }
            if (hideWhenDone)
                _root.SetActive(false);
        }

        /// <summary>
        /// Full PopCap Curtain Transition between scenes:
        /// 1. Sweeps 4-quadrant velvet curtains SHUT (`10 -> 0`).
        /// 2. Optionally shows the PopCap `Loading` dialog box + message/tip on the closed crimson curtains.
        /// 3. Invokes `onClosedMidpoint` to swap screens invisibly behind the curtains.
        /// 4. Sweeps 4-quadrant velvet curtains OPEN (`0 -> 10`) revealing the new screen!
        /// </summary>
        public void PlayTransition(Action onClosedMidpoint, bool showLoadingDialog = false, string loadingMessage = null, float holdSeconds = 0.36f)
        {
            if (_root == null)
            {
                onClosedMidpoint?.Invoke();
                return;
            }
            StopAllCoroutines();
            StartCoroutine(TransitionCoroutine(onClosedMidpoint, showLoadingDialog, loadingMessage, holdSeconds));
        }

        private IEnumerator TransitionCoroutine(Action onClosedMidpoint, bool showLoadingDialog, string loadingMessage, float holdSeconds)
        {
            _isTransitioning = true;
            yield return CloseCurtainsCoroutine(0.036f, bringToTop: true);

            if (showLoadingDialog)
            {
                string tip = !string.IsNullOrEmpty(loadingMessage)
                    ? loadingMessage
                    : LoadingTips[UnityEngine.Random.Range(0, LoadingTips.Length)];
                SetLoadingCardVisible(true, tip);
            }

            // Ensure at least one rendered frame shows the closed curtain + Loading card before swapping
            yield return null;
            onClosedMidpoint?.Invoke();
            // Keep curtains strictly above the newly activated screen!
            _root.transform.SetAsLastSibling();

            if (showLoadingDialog && holdSeconds > 0f)
                yield return WaitUnscaled(holdSeconds);

            SetLoadingCardVisible(false);
            yield return OpenCurtainsCoroutine(0.040f, hideWhenDone: true, bringToTop: true);
            _isTransitioning = false;
        }

        public static string GetRandomTip() => LoadingTips[UnityEngine.Random.Range(0, LoadingTips.Length)];

        private void ApplyFrame(int f)
        {
            _currentFrame = f;
            var sp = (_frames != null && f >= 0 && f < _frames.Length) ? _frames[f] : null;
            if (sp == null) return;
            if (_quadTL != null) _quadTL.sprite = sp;
            if (_quadTR != null) _quadTR.sprite = sp;
            if (_quadBL != null) _quadBL.sprite = sp;
            if (_quadBR != null) _quadBR.sprite = sp;
        }

        private static IEnumerator WaitUnscaled(float sec)
        {
            float t = 0f;
            while (t < sec)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private Image CreateQuadrant(string name, Transform parent, float x0, float y0, float x1, float y1, float sx, float sy)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = Color.white;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            Rect(rt, x0, y0, x1, y1);
            rt.localScale = new Vector3(sx, sy, 1f);
            return img;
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
