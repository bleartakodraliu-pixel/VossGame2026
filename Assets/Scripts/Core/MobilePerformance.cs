using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Voss.Core
{
    /// <summary>
    /// Mobile quality profile, added at start-up on phones and tablets only (desktop is untouched).
    /// It changes how the scenes are rendered, never what they contain:
    ///  - a runtime copy of the active URP asset (the project asset is never modified) with HDR and
    ///    MSAA off, shorter shadow distance, and a render scale that adapts to the frame time
    ///    (0.5-0.85: drops when the phone struggles, climbs back when it can);
    ///  - post-processing kept for the look (tone, colour, vignette, bloom) but without the
    ///    full-screen film grain and chromatic aberration passes, and with cheaper bloom;
    ///  - no anti-aliasing on cameras, half the dust particles, hard shadows instead of soft;
    ///  - unused assets released after every scene load and when the browser reports low memory.
    /// </summary>
    public class MobilePerformance : MonoBehaviour
    {
        private const float MinScale = 0.5f, MaxScale = 0.85f, StartScale = 0.75f;
        private UniversalRenderPipelineAsset urp;
        private RenderPipelineAsset original;
        private float window, frames;
        private float calmFor;

        private void Awake()
        {
            original = QualitySettings.renderPipeline;
            var source = (QualitySettings.renderPipeline ?? GraphicsSettings.defaultRenderPipeline) as UniversalRenderPipelineAsset;
            if (source != null)
            {
                urp = Instantiate(source);
                urp.name = source.name + " (Mobile)";
                urp.supportsHDR = false;
                urp.msaaSampleCount = 1;
                urp.renderScale = StartScale;
                urp.shadowDistance = Mathf.Min(urp.shadowDistance, 18f);
                urp.supportsCameraOpaqueTexture = false;
                urp.supportsCameraDepthTexture = false;
                QualitySettings.renderPipeline = urp;
            }
            QualitySettings.antiAliasing = 0;
            QualitySettings.shadows = UnityEngine.ShadowQuality.HardOnly;
            Application.lowMemory += OnLowMemory;
            SceneManager.sceneLoaded += OnSceneLoaded;
            DeviceProfile.ReleasePointerLock();
        }

        private void OnDestroy()
        {
            Application.lowMemory -= OnLowMemory;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            // Put the project's own asset back (matters in the editor, where the quality settings outlive Play).
            if (urp != null && QualitySettings.renderPipeline == urp) QualitySettings.renderPipeline = original;
            if (urp != null) Destroy(urp);
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            foreach (var root in scene.GetRootGameObjects()) Tune(root);
            StartCoroutine(ReleaseUnused());
        }

        private static void Tune(GameObject root)
        {
            foreach (var cam in root.GetComponentsInChildren<Camera>(true))
            {
                cam.allowMSAA = false;
                cam.allowHDR = false;
                var data = cam.GetUniversalAdditionalCameraData();
                if (data != null) data.antialiasing = AntialiasingMode.None;
            }
            foreach (var light in root.GetComponentsInChildren<Light>(true))
                if (light.shadows == LightShadows.Soft) light.shadows = LightShadows.Hard;
            foreach (var volume in root.GetComponentsInChildren<Volume>(true))
            {
                if (!volume.HasInstantiatedProfile() && volume.sharedProfile == null) continue;
                var profile = volume.profile; // a per-scene copy: the asset itself stays as designed
                if (profile.TryGet<FilmGrain>(out var grain)) grain.active = false;
                if (profile.TryGet<ChromaticAberration>(out var ca)) ca.active = false;
                if (profile.TryGet<Bloom>(out var bloom))
                {
                    bloom.highQualityFiltering.Override(false);
                    bloom.downscale.Override(BloomDownscaleMode.Quarter);
                    bloom.maxIterations.Override(4);
                }
            }
            foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                main.maxParticles = Mathf.Max(8, main.maxParticles / 2);
                var emission = ps.emission;
                emission.rateOverTimeMultiplier *= 0.5f;
            }
        }

        private static IEnumerator ReleaseUnused()
        {
            yield return null;
            yield return Resources.UnloadUnusedAssets();
            System.GC.Collect();
        }

        private void OnLowMemory() => StartCoroutine(ReleaseUnused());

        /// <summary>Adaptive resolution: averages the frame time over ~1.5 s and steps the render scale.</summary>
        private void Update()
        {
            if (urp == null) return;
            window += Time.unscaledDeltaTime;
            frames++;
            if (window < 1.5f) return;
            float avg = window / frames;
            window = frames = 0f;

            if (avg > 1f / 26f && urp.renderScale > MinScale + 0.001f)
            {
                urp.renderScale = Mathf.Max(MinScale, urp.renderScale - 0.1f);
                calmFor = 0f;
            }
            else if (avg < 1f / 50f)
            {
                calmFor += 1.5f;
                // Climb back slowly (every ~6 s of comfortable frames) so it does not oscillate.
                if (calmFor >= 6f && urp.renderScale < MaxScale - 0.001f)
                {
                    urp.renderScale = Mathf.Min(MaxScale, urp.renderScale + 0.05f);
                    calmFor = 0f;
                }
            }
            else calmFor = 0f;
        }

        public float RenderScale => urp != null ? urp.renderScale : 1f;
    }
}
