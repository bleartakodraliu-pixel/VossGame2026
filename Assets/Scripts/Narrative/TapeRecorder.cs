using System.Collections;
using UnityEngine;
using Voss.Audio;
using Voss.Core;
using Voss.Interaction;
using Voss.Player;

namespace Voss.Narrative
{
    /// <summary>Reel-to-reel recorder: plays one of Voss's rehearsal tapes as subtitled voice lines.</summary>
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

        private bool playing;
        private bool played;

        public void Configure(Transform a, Transform b) { reelA = a; reelB = b; }

        public string GetInteractionPrompt() => playing ? string.Empty : (played ? "Play the tape again" : "Press play");
        public bool CanInteract() => !playing;

        public void Interact(PlayerInteractor player)
        {
            if (playing) return;
            StartCoroutine(PlayTape());
        }

        private IEnumerator PlayTape()
        {
            var gm = GameManager.Instance;
            playing = true;
            gm?.Audio.PlayAt(SfxId.TapeButton, transform.position, 1f);
            StartHiss(gm);
            yield return new WaitForSeconds(0.9f);
            foreach (var line in lines)
            {
                // The voice comes out of the machine; the subtitle stays up exactly as long as it speaks.
                float dur = Mathf.Clamp(1.4f + line.Length * 0.055f, 2.2f, 5.5f);
                float shown = gm != null ? gm.VossSays(line, dur, transform) : dur;
                yield return new WaitForSeconds(shown + 0.55f);
            }
            yield return new WaitForSeconds(0.4f);
            gm?.Audio.PlayAt(SfxId.TapeButton, transform.position, 1f);
            StopHiss();
            playing = false;
            played = true;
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
                hiss.spatialBlend = 1f;
                hiss.rolloffMode = AudioRolloffMode.Logarithmic;
                hiss.minDistance = 0.8f;
                hiss.maxDistance = 12f;
                hiss.dopplerLevel = 0f;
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
            float deg = 220f * Time.deltaTime;
            if (reelA != null) reelA.Rotate(0f, deg, 0f, Space.Self);
            if (reelB != null) reelB.Rotate(0f, deg * 1.3f, 0f, Space.Self);
        }
    }
}
