using System;
using System.Collections.Generic;
using UnityEngine;

namespace PMStudio.IA
{
    public class ChatWindow : MonoBehaviour
    {
        const int WindowId = 0;
        const string Title = "Chat avec l'IA";
        const string AssistantName = "IA";
        const string PlayerName = "Moi";
        const string InputControlName = "input";

        [SerializeField] LlamaServer server;
        [SerializeField] ChatClient client;
        [SerializeField] ModelInstaller installer;
        [SerializeField] VoiceRecorder recorder;
        [SerializeField] VoiceSynthesizer voice;

        readonly List<ChatLine> _lines = new List<ChatLine>();
        Rect _windowRect = new Rect(20, 20, 460, 520);
        Vector2 _scroll;
        string _input = "";
        GUIStyle _messageStyle;

        void OnGUI() => _windowRect = GUI.Window(WindowId, _windowRect, DrawWindow, Title);

        void DrawWindow(int id)
        {
            _messageStyle ??= new GUIStyle(GUI.skin.label) { wordWrap = true, richText = true };

            DrawStatus();
            DrawHistory();
            DrawInputRow();

            GUI.DragWindow(new Rect(0, 0, 10000, 20));
        }

        void DrawStatus()
        {
            string status = installer && installer.IsBusy ? installer.Status
                          : server ? server.Status
                          : "?";
            GUILayout.Label("État : " + status, _messageStyle);

            if (server && server.HasFailed && GUILayout.Button("Réessayer"))
                server.TryRetry();
        }

        void DrawHistory()
        {
            _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.ExpandHeight(true));
            foreach (var line in _lines)
                GUILayout.Label($"<b>{line.Author} :</b> {line.Text}", _messageStyle);
            GUILayout.EndScrollView();
        }

        void DrawInputRow()
        {
            bool canSend = client && client.CanSend;

            // Lu avant le TextField, qui consomme l'événement de la touche Entrée.
            bool enterPressed = IsEnterKeyDown() && GUI.GetNameOfFocusedControl() == InputControlName;

            GUILayout.BeginHorizontal();

            GUI.SetNextControlName(InputControlName);
            _input = GUILayout.TextField(_input, GUILayout.ExpandWidth(true));

            GUI.enabled = canSend;
            bool sendClicked = GUILayout.Button("Envoyer", GUILayout.Width(80));
            if ((sendClicked || enterPressed) && canSend && !string.IsNullOrWhiteSpace(_input))
                SendTextMessage();

            if (server && server.SupportsAudio && recorder && recorder.IsMicrophoneAvailable)
                DrawPushToTalkButton(canSend);

            if (GUILayout.Button("Reset", GUILayout.Width(60)))
                ClearConversation();
            GUI.enabled = true;

            GUILayout.EndHorizontal();
        }

        // Bouton maison : un bouton IMGUI ne signale que le clic, pas l'appui puis le relâchement.
        void DrawPushToTalkButton(bool canSend)
        {
            var label = new GUIContent(recorder.IsRecording
                ? $"● {recorder.RecordedSeconds:0.0} / {recorder.MaxSeconds} s"
                : "Parler (maintenir)");
            Rect rect = GUILayoutUtility.GetRect(label, GUI.skin.button, GUILayout.Width(130));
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
                    GUI.skin.button.Draw(rect, label, controlId, recorder.IsRecording);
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
            var reply = new ChatLine(AssistantName);
            if (voice) voice.Stop();

            bool sent = trySend(
                token =>
                {
                    reply.Text += token;
                    if (voice) voice.AppendReply(token);
                    ScrollToBottom();
                },
                error =>
                {
                    if (error != null) reply.Text += $"\n<color=red>[Erreur : {error}]</color>";
                    else if (voice) voice.FinishReply();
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
        }

        void ScrollToBottom() => _scroll.y = float.MaxValue;

        class ChatLine
        {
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
