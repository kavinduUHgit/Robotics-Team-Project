using System;
using System.Text;
using DeskBuddy.Core;
using Unity.InferenceEngine;
using UnityEngine;

namespace DeskBuddy.Voice
{
    /// <summary>
    /// Offline speech-to-text with Whisper-tiny on Unity Inference Engine, following Unity's
    /// RunWhisper sample (huggingface.co/unity/inference-engine-whisper-tiny): log-mel spectrogram →
    /// encoder → greedy decoder loop (decoder 1 builds the key/value cache, decoder 2 predicts the
    /// next token) → byte-level BPE vocabulary. English only. Each decoder step awaits its GPU
    /// readback, so the work is spread over frames and the simulation keeps running.
    /// Audio stays in memory and is discarded after use: nothing is written to disk.
    /// </summary>
    public class WhisperSpeechToText : ConfiguredBehaviour, ISpeechToText
    {
        [Tooltip("logmel_spectrogram.onnx")] public ModelAsset logMelSpectro;
        [Tooltip("encoder_model.onnx")] public ModelAsset audioEncoder;
        [Tooltip("decoder_model.onnx")] public ModelAsset audioDecoder1;
        [Tooltip("decoder_with_past_model.onnx")] public ModelAsset audioDecoder2;
        [Tooltip("vocab.json")] public TextAsset vocab;
        [Tooltip("Inference backend (GPUCompute runs on Metal on a Mac).")] public BackendType backend = BackendType.GPUCompute;

        // Whisper special tokens (see the model's added_tokens).
        const int EndOfText = 50257;
        const int StartOfTranscript = 50258;
        const int English = 50259;
        const int Transcribe = 50359;
        const int NoTimeStamps = 50363;
        const int VocabSize = 51865;
        const int DecoderLayers = 4;
        // Whisper always looks at a 30 s window of 16 kHz audio (shorter clips are zero-padded).
        const int WindowSamples = 30 * 16000;

        Worker _spectrogram, _encoder, _decoder1, _decoder2, _argmax;
        WhisperTokenizer _tokenizer;
        string _status = "not loaded";

        /// <inheritdoc/>
        public string EngineName => "Whisper-tiny (" + backend + ")";
        /// <inheritdoc/>
        public bool Available { get; private set; }
        /// <inheritdoc/>
        public bool Busy { get; private set; }
        /// <inheritdoc/>
        public string Status => _status;

        /// <summary>Load the models and create the workers. Returns false (with Status set) on failure.</summary>
        public bool Load()
        {
            if (Available) return true;
            try
            {
                if (logMelSpectro == null || audioEncoder == null || audioDecoder1 == null || audioDecoder2 == null || vocab == null)
                    throw new Exception("model files missing (run DeskBuddy/Download ML Models)");
                _tokenizer = new WhisperTokenizer(vocab.text);
                _spectrogram = new Worker(ModelLoader.Load(logMelSpectro), backend);
                _encoder = new Worker(ModelLoader.Load(audioEncoder), backend);
                _decoder1 = new Worker(ModelLoader.Load(audioDecoder1), backend);
                _decoder2 = new Worker(ModelLoader.Load(audioDecoder2), backend);
                var graph = new FunctionalGraph();
                var logits = graph.AddInput(DataType.Float, new DynamicTensorShape(1, 1, VocabSize));
                _argmax = new Worker(graph.Compile(Functional.ArgMax(logits, -1, false)), backend);
                Available = true;
                _status = "ready";
            }
            catch (Exception e)
            {
                Available = false;
                _status = "failed to load: " + e.Message;
                Debug.LogWarning("[DeskBuddy] Whisper " + _status);
                DisposeWorkers();
            }
            return Available;
        }

        /// <inheritdoc/>
        void ISpeechToText.Transcribe(float[] samples, Action<string> done)
        {
            if (!Available || Busy) { done?.Invoke(null); return; }
            Run(samples, done);
        }

        async void Run(float[] samples, Action<string> done)
        {
            Busy = true;
            _status = "transcribing";
            string text = null;
            Tensor<float> audio = null;
            try
            {
                var window = new float[WindowSamples];
                Array.Copy(samples, window, Math.Min(samples.Length, WindowSamples));
                audio = new Tensor<float>(new TensorShape(1, WindowSamples), window);
                _spectrogram.Schedule(audio);
                _encoder.Schedule(_spectrogram.PeekOutput() as Tensor<float>);
                var encoded = _encoder.PeekOutput() as Tensor<float>;

                var tokens = new int[Cfg.voice.maxTokens + 4];
                tokens[0] = StartOfTranscript;
                tokens[1] = English;
                tokens[2] = Transcribe;
                int count = 3;
                int last = NoTimeStamps;
                var sb = new StringBuilder();
                while (count < tokens.Length - 1)
                {
                    int next = await Step(tokens, count, last, encoded);
                    tokens[count++] = last;
                    last = next;
                    if (next == EndOfText) break;
                    if (next < _tokenizer.Count) sb.Append(_tokenizer.Decode(next));
                }
                text = sb.ToString().Trim();
                _status = "ready";
            }
            catch (Exception e)
            {
                _status = "error: " + e.Message;
                Debug.LogWarning("[DeskBuddy] Whisper " + _status);
            }
            finally
            {
                audio?.Dispose();
                Busy = false;
            }
            done?.Invoke(text);
        }

        async Awaitable<int> Step(int[] tokens, int count, int last, Tensor<float> encoded)
        {
            var ids = new int[count];
            Array.Copy(tokens, ids, count);
            using var tokensTensor = new Tensor<int>(new TensorShape(1, count), ids);
            using var lastTensor = new Tensor<int>(new TensorShape(1, 1), new[] { last });

            _decoder1.SetInput("input_ids", tokensTensor);
            _decoder1.SetInput("encoder_hidden_states", encoded);
            _decoder1.Schedule();

            _decoder2.SetInput("input_ids", lastTensor);
            for (int l = 0; l < DecoderLayers; l++)
            {
                foreach (var part in new[] { "decoder.key", "decoder.value", "encoder.key", "encoder.value" })
                    _decoder2.SetInput($"past_key_values.{l}.{part}", _decoder1.PeekOutput($"present.{l}.{part}") as Tensor<float>);
            }
            _decoder2.Schedule();

            _argmax.Schedule(_decoder2.PeekOutput("logits") as Tensor<float>);
            using var token = await _argmax.PeekOutput().ReadbackAndCloneAsync() as Tensor<int>;
            return token[0];
        }

        void OnDestroy() => DisposeWorkers();

        void DisposeWorkers()
        {
            _spectrogram?.Dispose(); _encoder?.Dispose(); _decoder1?.Dispose(); _decoder2?.Dispose(); _argmax?.Dispose();
            _spectrogram = _encoder = _decoder1 = _decoder2 = _argmax = null;
        }
    }
}
