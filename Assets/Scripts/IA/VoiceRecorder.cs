using UnityEngine;

namespace PMStudio.IA
{
    // Enregistre le micro par défaut et rend l'enregistrement au format WAV, prêt à envoyer à l'IA.
    public class VoiceRecorder : MonoBehaviour
    {
        // Fréquence native des encodeurs audio de type Whisper/Gemma : llama.cpp rééchantillonne sinon.
        const int PreferredSampleRate = 16000;
        const float MinimumSeconds = 0.3f;

        [Tooltip("Durée maximale d'un message vocal.")]
        [SerializeField, Range(1, 30)] int maxSeconds = 30;

        AudioClip _clip;

        public bool IsMicrophoneAvailable => Microphone.devices.Length > 0;
        public bool IsRecording => _clip != null;
        public float RecordedSeconds => IsRecording ? Microphone.GetPosition(null) / (float)_clip.frequency : 0f;
        public int MaxSeconds => maxSeconds;

        void OnDisable() => DiscardRecording();

        public bool TryStartRecording()
        {
            if (IsRecording || !IsMicrophoneAvailable) return false;

            Microphone.GetDeviceCaps(null, out int minRate, out int maxRate);
            bool anyRate = minRate == 0 && maxRate == 0;
            int sampleRate = anyRate ? PreferredSampleRate : Mathf.Clamp(PreferredSampleRate, minRate, maxRate);

            _clip = Microphone.Start(null, false, maxSeconds, sampleRate);
            return _clip != null;
        }

        /// <returns>false si rien n'était enregistré ou si l'enregistrement est trop court pour être compris.</returns>
        public bool TryStopRecording(out byte[] wav, out float durationSeconds)
        {
            wav = null;
            durationSeconds = 0f;
            if (!IsRecording) return false;

            // Un enregistrement qui a atteint la durée maximale s'arrête seul : il est alors complet.
            int sampleCount = Microphone.IsRecording(null) ? Microphone.GetPosition(null) : _clip.samples;
            Microphone.End(null);

            durationSeconds = sampleCount / (float)_clip.frequency;
            if (durationSeconds >= MinimumSeconds)
            {
                var samples = new float[sampleCount * _clip.channels];
                _clip.GetData(samples, 0);
                wav = WavEncoder.Encode(samples, _clip.channels, _clip.frequency);
            }

            Destroy(_clip);
            _clip = null;
            return wav != null;
        }

        void DiscardRecording()
        {
            if (!IsRecording) return;
            Microphone.End(null);
            Destroy(_clip);
            _clip = null;
        }
    }

    static class WavEncoder
    {
        const int HeaderSize = 44;
        const int BytesPerSample = 2;

        // PCM 16 bits little-endian, le format WAV le plus largement lu.
        public static byte[] Encode(float[] samples, int channels, int sampleRate)
        {
            int dataSize = samples.Length * BytesPerSample;
            var wav = new byte[HeaderSize + dataSize];

            WriteAscii(wav, 0, "RIFF");
            WriteInt32(wav, 4, HeaderSize - 8 + dataSize);
            WriteAscii(wav, 8, "WAVE");
            WriteAscii(wav, 12, "fmt ");
            WriteInt32(wav, 16, 16);
            WriteInt16(wav, 20, 1);
            WriteInt16(wav, 22, channels);
            WriteInt32(wav, 24, sampleRate);
            WriteInt32(wav, 28, sampleRate * channels * BytesPerSample);
            WriteInt16(wav, 32, channels * BytesPerSample);
            WriteInt16(wav, 34, BytesPerSample * 8);
            WriteAscii(wav, 36, "data");
            WriteInt32(wav, 40, dataSize);

            for (int i = 0; i < samples.Length; i++)
            {
                short pcm = (short)(Mathf.Clamp(samples[i], -1f, 1f) * short.MaxValue);
                WriteInt16(wav, HeaderSize + i * BytesPerSample, pcm);
            }

            return wav;
        }

        static void WriteAscii(byte[] buffer, int offset, string text)
        {
            for (int i = 0; i < text.Length; i++) buffer[offset + i] = (byte)text[i];
        }

        static void WriteInt16(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)value;
            buffer[offset + 1] = (byte)(value >> 8);
        }

        static void WriteInt32(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)value;
            buffer[offset + 1] = (byte)(value >> 8);
            buffer[offset + 2] = (byte)(value >> 16);
            buffer[offset + 3] = (byte)(value >> 24);
        }
    }
}
