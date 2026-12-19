using UnityEngine;
using Voss.Audio;
using Voss.Core;

namespace Voss.Atmosphere
{
    /// <summary>A positional loop (CRT static, a buzzing lamp) audible only within a few metres.</summary>
    public class LoopingSound : MonoBehaviour
    {
        [SerializeField] private SfxId sound = SfxId.Static;
        [SerializeField] [Range(0f, 1f)] private float volume = 0.5f;
        [SerializeField] private float maxDistance = 6f;

        public void Configure(SfxId sfx, float vol, float distance)
        {
            sound = sfx;
            volume = vol;
            maxDistance = distance;
        }

        private AudioSource source;
        private AudioManager audioService;
        private float target;
        private float level;

        private void Start()
        {
            var audio = GameManager.Instance != null ? GameManager.Instance.Audio : null;
            if (audio == null) return;
            audioService = audio;
            source = gameObject.AddComponent<AudioSource>();
            source.clip = audio.GetClip(sound, out float v);
            source.loop = true;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 0.5f;
            source.maxDistance = maxDistance;
            source.dopplerLevel = 0f;
            target = volume * v;
            source.volume = 0f; // faded in, never switched on
            source.time = Random.Range(0f, Mathf.Max(0f, source.clip.length - 0.1f));
            source.Play();
        }

        private void Update()
        {
            if (source == null) return;
            if (level < target) level = Mathf.MoveTowards(level, target, target * Time.deltaTime / 1.5f);
            source.volume = level * audioService.AmbienceDuck;
        }
    }
}
