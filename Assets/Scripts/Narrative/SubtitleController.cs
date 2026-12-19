using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Voss.Core;
using Voss.UI;

namespace Voss.Narrative
{
    /// <summary>
    /// Queues subtitle lines and forwards them to the UI. A line may carry its recorded voice: the
    /// voice starts in the same frame the text appears and the text stays up until the voice has
    /// finished, so what is heard and what is read are always the same line at the same time.
    /// Lines play strictly one after another, so two voices never overlap: a new one starts only
    /// when the previous one has finished (and any voice played outside the queue has ended).
    /// One source's lines can be held where they are (<see cref="Suspend"/>: the tape recorder when the
    /// player walks out of earshot) and continued later from the very same word (<see cref="Resume"/>).
    /// </summary>
    public class SubtitleController : MonoBehaviour
    {
        /// <summary>How long a voiced subtitle lingers after the last word.</summary>
        public const float VoiceTail = 0.3f;

        private struct Line
        {
            public string Text;
            public float Duration;
            public AudioClip Voice;
            public Transform Emitter;
            /// <summary>A held line taken up again: seconds it had already been on screen.</summary>
            public float Elapsed;
            /// <summary>A held line taken up again: where its voice stopped (-1: its voice had already finished).</summary>
            public int VoiceSample;
        }

        private readonly Queue<Line> queue = new Queue<Line>();
        /// <summary>Held sources and their lines, in order (the interrupted one first).</summary>
        private readonly Dictionary<Transform, List<Line>> held = new Dictionary<Transform, List<Line>>();
        private bool suspendCurrent;
        private Coroutine runner;
        private string showing;
        private Transform showingEmitter;
        private bool showingVoiced;
        private bool cancelCurrent;

        public bool IsBusy => runner != null;

        /// <summary>
        /// Shows a line for at least <paramref name="duration"/> seconds, or for as long as its voice
        /// lasts. Returns the time it will be on screen (not counting any lines queued before it).
        /// The same line already showing or waiting is not queued twice.
        /// </summary>
        public float Show(string text, float duration = 3.5f, AudioClip voice = null, Transform emitter = null)
        {
            if (string.IsNullOrEmpty(text)) return 0f;
            float onScreen = OnScreen(duration, voice);
            if (text == showing) return onScreen;
            foreach (var l in queue) if (l.Text == text) return onScreen;
            var line = new Line { Text = text, Duration = duration, Voice = voice, Emitter = emitter };
            if (emitter != null && held.TryGetValue(emitter, out var waiting))
            {
                foreach (var l in waiting) if (l.Text == text) return onScreen;
                waiting.Add(line);
                return onScreen;
            }
            queue.Enqueue(line);
            if (runner == null) runner = StartCoroutine(Run());
            return onScreen;
        }

        public static float OnScreen(float duration, AudioClip voice) =>
            voice != null ? Mathf.Max(duration, voice.length + VoiceTail) : duration;

        /// <summary>
        /// Withdraws everything one source still has to say (the tape recorder when the player walks
        /// away): its waiting lines are dropped, and if it is speaking now its voice fades out and its
        /// subtitle goes. Other lines keep their place.
        /// </summary>
        public void Cancel(Transform emitter)
        {
            if (emitter == null) return;
            held.Remove(emitter);
            if (queue.Count > 0)
            {
                var keep = new List<Line>(queue);
                queue.Clear();
                foreach (var l in keep) if (l.Emitter != emitter) queue.Enqueue(l);
            }
            if (showing != null && showingEmitter == emitter) cancelCurrent = true;
        }

        /// <summary>
        /// Holds everything one source has to say, exactly where it is: if it is speaking now, its voice
        /// stops at once and its subtitle goes, the point reached is remembered, and its waiting lines step
        /// aside. Other sources' lines carry on meanwhile. Nothing is lost: <see cref="Resume"/> continues.
        /// </summary>
        public void Suspend(Transform emitter)
        {
            if (emitter == null || held.ContainsKey(emitter)) return;
            var waiting = new List<Line>();
            held[emitter] = waiting;
            if (queue.Count > 0)
            {
                var keep = new List<Line>(queue);
                queue.Clear();
                foreach (var l in keep)
                {
                    if (l.Emitter == emitter) waiting.Add(l);
                    else queue.Enqueue(l);
                }
            }
            // The line on screen is filed (at the head of the held lines) by the runner, which knows its timing.
            if (showing != null && showingEmitter == emitter) suspendCurrent = true;
        }

        /// <summary>
        /// Continues a held source: the interrupted line goes on from the word where it stopped, then its
        /// other lines, ahead of anything else waiting (but never over a voice still sounding).
        /// </summary>
        public void Resume(Transform emitter)
        {
            if (emitter == null || !held.TryGetValue(emitter, out var waiting)) return;
            held.Remove(emitter);
            // Held and released before the runner noticed: the line simply never stopped.
            if (suspendCurrent && showing != null && showingEmitter == emitter) suspendCurrent = false;
            if (waiting.Count == 0) return;
            var rest = new List<Line>(queue);
            queue.Clear();
            foreach (var l in waiting) queue.Enqueue(l);
            foreach (var l in rest) queue.Enqueue(l);
            if (runner == null) runner = StartCoroutine(Run());
        }

        /// <summary>True while this source is held (see <see cref="Suspend"/>).</summary>
        public bool IsSuspended(Transform emitter) => emitter != null && held.ContainsKey(emitter);

        /// <summary>True while a voiced line is showing or waiting its turn (held lines are not waiting).</summary>
        public bool HasVoicedLines
        {
            get
            {
                if (showing != null && showingVoiced) return true;
                foreach (var l in queue) if (l.Voice != null) return true;
                return false;
            }
        }

        /// <summary>True while this source has a line showing or waiting.</summary>
        public bool HasLinesFrom(Transform emitter)
        {
            if (emitter == null) return false;
            if (showing != null && showingEmitter == emitter) return true;
            foreach (var l in queue) if (l.Emitter == emitter) return true;
            return held.TryGetValue(emitter, out var waiting) && waiting.Count > 0;
        }

        /// <summary>Plays lines back to back. Returns a coroutine the caller can yield on.</summary>
        public Coroutine ShowSequence(IList<string> lines, float secondsPerLine = 3.5f, float gap = 0.4f)
        {
            return StartCoroutine(SequenceRoutine(lines, secondsPerLine, gap));
        }

        private IEnumerator SequenceRoutine(IList<string> lines, float per, float gap)
        {
            foreach (var l in lines)
            {
                Show(l, per);
                yield return new WaitForSeconds(per + gap);
            }
        }

        public void Clear()
        {
            queue.Clear();
            held.Clear();
            suspendCurrent = false;
            if (runner != null) StopCoroutine(runner);
            runner = null;
            showing = null;
            showingEmitter = null;
            showingVoiced = false;
            cancelCurrent = false;
            GameManager.Instance?.Audio.StopVoice();
            UIManager.Instance?.SetSubtitle(string.Empty);
        }

        private IEnumerator Run()
        {
            while (queue.Count > 0)
            {
                var audio = GameManager.Instance != null ? GameManager.Instance.Audio : null;
                // One voice at a time: a voiced line waits (still in the queue, so it can be withdrawn)
                // for any voice still sounding - a story card, the final message - to finish first.
                while (queue.Count > 0 && queue.Peek().Voice != null && audio != null && audio.VoicePlaying) yield return null;
                if (queue.Count == 0) break;
                var line = queue.Dequeue();

                showing = line.Text;
                showingEmitter = line.Emitter;
                showingVoiced = line.Voice != null;
                cancelCurrent = false;
                suspendCurrent = false;
                float duration = line.Duration;
                bool voiced = false;
                if (line.Voice != null)
                {
                    duration = Mathf.Max(duration, line.Voice.length + VoiceTail);
                    // A line taken up again continues its recording from the sample where it stopped.
                    if (audio != null && line.VoiceSample >= 0)
                    {
                        audio.PlayVoice(line.Voice, line.Emitter, 1f, line.VoiceSample);
                        voiced = true;
                    }
                }
                UIManager.Instance?.SetSubtitle(line.Text);

                float t = line.Elapsed;
                for (; t < duration && !cancelCurrent && !suspendCurrent; t += Time.deltaTime) yield return null;
                if (suspendCurrent && t < duration)
                {
                    // Held: remember exactly how far it got (the recording's own position, if it is still
                    // sounding) and stop the voice at once - a few milliseconds' fade, which the resumed line
                    // plays again, so not a syllable is lost.
                    bool sounding = voiced && audio != null && audio.VoicePlaying && audio.CurrentVoice == line.Voice;
                    line.Elapsed = t;
                    line.VoiceSample = sounding ? audio.VoiceTimeSamples : -1;
                    if (sounding) audio.FadeOutVoice(0.05f);
                    if (line.Emitter != null && held.TryGetValue(line.Emitter, out var waiting)) waiting.Insert(0, line);
                }
                else if (cancelCurrent && line.Voice != null) audio?.FadeOutVoice(0.6f);

                UIManager.Instance?.SetSubtitle(string.Empty);
                showing = null;
                showingEmitter = null;
                showingVoiced = false;
                cancelCurrent = false;
                suspendCurrent = false;
                yield return new WaitForSeconds(0.15f);
            }
            runner = null;
        }

    }
}
