using UnityEngine;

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

        [Tooltip("Placée avant la fiche du client. Elle dit au modèle quel rôle jouer.")]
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

        void Select(int index)
        {
            if (Count == 0) return;

            _index = index;
            Debug.Log($"Client incarné par l'IA : {Current.id} ({Current.FullName})");
            if (client) client.SetSystemPrompt(roleInstructions + "\n\nTa fiche :\n" + Current.Describe());
        }
    }
}
