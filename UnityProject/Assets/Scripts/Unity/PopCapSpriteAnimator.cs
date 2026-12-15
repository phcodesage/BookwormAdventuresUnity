using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BookwormAdventures.Unity
{
    [Serializable]
    public class AnimFrameRect
    {
        public float rx0;
        public float ry0;
        public float rx1;
        public float ry1;
    }

    [Serializable]
    public class AnimSheetData
    {
        public string sheet;
        public int cellWidth;
        public int cellHeight;
        public int totalFrames;
        public AnimFrameRect[] frameRects;
    }

    [Serializable]
    public class AnimClipInfo
    {
        public string name;
        public string sheet;
        public int start;
        public int count;
        public float slideX;
        public float hitNorm = 0.55f;
        public float rumble;
        public bool whiteScreen;
        public int biteCount;
        public float fps = 14f;
    }

    [Serializable]
    public class CharacterAnimData
    {
        public string id;
        public int cellWidth;
        public int cellHeight;
        public int totalFrames;
        public float idleAspect = 1f;
        public AnimSheetData[] sheets;
        public AnimClipInfo[] clips;
    }

    [Serializable]
    public class AnimManifestDatabase
    {
        public CharacterAnimData[] characters;
    }

    /// <summary>
    /// Plays real multi-sheet, multi-frame PopCap .pam sprite-sheet animations
    /// (idle, walk, eat, attack1..attack7, flinch, death, victory, stunned, frozen, petrify)
    /// with per-frame idle-relative unclipped arena rects and exact PAM timeline commands
    /// (SLIDE, CAUSEDAMAGE, screenrumble, whitescreen, multi-bite).
    /// </summary>
    public class PopCapSpriteAnimator : MonoBehaviour
    {
        private Image _targetImage;
        private GameDatabase _db;
        private CharacterAnimData _meta;
        private readonly Dictionary<string, AnimClipInfo> _clips = new Dictionary<string, AnimClipInfo>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, AnimSheetData> _sheetMeta = new Dictionary<string, AnimSheetData>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Sprite[]> _loadedSheets = new Dictionary<string, Sprite[]>(StringComparer.OrdinalIgnoreCase);

        private string _currentClip = "idle";
        private int _clipFrameIndex = 0;
        private float _timer = 0f;
        private float _fps = 9f;
        private bool _loop = true;
        private bool _returnToIdleWhenDone = true;
        private bool _isPlayingOneShot = false;
        private string _loadedCharId = "";

        public bool IsPlayingOneShot => _isPlayingOneShot;
        public string CurrentClipName => _currentClip;
        public bool HasCurrentFrameRect { get; private set; }
        public AnimFrameRect CurrentFrameRect { get; private set; }
        public float IdleAspect => _meta != null && _meta.idleAspect > 0.05f ? _meta.idleAspect : 1f;

        public float NormalizedProgress
        {
            get
            {
                if (!TryResolveClip(_currentClip, out var clip) || clip.count <= 1)
                    return _isPlayingOneShot ? 0f : 1f;
                return Mathf.Clamp01(_clipFrameIndex / (float)(clip.count - 1));
            }
        }

        public void Initialize(Image targetImage)
        {
            _targetImage = targetImage;
        }

        public bool LoadCharacter(string charId, GameDatabase db, Sprite fallbackSprite = null, bool forceResetIdle = false)
        {
            if (_targetImage == null) _targetImage = GetComponent<Image>();
            _db = db;
            if (charId == _loadedCharId && _meta != null && _clips.Count > 0)
            {
                if (forceResetIdle)
                    PlayLoop("idle", 8f);
                return true;
            }

            _loadedCharId = charId;
            _clips.Clear();
            _sheetMeta.Clear();
            _loadedSheets.Clear();
            HasCurrentFrameRect = false;
            CurrentFrameRect = null;
            _meta = db != null ? db.GetAnimMeta(charId) : null;

            if (_meta != null && _meta.clips != null && _meta.clips.Length > 0)
            {
                if (_meta.sheets != null)
                {
                    foreach (var sh in _meta.sheets)
                    {
                        if (sh != null && !string.IsNullOrEmpty(sh.sheet))
                            _sheetMeta[sh.sheet] = sh;
                    }
                }
                foreach (var cl in _meta.clips)
                {
                    if (cl != null && !string.IsNullOrEmpty(cl.name))
                        _clips[cl.name] = cl;
                }

                // Preload base sheet immediately so idle renders on frame 0 with zero hitch!
                EnsureSheetLoaded(charId);
                PlayLoop("idle", 8f);
                return true;
            }

            // Fallback to single static sprite if sheet not found
            _meta = null;
            if (fallbackSprite != null && _targetImage != null)
                _targetImage.sprite = fallbackSprite;
            return false;
        }

        private Sprite[] EnsureSheetLoaded(string sheetName)
        {
            if (string.IsNullOrEmpty(sheetName)) sheetName = _loadedCharId;
            if (_loadedSheets.TryGetValue(sheetName, out var cached))
                return cached;
            if (_db == null) return null;

            int total = _meta != null ? _meta.totalFrames : 0;
            if (_sheetMeta.TryGetValue(sheetName, out var sm) && sm.totalFrames > 0)
                total = sm.totalFrames;

            var frames = _db.GetSlicedSheetFrames(sheetName, total);
            if (frames != null)
                _loadedSheets[sheetName] = frames;
            return frames;
        }

        private bool TryResolveClip(string clipName, out AnimClipInfo clip)
        {
            clip = null;
            if (string.IsNullOrEmpty(clipName) || _clips.Count == 0) return false;
            if (_clips.TryGetValue(clipName, out clip) && clip.count > 0) return true;
            // Seamless aliases for legacy names ("attack" -> "attack1", "attack_big" -> "attack4")
            if (clipName.Equals("attack", StringComparison.OrdinalIgnoreCase) && _clips.TryGetValue("attack1", out clip)) return true;
            if (clipName.Equals("attack_big", StringComparison.OrdinalIgnoreCase) && _clips.TryGetValue("attack4", out clip)) return true;
            // Fallback for secondary attacks if creature PAM only has attack1
            if (clipName.StartsWith("attack", StringComparison.OrdinalIgnoreCase) && _clips.TryGetValue("attack1", out clip)) return true;
            return false;
        }

        public bool HasClip(string clipName) => TryResolveClip(clipName, out _);

        public AnimClipInfo GetClipInfo(string clipName) => TryResolveClip(clipName, out var c) ? c : null;

        public float GetClipDuration(string clipName, float fps = 0f)
        {
            if (TryResolveClip(clipName, out var clip) && clip.count > 0)
            {
                float useFps = fps > 0f ? fps : (clip.fps > 1f ? clip.fps : 14f);
                return clip.count / Mathf.Max(1f, useFps);
            }
            return 0.4f;
        }

        public void PlayLoop(string clipName, float fps = 8f)
        {
            if (!TryResolveClip(clipName, out var clip))
                return;
            string sheetName = string.IsNullOrEmpty(clip.sheet) ? _loadedCharId : clip.sheet;
            if (EnsureSheetLoaded(sheetName) == null)
                return;
            _currentClip = clip.name;
            _clipFrameIndex = 0;
            _timer = 0f;
            _fps = fps > 0f ? fps : (clip.fps > 1f ? clip.fps : 8f);
            _loop = true;
            _isPlayingOneShot = false;
            ApplyCurrentFrame();
        }

        public Coroutine PlayOnce(string clipName, float fps = 0f, bool returnToIdle = true)
        {
            if (!TryResolveClip(clipName, out var clip))
                return null;
            string sheetName = string.IsNullOrEmpty(clip.sheet) ? _loadedCharId : clip.sheet;
            if (EnsureSheetLoaded(sheetName) == null)
                return null;

            _currentClip = clip.name;
            _clipFrameIndex = 0;
            _timer = 0f;
            _fps = fps > 0f ? fps : (clip.fps > 1f ? clip.fps : 14f);
            _loop = false;
            _returnToIdleWhenDone = returnToIdle;
            _isPlayingOneShot = true;
            ApplyCurrentFrame();
            return StartCoroutine(WaitForOneShotCoroutine());
        }

        private IEnumerator WaitForOneShotCoroutine()
        {
            while (_isPlayingOneShot)
                yield return null;
        }

        private void Update()
        {
            if (_meta == null || _targetImage == null) return;
            if (!TryResolveClip(_currentClip, out var clip) || clip.count <= 1)
            {
                _isPlayingOneShot = false;
                return;
            }

            _timer += Time.deltaTime;
            float frameDuration = 1f / Mathf.Max(1f, _fps);
            if (_timer < frameDuration) return;
            _timer -= frameDuration;

            _clipFrameIndex++;
            if (_clipFrameIndex >= clip.count)
            {
                if (_loop)
                {
                    _clipFrameIndex = 0;
                }
                else
                {
                    _clipFrameIndex = clip.count - 1;
                    _isPlayingOneShot = false;
                    if (_returnToIdleWhenDone && _clips.ContainsKey("idle"))
                    {
                        PlayLoop("idle", 8f);
                        return;
                    }
                }
            }
            ApplyCurrentFrame();
        }

        private void ApplyCurrentFrame()
        {
            if (_meta == null || _targetImage == null) return;
            if (!TryResolveClip(_currentClip, out var clip)) return;

            string sheetName = string.IsNullOrEmpty(clip.sheet) ? _loadedCharId : clip.sheet;
            var frames = EnsureSheetLoaded(sheetName);
            if (frames == null || frames.Length == 0) return;

            int idx = Mathf.Clamp(clip.start + _clipFrameIndex, 0, frames.Length - 1);
            _targetImage.sprite = frames[idx];

            if (_sheetMeta.TryGetValue(sheetName, out var sm) && sm.frameRects != null && idx < sm.frameRects.Length)
            {
                CurrentFrameRect = sm.frameRects[idx];
                HasCurrentFrameRect = true;
            }
            else
            {
                HasCurrentFrameRect = false;
            }
        }
    }
}
