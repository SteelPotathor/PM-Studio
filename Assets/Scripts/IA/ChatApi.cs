using System;
using System.Globalization;
using System.Text;
using UnityEngine.Networking;

namespace PMStudio.IA
{
    static class ChatApi
    {
        public static UnityWebRequest CreatePost(string url, ChatRequest body, DownloadHandler downloadHandler)
        {
            byte[] json = Encoding.UTF8.GetBytes(body.ToJson());
            var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(json),
                downloadHandler = downloadHandler
            };
            request.SetRequestHeader("Content-Type", "application/json");
            return request;
        }
    }

    // Écrit à la main : JsonUtility ne sait pas produire un champ "content" qui est
    // tantôt un texte, tantôt une liste de morceaux (pour l'audio).
    class ChatMessage
    {
        readonly string _role;
        readonly string _text;
        readonly string _wavBase64;

        ChatMessage(string role, string text, string wavBase64)
        {
            _role = role;
            _text = text;
            _wavBase64 = wavBase64;
        }

        public string Role => _role;
        /// <summary>Le texte du message ; pour un message vocal, la consigne qui l'accompagne (souvent null).</summary>
        public string Text => _text;
        public bool IsVoice => _wavBase64 != null;

        public static ChatMessage FromText(string role, string text) => new ChatMessage(role, text, null);

        /// <param name="instruction">Consigne écrite envoyée avec l'audio, ou null.</param>
        public static ChatMessage FromWav(string role, byte[] wav, string instruction = null) =>
            new ChatMessage(role, instruction, Convert.ToBase64String(wav));

        public void WriteJson(StringBuilder json)
        {
            json.Append("{\"role\":");
            Json.AppendString(json, _role);
            json.Append(",\"content\":");

            if (_wavBase64 == null)
            {
                Json.AppendString(json, _text);
            }
            else
            {
                json.Append("[{\"type\":\"input_audio\",\"input_audio\":{\"format\":\"wav\",\"data\":");
                Json.AppendString(json, _wavBase64);
                json.Append("}}");
                if (!string.IsNullOrEmpty(_text))
                {
                    json.Append(",{\"type\":\"text\",\"text\":");
                    Json.AppendString(json, _text);
                    json.Append('}');
                }
                json.Append(']');
            }

            json.Append('}');
        }
    }

    class ChatRequest
    {
        public ChatMessage[] Messages;
        public bool Stream;
        public float Temperature;
        public int MaxTokens;

        public string ToJson()
        {
            var json = new StringBuilder("{\"messages\":[");
            for (int i = 0; i < Messages.Length; i++)
            {
                if (i > 0) json.Append(',');
                Messages[i].WriteJson(json);
            }

            json.Append("],\"stream\":").Append(Stream ? "true" : "false");
            json.Append(",\"temperature\":").Append(Temperature.ToString(CultureInfo.InvariantCulture));
            json.Append(",\"max_tokens\":").Append(MaxTokens.ToString(CultureInfo.InvariantCulture));
            json.Append('}');
            return json.ToString();
        }
    }

    static class Json
    {
        public static void AppendString(StringBuilder json, string value)
        {
            json.Append('"');
            foreach (char c in value ?? "")
            {
                switch (c)
                {
                    case '"': json.Append("\\\""); break;
                    case '\\': json.Append("\\\\"); break;
                    case '\n': json.Append("\\n"); break;
                    case '\r': json.Append("\\r"); break;
                    case '\t': json.Append("\\t"); break;
                    default:
                        if (c < ' ') json.Append("\\u").Append(((int)c).ToString("x4"));
                        else json.Append(c);
                        break;
                }
            }
            json.Append('"');
        }
    }

    [Serializable]
    class ChatChunk
    {
        public ChatChoice[] choices;

        public string FirstContent => choices != null && choices.Length > 0 ? choices[0].delta?.content : null;
    }

    [Serializable]
    class ChatChoice
    {
        public ChatDelta delta;
    }

    [Serializable]
    class ChatDelta
    {
        public string content;
    }

    [Serializable]
    class ChatCompletion
    {
        public ChatCompletionChoice[] choices;

        public string FirstContent => choices != null && choices.Length > 0 ? choices[0].message?.content : null;
    }

    [Serializable]
    class ChatCompletionChoice
    {
        public ChatDelta message;
    }

    [Serializable]
    class ServerProps
    {
        public ServerModalities modalities;
    }

    [Serializable]
    class ServerModalities
    {
        public bool audio;
        public bool vision;
    }
}
