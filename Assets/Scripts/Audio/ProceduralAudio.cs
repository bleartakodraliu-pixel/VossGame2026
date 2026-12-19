using System;
using UnityEngine;

namespace Voss.Audio
{
    /// <summary>
    /// Generates simple placeholder clips at runtime so every SFX and music cue is audible
    /// without any imported audio. Replace via AudioLibrary when real assets exist.
    /// </summary>
    public static class ProceduralAudio
    {
        // Phones synthesise at half rate: half the start-up CPU time and clip memory, and every sound
        // here (drones, thumps, noise) lives well below 11 kHz.
        private static readonly int SampleRate = Voss.Core.DeviceProfile.IsMobile ? 22050 : 44100;

        public static AudioClip CreateSfx(SfxId id)
        {
            switch (id)
            {
                case SfxId.DoorLock:        return Build("sfx_doorlock", 0.35f, t => Noise(t) * Env(t, 0.005f, 0.3f) * 0.6f + Sine(t, 90f) * Env(t, 0.01f, 0.2f));
                case SfxId.DoorOpen:        return Build("sfx_dooropen", 1.2f, t => Noise(t) * 0.15f * Env(t, 0.2f, 1.0f) + Sine(t, 60f + t * 20f) * 0.25f * Env(t, 0.3f, 1.0f));
                case SfxId.MetalMechanism:  return Build("sfx_mech", 0.6f, t => Sine(t, 220f * Mathf.Exp(-t * 4f)) * Env(t, 0.005f, 0.4f) * 0.5f + Noise(t) * 0.1f * Env(t, 0.001f, 0.15f));
                case SfxId.TerminalActivate:return Build("sfx_terminal", 0.5f, t => Square(t, 880f) * 0.12f * Env(t, 0.01f, 0.1f) + Sine(t, 440f) * 0.2f * Env(t, 0.1f, 0.4f));
                case SfxId.Reject:          return Build("sfx_reject", 0.7f, t => Sine(t, 110f) * 0.4f * Env(t, 0.01f, 0.5f) + Sine(t, 82f) * 0.3f * Env(t, 0.05f, 0.6f));
                case SfxId.Confirm:         return Build("sfx_confirm", 0.9f, t => Sine(t, 523f) * 0.25f * Env(t, 0.01f, 0.5f) + Sine(t, 784f) * 0.2f * Env(t - 0.15f, 0.01f, 0.6f));
                case SfxId.MirrorMechanism: return Build("sfx_mirror", 0.8f, t => Sine(t, 1500f * Mathf.Exp(-t * 2f)) * 0.2f * Env(t, 0.005f, 0.6f) + Noise(t) * 0.05f * Env(t, 0.01f, 0.5f));
                case SfxId.BlackBoxOpen:    return Build("sfx_box", 1.0f, t => Sine(t, 70f) * 0.35f * Env(t, 0.01f, 0.3f) + Noise(t) * 0.1f * Env(t - 0.3f, 0.05f, 0.5f));
                case SfxId.Projector:       return Build("sfx_projector", 1.5f, t => Noise(t) * 0.08f * Env(t, 0.3f, 1.2f) + Square(t, 24f) * 0.05f * Env(t, 0.2f, 1.3f));
                case SfxId.Applause:        return Build("sfx_applause", 4.0f, t => Noise(t) * 0.18f * (0.6f + 0.4f * Mathf.PerlinNoise(t * 30f, 0.5f)) * Env(t, 0.8f, 3.0f));
                case SfxId.Elevator:        return Build("sfx_elevator", 2.5f, t => Sine(t, 55f) * 0.3f * Env(t, 0.4f, 2.0f) + Noise(t) * 0.04f * Env(t, 0.5f, 2.0f));
                case SfxId.Footstep:        return CreateFootstep(FootSurface.Wood, 0);
                case SfxId.VossVoice:       return Build("sfx_voice", 0.6f, t => Sine(t, 130f + 10f * Mathf.Sin(t * 12f)) * 0.12f * Env(t, 0.05f, 0.5f));
                case SfxId.Click:           return Build("sfx_click", 0.08f, t => Square(t, 2000f) * 0.15f * Env(t, 0.001f, 0.05f));
                case SfxId.Paper:           return Build("sfx_paper", 0.3f, t => Noise(t) * 0.12f * Env(t, 0.02f, 0.25f));
                case SfxId.PowerDown:       return Build("sfx_powerdown", 1.5f, t => Sine(t, 300f * Mathf.Exp(-t * 2.5f)) * 0.3f * Env(t, 0.01f, 1.3f));
                case SfxId.Drip:            return Build("sfx_drip", 0.5f, t => Sine(t, 700f + 1100f * (1f - Mathf.Exp(-t * 60f))) * Mathf.Exp(-t * 22f) * 0.35f + Sine(t, 1500f) * Env(t - 0.2f, 0.002f, 0.08f) * 0.06f);
                case SfxId.Creak:           return Creak();
                case SfxId.Whisper:         return Whisper();
                case SfxId.Knock:           return Build("sfx_knock", 1.0f, t => KnockHit(t) + KnockHit(t - 0.3f) + KnockHit(t - 0.6f));
                case SfxId.DistantSteps:    return DistantSteps();
                case SfxId.DoorSlam:        return Build("sfx_doorslam", 1.2f, t => (Sine(t, 55f) * 0.7f + Sine(t, 110f) * 0.25f) * Mathf.Exp(-t * 6f) + Noise(t) * 0.45f * Mathf.Exp(-t * 40f) + Noise(t) * 0.06f * Env(t - 0.08f, 0.01f, 0.5f));
                case SfxId.RoomTone:        return RoomTone();
                case SfxId.ClockTick:       return Build("sfx_tick", 0.06f, t => (Sine(t, 3200f) * 0.25f + Noise(t) * 0.15f) * Mathf.Exp(-t * 160f));
                case SfxId.Static:          return Build("sfx_static", 2f, t => Noise(t) * 0.1f + Square(t, 60f) * 0.015f);
                // Placeholders for the rendered soundscape (Resources/Audio/Sfx), used only if it is missing.
                case SfxId.LabTone:         return RoomTone();
                case SfxId.MachineHum:      return Build("sfx_machinehum", 4f, t => Sine(t, 50f) * 0.12f + Sine(t, 100f) * 0.06f + Sine(t, 150f) * 0.03f);
                case SfxId.TapeHiss:        return Build("sfx_tapehiss", 2f, t => Noise(t) * 0.03f + Sine(t, 50f) * 0.01f);
                case SfxId.TapeButton:      return Build("sfx_tapebutton", 0.15f, t => (Sine(t, 160f) * 0.5f + Noise(t) * 0.2f) * Mathf.Exp(-t * 60f));
                case SfxId.PipeGroan:       return Creak();
                case SfxId.WindGust:        return Build("sfx_windgust", 3f, t => Noise(t) * 0.08f * Mathf.Sin(Mathf.PI * t / 3f));
                case SfxId.MusicBox:        return Build("sfx_musicbox", 3f, t => (Sine(t, 440f) * Env(t, 0.002f, 0.9f) + Sine(t, 587.3f) * Env(t - 0.9f, 0.002f, 0.9f) + Sine(t, 698.5f) * Env(t - 1.8f, 0.002f, 1.1f)) * 0.2f);
                case SfxId.Debris:          return Build("sfx_debris", 1f, t => Noise(t) * 0.2f * Mathf.Exp(-t * 4f) * (Mathf.PerlinNoise(t * 60f, 0.3f) > 0.6f ? 1f : 0.1f));
                default:                    return Build("sfx_default", 0.2f, t => Sine(t, 440f) * 0.2f * Env(t, 0.01f, 0.15f));
            }
        }

        public static AudioClip CreateMusic(MusicId id)
        {
            switch (id)
            {
                case MusicId.Drone:
                case MusicId.Menu:
                case MusicId.Laboratory:
                case MusicId.Tension:
                    return Build("music_drone", 12f, t => (Sine(t, 55f) * 0.18f + Sine(t, 82.4f) * 0.08f + Sine(t, 110f) * 0.05f * (0.5f + 0.5f * Mathf.Sin(t * 0.4f))) * Loop(t, 12f), loop: true);
                case MusicId.Resolve:
                    return Build("music_resolve", 10f, t => (Sine(t, 261.6f) * 0.12f + Sine(t, 329.6f) * 0.1f + Sine(t, 392f) * 0.1f + Sine(t, 523.2f) * 0.06f) * Env(t, 1.5f, 9f));
                case MusicId.Ending:
                    return Build("music_ending", 16f, t => (Sine(t, 65.4f) * 0.15f + Sine(t, 98f) * 0.07f + Sine(t, 196f) * 0.04f * (0.5f + 0.5f * Mathf.Sin(t * 0.25f))) * Loop(t, 16f), loop: true);
                default:
                    return null;
            }
        }

        // ----------------------------------------------------------- footsteps

        /// <summary>
        /// A soft, low-passed footstep for one surface: heel contact (muffled thump), then a quieter
        /// roll onto the toe. Every variant uses its own noise seed and slightly different timing, so a
        /// handful of variants never repeat mechanically. Peak level is deliberately low.
        /// </summary>
        public static AudioClip CreateFootstep(FootSurface surface, int variant)
        {
            var r = new System.Random(4099 + (int)surface * 97 + variant * 31);
            float Rand(float a, float b) => a + (float)r.NextDouble() * (b - a);

            // Surface character: noise brightness (one-pole coefficient), thump pitch and weight,
            // optional resonance (a hollow board, a steel plate), overall level.
            float bright, thumpHz, thump, ringHz = 0f, ring = 0f, ringDecay = 40f, level, scuff;
            switch (surface)
            {
                case FootSurface.Carpet: bright = 0.05f; thumpHz = 75f; thump = 0.35f; level = 0.45f; scuff = 0.25f; break;
                case FootSurface.Stone:  bright = 0.32f; thumpHz = 68f; thump = 0.30f; level = 0.62f; scuff = 0.55f; break;
                case FootSurface.Metal:  bright = 0.22f; thumpHz = 82f; thump = 0.35f; ringHz = Rand(540f, 620f); ring = 0.08f; ringDecay = 28f; level = 0.55f; scuff = 0.35f; break;
                default:                 bright = 0.16f; thumpHz = 95f; thump = 0.45f; ringHz = Rand(180f, 230f); ring = 0.10f; ringDecay = 55f; level = 0.6f; scuff = 0.4f; break; // wood
            }
            thumpHz *= Rand(0.9f, 1.1f);
            float toeAt = Rand(0.055f, 0.085f);
            float toeGain = Rand(0.35f, 0.55f) * scuff;
            const float seconds = 0.26f;
            int n = Mathf.CeilToInt(seconds * SampleRate);
            var data = new float[n];
            float lp1 = 0f, lp2 = 0f, peak = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float white = (float)(r.NextDouble() * 2.0 - 1.0);
                // Two cascaded one-pole low-passes: a muffled, cloth-and-sole texture, never a hiss.
                lp1 += (white - lp1) * bright;
                lp2 += (lp1 - lp2) * bright;
                float heel = Mathf.Exp(-t * 55f) * Mathf.Clamp01(t / 0.004f);
                float st = t - toeAt;
                float toe = st > 0f ? Mathf.Exp(-st * 70f) * Mathf.Clamp01(st / 0.006f) : 0f;
                float body = Mathf.Sin(2f * Mathf.PI * thumpHz * t) * Mathf.Exp(-t * 38f) * thump;
                float res = ring > 0f ? Mathf.Sin(2f * Mathf.PI * ringHz * t) * Mathf.Exp(-t * ringDecay) * ring : 0f;
                float v = lp2 * 3.2f * (heel + toe * toeGain) + body * Mathf.Clamp01(t / 0.003f) + res;
                // Gentle tail fade so the clip never ends on a click.
                v *= Mathf.Clamp01((seconds - t) / 0.04f);
                data[i] = v;
                peak = Mathf.Max(peak, Mathf.Abs(v));
            }
            float norm = peak > 0.0001f ? level / peak : 1f;
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(data[i] * norm, -1f, 1f);
            var clip = AudioClip.Create($"sfx_step_{surface}_{variant}", n, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ---------------------------------------------------------- atmosphere

        /// <summary>Stick-slip pulse train: an old door or floorboard under weight.</summary>
        private static AudioClip Creak()
        {
            var r = new System.Random(5);
            float phase = 0f;
            return Build("sfx_creak", 1.4f, t =>
            {
                float hz = 38f + 25f * Mathf.Sin(t * 2.2f) + (float)r.NextDouble() * 10f;
                phase += hz / SampleRate;
                if (phase >= 1f) phase -= 1f;
                float pulse = Mathf.Exp(-phase * 14f);
                float body = Sine(t, 180f + 40f * Mathf.Sin(t * 3f)) * 0.3f;
                return (pulse * 0.5f + body * pulse) * Env(t, 0.15f, 1.2f) * 0.45f;
            });
        }

        /// <summary>Breathy noise shaped into syllable-like bursts. Never intelligible, always human.</summary>
        private static AudioClip Whisper()
        {
            var r = new System.Random(77);
            float lp = 0f, prev = 0f;
            float[] onsets = { 0.05f, 0.3f, 0.52f, 0.9f, 1.12f };
            return Build("sfx_whisper", 1.6f, t =>
            {
                float n = (float)(r.NextDouble() * 2.0 - 1.0);
                lp += (n - lp) * 0.35f;
                float hp = lp - prev;
                prev = lp;
                float env = 0f;
                foreach (float s in onsets) env += Bump(t - s, 0.22f);
                return hp * 1.6f * env * (0.6f + 0.4f * Mathf.Sin(t * 9f)) * 0.55f;
            });
        }

        private static AudioClip DistantSteps()
        {
            float lp = 0f;
            return Build("sfx_distantsteps", 2.6f, t =>
            {
                float env = 0f;
                for (int i = 0; i < 4; i++)
                {
                    float s = t - 0.15f - i * 0.6f;
                    if (s >= 0f) env += Mathf.Exp(-s * 25f);
                }
                lp += (Noise(t) - lp) * 0.08f;
                return (lp * 2.2f + Sine(t, 60f) * 0.25f) * env * 0.5f;
            });
        }

        /// <summary>Seamless 8 s loop: mains hum and ventilation rumble with a slow swell.</summary>
        private static AudioClip RoomTone()
        {
            float lp = 0f;
            return Build("sfx_roomtone", 8f, t =>
            {
                lp += (Noise(t) - lp) * 0.02f;
                float swell = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * t / 8f);
                return (Sine(t, 50f) * 0.1f + Sine(t, 100f) * 0.05f + Sine(t, 150f) * 0.02f + lp * 0.9f) * swell;
            });
        }

        private static float KnockHit(float t)
        {
            if (t < 0f) return 0f;
            return (Sine(t, 95f) * 0.55f + Sine(t, 190f) * 0.2f) * Mathf.Exp(-t * 32f) + Noise(t) * 0.25f * Mathf.Exp(-t * 120f);
        }

        private static float Bump(float t, float length) => (t <= 0f || t >= length) ? 0f : Mathf.Sin(Mathf.PI * t / length);

        // ------------------------------------------------------------ helpers

        private static AudioClip Build(string name, float seconds, Func<float, float> f, bool loop = false)
        {
            int n = Mathf.CeilToInt(seconds * SampleRate);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                data[i] = Mathf.Clamp(f(t), -1f, 1f);
            }
            var clip = AudioClip.Create(name, n, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float Sine(float t, float hz) => Mathf.Sin(2f * Mathf.PI * hz * t);
        private static float Square(float t, float hz) => Mathf.Sin(2f * Mathf.PI * hz * t) > 0f ? 1f : -1f;

        private static readonly System.Random rng = new System.Random(1337);
        private static float Noise(float t) => (float)(rng.NextDouble() * 2.0 - 1.0);

        /// <summary>Attack/decay envelope.</summary>
        private static float Env(float t, float attack, float decay)
        {
            if (t < 0f) return 0f;
            if (t < attack) return t / Mathf.Max(attack, 0.0001f);
            float d = (t - attack) / Mathf.Max(decay, 0.0001f);
            return Mathf.Clamp01(1f - d);
        }

        /// <summary>Smooth fade at both ends so a looping clip has no click.</summary>
        private static float Loop(float t, float length)
        {
            float edge = 0.5f;
            if (t < edge) return t / edge;
            if (t > length - edge) return (length - t) / edge;
            return 1f;
        }
    }
}
