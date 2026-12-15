using UnityEngine;

namespace BookwormAdventures.Unity
{
    public class AudioManager : MonoBehaviour
    {
        private AudioSource _sfxSource;
        private AudioSource _pitchSource;
        private AudioSource _bgmSource;
        private GameDatabase _db;
        private string _currentBgm;
        public bool IsMuted { get; private set; } = false;

        public void Initialize(GameDatabase db)
        {
            _db = db;

            // Guarantee an active AudioListener exists in the scene
            if (Object.FindFirstObjectByType<AudioListener>() == null)
                gameObject.AddComponent<AudioListener>();

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;
            _sfxSource.volume = 1f;

            _pitchSource = gameObject.AddComponent<AudioSource>();
            _pitchSource.playOnAwake = false;
            _pitchSource.spatialBlend = 0f;
            _pitchSource.volume = 0.9f;

            _bgmSource = gameObject.AddComponent<AudioSource>();
            _bgmSource.playOnAwake = false;
            _bgmSource.loop = true;
            _bgmSource.spatialBlend = 0f;
            _bgmSource.volume = 0.42f;
        }

        public void ToggleMute()
        {
            IsMuted = !IsMuted;
            AudioListener.volume = IsMuted ? 0f : 1f;
        }

        public void PlaySfx(string clipName, float volume = 0.9f)
        {
            if (_db == null || _sfxSource == null || IsMuted) return;
            var clip = _db.GetAudio(clipName);
            if (clip == null) return;
            if (clip.loadState == AudioDataLoadState.Unloaded)
                clip.LoadAudioData();
            _sfxSource.PlayOneShot(clip, volume);
        }

        public void PlaySfxPitched(string clipName, float pitch, float volume = 0.85f)
        {
            if (_db == null || _pitchSource == null || IsMuted) return;
            var clip = _db.GetAudio(clipName);
            if (clip == null) return;
            if (clip.loadState == AudioDataLoadState.Unloaded)
                clip.LoadAudioData();
            _pitchSource.pitch = Mathf.Clamp(pitch, 0.6f, 2.0f);
            _pitchSource.PlayOneShot(clip, volume);
        }

        public void PlayBgm(string clipName, float volume = 0.40f)
        {
            if (_db == null || _bgmSource == null) return;
            if (_currentBgm == clipName && _bgmSource.isPlaying) return;
            var clip = _db.GetAudio(clipName) ?? _db.GetAudio("bgm_theme");
            if (clip == null) return;
            if (clip.loadState == AudioDataLoadState.Unloaded)
                clip.LoadAudioData();
            _currentBgm = clipName;
            _bgmSource.clip = clip;
            _bgmSource.volume = volume;
            _bgmSource.Play();
        }
    }
}
