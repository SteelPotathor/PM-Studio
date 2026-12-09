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
        [Tooltip("Optionnel : vocabulaire d'Orange ajouté aux consignes et corrections des réponses.")]
        [SerializeField] Glossary glossary;

        [Tooltip("Consigne utilisée seulement sans profil de client (voir CustomerProfiles), qui la remplace sinon.")]
        [SerializeField, TextArea(3, 8)]
        string systemPrompt =
            "Tu joues un client d'Orange qui appelle le service client d'Orange. " +
            "Le joueur est le conseiller Orange qui doit t'aider à résoudre ton problème ou répondre à tes questions. " +
            "Reste toujours dans ton personnage : ne dis jamais que tu es une IA et ne joue jamais le rôle du conseiller. " +
            "Tu parles au téléphone, en français : réponds par une à trois phrases courtes et naturelles, " +
            "sans liste, sans emoji ni mise en forme, car ton texte est lu à voix haute. " +
            "Tu appelles pour un problème plausible avec ta box, ta fibre, ta ligne fixe, ta TV, ton forfait mobile " +
            "ou ta facture : garde le même jusqu'à la fin de l'appel.";

        [SerializeField, Range(0f, 2f)] float temperature = 0.7f;
        // Une réplique de client au téléphone tient en quelques phrases : au-delà, le modèle divague.
        const int MaxReplyTokens = 512;
        [Tooltip("Longueur maximale d'une réplique du client, en tokens (512 au plus).")]
        [SerializeField, Range(64, MaxReplyTokens)] int maxTokens = MaxReplyTokens;

        [Header("Transcription des messages vocaux")]
        [Tooltip("Coché : le modèle transcrit l'audio, le chat l'affiche, puis le modèle répond au texte. " +
                 "Décoché : l'audio est envoyé tel quel et le chat affiche « [Message vocal] ».")]
        [SerializeField] bool transcribeWithModel = true;
        [Tooltip("Donner le contexte du jeu aide le modèle à choisir le bon mot entre deux sons proches " +
                 "(mesuré : « potions » au lieu de « portions »).")]
        [SerializeField, TextArea(2, 5)]
        string transcriptionPrompt =
            "Transcris mot pour mot ce que dit le joueur dans cet audio, avec la ponctuation. " +
            "Le joueur est conseiller au service client d'Orange et parle au téléphone à un client " +
            "qui l'appelle pour un problème ou une question sur sa box, sa fibre, sa ligne fixe, sa TV, " +
            "son forfait mobile, sa carte SIM ou sa facture. " +
            "Réponds uniquement par la transcription, sans guillemets ni commentaire.";
        [Tooltip("Assez pour 30 s de parole.")]
        [SerializeField] int transcriptionMaxTokens = 256;

        // Délais maximum : si le serveur ne répond plus, la requête échoue au lieu de bloquer l'appel pour toujours.
        const int ReplyTimeoutSeconds = 90;
        const int TranscriptionTimeoutSeconds = 60;

        public bool IsBusy { get; private set; }
        public bool CanSend => !IsBusy && server != null && server.IsReady;
        public bool TranscribesVoice => transcribeWithModel;

        // Le modèle n'a pas de mémoire propre : toute la conversation lui est renvoyée à chaque message.
        readonly List<ChatMessage> _history = new List<ChatMessage>();

        // La consigne en cours : celle de l'Inspector, ou celle d'un profil de client.
        string _activeSystemPrompt;

        // Change à chaque nouvelle conversation : une réponse arrivée après coup (appel raccroché pendant
        // que le client parlait) ne doit pas s'inscrire dans la conversation suivante.
        int _conversation;

        // Les actions du conseiller (bouton « Faire » d'une fiche), annoncées au client avec la réplique suivante.
        readonly List<string> _advisorActions = new List<string>();

        /// <summary>Une action faite par le conseiller dans ses outils : le client l'apprend avec la réplique suivante.</summary>
        public void AddAdvisorAction(string action)
        {
            if (!_advisorActions.Contains(action)) _advisorActions.Add(action);
        }

        string WithAdvisorActions(string text)
        {
            if (_advisorActions.Count == 0) return text;
            string actions = string.Join(" ; ", _advisorActions);
            _advisorActions.Clear();
            return $"[Le conseiller a fait : {actions}.] {text}";
        }

        void Awake()
        {
            _activeSystemPrompt = systemPrompt;
            ResetConversation();
        }

        public void ResetConversation()
        {
            _conversation++;
            _advisorActions.Clear();
            _history.Clear();
            string prompt = glossary ? glossary.AddVocabularyTo(_activeSystemPrompt) : _activeSystemPrompt;
            _history.Add(ChatMessage.FromText("system", prompt));
        }

        /// <summary>
        /// L'appel jusqu'ici, une réplique par ligne, sans la consigne du modèle :
        /// c'est ce qu'un témoin de l'appel aurait entendu.
        /// </summary>
        public string BuildTranscript(string playerLabel, string customerLabel)
        {
            var text = new StringBuilder();
            foreach (var message in _history)
            {
                if (message.Role == "system") continue;
                string author = message.Role == "user" ? playerLabel : customerLabel;
                string line = message.IsVoice ? "[message vocal non transcrit]" : message.Text;
                text.Append(author).Append(" : ").AppendLine(line);
            }
            return text.ToString().TrimEnd();
        }

        /// <summary>Remplace la consigne du modèle et recommence la conversation.</summary>
        public void SetSystemPrompt(string prompt)
        {
            _activeSystemPrompt = prompt;
            ResetConversation();
        }

        /// <param name="onToken">Reçoit chaque morceau de texte dès qu'il arrive.</param>
        /// <param name="onDone">Reçoit null en cas de succès, sinon le message d'erreur.</param>
        /// <returns>false si l'envoi est impossible pour l'instant (serveur pas prêt ou réponse en cours).</returns>
        public bool TrySend(string userText, Action<string> onToken, Action<string> onDone) =>
            CanSend && TrySendMessage(ChatMessage.FromText("user", WithAdvisorActions(userText)), onToken, onDone);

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
            int conversation = _conversation;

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

            if (conversation != _conversation)
            {
                IsBusy = false;
                yield break;
            }

            if (glossary) transcript = glossary.FixText(transcript);
            onTranscript?.Invoke(transcript);
            var userMessage = ChatMessage.FromText("user", WithAdvisorActions(transcript));
            _history.Add(userMessage);
            yield return SendRoutine(userMessage, onToken, onDone);
        }

        // Requête à part, hors de la conversation : le modèle ne doit faire que transcrire.
        // Température 0 pour qu'il recopie ce qu'il entend au lieu de reformuler.
        IEnumerator Transcribe(byte[] wav, Action<string, string> onFinished)
        {
            var body = new ChatRequest
            {
                Messages = new[] { ChatMessage.FromWav("user", wav, glossary ? glossary.AddVocabularyTo(transcriptionPrompt) : transcriptionPrompt) },
                Stream = false,
                Temperature = 0f,
                MaxTokens = transcriptionMaxTokens
            };

            using (var request = ChatApi.CreatePost(server.ChatCompletionsUrl, body, new DownloadHandlerBuffer()))
            {
                request.timeout = TranscriptionTimeoutSeconds;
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
            int conversation = _conversation;

            var body = new ChatRequest
            {
                Messages = _history.ToArray(),
                Stream = true,
                Temperature = temperature,
                MaxTokens = Mathf.Min(maxTokens, MaxReplyTokens)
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
                request.timeout = ReplyTimeoutSeconds;
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success) error = request.error;
            }

            // La conversation a été recommencée pendant la réponse : celle-ci appartient à l'appel d'avant.
            if (conversation != _conversation)
            {
                IsBusy = false;
                yield break;
            }

            if (error == null)
            {
                // Corrigée dans l'historique aussi : le modèle ne doit pas relire et répéter ses propres fautes.
                string text = answer.ToString();
                _history.Add(ChatMessage.FromText("assistant", glossary ? glossary.FixText(text) : text));
            }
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
