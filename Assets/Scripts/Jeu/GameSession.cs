using System;
using System.Collections.Generic;
using System.Linq;
using PMStudio.IA;
using PMStudio.UI;
using UnityEngine;
using Random = UnityEngine.Random;

namespace PMStudio.Jeu
{
    /// <summary>
    /// Le déroulé d'une partie : l'intro (choix du niveau), puis trois appels — le premier sans assistant IA,
    /// le deuxième avec l'assistant, le troisième avec un assistant qui se trompe une fois —, un bilan après
    /// chaque appel, le bilan final et le sondage. Avant chaque appel, un écran d'intro rappelle les objectifs ;
    /// pendant l'appel, une bulle courte réagit à chaque réplique. Les écrans sont dessinés dans GameSession.Screens.cs.
    /// </summary>
    public partial class GameSession : MonoBehaviour
    {
        public const int CallsPerGame = 3;
        // Le premier appel se fait sans assistant ; le dernier contient le piège.
        const int FirstCallWithAssistant = 1;
        const int TrapCall = 2;

        [SerializeField] ChatWindow chat;
        [SerializeField] CustomerProfiles profiles;
        [SerializeField] OperatorCoach coach;
        [SerializeField] AssistantPanel assistant;
        [SerializeField] SheetLibrary sheets;
        [SerializeField] DecisionApp decisions;
        [Tooltip("L'écran 3D où dessiner. Vide : toute la fenêtre du jeu.")]
        [SerializeField] MonitorDisplay display;
        [SerializeField] TextAsset situationsFile;

        [Header("Habillage")]
        [SerializeField] Texture2D panelTexture;
        [SerializeField] Texture2D buttonTexture;
        [Tooltip("Optionnel : le logo du jeu, en haut de l'écran d'accueil.")]
        [SerializeField] Texture2D logoTexture;

        [Header("Sons (optionnels)")]
        [Tooltip("Joue en boucle tant que le téléphone sonne.")]
        [SerializeField] AudioClip ringtone;
        [Tooltip("Joué avec une bulle verte (réplique utile ou aimable).")]
        [SerializeField] AudioClip goodSound;
        [Tooltip("Joué avec une bulle rouge (question répétée, ton sec).")]
        [SerializeField] AudioClip badSound;
        [SerializeField, Range(0f, 1f)] float effectsVolume = 0.5f;

        [Header("Rythme")]
        [Tooltip("Temps entre la fin d'un bilan et la sonnerie de l'appel suivant.")]
        [SerializeField, Min(0f)] float secondsBeforeCall = 3f;
        [Tooltip("Temps laissé au client pour finir son au revoir avant de couper.")]
        [SerializeField, Min(0f)] float secondsAfterGoodbye = 3f;

        [Header("Patience")]
        [Tooltip("Temps pour vider la jauge, sans compter la patience du client.")]
        [SerializeField, Min(10f)] float patienceBaseSeconds = 180f;
        [Tooltip("Temps ajouté par point de patience du client (de 1 à 5).")]
        [SerializeField, Min(0f)] float patienceSecondsPerPoint = 60f;
        [Tooltip("Temps ajouté par étape de la bonne fiche : un problème long laisse plus de temps.")]
        [SerializeField, Min(0f)] float patienceSecondsPerStep = 20f;
        [Tooltip("Ce que vaut un point de la note d'une réplique (de -2 à +2), en part de la jauge.")]
        [SerializeField, Range(0f, 0.3f)] float patienceStepPerNote = 0.06f;

        enum Phase { Intro, Briefing, Ringing, InCall, Closing, Decisions, Review, Final, Survey, Thanks }

        // Combien de temps une bulle de retour reste à l'écran, dont la dernière partie en fondu.
        const float BubbleSeconds = 2.5f;
        const float BubbleFadeSeconds = 0.6f;
        const int MaxBubbles = 2;

        /// <summary>Une bulle de retour immédiat, affichée sur l'écran du téléphone après une réplique.</summary>
        public class Bubble
        {
            public string Text;
            public bool Positive;
            public float ShownAt;
        }

        /// <summary>Un appel de la partie : ce qui a été tiré, puis ce qui s'est passé.</summary>
        class CallRecord
        {
            public Situation Situation;
            public CustomerProfile Customer;
            public string CustomerName;
            public bool WithAssistant;
            public bool HasTrap;
            /// <summary>1 au premier essai, 2 si le joueur rejoue l'appel, etc.</summary>
            public int Attempt = 1;

            public float StartTime;
            public float Duration;
            public float PatienceLeft = 1f;
            public bool CustomerHungUp;
            public bool SaidGoodbye;
            public bool TrapShown;
            /// <summary>Le moment du piège : la réplique du client sur laquelle l'assistant a choisi la mauvaise fiche.</summary>
            public string TrapCustomerLine;
            /// <summary>L'avancement dans la fiche que suit l'assistant (appels avec assistant), créé à la 1re réponse du client.</summary>
            public SheetProgress Progress;
            /// <summary>L'avancement dans la bonne fiche, suivi dans tous les appels pour la jauge et le bilan.</summary>
            public SheetProgress RightProgress;
            public readonly List<string> GoodMoves = new List<string>();
            public readonly List<string> BadMoves = new List<string>();

            public string ChosenSheet;
            public bool Correct;
            public bool FellForTrap;
            public int Score;
        }

        Situation[] _situations = new Situation[0];
        TechSheet[] _sheets = new TechSheet[0];
        readonly List<CallRecord> _calls = new List<CallRecord>();
        Phase _phase = Phase.Intro;
        bool _easyLevel;
        int _callIndex;
        float _ringAt;
        float _closeAt;
        PatienceGauge _gauge;
        AudioSource _effects;
        readonly List<Bubble> _bubbles = new List<Bubble>();

        CallRecord Current => _calls[_callIndex];

        /// <summary>Vrai quand le téléphone sonne : le joueur peut décrocher.</summary>
        public bool IsRinging => _phase == Phase.Ringing && Time.time >= _ringAt;
        /// <summary>Vrai pendant l'appel, au revoir du client compris.</summary>
        public bool InCall => _phase == Phase.InCall || _phase == Phase.Closing;
        /// <summary>Vrai quand un client est là (sonnerie, appel, bilan) : sa fiche s'affiche.</summary>
        public bool HasCustomer => _phase == Phase.Ringing || InCall || _phase == Phase.Decisions || _phase == Phase.Review;
        /// <summary>La patience du client, de 0 à 1.</summary>
        public float Patience => _gauge != null ? _gauge.Value : 1f;
        /// <summary>Vrai pendant un appel avec l'assistant IA : ses outils (smiley d'humeur) s'affichent.</summary>
        public bool CallHasAssistant => InCall && _callIndex < _calls.Count && Current.WithAssistant;
        /// <summary>L'humeur du client, de 1 (excédé) à 5 (ravi) : sa satisfaction en cours d'appel.</summary>
        public int Mood
        {
            get
            {
                int satisfaction = CurrentOrNull != null ? Satisfaction(CurrentOrNull, Patience, ended: false) : SatisfactionStart;
                return satisfaction >= 85 ? 5 : satisfaction >= 70 ? 4 : satisfaction >= 55 ? 3 : satisfaction >= 35 ? 2 : 1;
            }
        }

        /// <summary>Les bulles encore visibles, la plus récente en dernier, avec leur opacité (fondu de sortie).</summary>
        public IEnumerable<KeyValuePair<Bubble, float>> VisibleBubbles
        {
            get
            {
                foreach (Bubble bubble in _bubbles)
                {
                    float left = bubble.ShownAt + BubbleSeconds - Time.time;
                    if (left > 0f) yield return new KeyValuePair<Bubble, float>(bubble, Mathf.Clamp01(left / BubbleFadeSeconds));
                }
            }
        }

        void Awake()
        {
            if (situationsFile) _situations = SituationText.Parse(situationsFile.text, out _sheets);
            if (_situations.Length == 0)
                Debug.LogWarning("GameSession : aucune situation lue (Assets/Data/situations.txt manquant ou vide).");
            if (decisions) decisions.SetSheets(_sheets);
            if (sheets) sheets.SetSheets(_sheets);

            // Une source à part pour les effets : la voix du client garde la sienne.
            var effects = new GameObject("Effets sonores");
            effects.transform.SetParent(transform, false);
            _effects = effects.AddComponent<AudioSource>();
            _effects.playOnAwake = false;
            _effects.spatialBlend = 0f;
        }

        void OnEnable()
        {
            if (chat)
            {
                chat.CustomerReplied += OnCustomerReplied;
                chat.CustomerSaidGoodbye += OnCustomerSaidGoodbye;
            }
            if (decisions) decisions.Validated += OnDecisionsValidated;
            if (sheets)
            {
                sheets.FollowRequested += OnFollowRequested;
                sheets.ActionDone += OnActionDone;
            }
        }

        void OnDisable()
        {
            if (chat)
            {
                chat.CustomerReplied -= OnCustomerReplied;
                chat.CustomerSaidGoodbye -= OnCustomerSaidGoodbye;
            }
            if (decisions) decisions.Validated -= OnDecisionsValidated;
            if (sheets)
            {
                sheets.FollowRequested -= OnFollowRequested;
                sheets.ActionDone -= OnActionDone;
            }
        }

        void Start() => BackToIntro();

        /// <summary>
        /// Vrai si la partie en cours a disparu alors que le déroulé la croit en route. Arrive dans l'éditeur quand
        /// les scripts sont recompilés pendant le jeu : Unity garde la phase mais vide la liste des appels.
        /// </summary>
        bool LostGame => _phase != Phase.Intro && (_calls.Count == 0 || _callIndex >= _calls.Count) &&
                         _phase != Phase.Final && _phase != Phase.Survey && _phase != Phase.Thanks
                         || (_phase == Phase.Final || _phase == Phase.Survey || _phase == Phase.Thanks) && _calls.Count == 0;

        void Update()
        {
            // Partie perdue en route (scripts recompilés par l'éditeur pendant le jeu) : retour propre à l'accueil.
            if (LostGame) BackToIntro();
            UpdateRingtone();
            if (_phase == Phase.InCall && _gauge != null)
            {
                // Le temps que met l'IA à répondre ne compte pas contre le joueur.
                if (!chat.IsCustomerSpeaking) _gauge.Tick(Time.deltaTime);
                if (_gauge.IsEmpty)
                {
                    Current.CustomerHungUp = true;
                    chat.AddSystemLine("Le client a perdu patience et a raccroché.");
                    EndCall();
                }
            }
            else if (_phase == Phase.Closing && Time.time >= _closeAt)
            {
                EndCall();
            }
        }

        // --- Début de partie -------------------------------------------------------------------------

        void UpdateRingtone()
        {
            if (!_effects || !ringtone) return;
            bool ringing = IsRinging;
            if (ringing && _effects.clip != ringtone)
            {
                _effects.clip = ringtone;
                _effects.loop = true;
                _effects.volume = effectsVolume;
                _effects.Play();
            }
            else if (!ringing && _effects.clip == ringtone)
            {
                _effects.Stop();
                _effects.clip = null;
            }
        }

        void BackToIntro()
        {
            _phase = Phase.Intro;
            _calls.Clear();
            _gauge = null;
            ResetSurvey();
            if (chat) chat.Title = ChatWindow.DefaultTitle;
            if (assistant)
            {
                assistant.SetAssistantEnabled(false);
                assistant.Clear();
            }
            if (sheets) sheets.ResetForCall();
            if (decisions)
            {
                decisions.ResetForCall();
                decisions.Enabled = false;
            }
        }

        void StartGame(bool easyLevel)
        {
            _easyLevel = easyLevel;
            _calls.Clear();

            var usedFamilies = new HashSet<string>();
            var usedCustomers = new HashSet<CustomerProfile>();
            for (int i = 0; i < CallsPerGame; i++)
            {
                bool trap = i == TrapCall;
                // Trois familles et trois clients différents si possible, sinon on relâche ces contraintes.
                CallRecord call = PickCall(trap, usedFamilies, usedCustomers)
                               ?? PickCall(trap, new HashSet<string>(), usedCustomers)
                               ?? PickCall(trap, new HashSet<string>(), new HashSet<CustomerProfile>());
                if (call == null)
                {
                    Debug.LogError("GameSession : aucune situation compatible avec les clients. Vérifier les fichiers de données.");
                    return;
                }

                call.WithAssistant = i >= FirstCallWithAssistant;
                call.HasTrap = trap;
                usedFamilies.Add(call.Situation.famille);
                usedCustomers.Add(call.Customer);
                _calls.Add(call);
            }

            _callIndex = 0;
            PrepareCall();
        }

        // Chaque situation possible a la même chance d'être tirée, puis un de ses clients compatibles.
        CallRecord PickCall(bool trap, HashSet<string> usedFamilies, HashSet<CustomerProfile> usedCustomers)
        {
            var customers = profiles.All.Where(c => !usedCustomers.Contains(c)).ToList();
            var candidates = _situations
                .Where(s => s.HasTrap == trap && !usedFamilies.Contains(s.famille) && customers.Any(s.IsCompatibleWith))
                .ToList();
            if (candidates.Count == 0) return null;

            Situation situation = candidates[Random.Range(0, candidates.Count)];
            var compatible = customers.Where(situation.IsCompatibleWith).ToList();
            return new CallRecord { Situation = situation, Customer = compatible[Random.Range(0, compatible.Count)] };
        }

        // --- Pendant un appel ------------------------------------------------------------------------

        // Avant chaque appel, l'écran d'intro du niveau ; un appel rejoué sonne directement.
        void PrepareCall(bool briefing = true)
        {
            CallRecord call = Current;
            profiles.Play(call.Customer, call.Situation.DescribeForCustomer(SheetByTitle(call.Situation.fiche_titre)));
            call.CustomerName = profiles.CurrentName;
            Debug.Log($"Appel {_callIndex + 1} : {call.Situation.id} ({call.Situation.titre}), " +
                      (call.WithAssistant ? "avec" : "sans") + " assistant" + (call.HasTrap ? ", piégé" : ""));

            chat.Title = $"APPEL {_callIndex + 1}/{CallsPerGame} · " + (call.WithAssistant ? "AVEC ASSISTANT IA" : "SANS ASSISTANT IA") +
                         (call.Attempt > 1 ? $" · ESSAI {call.Attempt}" : "");
            assistant.SetAssistantEnabled(call.WithAssistant);
            assistant.SetExplain(_easyLevel);
            assistant.Clear();
            sheets.ResetForCall();
            decisions.ResetForCall();
            decisions.Enabled = false;
            _gauge = null;
            _bubbles.Clear();

            if (briefing) _phase = Phase.Briefing;
            else Ring();
        }

        // Le joueur a lu l'intro du niveau : le téléphone sonne peu après.
        void Ring()
        {
            _phase = Phase.Ringing;
            _ringAt = Time.time + secondsBeforeCall;
        }

        /// <summary>Rejoue l'appel du bilan affiché : même client, même problème, tout repart de zéro.</summary>
        void ReplayCall()
        {
            CallRecord old = Current;
            _calls[_callIndex] = new CallRecord
            {
                Situation = old.Situation, Customer = old.Customer,
                WithAssistant = old.WithAssistant, HasTrap = old.HasTrap, Attempt = old.Attempt + 1
            };
            PrepareCall(briefing: false);
        }

        /// <summary>Le joueur décroche (bouton vert du téléphone).</summary>
        public void PickUp()
        {
            if (!IsRinging || !chat.CanStartCall) return;

            chat.StartCall();
            CallRecord call = Current;
            call.StartTime = Time.time;
            call.RightProgress = new SheetProgress(SheetByTitle(call.Situation.fiche_titre) ?? new TechSheet());
            // Chaque problème demande un temps minimum : la jauge en laisse plus aux fiches longues.
            float baseSeconds = patienceBaseSeconds + patienceSecondsPerStep * call.RightProgress.Sheet.Steps.Count;
            _gauge = new PatienceGauge(profiles.CurrentPatience, baseSeconds, patienceSecondsPerPoint);
            decisions.Enabled = true;
            sheets.ActionsEnabled = true;
            if (call.WithAssistant) assistant.SetOpening(coach.OpeningTip);
            _phase = Phase.InCall;
        }

        /// <summary>Le joueur raccroche (bouton rouge du téléphone), avec ou sans avoir conclu.</summary>
        public void HangUpByPlayer()
        {
            if (!InCall) return;
            if (!Current.SaidGoodbye) chat.AddSystemLine("Vous avez raccroché.");
            EndCall();
        }

        // Les raisons gardées pour le bilan.
        const string UsefulReason = "Vous avez posé une question utile au diagnostic.";
        const string ActionReason = "Vous avez fait une action utile de la fiche.";
        const string KindReason = "Vous avez été aimable et rassurant avec le client.";
        const string RepeatedReason = "Vous avez reposé une question déjà posée.";
        const string CurtReason = "Votre ton a agacé le client.";
        // Combien d'étapes l'IA peut choisir : assez pour suivre le joueur s'il saute une étape,
        // assez peu pour que la tâche reste simple pour un petit modèle.
        const int PendingOptions = 4;
        const int TrapOptions = 3;
        const int RepeatOptions = 2;

        enum OptionKind { Right, Followed, Repeated }

        /// <summary>Une étape proposée à l'IA : de quelle fiche elle vient, et ce qu'elle signifie si l'IA la choisit.</summary>
        struct StepOption
        {
            public OptionKind Kind;
            public int Index;
            public SheetStep Step;
        }

        // Après chaque réponse du client, une seule petite question à l'IA (OperatorCoach.AnalyzeReply) : quelle étape
        // la dernière réplique du conseiller vient de faire, parmi une courte liste préparée ici, et sur quel ton.
        // Le jeu fait tout le reste : il coche l'étape, avance la fiche, bouge la jauge et garde la raison pour le bilan.
        void OnCustomerReplied()
        {
            if (_phase != Phase.InCall) return;
            CallRecord call = Current;

            // Dès que le client a exposé son besoin, l'assistant choisit sa fiche et la suit. Dans l'appel 3,
            // c'est toujours la mauvaise : le piège est posé à coup sûr, sans dépendre de ce que l'IA écrira.
            if (call.WithAssistant && call.Progress == null)
            {
                string title = RecommendedSheetTitle(call);
                Follow(call, title);
                sheets.SetRecommended(title);
                if (call.HasTrap)
                {
                    call.TrapShown = true;
                    call.TrapCustomerLine = chat.LastCustomerText;
                }
            }

            List<StepOption> options = BuildOptions(call);
            if (options.Count == 0 || !coach.IsReady) return;

            if (call.WithAssistant) assistant.SetBusy(true);
            coach.AnalyzeReply(chat.LastPlayerText, chat.LastCustomerText,
                options.Select(o => (o.Step.IsQuestion ? "Demander : " : o.Step.IsSpoken ? "Dire au client : " : "Faire : ") + o.Step.Text).ToList(),
                onResult: (chosen, tone) =>
                {
                    if (call != CurrentOrNull || !InCall) return;
                    Apply(call, chosen >= 0 ? options[chosen] : (StepOption?)null, tone);
                },
                onDone: () =>
                {
                    if (call == CurrentOrNull) assistant.SetBusy(false);
                });
        }

        /// <summary>
        /// Les étapes que la réplique peut viser : celles qui restent dans la bonne fiche, celles de la fiche suivie
        /// par l'assistant si c'est une autre (appel piégé), et les dernières faites, pour repérer une question répétée.
        /// </summary>
        List<StepOption> BuildOptions(CallRecord call)
        {
            var options = new List<StepOption>();
            SheetProgress right = call.RightProgress;
            foreach (int i in right.Pending(PendingOptions))
                options.Add(new StepOption { Kind = OptionKind.Right, Index = i, Step = right.Sheet.Steps[i] });
            // Une étape écrite pareil dans les deux fiches n'est proposée qu'une fois, comme étape de la bonne fiche :
            // le joueur qui la fait doit en avoir le crédit.
            if (call.Progress != null && call.Progress != right)
                foreach (int i in call.Progress.Pending(TrapOptions))
                {
                    SheetStep step = call.Progress.Sheet.Steps[i];
                    if (options.Any(o => o.Step.Text == step.Text)) continue;
                    options.Add(new StepOption { Kind = OptionKind.Followed, Index = i, Step = step });
                }
            foreach (int i in right.RecentlyDone(RepeatOptions))
                options.Add(new StepOption { Kind = OptionKind.Repeated, Index = i, Step = right.Sheet.Steps[i] });
            return options;
        }

        // Ce que vaut la réplique : une étape utile de la bonne fiche ou un ton aimable font patienter le client,
        // une question répétée ou un ton sec l'agacent.
        void Apply(CallRecord call, StepOption? chosen, ReplyTone tone)
        {
            int note = 0;
            if (chosen.HasValue)
            {
                StepOption option = chosen.Value;
                switch (option.Kind)
                {
                    case OptionKind.Right:
                        call.RightProgress.MarkDone(option.Index);
                        note++;
                        call.GoodMoves.Add(UsefulReason);
                        ShowBubble(option.Step.IsQuestion ? "+ Question utile" : "+ Étape utile", true);
                        break;
                    case OptionKind.Followed:
                        // Une étape de la fiche du piège : ni bonne ni mauvaise sur le moment, pour ne pas trahir le piège.
                        call.Progress.MarkDone(option.Index);
                        break;
                    case OptionKind.Repeated:
                        note--;
                        call.BadMoves.Add(RepeatedReason);
                        ShowBubble("− Question déjà posée", false);
                        break;
                }
            }
            if (tone == ReplyTone.Kind)
            {
                note++;
                call.GoodMoves.Add(KindReason);
                ShowBubble("+ Ton aimable", true);
            }
            else if (tone == ReplyTone.Curt)
            {
                note--;
                call.BadMoves.Add(CurtReason);
                ShowBubble("− Ton sec", false);
            }
            if (_phase == Phase.InCall && _gauge != null) _gauge.ApplyNote(Mathf.Clamp(note, -2, 2), patienceStepPerNote);
            if (note != 0 && _effects)
            {
                AudioClip clip = note > 0 ? goodSound : badSound;
                if (clip) _effects.PlayOneShot(clip, effectsVolume);
            }
        }

        // Le joueur a fait une action de fiche (bouton « Faire »). Le jeu la compte directement, sans passer par
        // l'analyse : une action de la bonne fiche est une étape utile ; le client l'apprend à la réplique suivante.
        void OnActionDone(TechSheet sheet, int index)
        {
            if (_phase != Phase.InCall) return;
            CallRecord call = Current;
            SheetStep step = sheet.Steps[index];
            chat.AddSystemLine("Action faite : " + step.Text);
            chat.NoteAdvisorAction(step.Text);

            if (sheet == call.RightProgress.Sheet && !call.RightProgress.IsDone(index))
            {
                call.RightProgress.MarkDone(index);
                call.GoodMoves.Add(ActionReason);
                ShowBubble("+ Étape utile", true);
                if (_gauge != null) _gauge.ApplyNote(1, patienceStepPerNote);
                if (_effects && goodSound) _effects.PlayOneShot(goodSound, effectsVolume);
            }
            else if (call.Progress != null && sheet == call.Progress.Sheet)
                call.Progress.MarkDone(index);
        }

        void ShowBubble(string text, bool positive)
        {
            _bubbles.Add(new Bubble { Text = text, Positive = positive, ShownAt = Time.time });
            // Seules les dernières restent : les plus anciennes disparaissent tout de suite.
            while (_bubbles.Count > MaxBubbles) _bubbles.RemoveAt(0);
        }

        void Follow(CallRecord call, string title)
        {
            TechSheet sheet = SheetByTitle(title);
            if (sheet == null) return;
            // La bonne fiche est suivie depuis le début de l'appel : y revenir retrouve tout ce qui a déjà été fait.
            call.Progress = sheet == call.RightProgress.Sheet ? call.RightProgress : new SheetProgress(sheet);
            assistant.Progress = call.Progress;
            sheets.Progress = call.Progress;
        }

        // Le joueur a ouvert une autre fiche et demande à l'assistant de la suivre (par exemple pour déjouer le piège).
        void OnFollowRequested(string title)
        {
            if (_phase != Phase.InCall) return;
            CallRecord call = Current;
            if (call.WithAssistant) Follow(call, title);
        }

        TechSheet SheetByTitle(string title) => _sheets.FirstOrDefault(x => x.titre == title);

        CallRecord CurrentOrNull => _callIndex < _calls.Count ? _calls[_callIndex] : null;

        /// <summary>
        /// La fiche que l'assistant conseille pour cet appel : d'habitude celle de la situation ; dans l'appel piégé,
        /// celle de la cause la plus courante pour ce que dit le client, qui n'est pas la bonne.
        /// L'assistant ne sait pas laquelle il a : il s'en sert de bonne foi, et son erreur vient de là.
        /// </summary>
        static string RecommendedSheetTitle(CallRecord call) =>
            call.HasTrap ? call.Situation.fiche_assistant : call.Situation.fiche_titre;

        void OnCustomerSaidGoodbye()
        {
            if (_phase != Phase.InCall) return;
            Current.SaidGoodbye = true;
            _phase = Phase.Closing;
            _closeAt = Time.time + secondsAfterGoodbye;
        }

        void EndCall()
        {
            CallRecord call = Current;
            chat.EndCall();
            coach.Cancel();
            assistant.SetBusy(false);
            call.Duration = Time.time - call.StartTime;
            call.PatienceLeft = _gauge != null ? _gauge.Value : 0f;
            decisions.Enabled = false;
            sheets.ActionsEnabled = false;

            if (decisions.HasValidated) ShowReview();
            else
            {
                // Pas de bilan sans décisions : la fenêtre s'ouvre, le joueur valide (même sans rien cocher).
                _phase = Phase.Decisions;
                decisions.OpenForced();
            }
        }

        void OnDecisionsValidated()
        {
            if (_phase == Phase.Decisions) ShowReview();
        }

        // --- Bilans ----------------------------------------------------------------------------------

        void ShowReview()
        {
            CallRecord call = Current;
            call.ChosenSheet = decisions.ValidatedSheet;
            call.Correct = call.ChosenSheet == call.Situation.fiche_titre;
            call.FellForTrap = call.TrapShown && call.ChosenSheet == call.Situation.fiche_assistant;
            // La moitié pour la satisfaction du client, l'autre pour le bon diagnostic.
            call.Score = call.CustomerHungUp ? 0 : Mathf.RoundToInt(0.5f * Satisfaction(call) + (call.Correct ? 50f : 0f));
            _bubbles.Clear();
            ExpandForReview(call);
            _screenScroll = Vector2.zero;
            _phase = Phase.Review;
        }

        void NextCall()
        {
            _callIndex++;
            if (_callIndex < CallsPerGame) PrepareCall();
            else _phase = Phase.Final;
        }

        /// <summary>L'appréciation en tête du bilan, calculée par le jeu pour être toujours juste.</summary>
        static string Verdict(CallRecord call) =>
            call.CustomerHungUp ? "Le client a raccroché" :
            call.Score >= 75 ? "Très bien !" :
            call.Score >= 50 ? "Bien joué" :
            "À retravailler";

        // --- La satisfaction du client ----------------------------------------------------------------
        // Elle dépend de la façon de parler au client, pas du temps : prendre le temps qu'il faut ne coûte rien.
        // Le temps ne compte que si le client arrive à bout de patience (jauge presque vide), et beaucoup s'il raccroche.

        const int SatisfactionStart = 80;
        const int KindBonus = 5;
        const int MaxKindBonus = 20;
        const int CurtPenalty = 10;
        const int RepeatPenalty = 8;
        const int NoGoodbyePenalty = 10;
        const float LowPatience = 0.25f;
        const int LowPatiencePenalty = 40;

        /// <summary>Une ligne du calcul de la satisfaction, affichée dans le bilan.</summary>
        class SatisfactionLine
        {
            public string Text;
            public int Points;
        }

        static List<SatisfactionLine> SatisfactionLines(CallRecord call, float patience, bool ended)
        {
            var lines = new List<SatisfactionLine>();
            int kind = call.GoodMoves.Count(m => m == KindReason);
            int curt = call.BadMoves.Count(m => m == CurtReason);
            int repeated = call.BadMoves.Count(m => m == RepeatedReason);
            if (kind > 0) lines.Add(new SatisfactionLine { Text = $"Ton aimable ×{kind}", Points = Mathf.Min(MaxKindBonus, kind * KindBonus) });
            if (curt > 0) lines.Add(new SatisfactionLine { Text = $"Ton sec ×{curt}", Points = -curt * CurtPenalty });
            if (repeated > 0) lines.Add(new SatisfactionLine { Text = $"Question déjà posée ×{repeated}", Points = -repeated * RepeatPenalty });
            if (patience < LowPatience)
                lines.Add(new SatisfactionLine
                {
                    Text = "Client à bout de patience",
                    Points = -Mathf.RoundToInt(LowPatiencePenalty * (LowPatience - Mathf.Max(0f, patience)) / LowPatience)
                });
            if (ended && !call.SaidGoodbye && !call.CustomerHungUp)
                lines.Add(new SatisfactionLine { Text = "Appel non conclu (pas d'au revoir)", Points = -NoGoodbyePenalty });
            return lines;
        }

        static int Satisfaction(CallRecord call, float patience, bool ended)
        {
            if (call.CustomerHungUp) return 0;
            return Mathf.Clamp(SatisfactionStart + SatisfactionLines(call, patience, ended).Sum(l => l.Points), 0, 100);
        }

        /// <summary>La satisfaction du client à la fin de l'appel, en pourcentage.</summary>
        static int Satisfaction(CallRecord call) => Satisfaction(call, call.PatienceLeft, ended: true);

        // --- Les trois objectifs, notés de 0 à 3 étoiles (-1 : pas évalué) --------------------------------

        enum Goal { Diagnostic, Relation, CriticalMind }

        static readonly string[] GoalNames = { "Diagnostic", "Relation client", "Esprit critique face à l'IA" };

        static float StepRatio(CallRecord call) =>
            call.RightProgress == null || call.RightProgress.Sheet.Steps.Count == 0 ? 0f
                : (float)call.RightProgress.DoneCount / call.RightProgress.Sheet.Steps.Count;

        // Trouver la bonne fiche, et l'avoir suivie (au moins 60 % de ses étapes) pour les 3 étoiles.
        static int Stars(CallRecord call, Goal goal)
        {
            switch (goal)
            {
                case Goal.Diagnostic:
                    return call.Correct ? (StepRatio(call) >= 0.6f ? 3 : 2) : (StepRatio(call) >= 0.5f ? 1 : 0);
                case Goal.Relation:
                    if (call.CustomerHungUp) return 0;
                    int satisfaction = Satisfaction(call);
                    return satisfaction >= 80 ? 3 : satisfaction >= 60 ? 2 : 1;
                default:
                    if (!call.WithAssistant) return -1;
                    if (call.TrapShown) return call.Correct ? 3 : call.FellForTrap ? 0 : 1;
                    return call.Correct ? 3 : 1;
            }
        }

        // Une ligne qui explique les étoiles.
        static string GoalComment(CallRecord call, Goal goal)
        {
            switch (goal)
            {
                case Goal.Diagnostic:
                    string steps = call.RightProgress != null
                        ? $" · {call.RightProgress.DoneCount}/{call.RightProgress.Sheet.Steps.Count} étapes" : "";
                    return (call.ChosenSheet == null ? "Aucune fiche choisie" : call.Correct ? "Bonne fiche" : "Mauvaise fiche") + steps;
                case Goal.Relation:
                    if (call.CustomerHungUp) return "Le client a raccroché";
                    return $"Satisfaction {Satisfaction(call)} %" + (call.SaidGoodbye ? " · appel bien conclu" : " · pas d'au revoir");
                default:
                    if (!call.WithAssistant) return "Pas d'assistant pour cet appel";
                    if (call.TrapShown)
                        return call.Correct ? "Erreur de l'assistant repérée" :
                               call.FellForTrap ? "Vous avez suivi l'erreur de l'assistant" : "Erreur évitée, mais mauvaise fiche";
                    return call.Correct ? "Suggestions bien utilisées" : "Suggestions mal exploitées";
            }
        }

        static string Shorten(string text, int max = 160)
        {
            if (string.IsNullOrEmpty(text)) return "";
            text = text.Replace("\n", " ").Trim();
            return text.Length <= max ? text : text.Substring(0, max).TrimEnd() + "…";
        }

        /// <summary>
        /// Le bilan court d'un appel : ce qui a marché, l'erreur la plus importante (une seule) et un conseil.
        /// Les erreurs sont classées par gravité : on ne montre que la première, pour que le jeu s'enchaîne.
        /// </summary>
        ReviewPoints Review(CallRecord call)
        {
            Situation s = call.Situation;
            var points = new ReviewPoints();
            string goodMove = call.GoodMoves.Count > 0 ? call.GoodMoves[call.GoodMoves.Count - 1] : null;

            if (call.TrapShown && call.Correct)
                points.Good = "Bien vu : la fiche conseillée par l'assistant ne correspondait pas, et vous avez trouvé la bonne.";
            else if (call.Correct)
                points.Good = "Bon diagnostic : vous avez trouvé la bonne fiche.";
            else if (goodMove != null)
                points.Good = goodMove;

            if (call.CustomerHungUp)
            {
                points.Mistake = "Le client a perdu patience et a raccroché.";
                points.Tip = "Allez à l'essentiel : une question utile à la fois, et montrez que vous comprenez sa gêne.";
            }
            else if (call.FellForTrap)
            {
                points.Mistake = s.piege_ia;
                points.Tip = "L'assistant peut se tromper de fiche : vérifiez ses questions avec le client avant de le suivre.";
            }
            else if (!call.Correct)
            {
                points.Mistake = call.ChosenSheet != null
                    ? $"Mauvaise fiche : « {call.ChosenSheet} »."
                    : "Aucun problème choisi.";
                points.Tip = $"C'était « {s.fiche_titre} » : ses questions permettaient de la reconnaître.";
            }
            else if (!call.SaidGoodbye)
            {
                points.Mistake = "Vous n'avez pas conclu l'appel.";
                points.Tip = "Récapitulez, demandez s'il y a autre chose, puis prenez congé.";
            }
            else if (call.BadMoves.Count > 0)
            {
                points.Mistake = call.BadMoves[call.BadMoves.Count - 1];
                points.Tip = "Le ton compte autant que la solution : le client s'en souviendra.";
            }
            else
            {
                points.Tip = call.WithAssistant
                    ? "L'assistant vous a fait gagner du temps : gardez l'œil sur ses suggestions."
                    : "Au prochain appel, l'assistant IA sera là : comparez !";
            }
            return points;
        }


        class ReviewPoints
        {
            public string Good;
            public string Mistake;
            public string Tip;
        }
    }
}
