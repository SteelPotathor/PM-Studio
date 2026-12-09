using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using PMStudio.UI;
using UnityEngine;

namespace PMStudio.IA
{
    public class ChatWindow : MonoBehaviour
    {
        public const string DefaultTitle = "CHAT AVEC LE CLIENT";
        // Sans profil chargé, le client n'a pas de nom.
        const string DefaultCustomerName = "Client";
        const string PlayerName = "Moi";
        const string InputControlName = "input";
        // Les rôles lus dans le transcript par l'assistant et le juge, plus clairs que « Moi » et le nom du client.
        const string TranscriptPlayerLabel = "Conseiller";
        const string TranscriptCustomerLabel = "Client";
        // Le client écrit ce marqueur à la fin de sa dernière réplique, quand il dit au revoir (voir CustomerProfiles).
        const string EndMarker = "[FIN]";
        // Si le modèle oublie le marqueur, l'appel se termine aussi quand le client dit « au revoir »
        // juste après que le conseiller a pris congé : un « au revoir » isolé ne coupe pas un appel en cours.
        const string GoodbyeWords = "au revoir";
        static readonly string[] PlayerClosingWords =
            { "au revoir", "bonne journée", "bonne soirée", "bonne fin de journée", "à bientôt", "bonne continuation" };
        // Hauteur de la partie visible des boutons.
        const float ButtonHeight = 48f;

        [SerializeField] LlamaServer server;
        [SerializeField] ChatClient client;
        [SerializeField] ModelInstaller installer;
        [SerializeField] VoiceRecorder recorder;
        [SerializeField] VoiceSynthesizer voice;
        [SerializeField] CustomerProfiles profiles;
        [SerializeField] Glossary glossary;
        [Tooltip("L'écran 3D où dessiner. Vide : toute la fenêtre du jeu.")]
        [SerializeField] MonitorDisplay display;
        [Tooltip("Coché : affiche dans l'éditeur le choix du client à la main, pour les tests. Jamais dans le jeu compilé.")]
        [SerializeField] bool showTestControls;

        [Header("Habillage")]
        [SerializeField] Texture2D panelTexture;
        [SerializeField] Texture2D buttonTexture;
        [Tooltip("Couleur de la barre de titre de l'image, repeinte pour y écrire le titre.")]
        [SerializeField] Color titleBarColor = new Color32(214, 112, 1, 255);

        readonly List<ChatLine> _lines = new List<ChatLine>();
        Vector2 _scroll;
        string _input = "";
        bool _inCall;

        GUIStyle _panelStyle, _buttonStyle, _messageStyle, _titleStyle, _inputStyle;
        Texture2D _titleBarTexture;

        /// <summary>Le client a fini de répondre (le texte est complet).</summary>
        public event Action CustomerReplied;
        /// <summary>Le client a dit au revoir : l'appel peut se terminer.</summary>
        public event Action CustomerSaidGoodbye;

        /// <summary>Le titre de la fenêtre : le déroulé de partie y écrit le numéro de l'appel.</summary>
        public string Title { get; set; } = DefaultTitle;

        /// <summary>Vrai si le client attend : on peut décrocher dès que le modèle est prêt.</summary>
        public bool CanStartCall => !_inCall && client && client.CanSend;
        public bool InCall => _inCall;
        /// <summary>Vrai pendant que le client écrit sa réponse (ou que la voix du joueur est transcrite).</summary>
        public bool IsCustomerSpeaking => client && client.IsBusy;

        /// <summary>La dernière réplique du conseiller (texte tapé, ou transcription de sa voix).</summary>
        public string LastPlayerText { get; private set; } = "";
        /// <summary>La dernière réplique du client, sans le marqueur de fin.</summary>
        public string LastCustomerText { get; private set; } = "";

        /// <summary>L'appel jusqu'ici, une réplique par ligne, comme un témoin l'aurait entendu.</summary>
        public string Transcript => client
            ? client.BuildTranscript(TranscriptPlayerLabel, TranscriptCustomerLabel).Replace(EndMarker, "")
            : "";

        /// <summary>Décroche : une nouvelle conversation commence avec le client en cours.</summary>
        public void StartCall()
        {
            ClearConversation();
            _inCall = true;
        }

        /// <summary>Raccroche : la conversation reste affichée jusqu'au prochain appel.</summary>
        public void EndCall()
        {
            _inCall = false;
            if (voice) voice.Stop();
        }

        /// <summary>Une action faite par le conseiller (bouton « Faire ») : le client l'apprend avec la réplique suivante.</summary>
        public void NoteAdvisorAction(string action)
        {
            if (client) client.AddAdvisorAction(action);
        }

        /// <summary>Une ligne en italique dans le chat, qui ne vient de personne (« Le client a raccroché »).</summary>
        public void AddSystemLine(string text)
        {
            _lines.Add(new ChatLine(null, text));
            ScrollToBottom();
        }

        void OnDestroy()
        {
            if (_titleBarTexture) Destroy(_titleBarTexture);
        }

        void OnGUI()
        {
            DeskLayout.BeginGUI(display);
            EnsureStyles();

            Rect panel = DeskLayout.ChatRect;
            DeskLayout.DrawWindow(panel, Title, _panelStyle, _titleBarTexture, _titleStyle);

            GUILayout.BeginArea(DeskLayout.ContentArea(panel));
            DrawStatus();
            if (ShowTestControls) DrawProfileRow();
            DrawHistory();
            DrawInputRow();
            GUILayout.EndArea();
            DeskLayout.EndGUI(display);
        }

        bool ShowTestControls => showTestControls && Application.isEditor;

        // Les styles ont besoin de GUI.skin, disponible seulement pendant OnGUI.
        void EnsureStyles()
        {
            if (_panelStyle != null) return;

            _panelStyle = DeskLayout.PanelStyle(panelTexture);
            _buttonStyle = DeskLayout.ButtonStyle(buttonTexture);
            _messageStyle = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = true, fontSize = 18 };
            _messageStyle.normal.textColor = Color.white;
            _titleStyle = new GUIStyle(_messageStyle) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = 20 };
            _inputStyle = new GUIStyle(GUI.skin.textField) { fontSize = 18, alignment = TextAnchor.MiddleLeft };

            _titleBarTexture = DeskLayout.SolidTexture(titleBarColor);
        }

        // L'état du modèle n'intéresse le joueur que tant qu'il n'est pas prêt (téléchargement, chargement, erreur).
        void DrawStatus()
        {
            bool ready = server && server.IsReady && !(installer && installer.IsBusy);
            if (ready && !ShowTestControls) return;

            string status = installer && installer.IsBusy ? installer.Status
                          : server ? server.Status
                          : "?";
            GUILayout.Label("État : " + status, _messageStyle);

            if (server && server.HasFailed && GUILayout.Button("Réessayer", _buttonStyle, GUILayout.Width(160), GUILayout.Height(ButtonHeight)))
                server.TryRetry();
        }

        // Choix du prochain client à la main, pour les tests : seulement entre deux appels.
        void DrawProfileRow()
        {
            if (!profiles || profiles.Count == 0) return;

            GUILayout.Label("Client : " + profiles.CurrentSummary, _messageStyle);
            if (_inCall) return;

            GUILayout.BeginHorizontal();
            // Changer de consigne pendant une réponse mélangerait les deux conversations.
            GUI.enabled = !(client && client.IsBusy);
            if (GUILayout.Button("◀ Précédent", _buttonStyle, GUILayout.Height(ButtonHeight))) ChangeProfile(profiles.SelectPrevious);
            if (GUILayout.Button("Au hasard", _buttonStyle, GUILayout.Height(ButtonHeight))) ChangeProfile(profiles.SelectRandom);
            if (GUILayout.Button("Suivant ▶", _buttonStyle, GUILayout.Height(ButtonHeight))) ChangeProfile(profiles.SelectNext);
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }

        void ChangeProfile(Action select)
        {
            select();
            ClearConversation();
        }

        void DrawHistory()
        {
            _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.ExpandHeight(true));
            if (!_inCall && _lines.Count == 0)
                GUILayout.Label("<i>Aucun appel en cours. Décrochez pour répondre au client.</i>", _messageStyle);
            foreach (var line in _lines)
            {
                if (line.Author == null)
                    GUILayout.Label($"<i>{line.Text}</i>", _messageStyle);
                else
                    GUILayout.Label($"<b>{line.Author} :</b> {line.Text}", _messageStyle);
            }
            GUILayout.EndScrollView();
        }

        void DrawInputRow()
        {
            bool canSend = _inCall && client && client.CanSend;

            // Lu avant le TextField, qui consomme l'événement de la touche Entrée.
            bool enterPressed = IsEnterKeyDown() && GUI.GetNameOfFocusedControl() == InputControlName;

            GUILayout.BeginHorizontal();

            GUI.SetNextControlName(InputControlName);
            _input = GUILayout.TextField(_input, _inputStyle, GUILayout.ExpandWidth(true), GUILayout.Height(ButtonHeight));

            GUI.enabled = canSend;
            bool sendClicked = GUILayout.Button("Envoyer", _buttonStyle, GUILayout.Width(130), GUILayout.Height(ButtonHeight));
            if ((sendClicked || enterPressed) && canSend && !string.IsNullOrWhiteSpace(_input))
                SendTextMessage();

            if (server && server.SupportsAudio && recorder && recorder.IsMicrophoneAvailable)
                DrawPushToTalkButton(canSend);
            GUI.enabled = true;

            GUILayout.EndHorizontal();
        }

        // Bouton maison : un bouton IMGUI ne signale que le clic, pas l'appui puis le relâchement.
        void DrawPushToTalkButton(bool canSend)
        {
            var label = new GUIContent(recorder.IsRecording
                ? $"● {recorder.RecordedSeconds:0.0} / {recorder.MaxSeconds} s"
                : "Parler (maintenir)");
            Rect rect = GUILayoutUtility.GetRect(label, _buttonStyle, GUILayout.Width(220), GUILayout.Height(ButtonHeight));
            int controlId = GUIUtility.GetControlID(FocusType.Passive);
            Event e = Event.current;

            switch (e.GetTypeForControl(controlId))
            {
                case EventType.MouseDown:
                    if (canSend && rect.Contains(e.mousePosition) && recorder.TryStartRecording())
                    {
                        // Sinon le micro enregistrerait l'IA en train de parler.
                        if (voice) voice.Stop();
                        GUIUtility.hotControl = controlId;
                        e.Use();
                    }
                    break;

                case EventType.MouseUp:
                    if (GUIUtility.hotControl == controlId)
                    {
                        GUIUtility.hotControl = 0;
                        e.Use();
                        SendVoiceMessage();
                    }
                    break;

                case EventType.Repaint:
                    _buttonStyle.Draw(rect, label, controlId, recorder.IsRecording);
                    break;
            }
        }

        static bool IsEnterKeyDown()
        {
            Event e = Event.current;
            return e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter);
        }

        void SendTextMessage()
        {
            string text = _input.Trim();
            if (TrySendAndShow(text, (onToken, onDone) => client.TrySend(text, onToken, onDone)))
                _input = "";
        }

        void SendVoiceMessage()
        {
            // Un enregistrement trop court (clic accidentel) est ignoré.
            if (!recorder.TryStopRecording(out byte[] wav, out float seconds)) return;

            string voiceLabel = $"<i>[Message vocal, {seconds:0.0} s]</i>";
            var playerLine = new ChatLine(PlayerName, client.TranscribesVoice
                ? $"<i>Transcription du message vocal ({seconds:0.0} s)...</i>"
                : voiceLabel);
            bool transcribed = false;
            TrySendAndShow(playerLine,
                (onToken, onDone) => client.TrySendVoice(wav,
                    onTranscript: transcript =>
                    {
                        transcribed = true;
                        playerLine.Text = transcript;
                    },
                    onToken,
                    onDone: error =>
                    {
                        if (!transcribed) playerLine.Text = voiceLabel;
                        onDone(error);
                    }));
        }

        bool TrySendAndShow(string playerText, Func<Action<string>, Action<string>, bool> trySend) =>
            TrySendAndShow(new ChatLine(PlayerName, playerText), trySend);

        bool TrySendAndShow(ChatLine playerLine, Func<Action<string>, Action<string>, bool> trySend)
        {
            var reply = new ChatLine(CustomerName);
            var rawReply = new StringBuilder();
            // Longueur du texte déjà donné à la voix : le marqueur de fin ne doit jamais être lu à voix haute.
            int spoken = 0;
            if (voice) voice.Stop();

            bool sent = trySend(
                token =>
                {
                    // Corrigé sur le texte entier : un mot (ou le marqueur) peut arriver coupé en deux morceaux.
                    rawReply.Append(token);
                    string visible = WithoutEndMarker(rawReply.ToString());
                    reply.Text = glossary ? glossary.FixText(visible) : visible;
                    if (voice && visible.Length > spoken)
                    {
                        voice.AppendReply(visible.Substring(spoken));
                        spoken = visible.Length;
                    }
                    ScrollToBottom();
                },
                error =>
                {
                    if (error != null)
                    {
                        reply.Text += $"\n<color=red>[Erreur : {error}]</color>";
                        return;
                    }
                    if (voice) voice.FinishReply();

                    string full = rawReply.ToString();
                    LastPlayerText = playerLine.Text ?? "";
                    LastCustomerText = WithoutEndMarker(full).Trim();
                    bool playerClosed = PlayerClosingWords.Any(w => playerLine.Text.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0);
                    bool goodbye = full.IndexOf(EndMarker, StringComparison.OrdinalIgnoreCase) >= 0
                                || (playerClosed && full.IndexOf(GoodbyeWords, StringComparison.OrdinalIgnoreCase) >= 0);
                    if (CustomerReplied != null) CustomerReplied();
                    if (goodbye && _inCall && CustomerSaidGoodbye != null) CustomerSaidGoodbye();
                });
            if (!sent) return false;

            _lines.Add(playerLine);
            _lines.Add(reply);
            ScrollToBottom();
            return true;
        }

        /// <summary>
        /// Le texte sans le marqueur de fin, ni le début de marqueur qui arrive peut-être (« [F »),
        /// gardé de côté jusqu'au morceau suivant.
        /// </summary>
        static string WithoutEndMarker(string text)
        {
            int index;
            while ((index = text.IndexOf(EndMarker, StringComparison.OrdinalIgnoreCase)) >= 0)
                text = text.Remove(index, EndMarker.Length);

            for (int length = Math.Min(EndMarker.Length - 1, text.Length); length > 0; length--)
            {
                if (string.Compare(text, text.Length - length, EndMarker, 0, length, StringComparison.OrdinalIgnoreCase) == 0)
                    return text.Substring(0, text.Length - length);
            }
            return text;
        }

        void ClearConversation()
        {
            client.ResetConversation();
            _lines.Clear();
            if (voice) voice.Stop();
        }

        string CustomerName => (profiles ? profiles.CurrentName : null) ?? DefaultCustomerName;

        void ScrollToBottom() => _scroll.y = float.MaxValue;

        class ChatLine
        {
            /// <summary>Null pour une ligne du jeu, qui ne vient ni du joueur ni du client.</summary>
            public readonly string Author;
            public string Text;

            public ChatLine(string author, string text = "")
            {
                Author = author;
                Text = text;
            }
        }
    }
}
