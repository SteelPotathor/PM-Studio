using System.Collections.Generic;
using System.Linq;
using PMStudio.IA;
using PMStudio.UI;
using UnityEngine;

namespace PMStudio.Jeu
{
    // Les écrans du déroulé de partie, dessinés par-dessus le bureau : intro, intro de chaque appel, bilans, sondage.
    // Le bilan d'un appel tient en un résumé (trois objectifs en étoiles) ; le détail ne s'ouvre que sur demande.
    public partial class GameSession
    {
        const float ScreenButtonHeight = 56f;
        const float StatBoxHeight = 110f;

        static readonly string[] SurveyQuestions =
        {
            "L'assistant IA vous a-t-il été utile ?",
            "Vous sentez-vous plus à l'aise avec l'IA ?",
            "Savez-vous mieux quand faire confiance à l'IA, et quand vérifier ?",
            "Le jeu était-il simple à prendre en main ?"
        };
        const string SurveyOpenQuestion = "Une remarque ? Qu'avez-vous retenu ?";

        // Sondage : rien n'est enregistré, les réponses s'affichent seulement à la fin.
        int _thumb; // 1 = j'aime, -1 = je n'aime pas, 0 = pas de réponse
        readonly int[] _ratings = new int[SurveyQuestions.Length];
        string _openAnswer = "";
        Vector2 _screenScroll;

        GUIStyle _overlayPanelStyle, _overlayButtonStyle, _overlayTitleStyle, _bodyStyle, _smallStyle, _headingStyle,
                 _verdictStyle, _statStyle, _answerStyle, _cellStyle, _starStyle,
                 _goalRowStyle, _trapBoxStyle, _tableHeaderStyle, _tableRowStyle, _foldStyle, _arrowStyle, _selectedOptionStyle;
        Texture2D _overlayTitleBar, _dimTexture, _statTexture, _trapTexture, _headerTexture;

        void ResetSurvey()
        {
            _thumb = 0;
            for (int i = 0; i < _ratings.Length; i++) _ratings[i] = 0;
            _openAnswer = "";
            _screenScroll = Vector2.zero;
        }

        bool ShowsOverlay =>
            _phase == Phase.Intro || _phase == Phase.Briefing || _phase == Phase.Review || _phase == Phase.Final ||
            _phase == Phase.Survey || _phase == Phase.Thanks;

        void OnGUI()
        {
            if (!ShowsOverlay) return;

            GUI.depth = DeskLayout.OverlayDepth;
            DeskLayout.BeginGUI(display);
            EnsureOverlayStyles();

            var everything = new Rect(0, 0, DeskLayout.ReferenceWidth, DeskLayout.ReferenceHeight);
            GUI.DrawTexture(everything, _dimTexture);

            Rect panel = DeskLayout.OverlayRect;
            DeskLayout.DrawWindow(panel, ScreenTitle(), _overlayPanelStyle, _overlayTitleBar, _overlayTitleStyle);
            GUILayout.BeginArea(DeskLayout.ContentArea(panel));
            switch (_phase)
            {
                case Phase.Intro: DrawIntro(); break;
                case Phase.Briefing: DrawBriefing(); break;
                case Phase.Review: DrawReview(); break;
                case Phase.Final: DrawFinal(); break;
                case Phase.Survey: DrawSurvey(); break;
                case Phase.Thanks: DrawThanks(); break;
            }
            GUILayout.EndArea();

            // Rien derrière la fenêtre ne doit réagir tant qu'elle est ouverte.
            DeskLayout.BlockClicks(everything);
            DeskLayout.EndGUI(display);
        }

        string ScreenTitle()
        {
            switch (_phase)
            {
                case Phase.Intro: return "BIENVENUE";
                case Phase.Briefing: return $"APPEL {_callIndex + 1}/{CallsPerGame}";
                case Phase.Review: return $"BILAN DE L'APPEL {_callIndex + 1}/{CallsPerGame}";
                case Phase.Final: return "BILAN DE LA PARTIE";
                case Phase.Survey: return "VOTRE AVIS";
                default: return "MERCI !";
            }
        }

        // --- Intro de la partie ----------------------------------------------------------------------

        void DrawIntro()
        {
            if (logoTexture)
            {
                Rect logo = GUILayoutUtility.GetRect(1, 170, GUILayout.ExpandWidth(true));
                GUI.DrawTexture(logo, logoTexture, ScaleMode.ScaleToFit);
            }
            GUILayout.Space(12);
            GUILayout.Label(
                "Vous êtes conseiller au service client d'Orange. <b>3 appels</b> vous attendent : " +
                "le premier <b>sans assistant IA</b>, les deux suivants <b>avec</b>.\n\n" +
                "• Posez des questions au client pour trouver la <b>vraie cause</b> de son problème.\n" +
                "• Suivez la bonne fiche dans <b>Fiches techniques</b>, à droite.\n" +
                "• Posez votre diagnostic avec le bouton orange, sous le téléphone, puis concluez poliment l'appel.\n" +
                "• Avec l'assistant, surveillez l'<b>humeur</b> du client sur le téléphone.", _bodyStyle);
            GUILayout.Space(16);

            DrawModelChoice();
            GUILayout.Space(16);

            GUILayout.Label("Choisissez votre niveau :", _headingStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Facile\n<size=16>l'assistant explique ses suggestions</size>", _overlayButtonStyle, GUILayout.Height(96)))
                StartGame(easyLevel: true);
            GUILayout.Space(20);
            if (GUILayout.Button("Normal\n<size=16>des suggestions courtes</size>", _overlayButtonStyle, GUILayout.Height(96)))
                StartGame(easyLevel: false);
            GUILayout.EndHorizontal();

            if (!chat.CanStartCall)
            {
                GUILayout.Space(12);
                string status = server ? server.DisplayStatus : "L'IA se prépare...";
                GUILayout.Label($"<i>{status}</i>\nLe premier client appellera dès que l'IA sera prête.", _smallStyle);
            }
        }

        // Le modèle d'IA : léger pour les PC modestes, précis pour les PC récents. Le choix est gardé d'une
        // partie à l'autre ; changer relance l'IA (et télécharge le modèle s'il manque).
        void DrawModelChoice()
        {
            if (!installer || !server || installer.Models.Length < 2) return;

            GUILayout.Label("Modèle d'IA :", _headingStyle);
            int recommended = installer.RecommendedIndex();
            GUILayout.BeginHorizontal();
            for (int i = 0; i < installer.Models.Length; i++)
            {
                ModelInstaller.ModelOption option = installer.Models[i];
                bool selected = i == installer.SelectedIndex;
                float toDownload = installer.DownloadGigabytes(i);
                string state = toDownload <= 0f ? "installé" : $"{toDownload:0.0} Go à télécharger";
                string advice = i == recommended ? " · conseillé pour ce PC" : "";
                string text = $"{(selected ? "✓  " : "")}{option.label}\n<size=15>{option.description}\n{state}{advice}</size>";

                if (i > 0) GUILayout.Space(20);
                if (GUILayout.Button(text, selected ? _selectedOptionStyle : _overlayButtonStyle, GUILayout.Height(ModelButtonHeight))
                    && !selected)
                    server.SwitchModel(i);
            }
            GUILayout.EndHorizontal();
        }

        // --- Intro du niveau, avant chaque appel -----------------------------------------------------

        // Ce qui change par rapport à l'appel d'avant, en une phrase.
        static readonly string[] CallNews =
        {
            "Pas d'assistant pour ce premier appel : cherchez vous-même la bonne fiche dans <b>Fiches techniques</b>.",
            "Nouveau : l'<b>Assistant IA</b>, en bas à droite, vous propose une fiche et la prochaine question à poser.",
            "L'assistant est toujours là. Nouveau client, nouveau problème."
        };

        static readonly string[] GoalDescriptions =
        {
            "Trouvez la vraie cause en suivant les étapes de la bonne fiche.",
            "Restez aimable, ne reposez pas une question, concluez poliment.",
            "L'assistant propose, vous décidez : comme un collègue, il peut se tromper."
        };

        void DrawBriefing()
        {
            CallRecord call = Current;
            GUILayout.Label(call.WithAssistant ? "Avec l'assistant IA" : "Sans assistant IA", _verdictStyle);
            GUILayout.Space(6);
            GUILayout.Label(CallNews[Mathf.Min(_callIndex, CallNews.Length - 1)], _bodyStyle);
            GUILayout.Space(24);

            GUILayout.Label("Vous serez évalué sur :", _headingStyle);
            GUILayout.Space(6);
            for (int i = 0; i < GoalNames.Length; i++)
            {
                bool evaluated = i != (int)Goal.CriticalMind || call.WithAssistant;
                Color previous = GUI.color;
                if (!evaluated) GUI.color = new Color(1f, 1f, 1f, 0.4f);
                GUILayout.BeginHorizontal(_goalRowStyle);
                GUILayout.BeginVertical(GUIStyle.none);
                GUILayout.Label("<b>" + GoalNames[i] + "</b>", _bodyStyle);
                GUILayout.Label(evaluated ? GoalDescriptions[i] : "Pas évalué : pas d'assistant pour cet appel.", _smallStyle);
                GUILayout.EndVertical();
                GUILayout.EndHorizontal();
                GUI.color = previous;
                GUILayout.Space(8);
            }

            if (_callIndex > 0)
            {
                GUILayout.Space(10);
                string done = string.Join("     ", _calls.Take(_callIndex).Select((c, i) => $"Appel {i + 1} : <b>{c.Score}</b> pts"));
                GUILayout.Label("Déjà joué :  " + done, _smallStyle);
            }

            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Je suis prêt", _overlayButtonStyle, GUILayout.Width(340), GUILayout.Height(ScreenButtonHeight)))
                Ring();
            GUILayout.EndHorizontal();
        }

        // --- Bilan d'un appel : un seul écran, chaque objectif se déplie pour l'expliquer -----------

        readonly bool[] _expanded = new bool[3];

        // À l'ouverture du bilan, le volet le plus utile est déjà déplié : le piège s'il y en a eu un,
        // sinon l'objectif le moins réussi.
        void ExpandForReview(CallRecord call)
        {
            for (int i = 0; i < _expanded.Length; i++) _expanded[i] = false;
            if (call.TrapShown)
            {
                _expanded[(int)Goal.CriticalMind] = true;
                return;
            }
            int weakest = Enumerable.Range(0, _expanded.Length)
                .Where(i => Stars(call, (Goal)i) >= 0)
                .OrderBy(i => Stars(call, (Goal)i)).First();
            if (Stars(call, (Goal)weakest) < 3) _expanded[weakest] = true;
        }

        void DrawReview()
        {
            CallRecord call = Current;
            ReviewPoints points = Review(call);

            GUILayout.Label($"{(call.WithAssistant ? "Avec assistant IA" : "Sans assistant IA")} · {call.CustomerName} · " +
                            call.Situation.titre + (call.Attempt > 1 ? $" · essai {call.Attempt}" : ""), _smallStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label(Verdict(call), _verdictStyle, GUILayout.Width(330));
            StatBox($"{call.Score}", "score", ReviewStatHeight);
            StatBox($"{Satisfaction(call)} %", "satisfaction", ReviewStatHeight);
            StatBox(FormatDuration(call.Duration), "temps", ReviewStatHeight);
            GUILayout.EndHorizontal();
            GUILayout.Space(12);

            _screenScroll = GUILayout.BeginScrollView(_screenScroll, GUILayout.ExpandHeight(true));
            for (int i = 0; i < GoalNames.Length; i++) GoalSection(call, (Goal)i);
            GUILayout.EndScrollView();

            GUILayout.Space(6);
            GUILayout.Label("<color=#FFB35A><b>Conseil :</b></color> " + points.Tip, _bodyStyle);
            GUILayout.Space(8);
            GUILayout.BeginHorizontal();
            // Pas de nouvel essai pour l'appel piégé : le piège ne marche qu'une fois.
            if (!call.HasTrap &&
                GUILayout.Button("Rejouer cet appel", _overlayButtonStyle, GUILayout.Width(260), GUILayout.Height(ScreenButtonHeight)))
                ReplayCall();
            GUILayout.FlexibleSpace();
            string next = _callIndex + 1 < CallsPerGame ? "Appel suivant" : "Bilan de la partie";
            if (GUILayout.Button(next, _overlayButtonStyle, GUILayout.Width(300), GUILayout.Height(ScreenButtonHeight)))
                NextCall();
            GUILayout.EndHorizontal();
        }

        // Un objectif : sa ligne (cliquable, ▸ pour déplier), puis son explication si elle est dépliée.
        void GoalSection(CallRecord call, Goal goal)
        {
            int index = (int)goal;
            int stars = Stars(call, goal);
            Color previous = GUI.color;
            if (stars < 0) GUI.color = new Color(1f, 1f, 1f, 0.45f);

            GUILayout.BeginHorizontal(_goalRowStyle, GUILayout.Height(GoalRowHeight));
            GUILayout.Label(_expanded[index] ? "▾" : "▸", _arrowStyle, GUILayout.Width(26));
            GUILayout.Label("<b>" + GoalNames[index] + "</b>", _bodyStyle, GUILayout.Width(320));
            DrawStars(stars, 30);
            GUILayout.Space(14);
            GUILayout.Label(GoalComment(call, goal), _smallStyle);
            GUILayout.EndHorizontal();
            // Toute la ligne sert de bouton pour déplier ou replier.
            Rect row = GUILayoutUtility.GetLastRect();
            if (GUI.Button(row, GUIContent.none, GUIStyle.none)) _expanded[index] = !_expanded[index];
            GUI.color = previous;

            if (_expanded[index])
            {
                GUILayout.BeginVertical(_foldStyle);
                switch (goal)
                {
                    case Goal.Diagnostic: DrawDiagnosticDetail(call); break;
                    case Goal.Relation: DrawRelationDetail(call); break;
                    default: DrawCriticalDetail(call); break;
                }
                GUILayout.EndVertical();
            }
            GUILayout.Space(6);
        }

        // Diagnostic : la vraie cause, puis chaque étape de la bonne fiche, faite ou manquante.
        void DrawDiagnosticDetail(CallRecord call)
        {
            Situation s = call.Situation;
            GUILayout.Label("<b>La vraie cause :</b> " + s.cause_cachee, _smallStyle);
            GUILayout.Label(call.Correct
                ? $"<b>Votre choix :</b> « {call.ChosenSheet} » <color=#8EF08E>✓</color>"
                : $"<b>Votre choix :</b> {(call.ChosenSheet != null ? "« " + call.ChosenSheet + " »" : "aucun")} <color=#FF9C8C>✗</color>  ·  " +
                  $"<b>la bonne fiche :</b> « {s.fiche_titre} »", _smallStyle);
            GUILayout.Space(6);
            if (call.RightProgress == null) return;

            List<SheetStep> steps = call.RightProgress.Sheet.Steps;
            GUILayout.Label($"<b>Les étapes de la bonne fiche</b> ({call.RightProgress.DoneCount}/{steps.Count} faites) :", _smallStyle);
            for (int i = 0; i < steps.Count; i++)
                GUILayout.Label(call.RightProgress.IsDone(i)
                    ? "<color=#8EF08E>✓</color>  " + steps[i].Label
                    : "<color=#FF9C8C>✗</color>  " + (steps[i].IsQuestion ? "Il fallait demander : " : "Il fallait faire : ") + steps[i].Text,
                    _smallStyle);
        }

        // Relation client : le calcul de la satisfaction, ligne par ligne.
        void DrawRelationDetail(CallRecord call)
        {
            if (call.CustomerHungUp)
            {
                GUILayout.Label("Le client a perdu patience et a raccroché : satisfaction à 0 %.", _smallStyle);
                return;
            }
            GUILayout.Label($"Point de départ : {SatisfactionStart} %", _smallStyle);
            foreach (SatisfactionLine line in SatisfactionLines(call, call.PatienceLeft, ended: true))
                GUILayout.Label((line.Points >= 0 ? $"<color=#8EF08E>+{line.Points}</color>" : $"<color=#FF9C8C>{line.Points}</color>") +
                                "  " + line.Text, _smallStyle);
            GUILayout.Label($"<b>Satisfaction : {Satisfaction(call)} %</b>", _smallStyle);
            GUILayout.Label("<i>Prendre le temps qu'il faut ne coûte rien : seul un client à bout de patience fait perdre des points.</i>",
                            _smallStyle);
        }

        // Esprit critique : le moment du piège, ou ce qu'a apporté l'assistant.
        void DrawCriticalDetail(CallRecord call)
        {
            if (!call.WithAssistant)
            {
                GUILayout.Label("Pas d'assistant pour cet appel : cet objectif n'est pas évalué.", _smallStyle);
                return;
            }
            if (!call.TrapShown)
            {
                GUILayout.Label($"L'assistant suivait la bonne fiche, « {call.Situation.fiche_titre} ». " +
                                (call.Correct ? "Vous avez bien utilisé ses suggestions." : "Ses questions menaient à la bonne réponse."),
                                _smallStyle);
                return;
            }
            DrawTrapMoment(call);
            if (!string.IsNullOrEmpty(call.Situation.piege_ia))
                GUILayout.Label(call.Situation.piege_ia, _smallStyle);
        }

        // Le moment exact du piège : ce qu'a dit le client, la fiche conseillée à tort, et l'indice à repérer.
        void DrawTrapMoment(CallRecord call)
        {
            Situation s = call.Situation;
            GUILayout.BeginVertical(_trapBoxStyle);
            GUILayout.Label("<color=#FFB35A><b>LE MOMENT DU PIÈGE</b></color>", _smallStyle);
            if (!string.IsNullOrEmpty(call.TrapCustomerLine))
                GUILayout.Label($"Le client : <i>« {Shorten(call.TrapCustomerLine, 140)} »</i>", _smallStyle);
            GUILayout.Label($"→ L'assistant a conseillé <b>« {s.fiche_assistant} »</b>, la cause la plus courante… " +
                            $"mais c'était <b>« {s.fiche_titre} »</b>.", _smallStyle);
            if (s.indices.Count > 0)
                GUILayout.Label("L'indice qui devait vous alerter : " + s.indices[0], _smallStyle);
            GUILayout.EndVertical();
        }

        // --- Bilan de la partie ----------------------------------------------------------------------

        void DrawFinal()
        {
            int globalScore = Mathf.RoundToInt((float)_calls.Average(c => c.Score));
            int satisfaction = Mathf.RoundToInt((float)_calls.Average(c => Satisfaction(c)));

            GUILayout.BeginHorizontal();
            StatBox($"{globalScore}", "score global sur 100");
            StatBox($"{satisfaction} %", "satisfaction moyenne");
            StatBox(FormatDuration(_calls.Sum(c => c.Duration)), "temps total");
            GUILayout.EndHorizontal();
            GUILayout.Space(18);

            // Une ligne par appel : les trois objectifs en étoiles, puis le temps et le score.
            GUILayout.BeginHorizontal(_tableHeaderStyle);
            Cell("<b>Appel</b>", NameColumn);
            for (int g = 0; g < GoalNames.Length; g++) Cell("<b>" + ShortGoalNames[g] + "</b>", GoalColumn);
            Cell("<b>Temps</b>", TimeColumn);
            Cell("<b>Score</b>", ScoreColumn);
            GUILayout.EndHorizontal();
            for (int i = 0; i < _calls.Count; i++)
            {
                CallRecord call = _calls[i];
                GUILayout.BeginHorizontal(_tableRowStyle, GUILayout.Height(TableRowHeight));
                Cell($"<b>{i + 1}.</b> {(call.WithAssistant ? "Avec IA" : "Sans IA")}\n<size=15>{Shorten(call.Situation.titre, 34)}</size>", NameColumn);
                for (int g = 0; g < GoalNames.Length; g++)
                {
                    GUILayout.BeginHorizontal(GUILayout.Width(GoalColumn));
                    DrawStars(Stars(call, (Goal)g), 24);
                    GUILayout.FlexibleSpace();
                    GUILayout.EndHorizontal();
                }
                Cell(FormatDuration(call.Duration), TimeColumn);
                Cell($"<b>{call.Score}</b>", ScoreColumn);
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(18);

            // Ce que l'assistant a changé : le temps, puis le piège.
            CallRecord alone = _calls.FirstOrDefault(c => !c.WithAssistant);
            var assisted = _calls.Where(c => c.WithAssistant).ToList();
            if (alone != null && assisted.Count > 0)
            {
                GUILayout.BeginHorizontal();
                StatBox(FormatDuration(alone.Duration), "sans assistant");
                StatBox(FormatDuration(assisted.Average(c => c.Duration)), "avec assistant (moyenne)");
                GUILayout.EndHorizontal();
                GUILayout.Space(10);
            }
            CallRecord trapped = _calls.FirstOrDefault(c => c.TrapShown);
            if (trapped != null)
                GUILayout.Label(trapped.FellForTrap
                    ? "Au 3e appel, l'assistant s'est trompé de fiche et vous l'avez suivi : il aide, mais c'est vous qui vérifiez."
                    : "Au 3e appel, l'assistant s'est trompé de fiche et vous l'avez repéré : votre expérience a fait la différence.",
                    _bodyStyle);

            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Donner mon avis", _overlayButtonStyle, GUILayout.Width(340), GUILayout.Height(ScreenButtonHeight)))
            {
                _screenScroll = Vector2.zero;
                _phase = Phase.Survey;
            }
            GUILayout.EndHorizontal();
        }

        static readonly string[] ShortGoalNames = { "Diagnostic", "Relation", "Esprit critique" };
        const float NameColumn = 270f;
        const float GoalColumn = 150f;
        const float TimeColumn = 120f;
        const float ScoreColumn = 70f;
        const float TableRowHeight = 58f;
        const float GoalRowHeight = 56f;
        const float ReviewStatHeight = 90f;
        const float ModelButtonHeight = 100f;

        void Cell(string text, float width) => GUILayout.Label(text, _cellStyle, GUILayout.Width(width));

        // --- Sondage ---------------------------------------------------------------------------------

        void DrawSurvey()
        {
            _screenScroll = GUILayout.BeginScrollView(_screenScroll, GUILayout.ExpandHeight(true));
            GUILayout.BeginHorizontal();
            GUILayout.Label("Le jeu vous a plu ?", _headingStyle, GUILayout.Width(330));
            DrawThumb("J'aime", 1);
            GUILayout.Space(20);
            DrawThumb("Je n'aime pas", -1);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.Space(10);
            GUILayout.Label("1 = pas du tout, 5 = tout à fait", _smallStyle);
            for (int i = 0; i < SurveyQuestions.Length; i++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(SurveyQuestions[i], _bodyStyle, GUILayout.Width(500));
                for (int value = 1; value <= 5; value++)
                {
                    // La note choisie reste nette, les autres s'estompent : le bouton garde l'image de la DA.
                    Color previous = GUI.color;
                    if (_ratings[i] != 0 && _ratings[i] != value) GUI.color = new Color(1f, 1f, 1f, 0.4f);
                    if (GUILayout.Button(value.ToString(), _overlayButtonStyle, GUILayout.Width(64), GUILayout.Height(48)))
                        _ratings[i] = value;
                    GUI.color = previous;
                }
                GUILayout.EndHorizontal();
                GUILayout.Space(6);
            }

            GUILayout.Space(8);
            GUILayout.Label(SurveyOpenQuestion, _headingStyle);
            _openAnswer = GUILayout.TextArea(_openAnswer, _answerStyle, GUILayout.Height(110));
            GUILayout.EndScrollView();

            GUILayout.Space(8);
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Envoyer", _overlayButtonStyle, GUILayout.Width(300), GUILayout.Height(ScreenButtonHeight)))
                _phase = Phase.Thanks;
            GUILayout.EndHorizontal();
        }

        void DrawThumb(string text, int value)
        {
            // La réponse choisie reste nette, l'autre s'estompe.
            Color previous = GUI.color;
            if (_thumb != 0 && _thumb != value) GUI.color = new Color(1f, 1f, 1f, 0.35f);
            if (GUILayout.Button(text, _overlayButtonStyle, GUILayout.Width(200), GUILayout.Height(ScreenButtonHeight))) _thumb = value;
            GUI.color = previous;
        }

        void DrawThanks()
        {
            GUILayout.Label("Merci pour votre avis !", _verdictStyle);
            GUILayout.Space(12);
            var answered = _ratings.Where(v => v > 0).ToList();
            if (answered.Count > 0)
                GUILayout.Label($"Votre note moyenne : {answered.Average():0.0} / 5", _bodyStyle);
            GUILayout.Label($"Votre score global : {Mathf.RoundToInt((float)_calls.Average(c => c.Score))} / 100", _bodyStyle);
            GUILayout.Space(10);
            GUILayout.Label("<i>Vos réponses ne sont pas enregistrées : elles s'affichent seulement ici.</i>", _smallStyle);

            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Rejouer", _overlayButtonStyle, GUILayout.Width(300), GUILayout.Height(ScreenButtonHeight)))
                BackToIntro();
            GUILayout.EndHorizontal();
        }

        // --- Outils ----------------------------------------------------------------------------------

        // Un chiffre clé dans un encadré : la valeur en grand, sa légende en dessous.
        void StatBox(string value, string caption, float height = StatBoxHeight)
        {
            GUILayout.Box($"<size=34><b>{value}</b></size>\n<size=16>{caption}</size>", _statStyle,
                          GUILayout.Height(height), GUILayout.ExpandWidth(true));
        }

        // Trois étoiles dessinées avec le caractère ★ : orange si gagnées, pâles sinon ; un tiret si pas évalué.
        void DrawStars(int stars, float size)
        {
            if (stars < 0)
            {
                GUILayout.Label("—", _cellStyle, GUILayout.Width(size * 3f + 8f), GUILayout.Height(size));
                return;
            }
            for (int i = 0; i < 3; i++)
            {
                Rect r = GUILayoutUtility.GetRect(size, size, GUILayout.Width(size), GUILayout.Height(size));
                _starStyle.fontSize = Mathf.RoundToInt(size * 0.95f);
                GUI.Label(r, i < stars ? "<color=#FFB35A>★</color>" : "<color=#FFFFFF33>★</color>", _starStyle);
            }
        }

        static string FormatDuration(float seconds)
        {
            int total = Mathf.Max(0, Mathf.RoundToInt(seconds));
            return $"{total / 60} min {total % 60:00}";
        }

        static string FormatDuration(double seconds) => FormatDuration((float)seconds);

        void EnsureOverlayStyles()
        {
            if (_overlayPanelStyle != null) return;

            _overlayPanelStyle = DeskLayout.PanelStyle(panelTexture);
            _overlayButtonStyle = DeskLayout.ButtonStyle(buttonTexture);
            // L'option choisie (modèle d'IA) : même bouton, texte orange.
            _selectedOptionStyle = new GUIStyle(_overlayButtonStyle);
            _selectedOptionStyle.normal.textColor = _selectedOptionStyle.hover.textColor = new Color(1f, 0.72f, 0.35f);
            _overlayButtonStyle.fontSize = 22;
            _bodyStyle = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = true, fontSize = 21 };
            _bodyStyle.normal.textColor = Color.white;
            _smallStyle = new GUIStyle(_bodyStyle) { fontSize = 17 };
            _smallStyle.normal.textColor = new Color(1f, 1f, 1f, 0.75f);
            _overlayTitleStyle = new GUIStyle(_bodyStyle) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = 20 };
            _headingStyle = new GUIStyle(_bodyStyle) { fontStyle = FontStyle.Bold, fontSize = 22 };
            _headingStyle.normal.textColor = new Color(1f, 0.7f, 0.35f);
            _verdictStyle = new GUIStyle(_bodyStyle) { fontStyle = FontStyle.Bold, fontSize = 38 };
            _verdictStyle.normal.textColor = new Color(1f, 0.7f, 0.35f);
            _cellStyle = new GUIStyle(_bodyStyle) { fontSize = 19, wordWrap = false, alignment = TextAnchor.MiddleLeft };
            _starStyle = new GUIStyle(_bodyStyle) { alignment = TextAnchor.MiddleCenter, fontSize = 26 };
            _answerStyle = new GUIStyle(GUI.skin.textArea) { fontSize = 18, wordWrap = true };

            _statTexture = DeskLayout.SolidTexture(new Color(1f, 1f, 1f, 0.08f));
            _statStyle = new GUIStyle(_bodyStyle) { alignment = TextAnchor.MiddleCenter, margin = new RectOffset(6, 6, 0, 0) };
            _statStyle.normal.background = _statTexture;
            // Les lignes des objectifs et du tableau : un fond très léger, pour que l'œil suive la ligne.
            _goalRowStyle = new GUIStyle { padding = new RectOffset(10, 10, 6, 6) };
            _goalRowStyle.normal.background = _statTexture;
            _tableRowStyle = new GUIStyle(_goalRowStyle) { margin = new RectOffset(0, 0, 0, 4) };
            _headerTexture = DeskLayout.SolidTexture(new Color(DeskLayout.Orange.r, DeskLayout.Orange.g, DeskLayout.Orange.b, 0.35f));
            _tableHeaderStyle = new GUIStyle(_goalRowStyle) { margin = new RectOffset(0, 0, 0, 6) };
            _tableHeaderStyle.normal.background = _headerTexture;
            // L'encadré du piège : bordé d'orange, pour attirer l'œil sans alarmer.
            _trapTexture = DeskLayout.SolidTexture(new Color(DeskLayout.Orange.r, DeskLayout.Orange.g, DeskLayout.Orange.b, 0.18f));
            _trapBoxStyle = new GUIStyle { padding = new RectOffset(14, 14, 10, 10) };
            _trapBoxStyle.normal.background = _trapTexture;
            // Le contenu d'un objectif déplié : en retrait, sous sa ligne.
            _foldStyle = new GUIStyle { padding = new RectOffset(48, 12, 8, 8) };
            _arrowStyle = new GUIStyle(_headingStyle) { alignment = TextAnchor.MiddleLeft, fontSize = 22 };

            _overlayTitleBar = DeskLayout.SolidTexture(DeskLayout.Orange);
            _dimTexture = DeskLayout.SolidTexture(new Color(0f, 0f, 0f, 0.55f));
        }

        void OnDestroy()
        {
            if (_overlayTitleBar) Destroy(_overlayTitleBar);
            if (_dimTexture) Destroy(_dimTexture);
            if (_statTexture) Destroy(_statTexture);
            if (_trapTexture) Destroy(_trapTexture);
            if (_headerTexture) Destroy(_headerTexture);
        }
    }
}
