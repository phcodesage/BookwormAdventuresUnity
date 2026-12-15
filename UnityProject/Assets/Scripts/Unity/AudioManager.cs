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
        private float _bgmBaseVolume = 0.42f;
        public bool IsMuted { get; private set; } = false;
        public float MusicVolume { get; private set; } = 0.80f;
        public float SfxVolume { get; private set; } = 1.0f;

        public void Initialize(GameDatabase db)
        {
            _db = db;
            MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat("BWA_MusicVol", 0.80f));
            SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat("BWA_SfxVol", 1.0f));
            IsMuted = PlayerPrefs.GetInt("BWA_Muted", 0) == 1;
            AudioListener.volume = IsMuted ? 0f : 1f;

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
            _bgmSource.volume = _bgmBaseVolume * MusicVolume;
        }

        public void SetMusicVolume(float v)
        {
            MusicVolume = Mathf.Clamp01(v);
            PlayerPrefs.SetFloat("BWA_MusicVol", MusicVolume);
            if (_bgmSource != null) _bgmSource.volume = _bgmBaseVolume * MusicVolume;
        }

        public void SetSfxVolume(float v)
        {
            SfxVolume = Mathf.Clamp01(v);
            PlayerPrefs.SetFloat("BWA_SfxVol", SfxVolume);
        }

        public void ToggleMute()
        {
            IsMuted = !IsMuted;
            AudioListener.volume = IsMuted ? 0f : 1f;
            PlayerPrefs.SetInt("BWA_Muted", IsMuted ? 1 : 0);
        }

        public void PlaySfx(string clipName, float volume = 0.9f)
        {
            if (_db == null || _sfxSource == null || IsMuted || SfxVolume <= 0.001f) return;
            var clip = _db.GetAudio(clipName);
            if (clip == null) return;
            if (clip.loadState == AudioDataLoadState.Unloaded)
                clip.LoadAudioData();
            _sfxSource.PlayOneShot(clip, volume * SfxVolume);
        }

        public void PlaySfxPitched(string clipName, float pitch, float volume = 0.85f)
        {
            if (_db == null || _pitchSource == null || IsMuted || SfxVolume <= 0.001f) return;
            var clip = _db.GetAudio(clipName);
            if (clip == null) return;
            if (clip.loadState == AudioDataLoadState.Unloaded)
                clip.LoadAudioData();
            _pitchSource.pitch = Mathf.Clamp(pitch, 0.6f, 2.0f);
            _pitchSource.PlayOneShot(clip, volume * SfxVolume);
        }

        public void PlayBgm(string clipName, float volume = 0.40f)
        {
            if (_db == null || _bgmSource == null) return;
            _bgmBaseVolume = volume;
            if (_currentBgm == clipName && _bgmSource.isPlaying)
            {
                _bgmSource.volume = _bgmBaseVolume * MusicVolume;
                return;
            }
            var clip = _db.GetAudio(clipName) ?? _db.GetAudio("bgm_theme");
            if (clip == null) return;
            if (clip.loadState == AudioDataLoadState.Unloaded)
                clip.LoadAudioData();
            _currentBgm = clipName;
            _bgmSource.clip = clip;
            _bgmSource.volume = _bgmBaseVolume * MusicVolume;
            _bgmSource.Play();
        }

        public void StopBgm()
        {
            if (_bgmSource != null) _bgmSource.Stop();
            _currentBgm = "";
        }
    }
}
