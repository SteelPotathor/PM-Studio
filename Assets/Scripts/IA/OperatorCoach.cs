using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace PMStudio.IA
{
    /// <summary>
    /// Souffle au joueur (le conseiller) quoi demander ou faire ensuite, d'après l'appel en cours.
    /// En attendant l'arbre de décision propre à chaque situation, il suit un parcours générique
    /// décrit dans sa consigne : on remplacera ce texte par l'arbre une fois modélisé.
    /// </summary>
    public class OperatorCoach : MonoBehaviour
    {
        [SerializeField] LlamaServer server;
        [SerializeField] Glossary glossary;

        [Tooltip("Affiché au début de chaque appel, sans interroger le modèle.")]
        [SerializeField, TextArea(2, 4)]
        string openingTip =
            "Présentez-vous (« Service client Orange, [prénom], bonjour »), " +
            "demandez le nom du client et le motif de son appel.";

        [Tooltip("Le parcours que le coach fait suivre au conseiller. À remplacer par l'arbre de décision.")]
        [SerializeField, TextArea(10, 30)]
        string coachInstructions =
            "Tu es un formateur expérimenté du service client d'Orange. Tu écoutes l'appel d'un conseiller débutant " +
            "et tu lui souffles la prochaine étape pour résoudre le problème du client au mieux.\n\n" +
            "Parcours à suivre, dans l'ordre :\n" +
            "1. Accueil : se présenter, identifier le client (nom, numéro de ligne ou de contrat), écouter le motif.\n" +
            "2. Qualifier : quel service est touché (internet et box, TV, téléphone fixe, mobile, facture), " +
            "depuis quand, tout le temps ou par moments, et s'il y a eu un changement récent " +
            "(orage, déménagement, travaux, nouvel appareil, changement d'offre).\n" +
            "3. Diagnostiquer, selon le service :\n" +
            "- Internet et box : couleur des voyants de la box, redémarrage (débrancher 30 secondes), câbles et prise fibre bien branchés, " +
            "panne sur tous les appareils ou un seul, en wifi seulement ou aussi en câble.\n" +
            "- TV : internet fonctionne-t-il, message ou code d'erreur à l'écran, redémarrage du décodeur, câble HDMI et source de la télé.\n" +
            "- Téléphone fixe : tonalité ou non, téléphone branché sur la box, internet fonctionne-t-il.\n" +
            "- Mobile : problème partout ou à un endroit, redémarrage, mode avion, carte SIM bien en place, données mobiles activées, forfait épuisé.\n" +
            "- Facture : montant attendu et montant reçu, quelle ligne de la facture, hors forfait, changement d'offre récent, " +
            "proposer un échéancier si le client a du mal à payer.\n" +
            "4. Résoudre : guider la manipulation pas à pas, sinon proposer un geste commercial, l'envoi de matériel " +
            "ou un rendez-vous technicien. Vérifier avec le client que tout fonctionne.\n" +
            "5. Conclure : récapituler la solution, demander s'il y a une autre question, prendre congé poliment.\n\n" +
            "Adapte le conseil au client : avec un client peu à l'aise en technique, des mots simples et une manipulation à la fois ; " +
            "avec un client énervé ou pressé, d'abord reconnaître son agacement, puis aller à l'essentiel. " +
            "Ne passe pas à l'étape suivante tant qu'une information utile de l'étape en cours manque.\n\n" +
            "Réponds en français, en trois lignes au plus, exactement sous cette forme :\n" +
            "Étape : <numéro et nom de l'étape en cours>\n" +
            "À demander : <la prochaine question à poser au client>\n" +
            "À faire : <l'action ou l'attitude à adopter, en une phrase>";

        [SerializeField, Range(0f, 1f)] float temperature = 0.3f;
        [Tooltip("Assez pour trois lignes courtes.")]
        [SerializeField] int maxTokens = 160;

        public string OpeningTip => openingTip;

        UnityWebRequest _request;
        // Chaque demande reçoit un numéro : la réponse d'une demande annulée entre-temps est ignorée.
        int _requestNumber;

        /// <summary>Demande un conseil sur l'appel en cours. Annule le conseil précédent s'il n'est pas encore arrivé.</summary>
        /// <param name="customerFile">Ce que le conseiller voit du client sur son écran.</param>
        /// <param name="transcript">L'appel jusqu'ici, une réplique par ligne.</param>
        /// <param name="onTip">Reçoit le conseil ; jamais appelé en cas d'échec ou d'annulation.</param>
        public void RequestTip(string customerFile, string transcript, Action<string> onTip)
        {
            Cancel();
            if (!server || !server.IsReady) return;
            StartCoroutine(TipRoutine(++_requestNumber, customerFile, transcript, onTip));
        }

        /// <summary>Abandonne le conseil en cours : à appeler dès que le conseiller reprend la parole.</summary>
        public void Cancel()
        {
            _requestNumber++;
            if (_request != null) _request.Abort();
        }

        void OnDisable() => Cancel();

        IEnumerator TipRoutine(int number, string customerFile, string transcript, Action<string> onTip)
        {
            string question =
                (string.IsNullOrWhiteSpace(customerFile) ? "" : "Fiche du client :\n" + customerFile + "\n\n") +
                "L'appel jusqu'ici :\n" + transcript + "\n\nQuel est ton conseil pour la suite ?";

            var body = new ChatRequest
            {
                // Requête à part : le coach ne voit pas la consigne secrète du client, seulement l'appel.
                Messages = new[]
                {
                    ChatMessage.FromText("system", glossary ? glossary.AddVocabularyTo(coachInstructions) : coachInstructions),
                    ChatMessage.FromText("user", question)
                },
                Stream = false,
                Temperature = temperature,
                MaxTokens = maxTokens
            };

            using (var request = ChatApi.CreatePost(server.ChatCompletionsUrl, body, new DownloadHandlerBuffer()))
            {
                _request = request;
                yield return request.SendWebRequest();
                if (_request == request) _request = null;

                bool stale = number != _requestNumber;
                if (request.result != UnityWebRequest.Result.Success)
                {
                    if (!stale) Debug.LogWarning($"[IA] Conseil indisponible : {request.error}");
                }
                else if (!stale)
                {
                    string tip = JsonUtility.FromJson<ChatCompletion>(request.downloadHandler.text)?.FirstContent?.Replace("*", "").Trim();
                    if (glossary) tip = glossary.FixText(tip);
                    if (!string.IsNullOrEmpty(tip)) onTip?.Invoke(tip);
                }
            }
        }
    }
}
