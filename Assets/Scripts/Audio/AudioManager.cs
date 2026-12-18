using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Voss.Audio
{
    /// <summary>
    /// Central 2D audio service. Loads an optional AudioLibrary from Resources and falls back
    /// to procedural placeholder clips. Music is cross-faded; silence is a deliberate state.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        private const string LibraryResourcePath = "VossAudioLibrary";
        private const int SfxVoices = 6;

        private AudioLibrary library;
        private readonly Dictionary<SfxId, AudioClip> sfxCache = new Dictionary<SfxId, AudioClip>();
        private readonly Dictionary<MusicId, AudioClip> musicCache = new Dictionary<MusicId, AudioClip>();
        private readonly List<AudioSource> sfxSources = new List<AudioSource>();
        private AudioSource musicA;
        private AudioSource musicB;
        private bool musicOnA = true;
        private Coroutine musicFade;

        public MusicId CurrentMusic { get; private set; } = MusicId.None;

        private void Awake()
        {
            library = Resources.Load<AudioLibrary>(LibraryResourcePath);
            for (int i = 0; i < SfxVoices; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                sfxSources.Add(s);
            }
            musicA = CreateMusicSource();
            musicB = CreateMusicSource();
        }

        private AudioSource CreateMusicSource()
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = true;
            s.spatialBlend = 0f;
            s.volume = 0f;
            return s;
        }

        // ---------------------------------------------------------------- SFX

        public void Play(SfxId id, float volumeScale = 1f)
        {
            var clip = GetSfx(id, out float vol);
            if (clip == null) return;
            var src = GetFreeSource();
            src.pitch = 1f;
            src.PlayOneShot(clip, vol * volumeScale);
        }

        /// <summary>
        /// Positional one-shot for world feedback (doors, mechanisms, distant noises). Uses a small pool
        /// of 3D sources with a soft logarithmic roll-off and a touch of pitch variation, instead of a
        /// fresh default-settings source per call, so repeated sounds neither click nor shout.
        /// </summary>
        public void PlayAt(SfxId id, Vector3 position, float volumeScale = 1f)
        {
            var clip = GetSfx(id, out float vol);
            if (clip == null) return;
            var src = GetFreePositionalSource();
            src.transform.position = position;
            src.pitch = Random.Range(0.96f, 1.04f);
            src.clip = clip;
            src.volume = vol * volumeScale;
            src.Play();
        }

        // ------------------------------------------------------------ footsteps

        private const int FootstepVariants = 5;
        private readonly Dictionary<int, AudioClip> footstepCache = new Dictionary<int, AudioClip>();

        public int FootstepVariantCount => FootstepVariants;

        /// <summary>
        /// One footstep variant for a surface. A clip assigned to the library's Footstep slot wins (the
        /// caller varies its pitch and level); otherwise a soft procedural step for that surface.
        /// </summary>
        public AudioClip GetFootstep(FootSurface surface, int variant, out float volume)
        {
            volume = 1f;
            if (library != null && library.TryGetSfx(SfxId.Footstep, out var libClip, out volume)) return libClip;
            int key = (int)surface * 16 + Mathf.Abs(variant % FootstepVariants);
            if (!footstepCache.TryGetValue(key, out var clip))
            {
                clip = ProceduralAudio.CreateFootstep(surface, key % 16);
                footstepCache[key] = clip;
            }
            return clip;
        }

        // ---------------------------------------------------------- master fade

        private Coroutine masterFade;

        /// <summary>Fades everything (listener volume) - used around scene loads so sound never cuts.</summary>
        public void FadeMaster(float target, float seconds)
        {
            if (masterFade != null) StopCoroutine(masterFade);
            masterFade = StartCoroutine(MasterFadeRoutine(Mathf.Clamp01(target), seconds));
        }

        private IEnumerator MasterFadeRoutine(float target, float seconds)
        {
            float start = AudioListener.volume;
            seconds = Mathf.Max(0.01f, seconds);
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                AudioListener.volume = Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, t / seconds));
                yield return null;
            }
            AudioListener.volume = target;
            masterFade = null;
        }

        /// <summary>Raw clip for components that own their own AudioSource (loops, ticking props).</summary>
        public AudioClip GetClip(SfxId id, out float volume) => GetSfx(id, out volume);

        private AudioClip GetSfx(SfxId id, out float volume)
        {
            volume = 1f;
            if (library != null && library.TryGetSfx(id, out var libClip, out volume)) return libClip;
            if (!sfxCache.TryGetValue(id, out var clip))
            {
                clip = ProceduralAudio.CreateSfx(id);
                sfxCache[id] = clip;
            }
            return clip;
        }

        private AudioSource GetFreeSource()
        {
            foreach (var s in sfxSources) if (!s.isPlaying) return s;
            return sfxSources[0];
        }

        private const int PositionalVoices = 8;
        private readonly List<AudioSource> positionalSources = new List<AudioSource>();
        private int positionalCursor;

        private AudioSource GetFreePositionalSource()
        {
            if (positionalSources.Count == 0)
            {
                for (int i = 0; i < PositionalVoices; i++)
                {
                    var go = new GameObject("PositionalVoice_" + i);
                    go.transform.SetParent(transform, false);
                    var s = go.AddComponent<AudioSource>();
                    s.playOnAwake = false;
                    s.spatialBlend = 1f;
                    s.rolloffMode = AudioRolloffMode.Logarithmic;
                    s.minDistance = 1.5f;
                    s.maxDistance = 30f;
                    s.spread = 60f;       // a little width, so close sounds do not jump between ears
                    s.dopplerLevel = 0f;
                    positionalSources.Add(s);
                }
            }
            foreach (var s in positionalSources) if (s != null && !s.isPlaying) return s;
            // All busy: steal the oldest in round-robin order.
            positionalCursor = (positionalCursor + 1) % positionalSources.Count;
            return positionalSources[positionalCursor];
        }

        // -------------------------------------------------------------- music

        public void PlayMusic(MusicId id, float fadeSeconds = 2f)
        {
            if (id == CurrentMusic) return;
            CurrentMusic = id;
            if (musicFade != null) StopCoroutine(musicFade);
            musicFade = StartCoroutine(CrossFade(id, fadeSeconds));
        }

        public void StopMusic(float fadeSeconds = 0.05f)
        {
            if (CurrentMusic == MusicId.None && !musicA.isPlaying && !musicB.isPlaying) return;
            CurrentMusic = MusicId.None;
            if (musicFade != null) StopCoroutine(musicFade);
            musicFade = StartCoroutine(CrossFade(MusicId.None, fadeSeconds));
        }

        private IEnumerator CrossFade(MusicId id, float seconds)
        {
            var from = musicOnA ? musicA : musicB;
            var to = musicOnA ? musicB : musicA;
            musicOnA = !musicOnA;

            float targetVol = 0f;
            if (id != MusicId.None)
            {
                var clip = GetMusic(id, out targetVol);
                if (clip != null)
                {
                    to.clip = clip;
                    to.volume = 0f;
                    to.Play();
                }
                else targetVol = 0f;
            }

            float fromStart = from.volume;
            float t = 0f;
            seconds = Mathf.Max(0.01f, seconds);
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / seconds);
                // Equal-power curves: no dip in loudness halfway through the cross-fade.
                from.volume = fromStart * Mathf.Cos(k * Mathf.PI * 0.5f);
                to.volume = targetVol * Mathf.Sin(k * Mathf.PI * 0.5f);
                yield return null;
            }
            from.Stop();
            from.volume = 0f;
            to.volume = targetVol;
            musicFade = null;
        }

        private AudioClip GetMusic(MusicId id, out float volume)
        {
            volume = 0.5f;
            if (library != null && library.TryGetMusic(id, out var libClip, out volume)) return libClip;
            if (!musicCache.TryGetValue(id, out var clip))
            {
                clip = ProceduralAudio.CreateMusic(id);
                musicCache[id] = clip;
            }
            return clip;
        }
    }
}
