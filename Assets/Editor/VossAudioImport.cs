using UnityEditor;
using UnityEngine;

namespace Voss.EditorTools
{
    /// <summary>
    /// Import settings for the rendered audio in Resources/Audio (see Tools/Audio), applied by folder so
    /// regenerated files never need hand-tuning:
    ///   Music  - streamed (a two-minute stereo loop is never decoded whole into memory, which matters
    ///            most in WebGL and on phones), Vorbis.
    ///   Voice  - mono, kept compressed in memory and ready to start in the same frame as its subtitle.
    ///   Sfx    - one-shots decompressed on load (instant, cheap to start); the long room tones stay
    ///            compressed in memory at a lower sample rate (they hold nothing above a few kHz).
    /// </summary>
    public class VossAudioImport : AssetPostprocessor
    {
        private const string Root = "Assets/Resources/Audio/";

        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(Root)) return;
            var importer = (AudioImporter)assetImporter;
            var s = importer.defaultSampleSettings;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;

            if (assetPath.StartsWith(Root + "Music/"))
            {
                s.loadType = AudioClipLoadType.Streaming;
                s.quality = 0.5f;
                importer.forceToMono = false;
                importer.loadInBackground = true;
            }
            else if (assetPath.StartsWith(Root + "Voice/"))
            {
                s.loadType = AudioClipLoadType.CompressedInMemory;
                s.quality = 0.6f;
                importer.forceToMono = true;
                importer.loadInBackground = false;
            }
            else if (IsRoomTone(assetPath))
            {
                s.loadType = AudioClipLoadType.CompressedInMemory;
                s.quality = 0.45f;
                s.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
                s.sampleRateOverride = 32000;
                importer.forceToMono = false;
                importer.loadInBackground = true;
            }
            else
            {
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.quality = 0.6f;
                importer.forceToMono = true;
                importer.loadInBackground = false;
            }
            importer.defaultSampleSettings = s;
        }

        private static bool IsRoomTone(string path) =>
            path.StartsWith(Root + "Sfx/RoomTone/") || path.StartsWith(Root + "Sfx/LabTone/");
    }
}
