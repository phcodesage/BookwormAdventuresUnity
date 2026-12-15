using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BookwormAdventures.Unity
{
    [Serializable]
    public class AnimClipInfo
    {
        public string name;
        public int start;
        public int count;
    }

    [Serializable]
    public class CharacterAnimData
    {
        public string id;
        public int cellWidth;
        public int cellHeight;
        public int totalFrames;
        public AnimClipInfo[] clips;
    }

    [Serializable]
    public class AnimManifestDatabase
    {
        public CharacterAnimData[] characters;
    }

    /// <summary>
    /// Plays real multi-frame PopCap .pam sprite-sheet animations (idle, attack, attack_big, flinch, death, victory)
    /// on any UI Image with zero frame jitter and automatic idle looping.
    /// </summary>
    public class PopCapSpriteAnimator : MonoBehaviour
    {
        private Image _targetImage;
        private Sprite[] _frames;
        private readonly Dictionary<string, AnimClipInfo> _clips = new Dictionary<string, AnimClipInfo>();
        private string _currentClip = "idle";
        private int _clipFrameIndex = 0;
        private float _timer = 0f;
        private float _fps = 9f;
        private bool _loop = true;
        private bool _returnToIdleWhenDone = true;
        private bool _isPlayingOneShot = false;
        private string _loadedCharId = "";

        public bool IsPlayingOneShot => _isPlayingOneShot;

        public void Initialize(Image targetImage)
        {
            _targetImage = targetImage;
        }

        public bool LoadCharacter(string charId, GameDatabase db, Sprite fallbackSprite = null, bool forceResetIdle = false)
        {
            if (_targetImage == null) _targetImage = GetComponent<Image>();
            if (charId == _loadedCharId && _frames != null && _frames.Length > 0)
            {
                if (forceResetIdle)
                    PlayLoop("idle", 8f);
                return true;
            }

            _loadedCharId = charId;
            _clips.Clear();
            _frames = db.GetSlicedAnimFrames(charId, out var animData);

            if (_frames != null && _frames.Length > 0 && animData != null && animData.clips != null)
            {
                foreach (var cl in animData.clips)
                    _clips[cl.name] = cl;

                PlayLoop("idle", 8f);
                return true;
            }

            // Fallback to single static sprite if sheet not found
            _frames = null;
            if (fallbackSprite != null && _targetImage != null)
                _targetImage.sprite = fallbackSprite;
            return false;
        }

        public float GetClipDuration(string clipName, float fps)
        {
            if (_clips.TryGetValue(clipName, out var clip) && clip.count > 0)
                return clip.count / Mathf.Max(1f, fps);
            return 0.4f;
        }

        public void PlayLoop(string clipName, float fps = 8f)
        {
            if (_frames == null || !_clips.TryGetValue(clipName, out var clip) || clip.count <= 0)
                return;
            _currentClip = clipName;
            _clipFrameIndex = 0;
            _timer = 0f;
            _fps = fps;
            _loop = true;
            _isPlayingOneShot = false;
            ApplyCurrentFrame();
        }

        public Coroutine PlayOnce(string clipName, float fps = 14f, bool returnToIdle = true)
        {
            if (_frames == null || !_clips.TryGetValue(clipName, out var clip) || clip.count <= 0)
                return null;

            _currentClip = clipName;
            _clipFrameIndex = 0;
            _timer = 0f;
            _fps = fps;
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
            if (_frames == null || _targetImage == null) return;
            if (!_clips.TryGetValue(_currentClip, out var clip) || clip.count <= 1)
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
            if (_frames == null || _targetImage == null) return;
            if (!_clips.TryGetValue(_currentClip, out var clip)) return;
            int idx = Mathf.Clamp(clip.start + _clipFrameIndex, 0, _frames.Length - 1);
            _targetImage.sprite = _frames[idx];
        }
    }
}
