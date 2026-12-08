using UnityEngine;
using Voss.Audio;
using Voss.Core;
using Voss.Player;
using Voss.UI;

namespace Voss.Interaction
{
    /// <summary>
    /// A physical clue. Taking it registers evidence; the object stays visible afterwards. A clue with
    /// letter content (<see cref="ConfigureLetter"/>) is a sealed envelope: taking it opens the envelope
    /// on screen and shows the letter; afterwards it can be read again. Otherwise it is examined in 3D.
    /// </summary>
    public class EvidencePickup : MonoBehaviour, IInteractable
    {
        [SerializeField] private string evidenceId;
        [SerializeField] private string prompt = "Take card";
        [SerializeField] private string takenPrompt = "Examine card";
        [SerializeField] [TextArea] private string examineNote;
        [SerializeField] private bool hideAfterPickup;
        [SerializeField] private string letterContent;

        private bool taken;

        public void Configure(string id, string note)
        {
            evidenceId = id;
            examineNote = note;
        }

        /// <summary>Present this clue as a sealed envelope whose letter reads exactly <paramref name="content"/>.</summary>
        public void ConfigureLetter(string content, string takePrompt = "Open envelope", string readPrompt = "Read letter")
        {
            letterContent = content;
            prompt = takePrompt;
            takenPrompt = readPrompt;
        }

        public bool IsLetter => !string.IsNullOrEmpty(letterContent);

        public string GetInteractionPrompt() => taken ? takenPrompt : prompt;
        public bool CanInteract() => true;

        public void Interact(PlayerInteractor player)
        {
            var gm = GameManager.Instance;
            if (IsLetter)
            {
                bool first = !taken;
                taken = true;
                var ui = UIManager.Instance;
                if (first) { gm?.Evidence.Discover(evidenceId); gm?.Audio.Play(SfxId.Paper, 0.8f); }
                if (ui == null) return;
                // Subtitles wait until the letter is put away, so nothing is drawn over the paper.
                ui.Letter.OpenEnvelope(letterContent, () =>
                {
                    if (!string.IsNullOrEmpty(examineNote)) gm?.Subtitles.Show(examineNote, 3.5f);
                    if (first) gm?.Subtitles.Show("Added to evidence. " + VossInput.Hint("(TAB to review)", "(EVIDENCE to review)"), 2.5f);
                }, first);
                return;
            }
            if (!taken)
            {
                taken = true;
                gm?.Evidence.Discover(evidenceId);
                gm?.Audio.Play(SfxId.Paper, 0.8f);
                gm?.Subtitles.Show("Added to evidence. " + VossInput.Hint("(TAB to review)", "(EVIDENCE to review)"), 2.5f);
                if (hideAfterPickup) { gameObject.SetActive(false); return; }
            }
            player?.Inspection?.BeginInspection(transform, 1f, null, examineNote);
        }
    }
}
