using System;
using System.Text.RegularExpressions;
using UnityEngine;

namespace PMStudio.IA
{
    /// <summary>
    /// Le vocabulaire d'Orange, pour compenser un petit modèle qui le connaît mal :
    /// on le lui donne dans ses consignes, puis on corrige ce qui passe quand même
    /// (réponses, transcriptions, conseils) et ce que la voix prononce mal.
    /// </summary>
    public class Glossary : MonoBehaviour
    {
        [Serializable]
        public class Rule
        {
            [Tooltip("Mot ou expression à remplacer, sans tenir compte des majuscules ni de l'apostrophe ’.")]
            public string from;
            public string to;

            public Rule(string from, string to)
            {
                this.from = from;
                this.to = to;
            }
        }

        [Tooltip("Ajouté aux consignes du client, du coach et de la transcription.")]
        [SerializeField, TextArea(3, 8)]
        string vocabulary =
            "Vocabulaire d'Orange à employer : « la box » ou « la Livebox » (jamais « la boîte » ni « le boîtier »), " +
            "« le décodeur TV », « la fibre », « l'ADSL », « le wifi », « la ligne fixe », « la carte SIM », " +
            "« le forfait », « la facture », « le prélèvement », « l'espace client », « un technicien ». " +
            "Orange s'écrit avec une majuscule.";

        [Tooltip("Corrections du texte écrit : réponses du client, transcriptions et conseils.")]
        [SerializeField]
        Rule[] textRules =
        {
            new Rule("boîte Orange", "box Orange"),
            new Rule("boite Orange", "box Orange"),
            new Rule("boîte internet", "box internet"),
            new Rule("boite internet", "box internet"),
            new Rule("boîtier internet", "box internet"),
            new Rule("boîtier Orange", "box Orange"),
            new Rule("ma boîte", "ma box"),
            new Rule("ma boite", "ma box"),
            new Rule("la boîte", "la box"),
            new Rule("la boite", "la box"),
            new Rule("live box", "Livebox"),
            new Rule("lifebox", "Livebox"),
            new Rule("chez orange", "chez Orange"),
            new Rule("d'orange", "d'Orange"),
            new Rule("service client orange", "service client Orange"),
            new Rule("conseiller orange", "conseiller Orange"),
            new Rule("wi-fi", "wifi"),
            new Rule("décodeur télé", "décodeur TV"),
            // Après les règles sur « la boîte » : ces boîtes-là existent vraiment chez Orange.
            new Rule("box mail", "boîte mail"),
            new Rule("box vocale", "boîte vocale"),
            new Rule("box aux lettres", "boîte aux lettres"),
        };

        [Tooltip("Réécritures pour la voix seulement : le texte affiché garde l'orthographe normale.")]
        [SerializeField]
        Rule[] speechRules =
        {
            new Rule("Livebox", "laïve boxe"),
            new Rule("box", "boxe"),
            new Rule("4G", "quatre G"),
            new Rule("5G", "cinq G"),
            new Rule("eSIM", "é-simme"),
            new Rule("SIM", "simme"),
            new Rule("ADSL", "A D S L"),
            new Rule("HDMI", "H D M I"),
            new Rule("TV", "télé"),
        };

        Regex[] _textPatterns;
        Regex[] _speechPatterns;

        /// <summary>Corrige le vocabulaire d'un texte affiché ou gardé dans la conversation.</summary>
        public string FixText(string text) => Apply(text, textRules, ref _textPatterns);

        /// <summary>Prépare une phrase pour la voix : vocabulaire corrigé, puis prononciation.</summary>
        public string FixSpeech(string text) => Apply(FixText(text), speechRules, ref _speechPatterns);

        /// <summary>Ajoute le vocabulaire à une consigne.</summary>
        public string AddVocabularyTo(string prompt) =>
            string.IsNullOrWhiteSpace(vocabulary) ? prompt : prompt + "\n" + vocabulary;

        // Modifier les règles dans l'Inspector pendant le jeu les reconstruit.
        void OnValidate()
        {
            _textPatterns = null;
            _speechPatterns = null;
        }

        static string Apply(string text, Rule[] rules, ref Regex[] patterns)
        {
            if (string.IsNullOrEmpty(text) || rules == null) return text;
            patterns ??= BuildPatterns(rules);

            for (int i = 0; i < rules.Length; i++)
            {
                if (patterns[i] == null) continue;
                string replacement = rules[i].to ?? "";
                text = patterns[i].Replace(text, match => MatchCase(match.Value, replacement));
            }
            return text;
        }

        static Regex[] BuildPatterns(Rule[] rules)
        {
            var patterns = new Regex[rules.Length];
            for (int i = 0; i < rules.Length; i++)
            {
                string from = rules[i].from?.Trim();
                if (string.IsNullOrEmpty(from)) continue;

                // Le modèle écrit l'apostrophe droite ou typographique : les deux comptent.
                string body = Regex.Escape(from).Replace("'", "['’]");
                // Mots entiers seulement : « box » ne doit pas toucher « boxe » ni « Livebox ».
                patterns[i] = new Regex($@"(?<![\w-]){body}(?![\w-])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            }
            return patterns;
        }

        // « La boîte » en début de phrase doit devenir « La box », pas « la box ».
        static string MatchCase(string original, string replacement)
        {
            if (replacement.Length == 0 || !char.IsUpper(original[0]) || char.IsUpper(replacement[0]))
                return replacement;
            return char.ToUpperInvariant(replacement[0]) + replacement.Substring(1);
        }
    }
}
