using System.Collections;
using UnityEngine;
using Voss.Audio;
using Voss.Core;
using Voss.UI;

namespace Voss.Narrative
{
    /// <summary>
    /// The opening of a new game, played over the black story card before the player gets control in
    /// the theatre: a short backstory (how the player came to be here), then a briefing page that says
    /// what the game asks of them. SPACE skips the story; the briefing waits for the player.
    /// </summary>
    public static class GameIntro
    {
        /// <summary>True until the intro has played; a new game from the main menu sets it again.</summary>
        public static bool Pending = true;

        public static readonly string[] Backstory =
        {
            "Twenty years ago, Edwin Voss - the greatest illusionist alive -\nstepped into a glass chamber in front of four hundred people.",
            "The lights went out for seven seconds.\nWhen they came back, the chamber was empty.\nHe was never seen again.",
            "You were in that audience.\nYou never stopped wondering how he did it.",
            "Last week a black envelope came for you.\nNo stamp. No sender. Only an address you knew too well.",
            "Tonight the doors of the abandoned Voss Theatre were unlocked.\nSomeone has been expecting you.",
        };

        public const string BriefingTitle = "THE VOSS EXPERIMENT";

        public static string BriefingBody =>
            "<color=#C79E52><b>YOUR GOAL</b></color>\n" +
            "Find out how Edwin Voss disappeared.\n\n" +
            "<color=#C79E52><b>WHAT TO DO</b></color>\n" +
            "1.  Something was left for you on the table in the theatre. Open it and read it carefully.\n" +
            "2.  Find the way into Voss's laboratory.\n" +
            "3.  The laboratory holds three tests - <b>PERCEPTION</b>, <b>REASON</b> and <b>MEMORY</b>. Solving one opens the next.\n" +
            "4.  Keep everything he gives you: letters, sealed envelopes, words, numbers. Nothing is given twice, and the last test asks what you remember.\n" +
            "5.  You have <b>" + GameState.MaxAttempts + " attempts</b> for the whole experiment. Every wrong answer costs one. Lose them all and the experiment starts over.\n\n" +
            "<color=#C79E52><b>CONTROLS</b></color>\n" +
            VossInput.Hint(
                "WASD  move     MOUSE  look     SHIFT  run     E  interact / read\nTAB  evidence and current objective     ESC  pause",
                "Left stick  move     Drag  look     USE  interact / read\nEVIDENCE  your clues and current objective     PAUSE  menu");

        public static string ContinueHint => VossInput.Hint("Press SPACE or ENTER to begin", "Tap SKIP to begin");

        /// <summary>Plays the backstory and the briefing. The story card must not already be open.</summary>
        public static IEnumerator Play()
        {
            Pending = false;
            var gm = GameManager.Instance;
            var ui = UIManager.Instance;
            if (ui == null) yield break;

            ui.Story.Open(StoryCards.SkipHint);
            while (gm != null && gm.Transitions.IsTransitioning) yield return null;
            yield return new WaitForSeconds(0.5f);

            bool skipped = false;
            yield return StoryCards.Play(Backstory, true, i => { if (i == 0) gm?.Audio.Play(SfxId.Applause, 0.5f); }, () => skipped = true);
            if (skipped) yield return null; // the skip key is not also the "begin" key

            // The briefing: fades in, then waits until the player is ready.
            gm?.Audio.Play(SfxId.Paper, 0.6f);
            for (float t = 0f; t < 0.6f; t += Time.deltaTime)
            {
                ui.Story.ShowBriefing(BriefingTitle, BriefingBody, ContinueHint, t / 0.6f);
                yield return null;
            }
            ui.Story.ShowBriefing(BriefingTitle, BriefingBody, ContinueHint, 1f);
            yield return new WaitForSeconds(0.4f);
            while (!VossInput.SkipPressed()) yield return null;

            gm?.Audio.Play(SfxId.Paper, 0.6f);
            yield return ui.FadeTo(1f, 0.5f);
            ui.Story.Close();
            yield return ui.FadeTo(0f, 1.2f);
        }
    }
}
