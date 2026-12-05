using System;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace PMStudio.IA
{
    static class ChatApi
    {
        public static UnityWebRequest CreatePost(string url, ChatRequest body, DownloadHandler downloadHandler)
        {
            byte[] json = Encoding.UTF8.GetBytes(JsonUtility.ToJson(body));
            var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(json),
                downloadHandler = downloadHandler
            };
            request.SetRequestHeader("Content-Type", "application/json");
            return request;
        }
    }

    [Serializable]
    class ChatMessage
    {
        public string role;
        public string content;

        public ChatMessage(string role, string content)
        {
            this.role = role;
            this.content = content;
        }
    }

    [Serializable]
    class ChatRequest
    {
        public ChatMessage[] messages;
        public bool stream;
        public float temperature;
        public int max_tokens;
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
}
