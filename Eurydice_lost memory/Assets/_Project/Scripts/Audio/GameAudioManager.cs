using UnityEngine;
using Eurydice.Gameplay.UI;

namespace Eurydice.Gameplay.Audio
{
    [DisallowMultipleComponent]
    public sealed class GameAudioManager : MonoBehaviour
    {
        [Header("Background Music")]
        [SerializeField] private AudioClip startingBgm;
        [SerializeField, Range(0f, 1f)] private float musicVolume = 0.5f;

        [Header("Sound Effects")]
        [SerializeField, Range(0f, 1f)] private float sfxVolume = 0.8f;

        private AudioSource musicSource;
        private AudioSource sfxSource;
        private readonly AudioSource[] worldVoices = new AudioSource[8];
        private int nextVoice;
        private float musicGain = 1f, targetGain = 1f, fadeRate;
        public float MusicVolume => musicVolume;
        public float SfxVolume => sfxVolume;

        private void Awake()
        {
            musicVolume = PlayerPrefs.GetFloat(GamePreferences.Music, musicVolume);
            sfxVolume = PlayerPrefs.GetFloat(GamePreferences.Effects, sfxVolume);
            musicSource = CreateSource("BGM", musicVolume, true);
            sfxSource = CreateSource("SFX", sfxVolume, false);
        }

        private void Start()
        {
            if (startingBgm != null && musicSource.clip == null)
                PlayBgm(startingBgm);
        }

        public void PlayBgm(AudioClip clip) => PlayBgm(clip, 0f);

        public void PlayBgm(AudioClip clip, float fadeInSeconds)
        {
            if (clip == null || musicSource == null)
                return;

            if (musicSource.clip == clip && musicSource.isPlaying)
                return;

            musicGain = fadeInSeconds > 0f ? 0f : 1f;
            targetGain = 1f;
            fadeRate = fadeInSeconds > 0f ? 1f / fadeInSeconds : 0f;
            musicSource.volume = musicVolume * musicGain;
            musicSource.clip = clip;
            musicSource.Play();
        }

        public void FadeOutMusic(float seconds)
        {
            targetGain = 0f;
            fadeRate = seconds > 0f ? musicGain / seconds : 0f;
            if (seconds <= 0f) StopBgm();
        }

        private void Update()
        {
            if (musicSource == null || musicGain == targetGain) return;
            musicGain = Mathf.MoveTowards(musicGain, targetGain, Time.unscaledDeltaTime * fadeRate);
            musicSource.volume = musicVolume * musicGain;
            if (musicGain == 0f && targetGain == 0f) StopBgm();
        }

        public void StopBgm()
        {
            if (musicSource == null)
                return;

            musicSource.Stop();
            musicSource.clip = null;
        }

        public void PlaySfx(AudioClip clip)
        {
            if (clip != null && sfxSource != null)
                sfxSource.PlayOneShot(clip);
        }

        public void PlayAt(AudioClip clip, Vector3 position)
        {
            if (clip == null) return;
            int slot = nextVoice;
            for (int i = 0; i < worldVoices.Length; i++)
            {
                int candidate = (nextVoice + i) % worldVoices.Length;
                if (worldVoices[candidate] == null || !worldVoices[candidate].isPlaying)
                {
                    slot = candidate;
                    break;
                }
            }
            var voice = worldVoices[slot];
            if (voice == null)
            {
                voice = worldVoices[slot] = CreateSource("World Sound " + (slot + 1), sfxVolume, false);
                voice.spatialBlend = .75f;
                voice.minDistance = 4f;
                voice.maxDistance = 24f;
                voice.rolloffMode = AudioRolloffMode.Linear;
                voice.dopplerLevel = 0f;
            }
            nextVoice = (slot + 1) % worldVoices.Length;
            voice.transform.position = position;
            voice.clip = clip;
            voice.Play();
        }

        public void SetMusicVolume(float volume)
        {
            musicVolume = Mathf.Clamp01(volume);
            if (musicSource != null)
                musicSource.volume = musicVolume * musicGain;
        }

        public void SetSfxVolume(float volume)
        {
            sfxVolume = Mathf.Clamp01(volume);
            if (sfxSource != null)
                sfxSource.volume = sfxVolume;
            foreach (var voice in worldVoices)
                if (voice != null) voice.volume = sfxVolume;
        }

        private AudioSource CreateSource(string objectName, float volume, bool loop)
        {
            var channel = new GameObject(objectName);
            channel.transform.SetParent(transform, false);

            AudioSource source = channel.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = volume;
            source.loop = loop;
            return source;
        }
    }
}
