using System.Collections;
using UnityEngine;
using Voss.Core;
using Voss.Player;
using Voss.UI;

namespace Voss.Narrative
{
    /// <summary>
    /// ESC (or the touch PAUSE button) pause menu for gameplay scenes: Resume / Restart Experiment / Main Menu.
    /// Restart goes through GameManager so every system resets from one place.
    /// </summary>
    public class GameRestartController : MonoBehaviour
    {
        private PlayerInteractor player;
        private int modalClosedFrame = -1;
        private bool opening;
        private bool modalOpenLastFrame;

        private void Start()
        {
            player = FindFirstObjectByType<PlayerInteractor>();
        }

        private void Update()
        {
            var ui = UIManager.Instance;
            var gm = GameManager.Instance;
            if (ui == null || gm == null) return;

            // Remember frames in which ESC was used for something else, so one press does one thing.
            // A Back press that just closed a panel (in UIManager, earlier or later this same frame)
            // must not also reopen the pause menu: ignore it if a panel was open at the end of last frame.
            if (ui.IsModalOpen || modalOpenLastFrame) { modalClosedFrame = Time.frameCount; return; }
            if (player != null && player.Inspection != null)
            {
                if (player.Inspection.IsInspecting) { modalClosedFrame = Time.frameCount; return; }
                if (player.Inspection.LastEndFrame == Time.frameCount) return;
            }
            if (modalClosedFrame == Time.frameCount) return;
            if (opening || gm.Transitions.IsTransitioning) return;
            if (!VossInput.BackPressed() && !VossInput.PausePressed()) return;

            StartCoroutine(OpenNextFrame());
        }

        private void LateUpdate()
        {
            var ui = UIManager.Instance;
            modalOpenLastFrame = ui != null && ui.IsModalOpen;
        }

        private IEnumerator OpenNextFrame()
        {
            opening = true;
            yield return null; // avoid the same ESC press being consumed by UIManager as "close"
            var ui = UIManager.Instance;
            var gm = GameManager.Instance;
            if (ui != null && gm != null && !ui.IsModalOpen)
            {
                ui.Choice.Open("PAUSED", "", new[] { "RESUME", "RESTART EXPERIMENT", "RETURN TO MAIN MENU" }, i =>
                {
                    ui.Choice.Close();
                    if (i == 1) gm.RestartExperiment();
                    else if (i == 2) gm.ReturnToMainMenu();
                }, true, null, new Color(0f, 0f, 0f, 0.7f));
            }
            opening = false;
        }

        public void Restart() => GameManager.Instance?.RestartExperiment();
        public void ReturnToMenu() => GameManager.Instance?.ReturnToMainMenu();
    }
}
