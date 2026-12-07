using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace PMStudio.IA
{
    /// <summary>
    /// Lit les réponses de l'IA à voix haute avec Piper, un programme de synthèse vocale local.
    /// Piper reste ouvert avec la voix chargée, si bien qu'une phrase ne prend qu'environ 0,1 à 0,3 s :
    /// la réponse est lue phrase par phrase pendant que l'IA écrit la suite.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class VoiceSynthesizer : MonoBehaviour
    {
        const string MarkdownCharacters = "*_#`~>|";
        // Pas « voix » : sous Windows, ce serait le même dossier que « Voix », où est rangé le modèle de voix.
        const string OutputFolderName = "VoixLue";
        const int ProcessExitTimeoutMilliseconds = 1000;
        const int WavReadyTimeoutMilliseconds = 2000;
        const int WavPollMilliseconds = 10;

        [SerializeField] ModelInstaller installer;
        [Tooltip("Optionnel : corrige le vocabulaire et la prononciation des mots que Piper lit mal.")]
        [SerializeField] Glossary glossary;

        public bool IsReady => _process != null && _failure == null;

        // Phrases à synthétiser (rempli par le thread principal, vidé par le thread de Piper)
        // et sons prêts à jouer (dans l'autre sens).
        readonly BlockingCollection<SpeechRequest> _pending = new BlockingCollection<SpeechRequest>();
        readonly ConcurrentQueue<SpeechClip> _ready = new ConcurrentQueue<SpeechClip>();
        readonly Queue<SpeechClip> _playlist = new Queue<SpeechClip>();
        readonly StringBuilder _replyBuffer = new StringBuilder();

        // Incrémenté par Stop() : tout ce qui a été demandé avant est abandonné.
        volatile int _generation;
        volatile string _failure;
        volatile string _lastPiperLog;
        bool _failureReported;

        AudioSource _audio;
        AudioClip _currentClip;
        Process _process;

        void Awake()
        {
            _audio = GetComponent<AudioSource>();
            _audio.playOnAwake = false;
        }

        void Update()
        {
            // La voix est téléchargée au premier lancement : Piper démarre dès qu'elle est là.
            if (_process == null && _failure == null && installer && installer.IsVoiceInstalled)
                StartPiper();

            if (_failure != null && !_failureReported)
            {
                _failureReported = true;
                Debug.LogWarning($"[IA] La voix de l'IA est désactivée : {_failure}", this);
            }

            PlayNextClip();
        }

        void OnDestroy()
        {
            _pending.CompleteAdding();
            if (_process != null)
            {
                try
                {
                    // Piper s'arrête de lui-même quand son entrée se ferme ; sinon on le force.
                    if (!_process.HasExited)
                    {
                        _process.StandardInput.Close();
                        if (!_process.WaitForExit(ProcessExitTimeoutMilliseconds)) _process.Kill();
                    }
                }
                catch (Exception e) when (e is InvalidOperationException || e is IOException || e is Win32Exception)
                {
                    // Déjà arrêté.
                }
                _process.Dispose();
            }
            if (_currentClip) Destroy(_currentClip);
        }

        /// <summary>Coupe la parole et abandonne les phrases en attente.</summary>
        public void Stop()
        {
            _generation++;
            _replyBuffer.Clear();
            _playlist.Clear();
            if (_audio) _audio.Stop();
        }

        /// <summary>Reçoit la réponse de l'IA au fil de l'eau ; chaque phrase complète est lue aussitôt.</summary>
        public void AppendReply(string text)
        {
            _replyBuffer.Append(text);
            int end = LastSentenceEnd(_replyBuffer);
            if (end < 0) return;

            Speak(_replyBuffer.ToString(0, end + 1));
            _replyBuffer.Remove(0, end + 1);
        }

        /// <summary>Lit la fin de la réponse, qui ne se termine pas forcément par une ponctuation.</summary>
        public void FinishReply()
        {
            Speak(_replyBuffer.ToString());
            _replyBuffer.Clear();
        }

        void Speak(string text)
        {
            if (!IsReady) return;

            string speech = CleanForSpeech(glossary ? glossary.FixSpeech(text) : text);
            if (speech.Length == 0) return;

            var json = new StringBuilder("{\"text\":");
            Json.AppendString(json, speech);
            json.Append('}');
            _pending.Add(new SpeechRequest(_generation, json.ToString()));
        }

        void StartPiper()
        {
            // Piper est installé dans AppData\LocalLow : Windows le lance donc en intégrité basse, et il n'a pas
            // le droit d'écrire ailleurs (dans le dossier Temp, il annonce le fichier sans jamais le créer).
            // Ses fichiers WAV vont donc à côté de lui, dans les données du jeu. Les restes d'une session
            // interrompue sont effacés au passage.
            string outputFolder = Path.Combine(Application.persistentDataPath, OutputFolderName);
            Directory.CreateDirectory(outputFolder);
            foreach (string leftover in Directory.GetFiles(outputFolder, "*.wav"))
            {
                try { File.Delete(leftover); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            }

            var info = new ProcessStartInfo
            {
                FileName = installer.PiperExe,
                Arguments = $"--model \"{installer.VoicePath}\" --config \"{installer.VoiceConfigPath}\" --json-input --output_dir \"{outputFolder}\"",
                WorkingDirectory = Path.GetDirectoryName(installer.PiperExe),
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8
            };

            Process process;
            try
            {
                process = Process.Start(info);
            }
            catch (Exception e) when (e is Win32Exception || e is InvalidOperationException)
            {
                _failure = $"impossible de lancer Piper ({e.Message})";
                return;
            }
            _process = process;

            // Piper écrit son journal sur la sortie d'erreur : elle doit être lue, sinon il finit par se bloquer.
            // La dernière ligne est gardée pour expliquer une éventuelle panne.
            process.ErrorDataReceived += (_, e) =>
            {
                if (!string.IsNullOrWhiteSpace(e.Data)) _lastPiperLog = e.Data;
            };
            process.BeginErrorReadLine();

            var worker = new Thread(() => SynthesizeLoop(process)) { IsBackground = true, Name = "Piper" };
            worker.Start();
        }

        // Thread de Piper : envoie une phrase, attend le chemin du fichier WAV produit, puis le lit.
        void SynthesizeLoop(Process process)
        {
            try
            {
                Stream input = process.StandardInput.BaseStream;
                foreach (SpeechRequest request in _pending.GetConsumingEnumerable())
                {
                    if (request.Generation != _generation) continue;

                    byte[] line = Encoding.UTF8.GetBytes(request.Json + "\n");
                    input.Write(line, 0, line.Length);
                    input.Flush();

                    string wavPath = process.StandardOutput.ReadLine()?.Trim();
                    if (wavPath == null) throw new IOException("Piper s'est arrêté.");

                    float[] samples = ReadWav(WaitForWav(wavPath), out int channels, out int sampleRate);
                    File.Delete(wavPath);
                    if (samples.Length > 0)
                        _ready.Enqueue(new SpeechClip(request.Generation, samples, channels, sampleRate));
                }
            }
            catch (Exception e) when (e is IOException || e is InvalidOperationException || e is ObjectDisposedException)
            {
                _failure = _lastPiperLog == null ? e.Message : $"{e.Message} (journal de Piper : {_lastPiperLog})";
            }
        }

        // Piper annonce le fichier juste avant de le refermer : on attend de pouvoir l'ouvrir seul.
        static byte[] WaitForWav(string path)
        {
            var clock = Stopwatch.StartNew();
            while (true)
            {
                try
                {
                    using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
                    {
                        var bytes = new byte[stream.Length];
                        int read = 0;
                        while (read < bytes.Length)
                        {
                            int count = stream.Read(bytes, read, bytes.Length - read);
                            if (count == 0) break;
                            read += count;
                        }
                        return bytes;
                    }
                }
                catch (IOException) when (clock.ElapsedMilliseconds < WavReadyTimeoutMilliseconds)
                {
                    Thread.Sleep(WavPollMilliseconds);
                }
            }
        }

        void PlayNextClip()
        {
            while (_ready.TryDequeue(out SpeechClip clip))
                if (clip.Generation == _generation) _playlist.Enqueue(clip);

            if (_audio.isPlaying || _playlist.Count == 0) return;

            SpeechClip next = _playlist.Dequeue();
            if (_currentClip) Destroy(_currentClip);
            _currentClip = AudioClip.Create("Voix de l'IA", next.Samples.Length / next.Channels,
                                            next.Channels, next.SampleRate, false);
            _currentClip.SetData(next.Samples, 0);
            _audio.clip = _currentClip;
            _audio.Play();
        }

        // Fin de phrase : ponctuation suivie d'un espace, ou retour à la ligne. Le "." de "3.5" ne compte pas.
        static int LastSentenceEnd(StringBuilder text)
        {
            for (int i = text.Length - 1; i >= 0; i--)
            {
                char c = text[i];
                if (c == '\n') return i;
                if ((c == '.' || c == '!' || c == '?' || c == '…') && i + 1 < text.Length && char.IsWhiteSpace(text[i + 1]))
                    return i;
            }
            return -1;
        }

        // Retire ce qui ne se prononce pas : mise en forme Markdown et émojis, que l'IA ajoute volontiers.
        static string CleanForSpeech(string text)
        {
            var speech = new StringBuilder(text.Length);
            bool hasWord = false;
            // Forme composée d'abord : un « é » écrit « e » + accent ne doit pas perdre son accent ci-dessous.
            foreach (char c in text.Normalize(NormalizationForm.FormC))
            {
                if (char.IsSurrogate(c) || MarkdownCharacters.IndexOf(c) >= 0) continue;
                UnicodeCategory category = char.GetUnicodeCategory(c);
                if (category == UnicodeCategory.OtherSymbol || category == UnicodeCategory.Format ||
                    category == UnicodeCategory.NonSpacingMark) continue;

                if (char.IsWhiteSpace(c))
                {
                    if (speech.Length > 0 && speech[speech.Length - 1] != ' ') speech.Append(' ');
                }
                else
                {
                    speech.Append(c);
                    hasWord |= char.IsLetterOrDigit(c);
                }
            }
            return hasWord ? speech.ToString().Trim() : "";
        }

        static float[] ReadWav(byte[] bytes, out int channels, out int sampleRate)
        {
            channels = 1;
            sampleRate = 0;

            for (int position = 12; position + 8 <= bytes.Length;)
            {
                string chunkId = Encoding.ASCII.GetString(bytes, position, 4);
                int chunkSize = BitConverter.ToInt32(bytes, position + 4);
                int data = position + 8;

                if (chunkId == "fmt ")
                {
                    channels = BitConverter.ToInt16(bytes, data + 2);
                    sampleRate = BitConverter.ToInt32(bytes, data + 4);
                }
                else if (chunkId == "data")
                {
                    int count = Math.Min(chunkSize, bytes.Length - data) / 2;
                    var samples = new float[count];
                    for (int i = 0; i < count; i++)
                        samples[i] = BitConverter.ToInt16(bytes, data + 2 * i) / 32768f;
                    return samples;
                }
                position = data + chunkSize + (chunkSize & 1);
            }
            throw new InvalidDataException("fichier audio de Piper illisible");
        }

        readonly struct SpeechRequest
        {
            public readonly int Generation;
            public readonly string Json;

            public SpeechRequest(int generation, string json)
            {
                Generation = generation;
                Json = json;
            }
        }

        readonly struct SpeechClip
        {
            public readonly int Generation;
            public readonly float[] Samples;
            public readonly int Channels;
            public readonly int SampleRate;

            public SpeechClip(int generation, float[] samples, int channels, int sampleRate)
            {
                Generation = generation;
                Samples = samples;
                Channels = channels;
                SampleRate = sampleRate;
            }
        }
    }
}
