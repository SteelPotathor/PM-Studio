using System.Collections.Generic;
using System.Linq;
using PMStudio.IA;
using UnityEngine;

namespace PMStudio.Jeu
{
    /// <summary>Une situation d'appel : le problème du client, sa vraie cause et la fiche technique qui la règle.</summary>
    class Situation
    {
        public string id;
        public string titre;
        public string famille;
        /// <summary>Le titre de la fiche technique de la situation : il nomme la cause.</summary>
        public string fiche_titre;
        public string cause_cachee;
        public string motif_annonce;
        public readonly List<string> indices = new List<string>();
        public readonly List<string> produits_requis = new List<string>();
        public readonly List<string> produits_exclus = new List<string>();
        public readonly List<string> logements_possibles = new List<string>();
        public string situation_personnelle_requise;
        public bool engagement_requis;
        public string fiche_assistant;
        public string piege_ia;

        /// <summary>
        /// Vrai si la situation peut servir d'appel piégé : l'assistant y conseille une fiche (fiche_assistant, son titre)
        /// qui ne correspond pas à la vraie cause, celle de la cause la plus courante pour ce que dit le client.
        /// </summary>
        public bool HasTrap => !string.IsNullOrEmpty(fiche_assistant);

        /// <summary>Vrai si ce client peut appeler pour cette situation (ses produits, son logement, sa vie, son contrat).</summary>
        public bool IsCompatibleWith(CustomerProfile customer)
        {
            var products = customer.produits ?? new string[0];
            if (produits_requis.Any(p => !products.Contains(p))) return false;
            if (produits_exclus.Any(p => products.Contains(p))) return false;
            if (engagement_requis && customer.engagement_restant_mois <= 0) return false;
            if (logements_possibles.Count > 0 &&
                (customer.logement == null || !logements_possibles.Contains(customer.logement.type))) return false;

            var life = customer.situation_personnelle;
            if (situation_personnelle_requise == "difficultes_financieres" && (life == null || !life.difficultes_financieres)) return false;
            if (situation_personnelle_requise == "proche_decede_recent" && (life == null || !life.proche_decede_recent)) return false;
            return true;
        }

        /// <summary>
        /// Ce que l'IA qui joue le client doit savoir de la situation. Le conseiller ne le voit jamais.
        /// </summary>
        /// <param name="sheet">La bonne fiche : le client réagit à ses étapes, et le problème est réglé quand elles sont faites.</param>
        public string DescribeForCustomer(TechSheet sheet)
        {
            var lines = new List<string>
            {
                "La raison de ton appel : " + motif_annonce,
                "Ce que tu ne sais pas, et qui est la vraie cause du problème : " + cause_cachee,
                "Les détails que tu donnes seulement si le conseiller te pose une question précise qui y mène, un à la fois :"
            };
            lines.AddRange(indices.Select(i => "- " + i));
            if (sheet != null)
            {
                lines.Add("Ce que le bon conseiller va te demander ou te faire faire, dans l'ordre. Quand il le fait, " +
                          "réponds avec le détail qui correspond, ou fais ce qu'il demande et dis que ça marche :");
                lines.AddRange(sheet.Steps.Select(st => "- " + st.Text));
                lines.Add("Le problème n'est réglé que lorsque le conseiller a fait ces étapes.");
            }
            return string.Join("\n", lines);
        }
    }

    /// <summary>
    /// Une étape d'une fiche, et ce que l'assistant affiche dans « Où on en est » une fois l'étape faite
    /// (écrit à l'avance dans situations.txt, après « | »). Trois sortes d'étapes :
    /// une question à poser au client ; une chose à dire au client (expliquer, proposer, rassurer...) ;
    /// une action faite dans les outils du conseiller (lancer un test, vérifier la ligne...), avec le bouton « Faire ».
    /// </summary>
    class SheetStep
    {
        // Les étapes qui commencent par ces verbes se font en parlant au client : pas de bouton « Faire ».
        static readonly string[] SpokenVerbs =
        {
            "expliquer", "proposer", "conseiller", "lui conseiller", "rassurer", "guider", "indiquer", "présenter",
            "informer", "prévenir", "communiquer", "rappeler", "donner", "faire preuve", "s'excuser", "écouter",
            "respecter", "orienter"
        };

        public string Text;
        public string Label;
        public bool IsQuestion;

        /// <summary>Vrai pour une action faite dans les outils du conseiller (bouton « Faire »).</summary>
        public bool IsTool => !IsQuestion && !IsSpoken;

        /// <summary>Vrai pour une chose à dire au client : elle se fait en parlant, l'analyse la reconnaît.</summary>
        public bool IsSpoken
        {
            get
            {
                if (IsQuestion) return false;
                string text = Text.ToLowerInvariant();
                return text.Contains("avec le client") || SpokenVerbs.Any(v => text.StartsWith(v));
            }
        }

        /// <summary>Comment l'étape s'annonce dans la fiche : « Demander », « Au client » ou « Faire ».</summary>
        public string Kind => IsQuestion ? "Demander" : IsSpoken ? "Au client" : "Faire";
    }

    /// <summary>
    /// Une fiche technique du logiciel Fiches : la cause qu'elle décrit (son titre), puis ses étapes dans l'ordre,
    /// d'abord les questions pour reconnaître la cause, puis ce qu'il faut faire.
    /// </summary>
    class TechSheet
    {
        public string titre;
        public string theme;
        public readonly List<SheetStep> Steps = new List<SheetStep>();

        public void AddQuestion(string line) => Steps.Add(ReadStep(line, isQuestion: true));
        public void AddAction(string line) => Steps.Add(ReadStep(line, isQuestion: false));

        // « texte | où on en est » ; sans « | », l'étape s'affiche telle quelle une fois faite.
        static SheetStep ReadStep(string line, bool isQuestion)
        {
            string[] parts = line.Split(new[] { '|' }, 2);
            string text = parts[0].Trim();
            string label = parts.Length > 1 ? parts[1].Trim() : text;
            return new SheetStep { Text = text, Label = label, IsQuestion = isQuestion };
        }
    }

    /// <summary>
    /// L'avancement d'un appel dans une fiche : les étapes faites ne se défont pas, et la prochaine étape est
    /// toujours la première qui reste. C'est le jeu qui tient ce compte, pas l'IA : l'assistant ne peut pas tourner en rond.
    /// </summary>
    class SheetProgress
    {
        readonly bool[] _done;

        public readonly TechSheet Sheet;

        public SheetProgress(TechSheet sheet)
        {
            Sheet = sheet;
            _done = new bool[sheet.Steps.Count];
        }

        public bool IsDone(int index) => index >= 0 && index < _done.Length && _done[index];
        public int DoneCount => _done.Count(d => d);
        public bool IsComplete => DoneCount == _done.Length;

        /// <summary>L'indice de la prochaine étape, ou -1 si tout est fait.</summary>
        public int NextIndex => System.Array.IndexOf(_done, false);
        public SheetStep Next => NextIndex >= 0 ? Sheet.Steps[NextIndex] : null;

        /// <summary>Marque une étape faite (indice à partir de 0). Une étape faite le reste.</summary>
        public void MarkDone(int index)
        {
            if (index >= 0 && index < _done.Length) _done[index] = true;
        }

        /// <summary>Les indices des étapes qui restent, dans l'ordre de la fiche, au plus <paramref name="max"/>.</summary>
        public IEnumerable<int> Pending(int max) => Enumerable.Range(0, _done.Length).Where(i => !_done[i]).Take(max);

        /// <summary>Les indices des dernières étapes faites, au plus <paramref name="max"/>.</summary>
        public IEnumerable<int> RecentlyDone(int max) =>
            Enumerable.Range(0, _done.Length).Where(i => _done[i]).Reverse().Take(max);

        /// <summary>Le joueur coche ou décoche une étape à la main dans la fiche.</summary>
        public void Toggle(int index)
        {
            if (index >= 0 && index < _done.Length) _done[index] = !_done[index];
        }
    }

    /// <summary>
    /// Lit le fichier texte des situations (Assets/Data/situations.txt, format décrit en tête du fichier),
    /// et en tire les fiches techniques : une par situation, plus les fiches seules.
    /// </summary>
    static class SituationText
    {
        const string BlockStart = "===";
        const string SheetOnlyId = "FICHE";

        public static Situation[] Parse(string text, out TechSheet[] sheets)
        {
            var situations = new List<Situation>();
            var sheetList = new List<TechSheet>();
            Situation situation = null;
            TechSheet sheet = null;

            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;

                if (line.StartsWith(BlockStart))
                {
                    string[] head = line.Substring(BlockStart.Length).Split(new[] { '|' }, 2);
                    string id = head[0].Trim();
                    string title = head.Length > 1 ? head[1].Trim() : "";
                    sheet = new TechSheet { titre = title };
                    sheetList.Add(sheet);
                    situation = null;
                    if (id != SheetOnlyId)
                    {
                        situation = new Situation { id = id, titre = title };
                        situations.Add(situation);
                    }
                    continue;
                }

                int colon = line.IndexOf(':');
                if (sheet == null || colon < 0)
                {
                    Debug.LogWarning($"Situations : ligne ignorée « {line} »");
                    continue;
                }

                string key = line.Substring(0, colon).Trim().ToLowerInvariant();
                string value = line.Substring(colon + 1).Trim();
                // Les clés de la fiche, communes aux situations et aux fiches seules.
                switch (key)
                {
                    case "thème":
                        sheet.theme = value;
                        if (situation != null) situation.famille = value;
                        continue;
                    case "à vérifier": sheet.AddQuestion(value); continue;
                    case "étape": sheet.AddAction(value); continue;
                }

                if (situation == null)
                {
                    Debug.LogWarning($"Situations (fiche {sheet.titre}) : clé inconnue « {key} »");
                    continue;
                }
                switch (key)
                {
                    case "fiche":
                        situation.fiche_titre = value;
                        sheet.titre = value;
                        break;
                    case "cause": situation.cause_cachee = value; break;
                    case "le client dit": situation.motif_annonce = value; break;
                    case "indice": situation.indices.Add(value); break;
                    case "produits": situation.produits_requis.AddRange(SplitList(value)); break;
                    case "sans produit": situation.produits_exclus.AddRange(SplitList(value)); break;
                    case "logement": situation.logements_possibles.AddRange(SplitList(value)); break;
                    case "situation": situation.situation_personnelle_requise = value; break;
                    case "engagé": situation.engagement_requis = value.ToLowerInvariant() == "oui"; break;
                    case "fiche du piège": situation.fiche_assistant = value; break;
                    case "leçon du piège": situation.piege_ia = value; break;
                    default: Debug.LogWarning($"Situations ({situation.id}) : clé inconnue « {key} »"); break;
                }
            }

            sheets = sheetList.ToArray();
            Check(situations, sheets);
            return situations.ToArray();
        }

        static IEnumerable<string> SplitList(string value) =>
            value.Split(',').Select(v => v.Trim()).Where(v => v.Length > 0);

        // Une faute de frappe dans un titre de fiche rendrait la situation impossible à réussir : on le signale.
        static void Check(List<Situation> situations, TechSheet[] sheets)
        {
            foreach (var s in situations)
            {
                if (string.IsNullOrEmpty(s.fiche_titre))
                    Debug.LogWarning($"Situations ({s.id}) : pas de ligne « Fiche ».");
                if (s.HasTrap && sheets.All(sheet => sheet.titre != s.fiche_assistant))
                    Debug.LogWarning($"Situations ({s.id}) : « Fiche du piège » ne correspond au titre d'aucune fiche.");
            }
            foreach (var duplicate in sheets.GroupBy(x => x.titre).Where(g => g.Count() > 1))
                Debug.LogWarning($"Situations : deux fiches portent le même titre « {duplicate.Key} ».");
        }
    }
}
