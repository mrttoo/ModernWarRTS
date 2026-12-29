using UnityEditor;
using UnityEngine;

// Keep the score compressed between reads and short, latency-sensitive effects in PCM.
sealed class CoastAudioImport : AssetPostprocessor
{
    void OnPreprocessAudio()
    {
        if(!assetPath.StartsWith("Assets/Coast/Resources/Audio/"))return;
        bool music=assetPath.Contains("/Score/");
        var importer=(AudioImporter)assetImporter;
        var settings=importer.defaultSampleSettings;
        settings.loadType=music?AudioClipLoadType.CompressedInMemory:AudioClipLoadType.DecompressOnLoad;
        settings.compressionFormat=music?AudioCompressionFormat.Vorbis:AudioCompressionFormat.PCM;
        settings.quality=.79f;
        settings.preloadAudioData=true;
        settings.sampleRateSetting=music?AudioSampleRateSetting.PreserveSampleRate:AudioSampleRateSetting.OverrideSampleRate;
        if(!music)settings.sampleRateOverride=32000;
        importer.defaultSampleSettings=settings;
    }
}
