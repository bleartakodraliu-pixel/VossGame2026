using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Voss.Audio
{
    /// <summary>
    /// Central audio service. Each sound comes from, in order: an optional AudioLibrary asset, the
    /// rendered score and soundscape in Resources/Audio (Music/&lt;MusicId&gt;, Sfx/&lt;SfxId&gt;/ with one
    /// or more variants), or a procedural placeholder. Music is cross-faded; silence is a deliberate
    /// state. Voss's voice has its own channel, and while he speaks the music and the room tone
    /// step back so every word is heard.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        private const string LibraryResourcePath = "VossAudioLibrary";
        private const string MusicFolder = "Audio/Music/";
        private const string SfxFolder = "Audio/Sfx/";
        private const int SfxVoices = 6;

        /// <summary>Playback level of each rendered cue (the files are mastered alike; this is the mix).</summary>
        private static readonly Dictionary<MusicId, float> MusicLevels = new Dictionary<MusicId, float>
        {
            { MusicId.Menu, 0.55f }, { MusicId.Drone, 0.5f }, { MusicId.Laboratory, 0.42f },
            { MusicId.Tension, 0.45f }, { MusicId.Resolve, 0.55f }, { MusicId.Ending, 0.55f },
        };

        private AudioLibrary library;
        private readonly Dictionary<SfxId, AudioClip[]> sfxCache = new Dictionary<SfxId, AudioClip[]>();
        private readonly Dictionary<SfxId, int> lastVariant = new Dictionary<SfxId, int>();
        private readonly Dictionary<MusicId, AudioClip> musicCache = new Dictionary<MusicId, AudioClip>();
        private readonly List<AudioSource> sfxSources = new List<AudioSource>();
        private AudioSource musicA;
        private AudioSource musicB;
        private float levelA;
        private float levelB;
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
            CreateVoiceSources();
        }

        private AudioSource CreateMusicSource()
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = true;
            s.spatialBlend = 0f;
            s.volume = 0f;
            s.priority = 32;
            return s;
        }

        private void Update()
        {
            UpdateDucking();
            musicA.volume = levelA * MusicDuck;
            musicB.volume = levelB * MusicDuck;
            if (voiceEmitter != null && voice3D.isPlaying) voice3D.transform.position = voiceEmitter.position;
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
            // A whisper over Voss's voice would sound like a second voice talking: it waits its turn.
            if (id == SfxId.Whisper && VoicePlaying)
            {
                StartCoroutine(PlayAfterVoice(id, position, volumeScale));
                return;
            }
            var clip = GetSfx(id, out float vol);
            if (clip == null) return;
            var src = GetFreePositionalSource();
            src.transform.position = position;
            src.pitch = Random.Range(0.96f, 1.04f);
            src.clip = clip;
            src.volume = vol * volumeScale;
            src.Play();
        }

        private IEnumerator PlayAfterVoice(SfxId id, Vector3 position, float volumeScale)
        {
            while (VoicePlaying) yield return null;
            yield return new WaitForSeconds(Random.Range(0.8f, 2f));
            if (!VoicePlaying) PlayAt(id, position, volumeScale);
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
            if (!sfxCache.TryGetValue(id, out var clips))
            {
                // Rendered variants first; the procedural placeholder only if there are none.
                clips = Resources.LoadAll<AudioClip>(SfxFolder + id);
                if (clips == null || clips.Length == 0) clips = new[] { ProceduralAudio.CreateSfx(id) };
                else System.Array.Sort(clips, (a, b) => string.CompareOrdinal(a.name, b.name));
                sfxCache[id] = clips;
            }
            return PickVariant(id, clips);
        }

        /// <summary>A random variant, never the same one twice in a row: the house breathes rather than repeats.</summary>
        private AudioClip PickVariant(SfxId id, AudioClip[] clips)
        {
            if (clips.Length == 1) return clips[0];
            int i;
            if (lastVariant.TryGetValue(id, out int last))
            {
                i = Random.Range(0, clips.Length - 1);
                if (i >= last) i++;
            }
            else i = Random.Range(0, clips.Length);
            lastVariant[id] = i;
            return clips[i];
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

        // -------------------------------------------------------------- voice

        /// <summary>A voice coming from an object (the tape recorder) is at full level within this distance...</summary>
        public const float RadioFullVolumeRadius = 2.5f;
        /// <summary>...fades out gradually with distance, and is silent from here on.</summary>
        public const float RadioSilentRadius = 10f;

        private AudioSource voice2D;
        private AudioSource voice3D;
        private Transform voiceEmitter;
        private Coroutine voiceFade;

        /// <summary>True while one of Voss's recorded lines is playing.</summary>
        public bool VoicePlaying => (voice2D != null && voice2D.isPlaying) || (voice3D != null && voice3D.isPlaying);

        /// <summary>The recording playing now, or null.</summary>
        public AudioClip CurrentVoice =>
            voice2D != null && voice2D.isPlaying ? voice2D.clip : voice3D != null && voice3D.isPlaying ? voice3D.clip : null;

        /// <summary>Where the line playing now has got to, in samples of its clip; -1 if no line is playing.</summary>
        public int VoiceTimeSamples =>
            voice2D != null && voice2D.isPlaying ? voice2D.timeSamples : voice3D != null && voice3D.isPlaying ? voice3D.timeSamples : -1;

        private void CreateVoiceSources()
        {
            voice2D = gameObject.AddComponent<AudioSource>();
            voice2D.playOnAwake = false;
            voice2D.spatialBlend = 0f;
            voice2D.priority = 0;   // never stolen

            var go = new GameObject("VossVoice3D");
            go.transform.SetParent(transform, false);
            voice3D = go.AddComponent<AudioSource>();
            voice3D.playOnAwake = false;
            voice3D.priority = 0;
            ApplyRadioRolloff(voice3D);
            voice3D.spread = 40f;
        }

        /// <summary>
        /// A sound that belongs to an object in a room (the radio, its tape hiss): fully placed in the
        /// world, clear up close, gradually quieter with distance and silent beyond RadioSilentRadius,
        /// so it cannot be heard from the next room.
        /// </summary>
        public static void ApplyRadioRolloff(AudioSource source)
        {
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Custom;
            source.minDistance = 1f;
            source.maxDistance = RadioSilentRadius;
            float full = RadioFullVolumeRadius / RadioSilentRadius;
            var curve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(full, 1f, 0f, 0f));
            // A smooth (ease-in-out) fall from full level to nothing.
            for (int i = 1; i <= 8; i++)
            {
                float k = i / 8f;
                curve.AddKey(Mathf.Lerp(full, 1f, k), 1f - Mathf.SmoothStep(0f, 1f, k));
            }
            for (int i = 0; i < curve.length; i++) curve.SmoothTangents(i, 0f);
            source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, curve);
        }

        /// <summary>
        /// Plays one recorded line, cutting off any line still playing (subtitles never overlap, so
        /// neither do voices). With an emitter the voice comes from that object, otherwise from the
        /// laboratory's speakers everywhere at once. <paramref name="startSample"/> continues a line from
        /// the point where it was paused (see <see cref="VoiceTimeSamples"/>). Returns the clip's length in seconds.
        /// </summary>
        public float PlayVoice(AudioClip clip, Transform emitter = null, float volume = 1f, int startSample = 0)
        {
            if (clip == null) return 0f;
            // Callers wait for the voice to be free (SubtitleController, GameManager.WaitForVoiceFree);
            // should one not, the old line is cut rather than two voices sounding at once.
            if (VoicePlaying && Application.isEditor) Debug.LogWarning("[Voss] A voice line started before the previous one finished: " + clip.name);
            StopVoice();
            voiceEmitter = emitter;
            var src = emitter != null ? voice3D : voice2D;
            if (emitter != null) voice3D.transform.position = emitter.position;
            src.clip = clip;
            src.volume = volume;
            src.Play();
            if (startSample > 0) src.timeSamples = Mathf.Clamp(startSample, 0, Mathf.Max(0, clip.samples - 1));
            duck = Mathf.Min(duck, 0.98f);   // start stepping back at once, not a frame late
            return clip.length;
        }

        public void StopVoice()
        {
            if (voiceFade != null) { StopCoroutine(voiceFade); voiceFade = null; }
            if (voice2D != null) voice2D.Stop();
            if (voice3D != null) voice3D.Stop();
            voiceEmitter = null;
        }

        /// <summary>Fades the line playing now out and stops it (still "playing" until it is silent).</summary>
        public void FadeOutVoice(float seconds)
        {
            if (!VoicePlaying) return;
            if (voiceFade != null) StopCoroutine(voiceFade);
            voiceFade = StartCoroutine(VoiceFadeRoutine(voice2D.isPlaying ? voice2D : voice3D, Mathf.Max(0.05f, seconds)));
        }

        private IEnumerator VoiceFadeRoutine(AudioSource src, float seconds)
        {
            float start = src.volume;
            for (float t = 0f; t < seconds && src.isPlaying; t += Time.unscaledDeltaTime)
            {
                src.volume = start * (1f - t / seconds);
                yield return null;
            }
            src.Stop();
            src.volume = start;
            voiceEmitter = null;
            voiceFade = null;
        }

        // ------------------------------------------------------------ ducking

        private const float DuckDownSeconds = 0.35f;
        private const float DuckUpSeconds = 1.4f;
        private const float MusicDuckLevel = 0.45f;
        private const float AmbienceDuckLevel = 0.65f;
        private float duck = 1f; // 1 = nobody speaking, 0 = fully ducked

        /// <summary>Multiplier for music while Voss speaks (smoothed).</summary>
        public float MusicDuck => Mathf.Lerp(MusicDuckLevel, 1f, duck);

        /// <summary>Multiplier for room tones and positional loops while Voss speaks (smoothed).</summary>
        public float AmbienceDuck => Mathf.Lerp(AmbienceDuckLevel, 1f, duck);

        private void UpdateDucking()
        {
            float target = VoicePlaying ? 0f : 1f;
            float seconds = target < duck ? DuckDownSeconds : DuckUpSeconds;
            duck = Mathf.MoveTowards(duck, target, Time.unscaledDeltaTime / seconds);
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
            var to = musicOnA ? musicB : musicA;
            float fromStart = musicOnA ? levelA : levelB;
            musicOnA = !musicOnA;

            float targetVol = 0f;
            if (id != MusicId.None)
            {
                var clip = GetMusic(id, out targetVol);
                if (clip != null)
                {
                    to.clip = clip;
                    SetLevel(to, 0f);
                    to.Play();
                }
                else targetVol = 0f;
            }
            var from = to == musicA ? musicB : musicA;

            float t = 0f;
            seconds = Mathf.Max(0.01f, seconds);
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / seconds);
                // Equal-power curves: no dip in loudness halfway through the cross-fade.
                SetLevel(from, fromStart * Mathf.Cos(k * Mathf.PI * 0.5f));
                SetLevel(to, targetVol * Mathf.Sin(k * Mathf.PI * 0.5f));
                yield return null;
            }
            from.Stop();
            SetLevel(from, 0f);
            SetLevel(to, targetVol);
            musicFade = null;
        }

        private void SetLevel(AudioSource source, float level)
        {
            if (source == musicA) levelA = level; else levelB = level;
            source.volume = level * MusicDuck;
        }

        private AudioClip GetMusic(MusicId id, out float volume)
        {
            volume = 0.5f;
            if (library != null && library.TryGetMusic(id, out var libClip, out volume)) return libClip;
            if (!musicCache.TryGetValue(id, out var clip))
            {
                clip = Resources.Load<AudioClip>(MusicFolder + id);
                if (clip == null) clip = ProceduralAudio.CreateMusic(id);
                musicCache[id] = clip;
            }
            if (clip != null && MusicLevels.TryGetValue(id, out float level) && clip.name == id.ToString()) volume = level;
            return clip;
        }
    }
}
