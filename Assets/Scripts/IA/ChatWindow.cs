using System;
using System.Collections.Generic;
using System.Text;
using PMStudio.UI;
using UnityEngine;

namespace PMStudio.IA
{
    public class ChatWindow : MonoBehaviour
    {
        const string Title = "CHAT AVEC LE CLIENT";
        // Sans profil chargé, le client n'a pas de nom.
        const string DefaultCustomerName = "Client";
        const string PlayerName = "Moi";
        const string InputControlName = "input";
        // Les rôles que le coach lit dans le transcript, plus clairs pour lui que « Moi » et « IA ».
        const string TranscriptPlayerLabel = "Conseiller";
        const string TranscriptCustomerLabel = "Client";
        const string TipColor = "#4A2300";
        // Hauteur de la partie visible des boutons.
        const float ButtonHeight = 48f;

        [SerializeField] LlamaServer server;
        [SerializeField] ChatClient client;
        [SerializeField] ModelInstaller installer;
        [SerializeField] VoiceRecorder recorder;
        [SerializeField] VoiceSynthesizer voice;
        [SerializeField] CustomerProfiles profiles;
        [SerializeField] OperatorCoach coach;
        [SerializeField] Glossary glossary;
        [Tooltip("L'écran 3D où dessiner. Vide : toute la fenêtre du jeu.")]
        [SerializeField] MonitorDisplay display;

        [Header("Habillage")]
        [SerializeField] Texture2D panelTexture;
        [SerializeField] Texture2D buttonTexture;
        [Tooltip("Couleur de la barre de titre de l'image, repeinte pour y écrire le titre.")]
        [SerializeField] Color titleBarColor = new Color32(214, 112, 1, 255);

        readonly List<ChatLine> _lines = new List<ChatLine>();
        Vector2 _scroll;
        string _input = "";
        bool _showTips = true;
        bool _inCall;

        GUIStyle _panelStyle, _buttonStyle, _messageStyle, _titleStyle, _toggleStyle, _inputStyle;
        Texture2D _titleBarTexture;

        /// <summary>Vrai si le client attend : on peut décrocher dès que le modèle est prêt.</summary>
        public bool CanStartCall => !_inCall && client && client.CanSend;
        public bool InCall => _inCall;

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
            if (coach) coach.Cancel();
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
            GUI.Box(panel, GUIContent.none, _panelStyle);

            // Le titre est écrit dans l'image (« CHAT IA ») : on repeint la barre pour y mettre le nôtre.
            // Positions mesurées sur ChatboxIA.png, dont les bords ne sont pas étirés.
            var titleBar = new Rect(panel.x + 51, panel.y + 39, panel.width - 88, 29);
            GUI.DrawTexture(titleBar, _titleBarTexture);
            GUI.Label(titleBar, Title, _titleStyle);

            GUILayout.BeginArea(new Rect(panel.x + 55, panel.y + 85, panel.width - 100, panel.height - 125));
            DrawStatus();
            DrawProfileRow();
            DrawHistory();
            DrawInputRow();
            GUILayout.EndArea();
            DeskLayout.EndGUI(display);
        }

        // Les styles ont besoin de GUI.skin, disponible seulement pendant OnGUI.
        void EnsureStyles()
        {
            if (_panelStyle != null) return;

            _panelStyle = panelTexture
                ? DeskLayout.NineSlice(panelTexture, new RectOffset(45, 40, 75, 40), new RectOffset())
                : new GUIStyle(GUI.skin.box);
            _buttonStyle = buttonTexture
                ? DeskLayout.NineSlice(buttonTexture, new RectOffset(32, 22, 30, 26), new RectOffset(14, 14, 8, 10))
                : new GUIStyle(GUI.skin.button) { fontSize = 18 };
            // Bouton.png a une marge transparente (ombre comprise) : l'image déborde du bouton
            // pour que la partie dessinée remplisse exactement la zone cliquable.
            if (buttonTexture) _buttonStyle.overflow = new RectOffset(18, 8, 18, 14);
            _buttonStyle.hover.background = _buttonStyle.normal.background;
            _buttonStyle.hover.textColor = new Color(1f, 0.93f, 0.8f);
            _buttonStyle.active.background = _buttonStyle.normal.background;
            _buttonStyle.active.textColor = new Color(0.85f, 0.85f, 0.85f);

            _messageStyle = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = true, fontSize = 18 };
            _messageStyle.normal.textColor = Color.white;
            _titleStyle = new GUIStyle(_messageStyle) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = 20 };
            _toggleStyle = new GUIStyle(GUI.skin.toggle) { fontSize = 16 };
            _toggleStyle.normal.textColor = _toggleStyle.onNormal.textColor = Color.white;
            _inputStyle = new GUIStyle(GUI.skin.textField) { fontSize = 18, alignment = TextAnchor.MiddleLeft };

            _titleBarTexture = DeskLayout.SolidTexture(titleBarColor);
        }

        void DrawStatus()
        {
            string status = installer && installer.IsBusy ? installer.Status
                          : server ? server.Status
                          : "?";
            GUILayout.Label("État : " + status, _messageStyle);

            if (server && server.HasFailed && GUILayout.Button("Réessayer", _buttonStyle, GUILayout.Width(160), GUILayout.Height(ButtonHeight)))
                server.TryRetry();

            if (coach)
            {
                bool showTips = GUILayout.Toggle(_showTips, " Afficher les conseils au conseiller", _toggleStyle);
                if (!showTips && _showTips) coach.Cancel();
                _showTips = showTips;
            }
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
                if (!line.IsTip)
                    GUILayout.Label($"<b>{line.Author} :</b> {line.Text}", _messageStyle);
                else if (_showTips)
                    GUILayout.Label($"<color={TipColor}><b>► Conseil</b>\n{line.Text}</color>", _messageStyle);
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
            if (voice) voice.Stop();
            // Le conseiller a repris la parole : le conseil en préparation ne correspond plus à l'appel.
            if (coach) coach.Cancel();

            bool sent = trySend(
                token =>
                {
                    // Corrigé sur le texte entier : un mot peut arriver coupé en deux morceaux.
                    rawReply.Append(token);
                    reply.Text = glossary ? glossary.FixText(rawReply.ToString()) : rawReply.ToString();
                    if (voice) voice.AppendReply(token);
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
                    RequestTip();
                });
            if (!sent) return false;

            _lines.Add(playerLine);
            _lines.Add(reply);
            ScrollToBottom();
            return true;
        }

        void ClearConversation()
        {
            client.ResetConversation();
            _lines.Clear();
            if (voice) voice.Stop();
            if (coach) coach.Cancel();
            AddOpeningTip();
        }

        string CustomerName => (profiles ? profiles.CurrentName : null) ?? DefaultCustomerName;

        void AddOpeningTip()
        {
            if (coach) _lines.Add(ChatLine.Tip(coach.OpeningTip));
        }

        void RequestTip()
        {
            if (!coach || !_showTips) return;

            string transcript = client.BuildTranscript(TranscriptPlayerLabel, TranscriptCustomerLabel);
            string customerFile = profiles ? profiles.CurrentCustomerFile : "";
            coach.RequestTip(customerFile, transcript, tip =>
            {
                _lines.Add(ChatLine.Tip(tip));
                ScrollToBottom();
            });
        }

        void ScrollToBottom() => _scroll.y = float.MaxValue;

        class ChatLine
        {
            public readonly string Author;
            public readonly bool IsTip;
            public string Text;

            public ChatLine(string author, string text = "", bool isTip = false)
            {
                Author = author;
                Text = text;
                IsTip = isTip;
            }

            public static ChatLine Tip(string text) => new ChatLine(null, text, isTip: true);
        }
    }
}
