using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using BookwormAdventures.Core;

namespace BookwormAdventures.Unity
{
    /// <summary>
    /// Animated, touch-enabled 4x4 letter tile using cleanly sliced PopCap sprites.
    /// Supports tap + finger drag, hollow-slot selected state (while letter sits on Altar),
    /// pulsing gem glow halo, pop bounce on tap, and smooth gravity drop-in on refill/scramble.
    /// </summary>
    public class TileView : MonoBehaviour, IPointerDownHandler, IPointerEnterHandler, IPointerUpHandler
    {
        public RectTransform VisualRoot;
        public Image GemGlowImage;
        public Image GemGlintImage;
        public Image HintGlowImage;
        public Image SelectGlowImage;
        public Image BackgroundImage;
        public Image HazardOverlayImage;
        public Image PipImage;
        public Text LetterText;
        public Text HazardTurnsText;

        public int Row { get; private set; }
        public int Col { get; private set; }

        private Action<int, int, bool> _onInteract;
        private static bool _isPointerDragging = false;
        private static int _lastDragRow = -1;
        private static int _lastDragCol = -1;
        private bool _hasGem = false;
        private bool _isFire = false;
        private bool _isSelected = false;
        private float _glintTimer = 0f;
        private float _glintInterval = 3.2f;
        private float _fireTimer = 0f;
        private int _fireFrame = 0;
        private GameDatabase _dbRef;
        private Coroutine _animCo;
        private Coroutine _hintCo;
        private Coroutine _flashCo;

        public void Setup(int row, int col, Action<int, int, bool> onInteract)
        {
            Row = row;
            Col = col;
            _onInteract = onInteract;
            _glintInterval = 2.4f + ((row * 4 + col) % 5) * 0.45f;
            _glintTimer = ((row * 4 + col) * 0.37f) % _glintInterval;
        }

        private void Update()
        {
            if (_hasGem && GemGlowImage != null && GemGlowImage.enabled)
            {
                float a = 0.68f + 0.32f * Mathf.Sin(Time.time * 4.5f + Row * 0.7f + Col * 0.9f);
                var c = GemGlowImage.color;
                c.a = a;
                GemGlowImage.color = c;
            }

            // Periodic diagonal Gem Glint shimmer sweep across jewel tiles!
            if (_hasGem && GemGlintImage != null && _dbRef != null)
            {
                _glintTimer += Time.deltaTime;
                if (_glintTimer >= _glintInterval)
                {
                    float elapsed = _glintTimer - _glintInterval;
                    int f = Mathf.FloorToInt(elapsed * 22f);
                    if (f < 8)
                    {
                        var sp = _dbRef.GetSprite($"Sliced/gem_glint_{f}");
                        if (sp != null)
                        {
                            GemGlintImage.sprite = sp;
                            GemGlintImage.enabled = true;
                        }
                    }
                    else
                    {
                        GemGlintImage.enabled = false;
                        _glintTimer = 0f;
                    }
                }
            }
            else if (GemGlintImage != null && GemGlintImage.enabled)
            {
                GemGlintImage.enabled = false;
            }

            // Live 5-frame flickering Fire Hazard tile animation!
            if (_isFire && HazardOverlayImage != null && HazardOverlayImage.enabled && _dbRef != null)
            {
                _fireTimer += Time.deltaTime;
                if (_fireTimer >= 0.095f)
                {
                    _fireTimer = 0f;
                    _fireFrame = (_fireFrame + 1) % 5;
                    var fsp = _dbRef.GetSprite($"Sliced/tile_fire_{_fireFrame}");
                    if (fsp != null) HazardOverlayImage.sprite = fsp;
                }
            }

            // Soft golden pulse on selected tile slots on the 4x4 board!
            if (_isSelected && SelectGlowImage != null && SelectGlowImage.enabled && _flashCo == null)
            {
                float a = 0.42f + 0.25f * Mathf.Sin(Time.time * 6f + Row * 0.5f + Col * 0.8f);
                SelectGlowImage.color = new Color(1f, 0.86f, 0.25f, a);
            }
        }

        public void PlaySelectLightUp(Color tint)
        {
            if (!gameObject.activeInHierarchy || SelectGlowImage == null) return;
            if (_flashCo != null) StopCoroutine(_flashCo);
            _flashCo = StartCoroutine(SelectLightUpCoroutine(tint));
        }

        private IEnumerator SelectLightUpCoroutine(Color tint)
        {
            // Quick golden burst as tile launches off shelf into arena word, then leave bookcase slot cleanly empty!
            SelectGlowImage.enabled = true;
            float dur = 0.16f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                float a = Mathf.Lerp(0.95f, 0f, u);
                float sc = Mathf.Lerp(1.18f, 0.92f, u);
                SelectGlowImage.color = new Color(tint.r, tint.g, tint.b, a);
                SelectGlowImage.rectTransform.localScale = new Vector3(sc, sc, 1f);
                yield return null;
            }
            SelectGlowImage.rectTransform.localScale = Vector3.one;
            SelectGlowImage.enabled = false;
            _flashCo = null;
        }

        public void PlayHintPulse(float delay, float duration = 2.6f)
        {
            if (!gameObject.activeInHierarchy || HintGlowImage == null) return;
            if (_hintCo != null) StopCoroutine(_hintCo);
            _hintCo = StartCoroutine(HintPulseCoroutine(delay, duration));
        }

        public void ClearHintPulse()
        {
            if (_hintCo != null) { StopCoroutine(_hintCo); _hintCo = null; }
            if (HintGlowImage != null) HintGlowImage.enabled = false;
        }

        private IEnumerator HintPulseCoroutine(float delay, float duration)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            HintGlowImage.enabled = true;
            PlayPop(1.14f, 0.16f);
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float pulse = 0.55f + 0.45f * Mathf.Sin(t * 9f);
                HintGlowImage.color = new Color(1f, 0.92f, 0.25f, pulse);
                yield return null;
            }
            HintGlowImage.enabled = false;
            _hintCo = null;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _isPointerDragging = true;
            _lastDragRow = Row;
            _lastDragCol = Col;
            _onInteract?.Invoke(Row, Col, false);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!_isPointerDragging) return;
            if (_lastDragRow == Row && _lastDragCol == Col) return;
            _lastDragRow = Row;
            _lastDragCol = Col;
            _onInteract?.Invoke(Row, Col, true);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _isPointerDragging = false;
            _lastDragRow = -1;
            _lastDragCol = -1;
        }

        public static void ResetDragState()
        {
            _isPointerDragging = false;
            _lastDragRow = -1;
            _lastDragCol = -1;
        }

        public void PlayPop(float peakScale = 1.18f, float duration = 0.14f)
        {
            if (!gameObject.activeInHierarchy || VisualRoot == null) return;
            if (_animCo != null) StopCoroutine(_animCo);
            _animCo = StartCoroutine(PopCoroutine(peakScale, duration));
        }

        public void PlayDropIn(float startOffsetY, float delay)
        {
            if (!gameObject.activeInHierarchy || VisualRoot == null) return;
            if (_animCo != null) StopCoroutine(_animCo);
            _animCo = StartCoroutine(DropInCoroutine(startOffsetY, delay));
        }

        private IEnumerator PopCoroutine(float peak, float duration)
        {
            float half = duration * 0.5f;
            float t = 0f;
            while (t < half)
            {
                t += Time.deltaTime;
                float s = Mathf.Lerp(1f, peak, t / half);
                VisualRoot.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            t = 0f;
            while (t < half)
            {
                t += Time.deltaTime;
                float s = Mathf.Lerp(peak, 1f, t / half);
                VisualRoot.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            VisualRoot.localScale = Vector3.one;
            _animCo = null;
        }

        private IEnumerator DropInCoroutine(float startOffsetY, float delay)
        {
            VisualRoot.anchoredPosition = new Vector2(0f, startOffsetY);
            VisualRoot.localScale = new Vector3(0.85f, 0.85f, 1f);
            if (delay > 0f) yield return new WaitForSeconds(delay);

            float dur = 0.24f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                // Ease-out back bounce
                float ease = 1f - Mathf.Pow(1f - u, 3f);
                float bounce = Mathf.Sin(u * Mathf.PI) * 6f * (1f - u);
                VisualRoot.anchoredPosition = new Vector2(0f, Mathf.Lerp(startOffsetY, 0f, ease) + bounce);
                float s = Mathf.Lerp(0.88f, 1f, ease);
                VisualRoot.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            VisualRoot.anchoredPosition = Vector2.zero;
            VisualRoot.localScale = Vector3.one;
            _animCo = null;
        }

        public void Refresh(TileState state, GameDatabase db)
        {
            _dbRef = db;
            // Official PopCap CooperBlack24 bitmap font embeds the iconic 'Qu' ligature directly at ASCII 'Q'!
            bool usesPopCapTileFont = LetterText.font != null && LetterText.font.name.StartsWith("CooperBlack");
            LetterText.text = usesPopCapTileFont ? state.Letter.ToString() : state.DisplayText;
            _hasGem = state.Gem != GemType.None && !state.IsSelected;
            _isFire = state.Hazard == TileHazard.Fire && !state.IsSelected;
            _isSelected = state.IsSelected;

            string spriteName = GetTileSpritePath(state.Gem, false);
            var sp = db.GetSprite(spriteName);
            if (sp != null)
                BackgroundImage.sprite = sp;

            // Authentic Bookworm behavior: when selected (floating in arena), vacate the bookcase shelf cleanly!
            if (state.IsSelected)
            {
                BackgroundImage.color = new Color(1f, 1f, 1f, 0f);
                LetterText.color = new Color(1f, 1f, 1f, 0f);
                ClearHintPulse();
                if (SelectGlowImage != null && _flashCo == null)
                    SelectGlowImage.enabled = false;
            }
            else
            {
                BackgroundImage.color = Color.white;
                if (usesPopCapTileFont)
                {
                    // CooperBlack24 preserves PopCap's literal jet-black core + radiant white outer halo on BOTH cream & gem tiles!
                    LetterText.color = state.Hazard == TileHazard.Smashed
                        ? new Color(1f, 1f, 1f, 0.40f)
                        : Color.white;
                }
                else
                {
                    LetterText.color = state.Hazard == TileHazard.Smashed
                        ? new Color(0.3f, 0.3f, 0.3f, 0.45f)
                        : Color.black;
                }
                if (SelectGlowImage != null && _flashCo == null)
                    SelectGlowImage.enabled = false;
            }

            if (GemGlowImage != null)
            {
                if (_hasGem)
                {
                    string glowPath = GetGemGlowPath(state.Gem);
                    GemGlowImage.sprite = db.GetSprite(glowPath);
                    GemGlowImage.color = Color.white;
                    GemGlowImage.enabled = GemGlowImage.sprite != null;
                }
                else if (_isFire)
                {
                    GemGlowImage.sprite = db.GetSprite("Tiles/tile_fire_glow");
                    GemGlowImage.color = new Color(1f, 0.65f, 0.2f, 0.85f);
                    GemGlowImage.enabled = GemGlowImage.sprite != null;
                }
                else
                {
                    GemGlowImage.enabled = false;
                }
            }

            if (PipImage != null)
            {
                int pipIdx = Mathf.Clamp(state.Pips, 1, 3);
                var pipSp = db.GetSprite($"Sliced/pip_{pipIdx}");
                PipImage.sprite = pipSp;
                PipImage.enabled = pipSp != null && !state.IsSelected;
            }

            if (state.Hazard != TileHazard.None && !state.IsSelected)
            {
                HazardOverlayImage.enabled = true;
                string hazSprite = state.Hazard switch
                {
                    TileHazard.Fire => "Sliced/tile_fire_0",
                    TileHazard.Plagued => "Sliced/tile_plagued_0",
                    TileHazard.Smashed => "Sliced/tile_smashed_0",
                    TileHazard.Locked => "Tiles/overlay_locked",
                    _ => null
                };
                var hsp = hazSprite != null ? db.GetSprite(hazSprite) : null;
                HazardOverlayImage.sprite = hsp;
                HazardOverlayImage.color = hsp != null ? Color.white : new Color(0.8f, 0.1f, 0.1f, 0.55f);
                if (HazardTurnsText != null)
                {
                    bool showCnt = state.Hazard == TileHazard.Locked && state.HazardTurnsRemaining > 0;
                    HazardTurnsText.enabled = showCnt;
                    if (showCnt) HazardTurnsText.text = state.HazardTurnsRemaining.ToString();
                }
            }
            else
            {
                HazardOverlayImage.enabled = false;
                if (HazardTurnsText != null) HazardTurnsText.enabled = false;
            }
        }

        public void SetTutorialVisual(bool dim, bool brightTarget)
        {
            if (_isSelected) return;
            bool usesPopCapTileFont = LetterText.font != null && LetterText.font.name.StartsWith("CooperBlack");
            if (dim)
            {
                BackgroundImage.color = new Color(0.50f, 0.48f, 0.44f, 1f);
                LetterText.color = usesPopCapTileFont ? new Color(0.60f, 0.58f, 0.54f, 0.85f) : new Color(0.10f, 0.06f, 0.03f, 0.80f);
                if (SelectGlowImage != null && _flashCo == null) SelectGlowImage.enabled = false;
            }
            else if (brightTarget)
            {
                BackgroundImage.color = new Color(1.0f, 0.99f, 0.88f, 1f);
                LetterText.color = usesPopCapTileFont ? Color.white : Color.black;
                if (SelectGlowImage != null && _flashCo == null)
                {
                    SelectGlowImage.enabled = true;
                    SelectGlowImage.color = new Color(1f, 0.94f, 0.45f, 0.82f);
                }
            }
        }

        public static string GetTileSpritePath(GemType gem, bool selectedLook) => gem switch
        {
            GemType.Amethyst => "Tiles/tile_amethyst",
            GemType.Emerald => "Tiles/tile_emerald",
            GemType.Sapphire => "Tiles/tile_saphire",
            GemType.Garnet => "Tiles/tile_garnet",
            GemType.Ruby => "Tiles/tile_ruby",
            GemType.Crystal => "Tiles/tile_crystal",
            GemType.Diamond => "Tiles/tile_diamond",
            GemType.Topaz => "Tiles/tile_topaz",
            _ => selectedLook ? "Sliced/tile_basic_selected" : "Sliced/tile_basic_normal"
        };

        public static string GetGemGlowPath(GemType gem) => gem switch
        {
            GemType.Amethyst => "Tiles/glow_amethyst_",
            GemType.Emerald => "Tiles/glow_emerald_",
            GemType.Sapphire => "Tiles/glow_saphire_",
            GemType.Garnet => "Tiles/glow_garnet_",
            GemType.Ruby => "Tiles/glow_ruby_",
            GemType.Crystal => "Tiles/glow_crystal_",
            GemType.Diamond => "Tiles/glow_diamond_",
            GemType.Topaz => "Tiles/glow_topaz_",
            _ => null
        };
    }
}
