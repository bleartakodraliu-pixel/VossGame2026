// Regression and verification checks for the environment, audio and UX refinement.
// Run from the menu (Voss > Tests > ...) or in batch mode:
//   Unity -batchmode -projectPath . -executeMethod Voss.EditorTools.VossRegressionTests.RunAll
// Results go to the console with the prefix [VossTest] and to $VOSS_VERIFY_OUT/voss_test_results.txt.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Voss.Atmosphere;
using Voss.Core;
using Voss.Interaction;
using Voss.Narrative;
using Voss.Player;
using Voss.Puzzles;
using Voss.UI;

namespace Voss.EditorTools
{
    public static class VossRegressionTests
    {
        private const string Scenes = "Assets/Scenes/";
        private static string Out => Environment.GetEnvironmentVariable("VOSS_VERIFY_OUT") ?? "/tmp";
        private static readonly StringBuilder report = new StringBuilder();
        private static int passed, failed;
        private static bool exitWhenDone;

        private static IEnumerator<float> routine;
        private static float nextAt;
        private static int lastFrame;
        private static double bootTime;

        private static void Log(string m) { Debug.Log("[VossTest] " + m); report.AppendLine(m); }
        private static void Check(bool ok, string what)
        {
            if (ok) passed++; else failed++;
            Log((ok ? "PASS " : "FAIL ") + what);
        }

        // ------------------------------------------------------------------ entry points

        /// <summary>Rebuilds every scene, runs the static checks, then the play-mode checks, then exits.</summary>
        public static void RunAll()
        {
            exitWhenDone = Application.isBatchMode;
            report.Clear(); passed = failed = 0;
            try
            {
                VossSceneBuilder.BuildAll();
                Log("PASS scenes rebuilt without exceptions");
                passed++;
                StaticChecks();
            }
            catch (Exception e) { Check(false, "static phase threw " + e); }
            StartPlay();
        }

        /// <summary>Static and play checks on the scenes as they are (no rebuild); exits in batch mode.</summary>
        public static void RunChecks()
        {
            exitWhenDone = Application.isBatchMode;
            report.Clear(); passed = failed = 0;
            try { StaticChecks(); }
            catch (Exception e) { Check(false, "static phase threw " + e); }
            StartPlay();
        }

        [MenuItem("Voss/Tests/Static Checks (no rebuild)")]
        public static void RunStaticOnly()
        {
            report.Clear(); passed = failed = 0;
            StaticChecks();
            WriteReport();
        }

        [MenuItem("Voss/Tests/Play Checks")]
        public static void RunPlayOnly()
        {
            report.Clear(); passed = failed = 0;
            StartPlay();
        }

        // ------------------------------------------------------------------ static checks

        private static void StaticChecks()
        {
            // Final theatre (the end of the game, in the laboratory scene).
            Open("02_VossLaboratory");
            var final = GameObject.Find("VossLaboratory/FinalExperiment");
            var chamber = final.transform.Find("GlassChamber");
            var seating = final.GetComponentInChildren<TheatreSeating>();
            Check(seating != null && seating.SeatCount >= 180, $"final theatre has >= 180 seats ({seating?.SeatCount})");
            Check(seating != null && seating.rowCount >= 10 && seating.seatsPerRow >= 18, "final theatre uses >= 10 rows x 18 seats");
            CheckFacing(seating, chamber.position, "final theatre");
            Check(SymmetricAboutAisle(seating, chamber.position), "final theatre seating is symmetric about the centre aisle");
            CheckNoOverlap(final.transform.Find("FinalQuestionTerminal"), seating, "final question terminal clear of seats");
            CheckAisleClear(seating, new Vector3(-16.6f, 1f, -2.5f), chamber.position, 0.45f, "centre aisle from hidden door to stage is clear");

            // Voss: the projection uses the canonical figure.
            var proj = chamber.Find("ProjectedVoss");
            var reference = new GameObject("RefVoss");
            VossFigure.Populate(reference.transform);
            var want = reference.GetComponentsInChildren<Renderer>(true).Select(r => r.name).OrderBy(n => n).ToArray();
            var got = proj.GetComponentsInChildren<Renderer>(true).Select(r => r.name).OrderBy(n => n).ToArray();
            UnityEngine.Object.DestroyImmediate(reference);
            Check(want.Length > 0 && want.SequenceEqual(got), $"projected Voss has the canonical figure's parts ({got.Length}/{want.Length})");

            // Mirror puzzle: the two left-wall figures are turned toward the mirror.
            foreach (var id in new[] { "Exhibit_AntiqueClock", "Exhibit_VossPortrait" })
            {
                var ex = FindDeep(GameObject.Find("VossLaboratory").transform, id);
                var prop = ex != null ? FindDeep(ex, "Object")?.Find("Prop") : null;
                Check(prop != null && Mathf.Abs(Mathf.DeltaAngle(prop.localEulerAngles.y, 115f)) < 0.5f, id + " prop turned toward the mirror (yaw 115)");
            }

            // Terminals: text inside the screen.
            int monitors = 0, inside = 0;
            var refresh = typeof(WorldText).GetMethod("Refresh", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            const string sample = "> VOSS EXPERIMENT TERMINAL\n> SUBJECT RECORD 7314 — MEMORY\n> ENTER THE CODE TO CONTINUE\n> _";
            foreach (var body in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                if (body.name != "ScreenBody") continue;
                foreach (Transform t in body.parent)
                {
                    var tm = t.GetComponent<TextMesh>();
                    if (tm == null) continue;
                    // Fill the screen with a long sample and let WorldText fit it as it would at runtime.
                    tm.text = sample;
                    var wt = t.GetComponent<WorldText>() ?? t.gameObject.AddComponent<WorldText>();
                    refresh?.Invoke(wt, null);
                    monitors++;
                    if (TextInside(t, body)) inside++; else Log("  text outside screen: " + Path(t));
                }
            }
            Check(monitors >= 4 && inside == monitors, $"terminal text sits inside its screen ({inside}/{monitors})");

            // Letters start as sealed envelopes.
            foreach (var n in new[] { "READEnvelope", "BACKWARDSEnvelope" })
            {
                var e = FindDeep(GameObject.Find("VossLaboratory").transform, n);
                var p = e != null ? e.GetComponent<EvidencePickup>() : null;
                Check(p != null && p.IsLetter && e.GetComponent<Collider>() != null, n + " is a sealed envelope with a collider and letter content");
            }

            // 03 theatre.
            Open("03_EmptyTheatre");
            var s3 = UnityEngine.Object.FindAnyObjectByType<TheatreSeating>();
            Check(s3 != null && s3.SeatCount >= 180, $"03 theatre has >= 180 seats ({s3?.SeatCount})");
            if (s3 != null) CheckFacing(s3, s3.transform.TransformPoint(s3.stageTarget), "03 theatre");
            Check(GameObject.Find("LabDoorBehind") == null, "03 theatre: elevator-like LabDoorBehind removed");

            // Introduction: no cabin; table and envelope remain.
            Open("VossIntroduction");
            Check(FindAnywhere("EnvelopeRoom") == null, "introduction: cabin (EnvelopeRoom) removed");
            Check(UnityEngine.Object.FindAnyObjectByType<EnvelopeInteraction>() != null, "introduction: envelope interaction still present");
            var labDoor = FindAnywhere("LabDoor");
            Check(labDoor != null && FindDeep(labDoor, "Bar") == null && FindDeep(labDoor, "Rail") == null, "introduction: lift-like cage bars beside the lab door removed");

            Open("00_MainMenu");
            var menuDoor = FindAnywhere("LabDoor");
            Check(menuDoor != null && FindDeep(menuDoor, "Bar") == null && FindDeep(menuDoor, "Rail") == null, "main menu: lift-like cage bars beside the lab door removed");

            // Arrival: no self-opening lift-style doors.
            Open("01b_TheatreArrival");
            Check(FindAnywhere("DoorLeaf") == null && FindAnywhere("HouseArch") != null, "arrival: sliding door leaves replaced by the house arch");

            AudioChecks();
        }

        /// <summary>
        /// The rendered score and soundscape are in place, and every line Voss says - from code, from the
        /// scenes' serialized fields - has a recording of exactly those words (Tools/Audio).
        /// </summary>
        private static void AudioChecks()
        {
            foreach (Voss.Audio.MusicId id in Enum.GetValues(typeof(Voss.Audio.MusicId)))
            {
                if (id == Voss.Audio.MusicId.None) continue;
                var clip = Resources.Load<AudioClip>("Audio/Music/" + id);
                Check(clip != null && clip.length > 8f, $"music '{id}' is rendered ({(clip != null ? clip.length.ToString("0") + " s" : "missing")})");
            }
            var rendered = new[]
            {
                Voss.Audio.SfxId.RoomTone, Voss.Audio.SfxId.LabTone, Voss.Audio.SfxId.MachineHum, Voss.Audio.SfxId.Static,
                Voss.Audio.SfxId.TapeHiss, Voss.Audio.SfxId.TapeButton, Voss.Audio.SfxId.Drip, Voss.Audio.SfxId.Creak,
                Voss.Audio.SfxId.Knock, Voss.Audio.SfxId.DistantSteps, Voss.Audio.SfxId.Whisper, Voss.Audio.SfxId.PipeGroan,
                Voss.Audio.SfxId.WindGust, Voss.Audio.SfxId.MusicBox, Voss.Audio.SfxId.Debris, Voss.Audio.SfxId.Applause,
                Voss.Audio.SfxId.Projector, Voss.Audio.SfxId.PowerDown, Voss.Audio.SfxId.DoorSlam,
            };
            var noClips = rendered.Where(id => Resources.LoadAll<AudioClip>("Audio/Sfx/" + id).Length == 0).ToList();
            Check(noClips.Count == 0, "every soundscape id has rendered variants" + (noClips.Count > 0 ? " (missing: " + string.Join(", ", noClips) + ")" : ""));

            var lines = new List<string>();
            lines.AddRange(FinalRevealController.VossDialogue);
            lines.Add(FinalRevealController.FinalMessage);
            lines.AddRange(TheatreEndingController.FinalDialogue);
            lines.Add(LaboratoryEntrance.WelcomeLine);
            lines.Add(FinalQuestionTerminal.HintWatchCameraB);
            lines.Add(FinalQuestionTerminal.HintWasHeEverIn);
            var literal = new System.Text.RegularExpressions.Regex("VossSays\\(\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
            foreach (var file in Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories))
                foreach (System.Text.RegularExpressions.Match m in literal.Matches(File.ReadAllText(file)))
                    lines.Add(System.Text.RegularExpressions.Regex.Unescape(m.Groups[1].Value));
            Open("02_VossLaboratory");
            int tapeLines = 0;
            foreach (var tape in UnityEngine.Object.FindObjectsByType<TapeRecorder>(FindObjectsInactive.Include))
            {
                var arr = new SerializedObject(tape).FindProperty("lines");
                for (int i = 0; i < arr.arraySize; i++) { lines.Add(arr.GetArrayElementAtIndex(i).stringValue); tapeLines++; }
            }
            foreach (var reveal in UnityEngine.Object.FindObjectsByType<DoorRevealSequence>(FindObjectsInactive.Include))
            {
                string l = new SerializedObject(reveal).FindProperty("vossLine").stringValue;
                if (!string.IsNullOrEmpty(l)) lines.Add(l);
            }
            var all = lines.Where(l => !string.IsNullOrEmpty(l)).Distinct().ToList();
            var unvoiced = all.Where(l => Voss.Audio.VoiceOver.Find(l) == null).ToList();
            foreach (var l in unvoiced) Log("  no voice recording for: " + l);
            Check(tapeLines >= 5, $"tape recorder lines found in the laboratory scene ({tapeLines})");
            Check(all.Count >= 25 && unvoiced.Count == 0, $"every Voss line has a recording of its exact words ({all.Count - unvoiced.Count}/{all.Count})");

            var probe = new GameObject("RolloffProbe").AddComponent<AudioSource>();
            Voss.Audio.AudioManager.ApplyRadioRolloff(probe);
            var curve = probe.GetCustomCurve(AudioSourceCurveType.CustomRolloff);
            float Gain(float d) => curve.Evaluate(Mathf.Clamp01(d / probe.maxDistance));
            Check(Gain(1f) > 0.99f && Gain(2.5f) > 0.99f && Gain(6f) > 0.2f && Gain(6f) < 0.8f && Gain(8f) < Gain(6f) && Gain(10f) < 0.01f && Gain(14f) < 0.01f,
                $"radio voice: full up close, fading with distance, silent beyond {Voss.Audio.AudioManager.RadioSilentRadius} m (1 m {Gain(1f):0.00}, 6 m {Gain(6f):0.00}, 8 m {Gain(8f):0.00}, 10 m {Gain(10f):0.00})");
            UnityEngine.Object.DestroyImmediate(probe.gameObject);

            var labScape = UnityEngine.Object.FindObjectsByType<AmbientSoundscape>(FindObjectsInactive.Include)
                .Select(a => new SerializedObject(a)).FirstOrDefault(so => so.FindProperty("roomTone").boolValue);
            Check(labScape != null && labScape.FindProperty("roomToneSound").intValue == (int)Voss.Audio.SfxId.LabTone,
                "laboratory room tone is the ventilation bed (LabTone)");
        }

        private static void CheckFacing(TheatreSeating seating, Vector3 targetWorld, string label)
        {
            if (seating == null) { Check(false, label + ": no seating"); return; }
            int bad = 0;
            float worst = 1f;
            foreach (Transform seat in seating.transform)
            {
                Vector3 to = targetWorld - seat.position; to.y = 0f;
                Vector3 fwd = seat.forward; fwd.y = 0f;
                float d = Vector3.Dot(fwd.normalized, to.normalized);
                worst = Mathf.Min(worst, d);
                if (d < 0.98f) bad++;
            }
            Check(bad == 0, $"{label}: every seat faces the stage centre (worst dot {worst:0.000}, {bad} off)");
        }

        private static bool SymmetricAboutAisle(TheatreSeating s, Vector3 stage)
        {
            var layout = s.ComputeLayout();
            for (int i = 0; i < layout.Count; i++)
            {
                int row = i / s.seatsPerRow, k = i % s.seatsPerRow;
                var mirror = layout[row * s.seatsPerRow + (s.seatsPerRow - 1 - k)].position;
                var p = layout[i].position;
                if (Mathf.Abs(p.x + mirror.x) > 0.01f || Mathf.Abs(p.z - mirror.z) > 0.01f) return false;
            }
            return true;
        }

        private static void CheckNoOverlap(Transform thing, TheatreSeating seating, string label)
        {
            if (thing == null || seating == null) { Check(false, label + " (missing)"); return; }
            var cols = thing.GetComponentsInChildren<Collider>();
            int hits = 0;
            foreach (var c in cols)
                foreach (var sc in seating.GetComponentsInChildren<Collider>())
                    if (c.bounds.Intersects(sc.bounds)) hits++;
            Check(hits == 0, label + $" ({hits} overlaps)");
        }

        private static void CheckAisleClear(TheatreSeating seating, Vector3 from, Vector3 to, float radius, string label)
        {
            Physics.SyncTransforms();
            from.y = to.y = 1f;
            Vector3 stop = to + (from - to).normalized * 2.2f; // up to the dais
            var hits = Physics.SphereCastAll(from, radius, (stop - from).normalized, Vector3.Distance(from, stop));
            var blocking = hits.Where(h => !h.collider.isTrigger).Select(h => Path(h.collider.transform)).ToArray();
            Check(blocking.Length == 0, label + (blocking.Length > 0 ? " — blocked by " + string.Join(", ", blocking) : ""));
        }

        private static bool TextInside(Transform text, Transform screen)
        {
            var r = text.GetComponent<Renderer>();
            if (r == null) return false;
            // Compare in the screen's local frame (x,y = face plane).
            var b = r.bounds;
            foreach (var corner in Corners(b))
            {
                var l = screen.InverseTransformPoint(corner);
                if (Mathf.Abs(l.x) > 0.5f + 0.02f || Mathf.Abs(l.y) > 0.5f + 0.02f) return false;
            }
            return true;
        }

        private static IEnumerable<Vector3> Corners(Bounds b)
        {
            for (int i = 0; i < 8; i++)
                yield return b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
        }

        // ------------------------------------------------------------------ play checks

        private enum Phase { Desktop, SwitchingToTouch, Touch }
        private static Phase phase;

        private static void StartPlay()
        {
            DeviceProfile.ForceMobile = false;
            phase = Phase.Desktop;
            Open("02_VossLaboratory");
            routine = PlayRoutine();
            nextAt = 0f;
            bootTime = EditorApplication.timeSinceStartup;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            EditorApplication.isPlaying = true;
        }

        private static void Tick()
        {
            if (EditorApplication.timeSinceStartup - bootTime > 480) { Check(false, "play phase TIMEOUT"); Finish(); return; }
            if (phase == Phase.SwitchingToTouch)
            {
                // Second session: the same scene as a touch device (domain reload is off, so this
                // static state survives leaving and re-entering Play).
                if (EditorApplication.isPlaying) return;
                Log("--- touch device session ---");
                DeviceProfile.ForceMobile = true;
                phase = Phase.Touch;
                Open("02_VossLaboratory");
                routine = TouchRoutine();
                nextAt = 0f;
                lastFrame = -1;
                EditorApplication.isPlaying = true;
                return;
            }
            if (!EditorApplication.isPlaying || Time.frameCount == lastFrame) return;
            lastFrame = Time.frameCount;
            try
            {
                if (Time.time < nextAt) return;
                if (!routine.MoveNext())
                {
                    if (phase == Phase.Desktop) { phase = Phase.SwitchingToTouch; EditorApplication.isPlaying = false; }
                    else Finish();
                    return;
                }
                nextAt = Time.time + routine.Current;
            }
            catch (Exception e) { Check(false, "play phase threw " + e); Finish(); }
        }

        private static void Finish()
        {
            EditorApplication.update -= Tick;
            DeviceProfile.ForceMobile = null;
            TouchControls.Clear();
            WriteReport();
            if (exitWhenDone) EditorApplication.Exit(failed == 0 ? 0 : 1);
            else EditorApplication.isPlaying = false;
        }

        private static IEnumerator<float> PlayRoutine()
        {
            // Batch mode has no vsync; uncapped, frames are so short that the CharacterController drops
            // per-frame moves below its minMoveDistance. Run at a normal frame rate, as a player would.
            Application.targetFrameRate = 60;
            yield return 2f;
            var player = UnityEngine.Object.FindAnyObjectByType<FirstPersonController>();
            var interactor = UnityEngine.Object.FindAnyObjectByType<PlayerInteractor>();
            var steps = player.GetComponent<FootstepAudio>();
            Check(steps != null, "player has FootstepAudio");

            // Footsteps: none while standing, regular steps while walking, faster cadence sprinting.
            player.Teleport(new Vector3(0f, 1.05f, -2f), 90f);
            yield return 1f;
            int s0 = steps.StepsPlayed;
            yield return 1.5f;
            Check(steps.StepsPlayed == s0, "no footsteps while standing still");
            Vector3 p0 = player.transform.position;
            player.DebugMoveInput = new Vector2(0f, 1f);
            yield return 4f;
            player.DebugMoveInput = null;
            float walked = Vector3.Distance(Flat(player.transform.position), Flat(p0));
            int walkSteps = steps.StepsPlayed - s0;
            float stride = walkSteps > 0 ? walked / walkSteps : 0f;
            Check(walkSteps >= 3 && stride > 0.6f && stride < 1.0f, $"walking plays steps synced to distance ({walkSteps} steps over {walked:0.0} m, stride {stride:0.00} m, surface {steps.LastSurface})");
            yield return 1f;

            // Voss's voice: the tape speaks each subtitle from the frame it appears, and the subtitle
            // stays exactly as long as the recording (plus the short tail). The player stands at the desk.
            var tape = UnityEngine.Object.FindAnyObjectByType<TapeRecorder>();
            var audio = GameManager.Instance.Audio;
            var subs = GameManager.Instance.Subtitles;
            player.Teleport(new Vector3(tape.transform.position.x, 1.05f, tape.transform.position.z - 1.3f), 0f);
            yield return 0.5f;
            tape.Interact(interactor);
            for (float waited = 0f; waited < 3f && string.IsNullOrEmpty(UIManager.Instance.SubtitleText); waited += Time.deltaTime) yield return 0f;
            string firstLine = UIManager.Instance.SubtitleText;
            float shownAt = Time.time;
            var firstVoice = Voss.Audio.VoiceOver.Find(firstLine);
            bool voiceWithText = firstVoice != null && audio.CurrentVoice == firstVoice;
            // A line from the laboratory's speakers arrives while the tape is talking: it must wait its turn.
            const string interjection = "Look backward.";
            var interjectionVoice = Voss.Audio.VoiceOver.Find(interjection);
            GameManager.Instance.VossSays(interjection, 2.5f);
            bool overlapped = false;
            yield return 0.6f;
            float duck = audio.MusicDuck;
            bool voiceEndedFirst = false;
            while (UIManager.Instance.SubtitleText == firstLine && Time.time - shownAt < 10f)
            {
                if (!audio.VoicePlaying) voiceEndedFirst = true;
                if (audio.CurrentVoice == interjectionVoice) overlapped = true;
                yield return 0f;
            }
            float onScreen = Time.time - shownAt;
            float expected = firstVoice != null ? firstVoice.length + SubtitleController.VoiceTail : -1f;
            Check(firstVoice != null && voiceWithText, $"tape: the first subtitle and its voice start in the same frame (\"{firstLine}\")");
            Check(firstVoice != null && Mathf.Abs(onScreen - Mathf.Max(expected, 1.4f)) < 0.12f,
                $"tape: the subtitle stays as long as the recording ({onScreen:0.00} s on screen, voice {(firstVoice != null ? firstVoice.length : 0f):0.00} s)");
            Check(voiceEndedFirst, "tape: the voice has finished before its subtitle goes");
            Check(duck < 0.7f, $"music ducks while Voss speaks (x{duck:0.00})");

            for (float waited = 0f; waited < 3f && string.IsNullOrEmpty(UIManager.Instance.SubtitleText); waited += Time.deltaTime) yield return 0f;
            float interjectionAt = Time.time;
            Check(!overlapped && UIManager.Instance.SubtitleText == interjection && audio.CurrentVoice == interjectionVoice
                  && interjectionAt - shownAt >= (firstVoice != null ? firstVoice.length : 0f),
                $"voices never overlap: the speaker line waited for the tape line to finish ({interjectionAt - shownAt:0.00} s after it began)");
            while (UIManager.Instance.SubtitleText == interjection && Time.time - interjectionAt < 6f) yield return 0f;
            for (float waited = 0f; waited < 3f && string.IsNullOrEmpty(UIManager.Instance.SubtitleText); waited += Time.deltaTime) yield return 0f;
            string secondLine = UIManager.Instance.SubtitleText;
            var secondVoice = Voss.Audio.VoiceOver.Find(secondLine);
            Check(secondLine != firstLine && secondLine != interjection && secondVoice != null && audio.CurrentVoice == secondVoice,
                $"tape: it resumes after the speaker line, with the recording of the same words (\"{secondLine}\")");

            // The player walks out of earshot mid-line: the tape pauses at once - voice, subtitle and reels -
            // keeping its place; the laboratory's speakers may still talk meanwhile.
            yield return 0.5f;
            Vector3 atDesk = player.transform.position;
            int leftAt = audio.CurrentVoice == secondVoice ? audio.VoiceTimeSamples : -1;
            player.Teleport(new Vector3(0f, 1.05f, -2f), 180f);
            yield return 0.25f;
            Check(tape.IsPlaying && tape.IsPaused && !audio.VoicePlaying && string.IsNullOrEmpty(UIManager.Instance.SubtitleText) && subs.HasLinesFrom(tape.transform),
                "tape: out of earshot it pauses at once - voice and subtitle stop, the rest of the tape is kept");
            const string meanwhile = "One door is open to you. The others will open when you have earned them.";
            var meanwhileVoice = Voss.Audio.VoiceOver.Find(meanwhile);
            GameManager.Instance.VossSays(meanwhile, 4f);
            bool meanwhileSpoke = false;
            for (float waited = 0f; waited < 9f; waited += Time.deltaTime)
            {
                meanwhileSpoke |= UIManager.Instance.SubtitleText == meanwhile && audio.CurrentVoice == meanwhileVoice;
                if (meanwhileSpoke && !subs.IsBusy) break;
                yield return 0f;
            }
            Check(meanwhileSpoke && tape.IsPaused && !subs.IsBusy, "tape: while it waits, the speakers' lines still play (nothing is blocked)");
            yield return 2f;
            Check(tape.IsPaused && !audio.VoicePlaying && string.IsNullOrEmpty(UIManager.Instance.SubtitleText), "tape: stays paused while the player is away - nothing moves on");

            // Back within earshot: it resumes by itself, the same line from where it stopped.
            player.Teleport(atDesk, 0f);
            for (float waited = 0f; waited < 2f && UIManager.Instance.SubtitleText != secondLine; waited += Time.deltaTime) yield return 0f;
            int resumedAt = audio.CurrentVoice == secondVoice ? audio.VoiceTimeSamples : -1;
            int freq = secondVoice != null ? secondVoice.frequency : 24000;
            Check(!tape.IsPaused && UIManager.Instance.SubtitleText == secondLine && audio.CurrentVoice == secondVoice
                  && leftAt > 0 && resumedAt >= leftAt && resumedAt - leftAt < freq / 3,
                $"tape: back within earshot it resumes the same line, voice and subtitle together, from where it stopped (sample {leftAt} -> {resumedAt})");
            // ... and plays the rest of the tape in order, each line once, without being touched.
            var heard = new List<string> { secondLine };
            float tr = Time.time;
            while (tape.IsPlaying && Time.time - tr < 40f)
            {
                string now = UIManager.Instance.SubtitleText;
                if (!string.IsNullOrEmpty(now) && now != heard[heard.Count - 1]) heard.Add(now);
                yield return 0f;
            }
            var tapeLines = new List<string>(tape.Lines);
            var expectedRest = tapeLines.GetRange(tapeLines.IndexOf(secondLine), tapeLines.Count - tapeLines.IndexOf(secondLine));
            Check(!tape.IsPlaying && heard.SequenceEqual(expectedRest),
                $"tape: then plays to the end, every remaining line once and in order ({heard.Count}/{expectedRest.Count}: {string.Join(" | ", heard)})");
            Check(tape.CanInteract() && tape.GetInteractionPrompt().Length > 0, $"tape: can be played again afterwards (\"{tape.GetInteractionPrompt()}\")");
            subs.Clear();

            // Final theatre: walk the centre aisle and a side aisle without being blocked.
            var final = GameObject.Find("VossLaboratory/FinalExperiment").transform;
            var chamber = final.Find("GlassChamber");
            Capture("theatre_from_door", new Vector3(-16.8f, 1.7f, -2.5f), chamber.position + Vector3.up * 1.2f);
            Capture("theatre_from_stage", chamber.position + new Vector3(3.6f, 2.2f, -3.5f), new Vector3(-21f, 1f, -2.5f));
            Capture("theatre_side", new Vector3(-17.5f, 5.5f, -11f), new Vector3(-32f, 0.5f, 2f));
            var walks = new[]
            {
                new Walk { player = player, start = new Vector3(-17.4f, 1.05f, -2.5f), yaw = -90f, targetX = -32.5f, label = "centre aisle walkable from the hidden door to the front row" },
                new Walk { player = player, start = new Vector3(-18.2f, 1.05f, -10.6f), yaw = -90f, targetX = -38f, label = "south side aisle walkable to the stage" },
                new Walk { player = player, start = new Vector3(-18.2f, 1.05f, 5.4f), yaw = -90f, targetX = -38f, label = "north side aisle walkable to the stage" },
            };
            foreach (var w in walks)
            {
                var it = WalkRoutine(w);
                while (it.MoveNext()) yield return it.Current;
            }
            player.DebugMoveInput = null;

            // Perception: solve, then the READ envelope opens as an animated letter.
            var pp = UnityEngine.Object.FindAnyObjectByType<PerceptionPuzzle>();
            string impossible = null;
            foreach (var d in UnityEngine.Object.FindObjectsByType<MirrorDisplay>(FindObjectsInactive.Exclude)) if (d.IsImpossible) impossible = d.DisplayId;
            Check(pp.Submit(impossible), "PERCEPTION solves with the unchanged answer");
            yield return 2.5f;
            var read = FindDeep(GameObject.Find("VossLaboratory").transform, "READEnvelope").GetComponent<EvidencePickup>();
            read.Interact(interactor);
            var letter = UIManager.Instance.Letter;
            Check(letter.IsOpen && letter.IsAnimating, "READ letter opens with the envelope animation");
            yield return 3f;
            Check(letter.IsOpen && !letter.IsAnimating, "envelope animation finishes and the letter stays open");
            var ui = GameObject.Find("LetterPanel")?.transform;
            var paper = ui != null ? FindDeep(ui, "Paper") as RectTransform : null;
            var bar = ui != null ? FindDeep(ui, "CommandBar") as RectTransform : null;
            Check(paper != null && bar != null && !ScreenRect(paper).Overlaps(ScreenRect(bar)), "command bar sits outside the paper");
            letter.Close();
            yield return 1f;

            // Room 3: the right code. The fake ending is told on the terminal only - no overlay on screen.
            var memory = UnityEngine.Object.FindAnyObjectByType<MemoryPuzzle>();
            var memoryTexts = FindDeep(GameObject.Find("VossLaboratory").transform, "FinalTerminal").GetComponentsInChildren<TextMesh>(true);
            bool TerminalSays(string what) => memoryTexts.Any(tm => tm.text.Contains(what));
            memory.SetLocked(false);
            Check(memory.Submit(MemoryPuzzleLogic.ExpectedCode()), "MEMORY solves with the reversed ticket number");
            string overlay = null;
            bool terminalSaid = false;
            // The terminal types at 12 characters a second: the last line is complete about 15 s after the code.
            for (float t = 0f; t < 20f && !TerminalSays("THE ILLUSION"); t += Time.deltaTime)
            {
                if (UIManager.Instance.MessageShowing && overlay == null) overlay = UIManager.Instance.MessageText;
                if (TerminalSays("EXPERIMENT COMPLETE")) terminalSaid = true;
                yield return 0f;
            }
            Check(terminalSaid, "MEMORY: the success message is typed on the terminal");
            Check(overlay == null, "MEMORY: the success message is not repeated on screen" + (overlay != null ? " (overlay: " + overlay + ")" : ""));
            Check(TerminalSays("THE ILLUSION"), "MEMORY: the terminal then reads YOU SOLVED THE PUZZLES / BUT YOU STILL BELIEVE THE ILLUSION");
        }

        /// <summary>The same game on a (simulated) touch device: the on-screen controls drive everything.</summary>
        private static IEnumerator<float> TouchRoutine()
        {
            Application.targetFrameRate = 60;
            TouchControls.Clear();
            yield return 2f;
            var ui = UIManager.Instance;
            var player = UnityEngine.Object.FindAnyObjectByType<FirstPersonController>();
            var interactor = player.GetComponent<PlayerInteractor>();
            var steps = player.GetComponent<FootstepAudio>();

            Check(ui.Mobile != null && ui.transform.Find("MobileControls") != null, "touch: on-screen controls are built on a touch device");
            Check(Cursor.lockState == CursorLockMode.None, "touch: no pointer lock");
            var scaler = ui.GetComponent<UnityEngine.UI.CanvasScaler>();
            Check(scaler != null && Mathf.Approximately(scaler.matchWidthOrHeight, 1f), "touch: canvas fits the screen height (landscape phones)");
            var keypadCard = ui.transform.Find("KeypadPanel/Card");
            Check(keypadCard != null && keypadCard.localScale.x > 1.2f, $"touch: panel buttons enlarged toward thumb size (keypad x{keypadCard?.localScale.x:0.00})");

            var perf = UnityEngine.Object.FindAnyObjectByType<MobilePerformance>();
            var urp = QualitySettings.renderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            Check(perf != null && urp != null && !urp.supportsHDR && urp.msaaSampleCount == 1 && urp.renderScale <= 0.85f && urp.name.Contains("(Mobile)"),
                $"touch: mobile quality profile active (runtime URP copy, HDR off, MSAA off, render scale {urp?.renderScale:0.00})");
            var volume = UnityEngine.Object.FindAnyObjectByType<Volume>();
            bool grainOff = volume != null && (!volume.profile.TryGet<UnityEngine.Rendering.Universal.FilmGrain>(out var fg) || !fg.active);
            Check(grainOff, "touch: film grain pass off on mobile (scene volume copy; the asset is unchanged)");
            var asset = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
            Check(asset != null && asset.supportsHDR, "touch: project URP asset itself left untouched");

            // Joystick: walk forward; footsteps follow.
            player.Teleport(new Vector3(0f, 1.05f, -2f), 90f);
            yield return 1f;
            Vector3 p0 = player.transform.position;
            int s0 = steps.StepsPlayed;
            TouchControls.Move = new Vector2(0f, 1f);
            yield return 3f;
            TouchControls.Move = Vector2.zero;
            float moved = Vector3.Distance(Flat(player.transform.position), Flat(p0));
            Check(moved > 3f && steps.StepsPlayed - s0 >= 3, $"touch: joystick moves the player ({moved:0.0} m, {steps.StepsPlayed - s0} footsteps)");

            // Swipe look, then move and look at the same time (two fingers).
            float yaw0 = player.transform.eulerAngles.y;
            for (int i = 0; i < 30; i++) { TouchControls.AddLook(new Vector2(12f, 0f) * Screen.height / 1080f); yield return 0f; }
            yield return 0.1f;
            float turned = Mathf.Abs(Mathf.DeltaAngle(yaw0, player.transform.eulerAngles.y));
            Check(turned > 5f, $"touch: swipe turns the view ({turned:0.0} deg)");
            player.Teleport(new Vector3(0f, 1.05f, -2f), 90f);
            yield return 0.5f;
            p0 = player.transform.position; yaw0 = player.transform.eulerAngles.y;
            TouchControls.Move = new Vector2(0f, 1f);
            for (int i = 0; i < 60; i++) { TouchControls.AddLook(new Vector2(6f, 0f) * Screen.height / 1080f); yield return 0f; }
            TouchControls.Move = Vector2.zero;
            moved = Vector3.Distance(Flat(player.transform.position), Flat(p0));
            turned = Mathf.Abs(Mathf.DeltaAngle(yaw0, player.transform.eulerAngles.y));
            Check(moved > 0.5f && turned > 5f, $"touch: multitouch move + look together ({moved:0.0} m, {turned:0.0} deg)");

            // Contextual USE: look at the stage plan in the final theatre, use it, put it down with BACK.
            player.Teleport(new Vector3(-17.4f, 1.05f, 0.4f), 90f);
            yield return 1f;
            var useBtn = ui.transform.Find("MobileControls/Use")?.gameObject;
            Check(interactor.CurrentTarget != null && useBtn != null && useBtn.activeInHierarchy,
                $"touch: USE button appears for the object in view (\"{interactor.CurrentVerb}\")");
            TouchControls.Press(TouchButton.Interact);
            yield return 1.2f;
            Check(interactor.Inspection.IsInspecting, "touch: USE examines the object");
            var backBtn = ui.transform.Find("MobileControls/Back")?.gameObject;
            Check(backBtn != null && backBtn.activeInHierarchy, "touch: BACK button shown while examining");
            TouchControls.Press(TouchButton.Back);
            yield return 1.2f;
            Check(!interactor.Inspection.IsInspecting, "touch: BACK puts the object down");

            // PAUSE opens the pause menu; CLOSE resumes.
            yield return 0.5f;
            TouchControls.Press(TouchButton.Pause);
            yield return 0.5f;
            Check(ui.Choice.IsOpen, "touch: PAUSE opens the pause menu");
            TouchControls.Press(TouchButton.Back);
            yield return 0.5f;
            Check(!ui.Choice.IsOpen, "touch: CLOSE resumes from the pause menu");

            // EVIDENCE opens the evidence panel; CLOSE closes it.
            ui.EvidenceEnabled = true;
            TouchControls.Press(TouchButton.Evidence);
            yield return 0.5f;
            Check(ui.IsEvidenceOpen, "touch: EVIDENCE opens the evidence panel");
            TouchControls.Press(TouchButton.Back);
            yield return 0.5f;
            Check(!ui.IsEvidenceOpen, "touch: CLOSE closes the evidence panel");

            // Letter on touch: same envelope animation, touch wording, bar still off the paper.
            var pp = UnityEngine.Object.FindAnyObjectByType<PerceptionPuzzle>();
            string impossible = null;
            foreach (var d in UnityEngine.Object.FindObjectsByType<MirrorDisplay>(FindObjectsInactive.Exclude)) if (d.IsImpossible) impossible = d.DisplayId;
            pp.Submit(impossible);
            yield return 2.5f;
            FindDeep(GameObject.Find("VossLaboratory").transform, "READEnvelope").GetComponent<EvidencePickup>().Interact(interactor);
            yield return 3f;
            var letterUi = GameObject.Find("LetterPanel")?.transform;
            var primary = letterUi != null ? FindDeep(letterUi, "Primary")?.GetComponentInChildren<UnityEngine.UI.Text>() : null;
            var paper = letterUi != null ? FindDeep(letterUi, "Paper") as RectTransform : null;
            var bar = letterUi != null ? FindDeep(letterUi, "CommandBar") as RectTransform : null;
            Check(ui.Letter.IsOpen && primary != null && !primary.text.Contains("[") && paper != null && bar != null && !ScreenRect(paper).Overlaps(ScreenRect(bar)),
                $"touch: letter opens with touch labels (\"{primary?.text}\") and the bar stays off the paper");
            ui.Letter.Close();
            yield return 0.2f;
        }

        private class Walk { public FirstPersonController player; public Vector3 start; public float yaw, targetX; public string label; }

        private static IEnumerator<float> WalkRoutine(Walk w)
        {
            w.player.Teleport(w.start, w.yaw);
            yield return 0.3f;
            w.player.DebugMoveInput = new Vector2(0f, 1f);
            float t0 = Time.time;
            while (w.player.transform.position.x > w.targetX && Time.time - t0 < 14f) yield return 0.1f;
            w.player.DebugMoveInput = null;
            Check(w.player.transform.position.x <= w.targetX, $"{w.label} (reached x {w.player.transform.position.x:0.0})");
        }

        private static Rect ScreenRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        // ------------------------------------------------------------------ helpers

        private static void Open(string scene) => EditorSceneManager.OpenScene(Scenes + scene + ".unity");

        private static Transform FindAnywhere(string name)
        {
            foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                var t = FindDeep(go.transform, name);
                if (t != null) return t;
            }
            return null;
        }

        private static Transform FindDeep(Transform t, string name)
        {
            if (t == null) return null;
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                var r = FindDeep(c, name);
                if (r != null) return r;
            }
            return null;
        }

        private static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;

        private static void Capture(string name, Vector3 eye, Vector3 lookAt)
        {
            var go = new GameObject("TestCaptureCam");
            var cam = go.AddComponent<Camera>();
            if (Camera.main != null) cam.CopyFrom(Camera.main);
            go.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(lookAt - eye, Vector3.up));
            cam.fieldOfView = 70f;
            cam.farClipPlane = 80f;
            cam.cullingMask &= ~(1 << FirstPersonHands.HandsLayer);
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            var req = new RenderPipeline.StandardRequest { destination = rt };
            if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req);
            else { cam.targetTexture = rt; cam.Render(); }
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(System.IO.Path.Combine(Out, name + ".png"), tex.EncodeToPNG());
            rt.Release();
            UnityEngine.Object.DestroyImmediate(go);
            Log("captured " + name);
        }

        private static void WriteReport()
        {
            Log($"RESULT passed={passed} failed={failed}");
            try { File.WriteAllText(System.IO.Path.Combine(Out, "voss_test_results.txt"), report.ToString()); }
            catch (Exception e) { Debug.LogWarning("[VossTest] could not write report: " + e.Message); }
        }
    }
}
