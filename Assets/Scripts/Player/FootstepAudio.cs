using System.Collections.Generic;
using UnityEngine;
using Voss.Audio;
using Voss.Core;

namespace Voss.Player
{
    /// <summary>
    /// The player's own footsteps, driven by distance actually travelled rather than a timer: one step
    /// per stride, so the cadence follows real speed (walking, sprinting, sliding along a wall) and
    /// stops the moment the player does. Steps are soft, low-passed and picked from several variants
    /// per surface (wood, stone, carpet, metal - read from the floor's material) with small pitch and
    /// level changes, so they never repeat mechanically. A smoothed gain eases the first step in and a
    /// lighter settling step closes a walk, so starting and stopping never sound abrupt.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FootstepAudio : MonoBehaviour
    {
        [SerializeField] private float walkStride = 0.78f;
        [SerializeField] private float sprintStride = 1.05f;
        [SerializeField] [Range(0f, 1f)] private float walkVolume = 0.22f;
        [SerializeField] [Range(0f, 1f)] private float sprintVolume = 0.3f;
        [SerializeField] private float minSpeed = 0.35f;

        private CharacterController controller;
        private FirstPersonController fps;
        private readonly AudioSource[] voices = new AudioSource[2];
        private int voice;
        private Vector3 lastPos;
        private const float SampleWindow = 0.05f;
        private float sampleTime;
        private float travelled;
        private float gain;
        private bool walking;
        private int lastVariant = -1;
        private readonly Dictionary<Collider, FootSurface> surfaceCache = new Dictionary<Collider, FootSurface>();

        public int StepsPlayed { get; private set; }
        public FootSurface LastSurface { get; private set; }

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            fps = GetComponent<FirstPersonController>();
            for (int i = 0; i < voices.Length; i++)
            {
                // Two voices, alternated: a new pitch never bends a step that is still ringing.
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f; // the listener's own feet
                s.loop = false;
                voices[i] = s;
            }
            lastPos = transform.position;
        }

        private void OnEnable() { lastPos = transform.position; travelled = 0f; gain = 0f; walking = false; sampleTime = 0f; }

        private void Update()
        {
            // Measured over short windows, not per frame: at very high frame rates the controller's
            // per-frame depenetration jitter (a millimetre back and forth) would otherwise add up to
            // "distance" and play steps while standing still. Over 50 ms that jitter cancels out.
            sampleTime += Time.deltaTime;
            if (sampleTime < SampleWindow) return;
            float dt = sampleTime;
            sampleTime = 0f;
            Vector3 pos = transform.position;
            Vector3 delta = pos - lastPos;
            lastPos = pos;
            delta.y = 0f;
            float dist = delta.magnitude;
            // Teleports (cinematics, scene placement) are not steps.
            if (dist > 1.5f) { travelled = 0f; return; }
            float speed = dt > 0f ? dist / dt : 0f;

            bool grounded = controller != null && controller.isGrounded;
            bool moving = grounded && speed > minSpeed && (fps == null || fps.IsMoving);
            bool sprint = fps != null && fps.IsSprinting;

            // Ease in quickly, out a little faster still.
            gain = Mathf.MoveTowards(gain, moving ? 1f : 0f, dt / (moving ? 0.3f : 0.15f));

            if (moving)
            {
                float stride = sprint ? sprintStride : walkStride;
                if (!walking)
                {
                    // The first step lands a little after moving off, not on the very first frame.
                    walking = true;
                    travelled = stride * 0.55f;
                }
                travelled += dist;
                if (travelled >= stride)
                {
                    travelled -= stride;
                    Step(sprint ? sprintVolume : walkVolume, sprint, Mathf.Lerp(0.55f, 1f, gain));
                }
            }
            else if (walking)
            {
                walking = false;
                // Settling onto both feet: a quieter last step, only if one was half-taken.
                float stride = sprint ? sprintStride : walkStride;
                if (grounded && travelled > stride * 0.4f) Step(walkVolume * 0.55f, false, 1f);
                travelled = 0f;
            }
        }

        private void Step(float volume, bool sprint, float ease)
        {
            var audio = GameManager.Instance != null ? GameManager.Instance.Audio : null;
            if (audio == null) return;
            LastSurface = DetectSurface();
            int count = audio.FootstepVariantCount;
            int v = Random.Range(0, count);
            if (v == lastVariant) v = (v + 1 + Random.Range(0, count - 1)) % count;
            lastVariant = v;
            var clip = audio.GetFootstep(LastSurface, v, out float libVolume);
            if (clip == null) return;

            var src = voices[voice];
            voice = (voice + 1) % voices.Length;
            src.pitch = Random.Range(0.93f, 1.06f) * (sprint ? 1.04f : 1f);
            src.PlayOneShot(clip, volume * libVolume * ease * Random.Range(0.82f, 1f));
            StepsPlayed++;
        }

        /// <summary>The floor's material decides the surface; cached per collider.</summary>
        private FootSurface DetectSurface()
        {
            if (!Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down, out var hit, 1.2f, ~0, QueryTriggerInteraction.Ignore))
                return FootSurface.Stone;
            var key = hit.collider;
            if (surfaceCache.TryGetValue(key, out var cached)) return cached;
            var r = hit.collider.GetComponent<Renderer>();
            var surface = Classify(r != null && r.sharedMaterial != null ? r.sharedMaterial.name : string.Empty);
            surfaceCache[key] = surface;
            return surface;
        }

        public static FootSurface Classify(string materialName)
        {
            string n = materialName.ToLowerInvariant();
            if (n.Contains("velvet") || n.Contains("rug") || n.Contains("carpet") || n.Contains("curtain") || n.Contains("fabric")) return FootSurface.Carpet;
            if (n.Contains("metal") || n.Contains("steel") || n.Contains("rust") || n.Contains("hazard")) return FootSurface.Metal;
            if (n.Contains("wood") || n.Contains("stage")) return FootSurface.Wood;
            return FootSurface.Stone; // concrete, marble, tile, wet floor
        }
    }
}
