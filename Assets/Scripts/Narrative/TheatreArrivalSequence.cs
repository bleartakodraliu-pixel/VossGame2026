using System.Collections;
using UnityEngine;
using Voss.Audio;
using Voss.Core;
using Voss.Interaction;
using Voss.Player;
using Voss.UI;

namespace Voss.Narrative
{
    /// <summary>
    /// Scene 01b: the abandoned Voss Theatre. The lobby opens onto the house through an arch (older
    /// builds had padded doors here that swung open by themselves; they still work if assigned).
    /// Footsteps cross the dark stage although nobody is there. Inside, a single spotlight snaps on over a steel
    /// door in the back wall of the stage, which unlocks and swings open onto darkness. When the player
    /// walks in, Voss says "Welcome back. I've been waiting for you.", the lights die, and the laboratory begins.
    /// </summary>
    public class TheatreArrivalSequence : MonoBehaviour
    {
        [SerializeField] private Transform doorLeft;
        [SerializeField] private Transform doorRight;
        [SerializeField] private PlayerTriggerZone insideZone;
        [SerializeField] private PlayerTriggerZone stageDoorZone;
        [SerializeField] private Light stageDoorSpot;
        [SerializeField] private Transform footstepsAt;
        [SerializeField] private Transform stageDoorLeaf;
        [SerializeField] private FirstPersonController player;

        private bool spotOn;
        private bool entering;
        private bool doorOpen;

        public void Configure(Transform left, Transform right, PlayerTriggerZone inside, PlayerTriggerZone doorZone, Light spot,
            Transform steps, Transform stageDoor, FirstPersonController fps)
        {
            doorLeft = left;
            doorRight = right;
            insideZone = inside;
            stageDoorZone = doorZone;
            stageDoorSpot = spot;
            footstepsAt = steps;
            stageDoorLeaf = stageDoor;
            player = fps;
        }

        private void Start()
        {
            var gm = GameManager.Instance;
            var ui = UIManager.Instance;
            if (ui != null) { ui.EvidenceEnabled = false; ui.SetCursorFree(false); }
            gm?.State.SetStage(GameStage.Introduction);
            gm?.Audio.PlayMusic(MusicId.Drone, 4f);
            if (stageDoorSpot != null) stageDoorSpot.enabled = false;
            if (insideZone != null) insideZone.OnPlayerEnter.AddListener(OnInside);
            if (stageDoorZone != null) { stageDoorZone.Once = false; stageDoorZone.OnPlayerEnter.AddListener(OnStageDoor); }
            StartCoroutine(DoorsOpen());
        }

        private IEnumerator DoorsOpen()
        {
            var gm = GameManager.Instance;
            yield return new WaitForSeconds(2.5f);
            if (doorLeft == null && doorRight == null)
            {
                // An open arch: the house is simply there. A floorboard answers the player, then the steps.
                gm?.Audio.PlayAt(SfxId.Creak, transform.position + new Vector3(-3f, 1f, -12f), 0.6f);
                yield return new WaitForSeconds(3.2f);
                yield return Footsteps(gm);
                yield break;
            }
            if (doorLeft != null) gm?.Audio.PlayAt(SfxId.Creak, doorLeft.position + Vector3.up, 1f);
            Quaternion l0 = doorLeft != null ? doorLeft.localRotation : Quaternion.identity;
            Quaternion r0 = doorRight != null ? doorRight.localRotation : Quaternion.identity;
            for (float t = 0f; t < 4.5f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 4.5f);
                if (doorLeft != null) doorLeft.localRotation = l0 * Quaternion.Euler(0f, -100f * k, 0f);
                if (doorRight != null) doorRight.localRotation = r0 * Quaternion.Euler(0f, 100f * k, 0f);
                yield return null;
            }
            yield return new WaitForSeconds(1.2f);
            yield return Footsteps(gm);
        }

        /// <summary>Somebody walks across the stage. Nobody is there.</summary>
        private IEnumerator Footsteps(GameManager gm)
        {
            if (footstepsAt == null) yield break;
            gm?.Audio.PlayAt(SfxId.DistantSteps, footstepsAt.position, 1f);
            yield return new WaitForSeconds(3.5f);
            gm?.Audio.PlayAt(SfxId.DistantSteps, footstepsAt.position + Vector3.right * 4f, 1f);
        }

        private void OnInside()
        {
            if (spotOn) return;
            spotOn = true;
            StartCoroutine(SpotOn());
        }

        private IEnumerator SpotOn()
        {
            var gm = GameManager.Instance;
            yield return new WaitForSeconds(1.2f);
            if (stageDoorSpot == null) yield break;
            gm?.Audio.PlayAt(SfxId.DoorLock, stageDoorSpot.transform.position, 1f);
            for (int i = 0; i < 4; i++)
            {
                stageDoorSpot.enabled = i % 2 == 0;
                yield return new WaitForSeconds(Random.Range(0.05f, 0.15f));
            }
            stageDoorSpot.enabled = true;

            // The lock lets go and the door swings out by itself.
            yield return new WaitForSeconds(1.6f);
            gm?.Audio.PlayAt(SfxId.MetalMechanism, stageDoorSpot.transform.position, 0.9f);
            yield return new WaitForSeconds(0.5f);
            if (stageDoorLeaf == null) yield break;
            gm?.Audio.PlayAt(SfxId.DoorOpen, stageDoorLeaf.position, 1f);
            Quaternion closed = stageDoorLeaf.localRotation;
            for (float t = 0f; t < 2.4f; t += Time.deltaTime)
            {
                stageDoorLeaf.localRotation = closed * Quaternion.Euler(0f, 100f * Mathf.SmoothStep(0f, 1f, t / 2.4f), 0f);
                yield return null;
            }
            stageDoorLeaf.localRotation = closed * Quaternion.Euler(0f, 100f, 0f);
            doorOpen = true;
        }

        private void OnStageDoor()
        {
            if (entering || !doorOpen) return;
            entering = true;
            StartCoroutine(GoDown());
        }

        private IEnumerator GoDown()
        {
            var gm = GameManager.Instance;
            var ui = UIManager.Instance;
            if (player == null) player = FindAnyObjectByType<FirstPersonController>();
            if (player != null) player.SetControlLocked(true);

            gm?.Audio.PlayAt(SfxId.DoorSlam, stageDoorSpot != null ? stageDoorSpot.transform.position : Vector3.zero, 0.5f);
            bool spoke = false, dark = false;
            Vector3 start = player != null ? player.transform.position : Vector3.zero;
            Vector3 target = stageDoorLeaf != null ? stageDoorLeaf.parent.TransformPoint(new Vector3(0f, 0f, 0.15f)) : start;
            target.y = start.y;
            float stepTimer = 0f;
            for (float t = 0f; t < 4f; t += Time.deltaTime)
            {
                // A slow, drawn-in walk toward the dark doorway.
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 3.4f));
                if (player != null) player.Teleport(Vector3.Lerp(start, target, k), player.transform.eulerAngles.y);
                stepTimer -= Time.deltaTime;
                if (stepTimer <= 0f && t < 3.4f) { stepTimer = 0.6f; gm?.Audio.Play(SfxId.Footstep, 0.5f); }
                if (!spoke && t > 0.6f) { spoke = true; gm?.VossSays("Welcome back. I've been waiting for you.", 3.6f); }
                if (!dark && t > 2.6f)
                {
                    dark = true;
                    gm?.Audio.Play(SfxId.PowerDown, 0.8f);
                    if (stageDoorSpot != null) stageDoorSpot.enabled = false;
                    if (ui != null) ui.FadeTo(1f, 0.6f);
                }
                yield return null;
            }
            yield return new WaitForSeconds(0.8f);
            gm?.Audio.StopMusic(1f);
            gm?.Transitions.LoadScene(SceneNames.Laboratory, 1.2f);
        }
    }
}
