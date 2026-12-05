using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace PMStudio.IA
{
    public class ChatClient : MonoBehaviour
    {
        [SerializeField] LlamaServer server;

        [SerializeField, TextArea(3, 8)]
        string systemPrompt =
            "Tu es un assistant sympathique intégré dans un jeu vidéo. Réponds en français, de façon concise.";

        [SerializeField, Range(0f, 2f)] float temperature = 0.7f;
        [SerializeField] int maxTokens = 512;

        [Header("Transcription des messages vocaux")]
        [Tooltip("Coché : le modèle transcrit l'audio, le chat l'affiche, puis le modèle répond au texte. " +
                 "Décoché : l'audio est envoyé tel quel et le chat affiche « [Message vocal] ».")]
        [SerializeField] bool transcribeWithModel = true;
        [Tooltip("Donner le contexte du jeu aide le modèle à choisir le bon mot entre deux sons proches " +
                 "(mesuré : « potions » au lieu de « portions »).")]
        [SerializeField, TextArea(2, 5)]
        string transcriptionPrompt =
            "Transcris mot pour mot ce que dit le joueur dans cet audio, avec la ponctuation. " +
            "Le joueur parle à un personnage dans un jeu vidéo de fantasy. " +
            "Réponds uniquement par la transcription, sans guillemets ni commentaire.";
        [Tooltip("Assez pour 30 s de parole.")]
        [SerializeField] int transcriptionMaxTokens = 256;

        public bool IsBusy { get; private set; }
        public bool CanSend => !IsBusy && server != null && server.IsReady;
        public bool TranscribesVoice => transcribeWithModel;

        // Le modèle n'a pas de mémoire propre : toute la conversation lui est renvoyée à chaque message.
        readonly List<ChatMessage> _history = new List<ChatMessage>();

        void Awake() => ResetConversation();

        public void ResetConversation()
        {
            _history.Clear();
            _history.Add(ChatMessage.FromText("system", systemPrompt));
        }

        /// <param name="onToken">Reçoit chaque morceau de texte dès qu'il arrive.</param>
        /// <param name="onDone">Reçoit null en cas de succès, sinon le message d'erreur.</param>
        /// <returns>false si l'envoi est impossible pour l'instant (serveur pas prêt ou réponse en cours).</returns>
        public bool TrySend(string userText, Action<string> onToken, Action<string> onDone) =>
            TrySendMessage(ChatMessage.FromText("user", userText), onToken, onDone);

        /// <summary>
        /// Envoie un message vocal (WAV). Si la transcription est activée, le modèle le transcrit d'abord,
        /// puis répond au texte, et l'historique ne garde que le texte, bien plus léger que l'audio.
        /// Sinon, l'audio est envoyé tel quel.
        /// </summary>
        /// <param name="onTranscript">Reçoit le texte compris, avant la réponse (jamais appelé sans transcription).</param>
        /// <returns>false si l'envoi est impossible pour l'instant ou si le modèle chargé n'accepte pas l'audio.</returns>
        public bool TrySendVoice(byte[] wav, Action<string> onTranscript, Action<string> onToken, Action<string> onDone)
        {
            if (!CanSend || !server.SupportsAudio) return false;

            if (transcribeWithModel)
                StartCoroutine(VoiceRoutine(wav, onTranscript, onToken, onDone));
            else
                TrySendMessage(ChatMessage.FromWav("user", wav), onToken, onDone);
            return true;
        }

        IEnumerator VoiceRoutine(byte[] wav, Action<string> onTranscript, Action<string> onToken, Action<string> onDone)
        {
            IsBusy = true;

            string transcript = null;
            string error = null;
            yield return Transcribe(wav, (text, failure) => { transcript = text; error = failure; });

            if (error == null && string.IsNullOrWhiteSpace(transcript))
                error = "aucune parole reconnue";
            if (error != null)
            {
                IsBusy = false;
                onDone?.Invoke(error);
                yield break;
            }

            onTranscript?.Invoke(transcript);
            var userMessage = ChatMessage.FromText("user", transcript);
            _history.Add(userMessage);
            yield return SendRoutine(userMessage, onToken, onDone);
        }

        // Requête à part, hors de la conversation : le modèle ne doit faire que transcrire.
        // Température 0 pour qu'il recopie ce qu'il entend au lieu de reformuler.
        IEnumerator Transcribe(byte[] wav, Action<string, string> onFinished)
        {
            var body = new ChatRequest
            {
                Messages = new[] { ChatMessage.FromWav("user", wav, transcriptionPrompt) },
                Stream = false,
                Temperature = 0f,
                MaxTokens = transcriptionMaxTokens
            };

            using (var request = ChatApi.CreatePost(server.ChatCompletionsUrl, body, new DownloadHandlerBuffer()))
            {
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    onFinished(null, request.error);
                    yield break;
                }

                string text = JsonUtility.FromJson<ChatCompletion>(request.downloadHandler.text)?.FirstContent;
                onFinished(text?.Trim().Trim('"', '«', '»').Trim(), null);
            }
        }

        bool TrySendMessage(ChatMessage userMessage, Action<string> onToken, Action<string> onDone)
        {
            if (!CanSend) return false;

            _history.Add(userMessage);
            StartCoroutine(SendRoutine(userMessage, onToken, onDone));
            return true;
        }

        IEnumerator SendRoutine(ChatMessage userMessage, Action<string> onToken, Action<string> onDone)
        {
            IsBusy = true;

            var body = new ChatRequest
            {
                Messages = _history.ToArray(),
                Stream = true,
                Temperature = temperature,
                MaxTokens = maxTokens
            };

            var answer = new StringBuilder();
            var downloadHandler = new SseDownloadHandler(token =>
            {
                answer.Append(token);
                onToken?.Invoke(token);
            });

            string error = null;
            using (var request = ChatApi.CreatePost(server.ChatCompletionsUrl, body, downloadHandler))
            {
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success) error = request.error;
            }

            if (error == null)
                _history.Add(ChatMessage.FromText("assistant", answer.ToString()));
            else
                _history.Remove(userMessage);

            IsBusy = false;
            onDone?.Invoke(error);
        }

        // Lit le flux Server-Sent Events : une ligne "data: {json}" par morceau, puis "data: [DONE]".
        class SseDownloadHandler : DownloadHandlerScript
        {
            const string DataPrefix = "data:";
            const string DoneMarker = "[DONE]";

            readonly Action<string> _onToken;
            readonly StringBuilder _pending = new StringBuilder();

            // Un caractère accentué peut être coupé entre deux paquets : le Decoder garde les octets incomplets.
            readonly Decoder _utf8 = Encoding.UTF8.GetDecoder();

            public SseDownloadHandler(Action<string> onToken) : base(new byte[4096]) => _onToken = onToken;

            protected override bool ReceiveData(byte[] data, int length)
            {
                var chars = new char[_utf8.GetCharCount(data, 0, length)];
                _utf8.GetChars(data, 0, length, chars, 0);
                _pending.Append(chars);
                HandleCompleteLines();
                return true;
            }

            void HandleCompleteLines()
            {
                string text = _pending.ToString();
                int start = 0;
                int newline;
                while ((newline = text.IndexOf('\n', start)) >= 0)
                {
                    HandleLine(text.Substring(start, newline - start).Trim());
                    start = newline + 1;
                }
                _pending.Remove(0, start);
            }

            void HandleLine(string line)
            {
                if (!line.StartsWith(DataPrefix, StringComparison.Ordinal)) return;

                string payload = line.Substring(DataPrefix.Length).Trim();
                if (payload == DoneMarker) return;

                string token = JsonUtility.FromJson<ChatChunk>(payload)?.FirstContent;
                if (!string.IsNullOrEmpty(token)) _onToken(token);
            }
        }
    }
}
