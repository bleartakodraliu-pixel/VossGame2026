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
        }

        private readonly Queue<Line> queue = new Queue<Line>();
        private Coroutine runner;
        private string showing;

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
            queue.Enqueue(new Line { Text = text, Duration = duration, Voice = voice, Emitter = emitter });
            if (runner == null) runner = StartCoroutine(Run());
            return onScreen;
        }

        public static float OnScreen(float duration, AudioClip voice) =>
            voice != null ? Mathf.Max(duration, voice.length + VoiceTail) : duration;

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
            if (runner != null) StopCoroutine(runner);
            runner = null;
            showing = null;
            GameManager.Instance?.Audio.StopVoice();
            UIManager.Instance?.SetSubtitle(string.Empty);
        }

        private IEnumerator Run()
        {
            while (queue.Count > 0)
            {
                var line = queue.Dequeue();
                showing = line.Text;
                float duration = line.Duration;
                if (line.Voice != null)
                {
                    var audio = GameManager.Instance != null ? GameManager.Instance.Audio : null;
                    if (audio != null) duration = Mathf.Max(duration, audio.PlayVoice(line.Voice, line.Emitter) + VoiceTail);
                }
                UIManager.Instance?.SetSubtitle(line.Text);
                yield return new WaitForSeconds(duration);
                UIManager.Instance?.SetSubtitle(string.Empty);
                showing = null;
                yield return new WaitForSeconds(0.15f);
            }
            runner = null;
        }
    }
}
