using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Voss.Audio
{
    /// <summary>
    /// Finds the recorded voice for a line of Voss's dialogue. Each clip in Resources/Audio/Voice is
    /// named after a hash of the exact subtitle it speaks (Tools/Audio/generate_voice.py computes the
    /// same key), so a line is only ever voiced by a recording of those very words: change the text and
    /// the old recording is no longer found.
    /// </summary>
    public static class VoiceOver
    {
        public const string ResourceFolder = "Audio/Voice/";

        private static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();

        /// <summary>Line breaks and runs of spaces count as one space; nothing else is changed.</summary>
        public static string Normalize(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            var sb = new StringBuilder(text.Length);
            bool space = false;
            foreach (char c in text.Trim())
            {
                if (char.IsWhiteSpace(c)) { space = true; continue; }
                if (space && sb.Length > 0) sb.Append(' ');
                space = false;
                sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>Resource name of a line's clip: "vo_" + FNV-1a (32 bit) of its UTF-8 text.</summary>
        public static string Key(string text)
        {
            uint h = 2166136261u;
            foreach (byte b in Encoding.UTF8.GetBytes(Normalize(text)))
            {
                h ^= b;
                h = unchecked(h * 16777619u);
            }
            return "vo_" + h.ToString("x8");
        }

        /// <summary>The recording of this exact line, or null when it has none.</summary>
        public static AudioClip Find(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            string key = Key(text);
            if (!cache.TryGetValue(key, out var clip))
            {
                clip = Resources.Load<AudioClip>(ResourceFolder + key);
                cache[key] = clip;
            }
            return clip;
        }
    }
}
