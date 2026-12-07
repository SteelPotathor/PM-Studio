using System;
using System.Globalization;
using System.Text;

namespace PMStudio.IA
{
    // Champs en snake_case : JsonUtility exige le nom exact des clés de profils_clients.json.
    // Les clés absentes ici (meta, situations_exclues...) sont ignorées à la lecture.
    [Serializable]
    class CustomerProfileFile
    {
        public CustomerProfile[] clients;
    }

    [Serializable]
    class CustomerProfile
    {
        public string id;
        public string civilite;
        public string prenom;
        public string nom;
        public int age;
        public string profession;
        public string ville;
        public string type_logement;
        public int niveau_technique;
        public string temperament;
        public int patience;
        public string style_de_parole;
        public string[] phrases_types;
        public CustomerOffer offre_actuelle;
        public string[] produits_detenus;
        public CustomerSituation situation_personnelle;
        public string notes_jeu;

        public string FullName => $"{civilite} {prenom} {nom}";

        /// <summary>
        /// Ce que le conseiller voit sur son écran : le contrat, pas le caractère ni la vie privée du client.
        /// </summary>
        public string DescribeForOperator()
        {
            var text = new StringBuilder();
            text.AppendLine($"{FullName}, {age} ans, {ville}.");
            if (offre_actuelle != null)
                text.AppendLine($"Offre : {offre_actuelle.Describe()}.");
            if (produits_detenus != null && produits_detenus.Length > 0)
                text.AppendLine("Produits : " + string.Join(", ", produits_detenus) + ".");
            return text.ToString().TrimEnd();
        }

        /// <summary>La fiche du personnage, écrite pour le modèle.</summary>
        public string Describe()
        {
            var text = new StringBuilder();
            text.AppendLine($"Tu es {FullName}, {age} ans, {profession}, tu vis à {ville} ({type_logement}).");
            text.AppendLine($"Caractère : {temperament}.");
            text.AppendLine($"Façon de parler : {style_de_parole}");
            if (phrases_types != null && phrases_types.Length > 0)
                text.AppendLine("Exemples de phrases que tu dirais : « " + string.Join(" » ; « ", phrases_types) + " »");
            text.AppendLine($"Patience : {patience} sur 5 (1 = s'énerve très vite, 5 = très patient).");
            text.AppendLine($"Aisance technique : {niveau_technique} sur 3 " +
                            "(1 = ne comprend pas le jargon, 3 = à l'aise, attend un diagnostic pointu).");

            if (offre_actuelle != null)
                text.AppendLine($"Ton abonnement : {offre_actuelle.Describe()}.");
            if (produits_detenus != null && produits_detenus.Length > 0)
                text.AppendLine("Ce que tu as chez Orange : " + string.Join(", ", produits_detenus) + ".");

            if (situation_personnelle != null && situation_personnelle.difficultes_financieres)
                text.AppendLine("Tu as des difficultés financières en ce moment.");
            if (situation_personnelle != null && situation_personnelle.proche_decede_recent)
                text.AppendLine("Un de tes proches est décédé récemment.");

            if (!string.IsNullOrWhiteSpace(notes_jeu))
                text.AppendLine($"À savoir : {notes_jeu}");
            return text.ToString().TrimEnd();
        }
    }

    [Serializable]
    class CustomerOffer
    {
        public string nom;
        public float prix_mensuel_eur;
        public int anciennete_annees;
        public int engagement_restant_mois;
        public string mode_paiement;

        public string Describe()
        {
            // Formaté à la main : la culture « fr-FR » n'est pas forcément disponible dans le jeu compilé.
            string price = prix_mensuel_eur.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',');
            string commitment = engagement_restant_mois > 0
                ? $"encore {engagement_restant_mois} mois d'engagement"
                : "sans engagement";
            return $"{nom}, {price} € par mois, client depuis {anciennete_annees} ans, {commitment}, " +
                   $"paiement par {mode_paiement}";
        }
    }

    [Serializable]
    class CustomerSituation
    {
        public bool difficultes_financieres;
        public bool proche_decede_recent;
    }
}
