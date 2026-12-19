using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Voss.Atmosphere;
using Voss.Audio;
using Voss.Core;
using Voss.Interaction;
using Voss.Player;

namespace Voss.Narrative
{
    /// <summary>
    /// Reel-to-reel recorder: plays one of Voss's rehearsal tapes as voiced, subtitled lines. Its sound
    /// belongs to the room it stands in: clear beside the desk, gradually quieter further away, silent
    /// beyond <see cref="AudioManager.RadioSilentRadius"/>. A player who walks out of that radius (or out
    /// of the room) pauses the tape on the spot - voice, subtitle, hiss and reels all stop where they are.
    /// Back within earshot, it carries on by itself from that very word, so the whole tape is heard from
    /// beginning to end without pressing play again.
    /// </summary>
    public class TapeRecorder : MonoBehaviour, IInteractable
    {
        [SerializeField] private Transform reelA;
        [SerializeField] private Transform reelB;
        [SerializeField] [TextArea] private string[] lines =
        {
            "Session forty-one.",
            "Ask them what they saw, and they describe it perfectly.",
            "Ask them what they heard, and they describe it perfectly.",
            "Nobody remembers what they were not shown.",
            "Do you remember where you were sitting? I do."
        };
        [Tooltip("Coming back, the tape resumes this far (m) inside its hearing radius, so it cannot stutter at the edge.")]
        [SerializeField] private float resumeMargin = 0.3f;

        private bool playing;
        private bool paused;
        private bool played;
        private bool hasRoom;
        private Bounds room;
        private AudioListener listener;

        public bool IsPlaying => playing;
        /// <summary>True while the player is out of earshot and the tape waits for them.</summary>
        public bool IsPaused => paused;
        public IReadOnlyList<string> Lines => lines;

        public void Configure(Transform a, Transform b) { reelA = a; reelB = b; }

        public string GetInteractionPrompt() => playing ? string.Empty : (played ? "Play the tape again" : "Press play");
        public bool CanInteract() => !playing;

        private void Start()
        {
            // The room the recorder stands in (the laboratory's areas, as ShadowZones knows them).
            var zones = FindAnyObjectByType<ShadowZones>();
            hasRoom = zones != null && zones.TryGetArea(transform.position, out room);
        }

        public void Interact(PlayerInteractor player)
        {
            if (playing) return;
            StartCoroutine(PlayTape());
        }

        private IEnumerator PlayTape()
        {
            var gm = GameManager.Instance;
            playing = true;
            paused = false;
            gm?.Audio.PlayAt(SfxId.TapeButton, transform.position, 1f);
            StartHiss(gm);
            yield return TapeTime(0.9f);
            foreach (var line in lines)
            {
                while (paused) yield return null;
                // The voice comes out of the machine; the subtitle stays up exactly as long as it speaks,
                // and each line waits for the one before it (and for any other voice) to finish.
                float dur = Mathf.Clamp(1.4f + line.Length * 0.055f, 2.2f, 5.5f);
                if (gm != null)
                {
                    gm.VossSays(line, dur, transform);
                    // Said in full before the next: a pause in between only holds it, never shortens it.
                    while (gm.Subtitles.HasLinesFrom(transform)) yield return null;
                }
                else yield return TapeTime(dur);
                yield return TapeTime(0.55f);
            }
            yield return TapeTime(0.4f);
            gm?.Audio.PlayAt(SfxId.TapeButton, transform.position, 1f);
            StopHiss();
            playing = false;
            played = true;
        }

        /// <summary>Waits this long in tape time: the clock stands still while the tape is paused.</summary>
        private IEnumerator TapeTime(float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                yield return null;
                if (!paused) t += Time.deltaTime;
            }
        }

        /// <summary>Out of earshot: everything stops exactly where it is.</summary>
        private void PauseTape()
        {
            paused = true;
            GameManager.Instance?.Subtitles.Suspend(transform);
            if (hiss != null && hiss.isPlaying) hiss.Pause();
        }

        /// <summary>Back within earshot: on from the same word.</summary>
        private void ResumeTape()
        {
            paused = false;
            GameManager.Instance?.Subtitles.Resume(transform);
            if (hiss != null && hissTarget > 0f) hiss.UnPause();
        }

        /// <summary>Inside the box by at least <paramref name="margin"/> on every side.</summary>
        private static bool Inside(Bounds box, Vector3 p, float margin)
        {
            box.Expand(-2f * margin);
            return box.Contains(p);
        }

        /// <summary>Distance from the listener, or -1 if there is none.</summary>
        private float ListenerDistance(out Vector3 at)
        {
            if (listener == null || !listener.isActiveAndEnabled) listener = FindAnyObjectByType<AudioListener>();
            at = listener != null ? listener.transform.position : Vector3.zero;
            return listener != null ? Vector3.Distance(at, transform.position) : -1f;
        }

        private AudioSource hiss;
        private float hissTarget;

        /// <summary>The tape running: hiss and motor from the recorder itself, faded in and out.</summary>
        private void StartHiss(GameManager gm)
        {
            if (gm == null) return;
            if (hiss == null)
            {
                hiss = gameObject.AddComponent<AudioSource>();
                hiss.playOnAwake = false;
                hiss.loop = true;
                AudioManager.ApplyRadioRolloff(hiss);
            }
            hiss.clip = gm.Audio.GetClip(SfxId.TapeHiss, out float v);
            hissTarget = 0.5f * v;
            hiss.volume = 0f;
            hiss.Play();
        }

        private void StopHiss() => hissTarget = 0f;

        private void Update()
        {
            if (hiss != null && hiss.isPlaying)
            {
                hiss.volume = Mathf.MoveTowards(hiss.volume, hissTarget, Time.deltaTime * 0.8f);
                if (hissTarget <= 0f && hiss.volume <= 0f) hiss.Stop();
            }
            if (!playing) return;

            // Audible only within its radius (and its room): outside, the tape pauses at once; back
            // inside, it resumes by itself.
            float d = ListenerDistance(out var ear);
            if (!paused)
            {
                if (d >= 0f && (d > AudioManager.RadioSilentRadius || (hasRoom && !room.Contains(ear)))) PauseTape();
            }
            else if (d < 0f || (d < AudioManager.RadioSilentRadius - resumeMargin && (!hasRoom || Inside(room, ear, resumeMargin)))) ResumeTape();
            if (paused) return;

            float deg = 220f * Time.deltaTime;
            if (reelA != null) reelA.Rotate(0f, deg, 0f, Space.Self);
            if (reelB != null) reelB.Rotate(0f, deg * 1.3f, 0f, Space.Self);
        }

        private void OnDestroy()
        {
            if (playing) GameManager.Instance?.Subtitles.Cancel(transform);
        }
    }
}
