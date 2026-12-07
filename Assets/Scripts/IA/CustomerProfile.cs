using System;
using System.Globalization;
using System.Text;

namespace PMStudio.IA
{
    // Champs en snake_case : JsonUtility exige le nom exact des clés de profils_clients.json.
    // Les clés absentes ici (meta) sont ignorées à la lecture.
    [Serializable]
    class CustomerProfileFile
    {
        public CustomerProfile[] clients;
    }

    /// <summary>
    /// Un client joué par l'IA. Le conseiller ne voit que son contrat (DescribeForOperator) ;
    /// le tempérament, l'aisance technique, la patience et la situation personnelle ne servent qu'à l'IA.
    /// </summary>
    [Serializable]
    class CustomerProfile
    {
        public string id;
        public string civilite;
        public string prenom;
        public string nom;
        public int age;
        public CustomerHousing logement;
        public string temperament;
        public int niveau_technique;
        public int patience;
        public CustomerOffer offre_souscrite;
        public int anciennete_annees;
        public int engagement_restant_mois;
        public string paiement;
        public string[] produits;
        public CustomerSituation situation_personnelle;

        public string FullName => $"{civilite} {prenom} {nom}";
        public string City => logement != null ? logement.ville : "";

        /// <summary>Ce que le conseiller voit sur son écran : l'identité et le contrat.</summary>
        public string DescribeForOperator()
        {
            var text = new StringBuilder();
            text.AppendLine($"{FullName}, {age} ans, habite {DescribeHousing()}.");
            text.AppendLine($"Contrat : {DescribeContract()}.");
            if (produits != null && produits.Length > 0)
                text.AppendLine("Produits : " + string.Join(", ", produits) + ".");
            return text.ToString().TrimEnd();
        }

        /// <summary>La fiche du personnage, écrite pour le modèle : tout le profil.</summary>
        public string Describe()
        {
            var text = new StringBuilder();
            text.AppendLine($"Tu es {FullName}, {age} ans, tu vis dans {DescribeHousing()}.");
            // Le tempérament est écrit à la 3e personne, comme un portrait du personnage.
            text.AppendLine($"Ton portrait : {temperament}");
            text.AppendLine($"Patience : {patience} sur 5 (1 = s'énerve très vite, 5 = très patient).");
            text.AppendLine($"Aisance technique : {niveau_technique} sur 3 " +
                            "(1 = ne comprend pas le jargon, 3 = à l'aise, attend un diagnostic pointu).");
            text.AppendLine($"Ton contrat chez Orange : {DescribeContract()}.");
            if (produits != null && produits.Length > 0)
                text.AppendLine("Ce que tu as chez Orange : " + string.Join(", ", produits) + ".");

            if (situation_personnelle != null && situation_personnelle.difficultes_financieres)
                text.AppendLine("Tu as des difficultés financières en ce moment.");
            if (situation_personnelle != null && situation_personnelle.proche_decede_recent)
                text.AppendLine("Un de tes proches est décédé récemment.");
            return text.ToString().TrimEnd();
        }

        string DescribeHousing()
        {
            if (logement == null) return "un logement";
            // « maison » est le seul type féminin parmi les valeurs du fichier (maison, appartement, studio).
            string article = logement.type == "maison" ? "une" : "un";
            return $"{article} {logement.type} à {logement.ville}";
        }

        string DescribeContract()
        {
            string offer = offre_souscrite != null ? offre_souscrite.Describe() : "offre inconnue";
            string customer = civilite == "Mme" ? "cliente" : "client";
            string years = anciennete_annees <= 1 ? "1 an" : $"{anciennete_annees} ans";
            string seniority = $"{customer} depuis {years}";
            string commitment = engagement_restant_mois > 0
                ? $"encore {engagement_restant_mois} mois d'engagement"
                : "sans engagement";
            return $"{offer} ; {seniority} ; {commitment} ; paiement par {paiement}";
        }
    }

    [Serializable]
    class CustomerHousing
    {
        public string type;
        public string ville;
    }

    [Serializable]
    class CustomerOffer
    {
        public string nom;
        public float prix_mensuel_eur;

        public string Describe()
        {
            // Formaté à la main : la culture « fr-FR » n'est pas forcément disponible dans le jeu compilé.
            string price = prix_mensuel_eur.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',');
            return $"{nom}, {price} € par mois";
        }
    }

    [Serializable]
    class CustomerSituation
    {
        public bool difficultes_financieres;
        public bool proche_decede_recent;
    }
}
