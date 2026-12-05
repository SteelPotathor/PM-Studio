using System.Collections.Generic;
using UnityEngine;

namespace PMStudio.IA
{
    public class ChatWindow : MonoBehaviour
    {
        const int WindowId = 0;
        const string Title = "Chat avec l'IA";
        const string AssistantName = "IA";
        const string InputControlName = "input";

        [SerializeField] LlamaServer server;
        [SerializeField] ChatClient client;
        [SerializeField] ModelInstaller installer;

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
                SendUserMessage();

            if (GUILayout.Button("Reset", GUILayout.Width(60)))
                ClearConversation();
            GUI.enabled = true;

            GUILayout.EndHorizontal();
        }

        static bool IsEnterKeyDown()
        {
            Event e = Event.current;
            return e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter);
        }

        void SendUserMessage()
        {
            string text = _input.Trim();
            var reply = new ChatLine(AssistantName);

            bool sent = client.TrySend(text,
                onToken: token =>
                {
                    reply.Text += token;
                    ScrollToBottom();
                },
                onDone: error =>
                {
                    if (error != null) reply.Text += $"\n<color=red>[Erreur : {error}]</color>";
                });
            if (!sent) return;

            _input = "";
            _lines.Add(new ChatLine("Moi", text));
            _lines.Add(reply);
            ScrollToBottom();
        }

        void ClearConversation()
        {
            client.ResetConversation();
            _lines.Clear();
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
