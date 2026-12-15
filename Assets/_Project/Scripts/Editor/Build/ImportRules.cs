using UnityEditor;
using UnityEngine;

namespace Game.Editor.Build
{
    /// <summary>How new pictures, models and sounds are imported, so a mistake in the import window
    /// cannot ship. The rules apply when a file is first imported; an asset set by hand afterwards
    /// is kept, and the tests report one that is out of bounds.</summary>
    public sealed class ImportRules : AssetPostprocessor
    {
        public const int MaxTextureSize = 2048;
        /// <summary>Longer than this and a sound streams instead of being held in memory.</summary>
        public const float LongSoundSeconds = 8f;

        static bool Ours(string path) => path.StartsWith(AssetChecks.Root + "/") && !path.Contains("/Tests/");

        void OnPreprocessTexture()
        {
            if (!Ours(assetPath) || !assetImporter.importSettingsMissing) return;
            var importer = (TextureImporter)assetImporter;
            importer.maxTextureSize = MaxTextureSize;
            importer.isReadable = false;
            importer.mipmapEnabled = !assetPath.Contains("/UI/");
            var android = importer.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = MaxTextureSize;
            android.format = TextureImporterFormat.ASTC_6x6;
            importer.SetPlatformTextureSettings(android);
        }

        void OnPreprocessModel()
        {
            if (!Ours(assetPath) || !assetImporter.importSettingsMissing) return;
            var importer = (ModelImporter)assetImporter;
            importer.isReadable = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.meshCompression = ModelImporterMeshCompression.Medium;
        }

        void OnPreprocessAudio()
        {
            if (!Ours(assetPath) || !assetImporter.importSettingsMissing) return;
            var importer = (AudioImporter)assetImporter;
            importer.forceToMono = true;
            importer.loadInBackground = true;
            var settings = importer.defaultSampleSettings;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.5f;
            // short effects are decoded when loaded, so playing one costs no time
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            importer.defaultSampleSettings = settings;
        }
    }
}
