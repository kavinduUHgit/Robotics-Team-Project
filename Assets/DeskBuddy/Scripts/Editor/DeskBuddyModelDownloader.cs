using System.IO;
using System.Net.Http;
using UnityEditor;
using UnityEngine;

namespace DeskBuddy.EditorTools
{
    /// <summary>
    /// Downloads the large ML model files that are kept out of git (see ThirdParty/CREDITS.md):
    /// Whisper-tiny from Unity's Hugging Face sample. Then re-run Install Robot Software.
    /// </summary>
    public static class DeskBuddyModelDownloader
    {
        const string WhisperRepo = "https://huggingface.co/unity/inference-engine-whisper-tiny/resolve/main/";
        static readonly string[] WhisperFiles =
        {
            "models/logmel_spectrogram.onnx", "models/encoder_model.onnx", "models/decoder_model.onnx",
            "models/decoder_with_past_model.onnx", "data/vocab.json"
        };

        /// <summary>Download any missing model files.</summary>
        [MenuItem("DeskBuddy/Download ML Models", priority = 30)]
        public static async void Download()
        {
            string dir = Path.Combine(Application.dataPath, "DeskBuddy/Models/ML/Whisper");
            Directory.CreateDirectory(dir);
            using var http = new HttpClient { Timeout = System.TimeSpan.FromMinutes(15) };
            int i = 0;
            foreach (var f in WhisperFiles)
            {
                string dest = Path.Combine(dir, Path.GetFileName(f));
                i++;
                if (File.Exists(dest) && new FileInfo(dest).Length > 0) continue;
                EditorUtility.DisplayProgressBar("DeskBuddy", "Downloading " + Path.GetFileName(f), i / (float)WhisperFiles.Length);
                try
                {
                    var bytes = await http.GetByteArrayAsync(WhisperRepo + f);
                    File.WriteAllBytes(dest, bytes);
                }
                catch (System.Exception e)
                {
                    Debug.LogError($"[DeskBuddy] Download of {f} failed: {e.Message}");
                }
            }
            EditorUtility.ClearProgressBar();
            AssetDatabase.Refresh();
            Debug.Log("[DeskBuddy] ML models ready. Run DeskBuddy/Install Robot Software to hook them up.");
        }
    }
}
