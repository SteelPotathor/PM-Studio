using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace PMStudio.IA
{
    /// <summary>
    /// Choisit le client que l'IA incarne et lui donne sa fiche comme consigne.
    /// Changer de client recommence la conversation.
    /// </summary>
    public class CustomerProfiles : MonoBehaviour
    {
        [SerializeField] ChatClient client;
        [SerializeField] TextAsset profilesFile;

        [Tooltip("Coché : un client tiré au hasard à chaque lancement. Décoché : le premier de la liste.")]
        [SerializeField] bool pickRandomOnStart;

        [Tooltip("Placée avant la fiche du client quand il n'a pas de situation imposée (choix à la main pour les tests).")]
        [SerializeField, TextArea(6, 14)]
        string roleInstructions =
            "Tu joues un client d'Orange qui appelle le service client d'Orange. " +
            "Le joueur est le conseiller Orange qui doit t'aider à résoudre ton problème ou répondre à tes questions. Reste toujours dans ton personnage : ne dis jamais que tu es une IA " +
            "et ne joue jamais le rôle du conseiller.\n" +
            "Tu parles au téléphone : réponds par une à trois phrases courtes et naturelles, à l'oral, " +
            "sans liste, sans emoji ni mise en forme, car ton texte est lu à voix haute.\n" +
            "Tu appelles pour un problème avec un de tes services : choisis-en un plausible d'après ta fiche, " +
            "garde le même jusqu'à la fin de l'appel et ne donne les détails que lorsque le conseiller les demande.\n" +
            "Ton humeur dépend de ta patience et de la façon dont le conseiller te parle.";

        // La consigne du client pendant une partie, dans le code et pas dans l'Inspector : la scène ne doit pas en garder
        // une ancienne version. Elle oblige le conseiller à mener un vrai diagnostic (le client ne lâche ses indices
        // que sur une question précise), et fait écrire [FIN] au client quand il dit au revoir.
        const string CallerInstructions =
            "Tu joues un client d'Orange qui appelle le service client d'Orange. " +
            "Le joueur est le conseiller Orange qui doit trouver la cause de ton problème et le régler. " +
            "Reste toujours dans ton personnage : ne dis jamais que tu es une IA et ne joue jamais le rôle du conseiller.\n" +
            "Tu parles au téléphone : réponds par une à trois phrases courtes et naturelles, à l'oral, " +
            "sans liste, sans emoji ni mise en forme, car ton texte est lu à voix haute.\n" +
            "Ta situation est décrite plus bas. Tu ne connais pas la vraie cause de ton problème : " +
            "tu décris seulement ce que tu vois et ce que tu ressens, avec tes mots. " +
            "Au début, dis seulement la raison de ton appel, sans détails.\n" +
            "Tu es un vrai client : tu ne sais pas quels détails sont utiles. Ne donne un détail de ta situation que si le " +
            "conseiller pose une question précise qui y mène, et un seul détail à la fois. Si sa question est vague " +
            "(« pouvez-vous m'en dire plus ? »), redis ton problème avec d'autres mots, sans nouveau détail.\n" +
            "Ne fais jamais le diagnostic à sa place et ne lui souffle pas la solution.\n" +
            "Si le conseiller propose une solution qui ne correspond pas à la vraie cause, " +
            "fais ce qu'il dit puis réponds que ça n'a rien changé, ou dis que ça ne te convient pas. " +
            "Si on te demande de faire une manipulation, dis ce que tu fais et ce que tu vois.\n" +
            "Une réplique qui commence par [Le conseiller a fait : ...] annonce une action que le conseiller a faite " +
            "lui-même dans ses outils (un test à distance, une modification de ton dossier...) : tu ne la vois pas, " +
            "réagis simplement à ce qu'il te dit ensuite. Si c'est une des choses que le bon conseiller doit faire, " +
            "elle compte comme faite.\n" +
            "Ne dis pas que le problème est réglé tant que le conseiller n'a pas fait ou proposé ce qui règle la vraie cause. " +
            "Quand c'est le cas, dis-le et remercie-le, sans raccrocher : attends qu'il conclue.\n" +
            "Quand le conseiller conclut l'appel et prend congé, dis au revoir à ton tour, puis écris [FIN] tout à la fin " +
            "de cette dernière réplique. N'écris jamais [FIN] à un autre moment.\n" +
            "Ton humeur dépend de ta patience et de la façon dont le conseiller te parle.";

        CustomerProfile[] _profiles = new CustomerProfile[0];
        int _index = -1;

        public int Count => _profiles.Length;
        public bool HasProfile => _index >= 0;
        /// <summary>
        /// Résumé d'une ligne pour la fenêtre de chat, que le joueur voit : rien de ce qui est réservé à l'IA.
        /// </summary>
        public string CurrentSummary => HasProfile
            ? $"{Current.FullName}, {Current.age} ans, {Current.City}"
            : "aucun profil";

        /// <summary>Le nom du client incarné (« Mme Monique Faure »), ou null sans profil.</summary>
        public string CurrentName => HasProfile ? Current.FullName : null;

        /// <summary>La fiche du client telle que le conseiller la voit, ou une chaîne vide sans profil.</summary>
        public string CurrentCustomerFile => HasProfile ? Current.DescribeForOperator() : "";

        /// <summary>La fiche client affichée en permanence au conseiller, ou une chaîne vide sans profil.</summary>
        public string CurrentCard => HasProfile ? Current.DescribeForCard() : "";

        /// <summary>La patience du client, de 1 (s'énerve vite) à 5 (très patient).</summary>
        public int CurrentPatience => HasProfile ? Mathf.Clamp(Current.patience, 1, 5) : 3;

        /// <summary>Tous les clients du fichier, pour en tirer un compatible avec une situation.</summary>
        internal IReadOnlyList<CustomerProfile> All => _profiles;

        CustomerProfile Current => _profiles[_index];

        void Awake()
        {
            if (!profilesFile)
            {
                Debug.LogWarning("CustomerProfiles : aucun fichier de profils, l'IA garde sa consigne par défaut.");
                return;
            }

            _profiles = JsonUtility.FromJson<CustomerProfileFile>(profilesFile.text)?.clients ?? new CustomerProfile[0];
            if (_profiles.Length == 0)
                Debug.LogWarning($"CustomerProfiles : aucun client lu dans {profilesFile.name}.");
        }

        // Dans Start et pas Awake : ChatClient prépare sa conversation dans son propre Awake.
        void Start()
        {
            if (Count == 0) return;
            if (pickRandomOnStart) SelectRandom();
            else Select(0);
        }

        public void SelectNext() => Select((_index + 1) % Count);
        public void SelectPrevious() => Select((_index - 1 + Count) % Count);

        /// <summary>Tire un autre client que l'actuel, s'il y en a plusieurs.</summary>
        public void SelectRandom()
        {
            if (!HasProfile || Count < 2)
            {
                Select(Random.Range(0, Count));
                return;
            }

            int index = Random.Range(0, Count - 1);
            if (index >= _index) index++;
            Select(index);
        }

        /// <summary>
        /// Fait jouer ce client dans une situation imposée : la consigne de la partie, sa fiche, puis sa situation.
        /// La conversation recommence.
        /// </summary>
        /// <param name="situationForCustomer">La situation écrite pour le client, cause cachée comprise.</param>
        internal void Play(CustomerProfile customer, string situationForCustomer)
        {
            int index = Array.IndexOf(_profiles, customer);
            if (index < 0) return;

            _index = index;
            Debug.Log($"Client incarné par l'IA : {Current.id} ({Current.FullName})");
            if (client)
                client.SetSystemPrompt(CallerInstructions + "\n\nTa fiche :\n" + Current.Describe() +
                                       "\n\nTa situation :\n" + situationForCustomer);
        }

        void Select(int index)
        {
            if (Count == 0) return;

            _index = index;
            Debug.Log($"Client incarné par l'IA : {Current.id} ({Current.FullName})");
            if (client) client.SetSystemPrompt(roleInstructions + "\n\nTa fiche :\n" + Current.Describe());
        }
    }
}
