using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

namespace PMStudio.IA
{
    /// <summary>Le ton d'une réplique du conseiller, tel que l'IA le perçoit.</summary>
    public enum ReplyTone { Neutral, Kind, Curt }

    /// <summary>
    /// L'analyse IA de chaque réplique du conseiller, réduite au plus simple pour un petit modèle local :
    /// il ne voit ni l'historique ni les consignes de la partie, seulement la dernière réplique, la réponse du client,
    /// et une courte liste d'étapes possibles préparée par le jeu. Il répond par un numéro et un ton, rien d'autre.
    /// Tout le reste (avancement, « où on en est », prochaine étape) est écrit à l'avance dans les fiches et tenu par le jeu.
    /// </summary>
    public class OperatorCoach : MonoBehaviour
    {
        // Dans le code et pas dans l'Inspector : la scène ne doit pas garder une ancienne version de la consigne.
        const string Instructions =
            "Tu analyses une seule réplique d'un conseiller du service client d'Orange, pour un jeu de formation. " +
            "Réponds exactement sur deux lignes, sans aucun autre texte :\n" +
            "ÉTAPE: <le numéro de l'étape de la liste que le conseiller vient de poser ou de faire, même avec d'autres mots, ou 0 si aucune>\n" +
            "TON: <aimable, neutre ou sec>";

        const int MinAnalysisTokens = 32;
        // Si le serveur ne répond plus, l'analyse est abandonnée : la partie continue sans elle.
        const int AnalysisTimeoutSeconds = 20;

        static readonly Regex StepPattern = new Regex(@"[ÉE]TAPE\s*:\s*(\d+)", RegexOptions.IgnoreCase);
        static readonly Regex TonePattern = new Regex(@"TON\s*:\s*(\w+)", RegexOptions.IgnoreCase);

        [Tooltip("Affiché au début de chaque appel, sans interroger le modèle.")]
        [SerializeField, TextArea(2, 4)]
        string openingTip =
            "Présentez-vous (« Service client Orange, [prénom], bonjour »), " +
            "demandez le nom du client et le motif de son appel.";

        [SerializeField] LlamaServer server;
        [SerializeField] Glossary glossary;
        [Tooltip("Assez pour les deux lignes de la réponse.")]
        [SerializeField] int analysisMaxTokens = 32;

        public string OpeningTip => openingTip;

        UnityWebRequest _request;
        // Chaque demande reçoit un numéro : la réponse d'une demande annulée entre-temps est ignorée.
        int _requestNumber;

        /// <summary>Vrai si le modèle est prêt à analyser une réplique.</summary>
        public bool IsReady => server && server.IsReady;

        /// <summary>
        /// Demande quelle étape de la liste la réplique du conseiller vient de faire, et sur quel ton.
        /// Annule la demande précédente si elle n'est pas arrivée.
        /// </summary>
        /// <param name="playerLine">La dernière réplique du conseiller.</param>
        /// <param name="customerLine">La réponse du client qui a suivi.</param>
        /// <param name="options">Les étapes possibles, déjà rédigées (« Demander : … », « Faire : … »), dans l'ordre.</param>
        /// <param name="onResult">Reçoit l'indice dans options (-1 : aucune) et le ton ; jamais appelé en cas d'échec ou d'annulation.</param>
        /// <param name="onDone">Appelé à la fin, réussite ou échec, sauf si la demande a été annulée.</param>
        public void AnalyzeReply(string playerLine, string customerLine, IList<string> options,
                                 Action<int, ReplyTone> onResult, Action onDone)
        {
            Cancel();
            if (!IsReady)
            {
                onDone?.Invoke();
                return;
            }
            StartCoroutine(AnalyzeRoutine(++_requestNumber, playerLine, customerLine, options, onResult, onDone));
        }

        /// <summary>Abandonne la demande en cours : à appeler quand l'appel se termine.</summary>
        public void Cancel()
        {
            _requestNumber++;
            if (_request != null) _request.Abort();
        }

        void OnDisable() => Cancel();

        IEnumerator AnalyzeRoutine(int number, string playerLine, string customerLine, IList<string> options,
                                   Action<int, ReplyTone> onResult, Action onDone)
        {
            string question =
                $"Réplique du conseiller : « {playerLine} »\n" +
                $"Réponse du client : « {customerLine} »\n\n" +
                "Étapes possibles :\n" + string.Join("\n", options.Select((o, i) => $"{i + 1}. {o}"));

            var body = new ChatRequest
            {
                Messages = new[]
                {
                    ChatMessage.FromText("system", glossary ? glossary.AddVocabularyTo(Instructions) : Instructions),
                    ChatMessage.FromText("user", question)
                },
                Stream = false,
                Temperature = 0f,
                // Au moins 32 : une réponse coupée perdrait la ligne du ton.
                MaxTokens = Mathf.Max(analysisMaxTokens, MinAnalysisTokens)
            };

            using (var request = ChatApi.CreatePost(server.ChatCompletionsUrl, body, new DownloadHandlerBuffer()))
            {
                request.timeout = AnalysisTimeoutSeconds;
                _request = request;
                yield return request.SendWebRequest();
                if (_request == request) _request = null;

                if (number != _requestNumber) yield break;
                if (request.result != UnityWebRequest.Result.Success)
                    Debug.LogWarning($"[IA] Analyse indisponible : {request.error}");
                else
                {
                    string text = JsonUtility.FromJson<ChatCompletion>(request.downloadHandler.text)?.FirstContent ?? "";
                    onResult?.Invoke(ChosenOption(text, options.Count), Tone(text));
                }
                onDone?.Invoke();
            }
        }

        static int ChosenOption(string text, int optionCount)
        {
            Match step = StepPattern.Match(text);
            if (!step.Success) return -1;
            int number = int.Parse(step.Groups[1].Value);
            return number >= 1 && number <= optionCount ? number - 1 : -1;
        }

        static ReplyTone Tone(string text)
        {
            Match tone = TonePattern.Match(text);
            if (!tone.Success) return ReplyTone.Neutral;
            string word = tone.Groups[1].Value.ToLowerInvariant();
            return word.StartsWith("aimable") ? ReplyTone.Kind : word.StartsWith("sec") ? ReplyTone.Curt : ReplyTone.Neutral;
        }
    }
}
