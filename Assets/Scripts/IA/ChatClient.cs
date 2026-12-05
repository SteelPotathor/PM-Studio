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

        public bool IsBusy { get; private set; }
        public bool CanSend => !IsBusy && server != null && server.IsReady;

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

        /// <summary>Envoie un message vocal (WAV). Le modèle l'écoute directement, sans transcription.</summary>
        /// <returns>false si l'envoi est impossible pour l'instant ou si le modèle chargé n'accepte pas l'audio.</returns>
        public bool TrySendVoice(byte[] wav, Action<string> onToken, Action<string> onDone) =>
            server != null && server.SupportsAudio &&
            TrySendMessage(ChatMessage.FromWav("user", wav), onToken, onDone);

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
