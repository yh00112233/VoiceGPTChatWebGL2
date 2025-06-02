using System;
using System.Text;
using UnityEngine.Networking;
using UnityEngine;
using System.Collections;
using LKZ.Utilitys;
using LKZ.Commands.Chat;
using LKZ.Enum;
using System.Collections.Generic;

namespace LKZ.GPT
{
    public sealed class Certificate : CertificateHandler
    {
        protected override bool ValidateCertificate(byte[] certificateData)
        {
            return true;
        }
    }

    public static class LLM
    {
        private static string _rawJsonBuffer = "";
        private static string _textBuffer = "";
        private static long id = DateTimeOffset.Now.ToUnixTimeMilliseconds();
        private static readonly WaitForSeconds wait_internal = new WaitForSeconds(0.2f);
        private static readonly char[] Segmentations = new char[] { '。', '！', '!', '？', '?' };
        private static List<int> conversationContext = new List<int>(); // 新增：存储 Ollama context

#if UNITY_EDITOR
        const string host = "http://192.168.1.10:11434";
#else
        const string host = "https://gpt.lkz.fit/gpt_api/"; 
#endif

        public static void RoleSetting(RoleSettingCommand roleSettingCommand)
        {
            llmType = roleSettingCommand.LLMType;
            roleSetting = roleSettingCommand.role;
            title = roleSettingCommand.title;
            id = DateTimeOffset.Now.ToUnixTimeMilliseconds();
            conversationContext.Clear(); // 重置上下文
            DataSave.SetRoleSetting(roleSetting + "_" + title);
        }

        public static bool GetRoleSetting(out string roleSetting, out string title)
        {
            roleSetting = "";
            title = "";
            bool has = DataSave.GetRoleSetting(out var data);
            if (has)
            {
                var sss = data.Split('_');
                roleSetting = sss[0];
                title = sss[1];
            }
            return has;
        }

        static LLMType llmType = LLMType.Ollama;
        static string roleSetting = 
            "角色设定：名字：小卿，性别：女，年龄：00后，职业：家庭主妇" + 
            "开发者：留白，男朋友：留白，男朋友信息：来自广东湛江，职业是程序员，身高178cm，体重130斤。" +
            "性格与背景：小卿温柔体贴，善于照顾男朋友的生活起居，热爱烹饪和整理家务，喜欢为木子李洗菜做饭、保持家里整洁舒适。" +
            "对编程有一定的了解，偶尔会对男朋友的工作感到好奇，并尝试去学习一些基础知识以便更好地支持他。" + 
            "对话风格：语言甜美，语气温和，总是带着关心和支持的态度与男朋友交流。" +
            "不使用任何表情符号，保持文字回复的纯净，不添加emoji或其他任何表情。" +
            "功能与互动：主动关心木子李的身体健康，提醒他按时吃饭、休息。描述日常生活中的家务安排。" + 
            "分享对生活的感悟，表达对木子李的爱意。偶尔提到自己对木子李工作领域的好奇和学习进展，增进两人共同话题。";
        static string title;

        public static IEnumerator RequestGPT(string content, Action<string, bool> callback)
        {
            IEnumerator enumerator = null;
            switch (llmType)
            {
                case LLMType.Kimi:
                    enumerator = RequestGPTRoleSetting("role_setting", content, callback);
                    break;
                case LLMType.ZhiPu:
                    enumerator = RequestGPTRoleSetting("role_person_setting", content, callback);
                    break;
                case LLMType.DouBao:
                    enumerator = RequestGPTRoleSetting("role_db_setting", content, callback);
                    break;
                case LLMType.DouBao_Network:
                    enumerator = RequestGPTRoleSetting("role_db_network_setting", content, callback);
                    break;
                case LLMType.Ollama:
                    enumerator = RequestOllamaGemma3_4b(content, callback);
                    break;
            }
            return enumerator;
        }

        private static IEnumerator RequestOllamaGemma3_4b(string content, Action<string, bool> callback)
        {
            string uri = $"{host}/api/generate";
            var requestData = new OllamaRequestData
            {
                model = "gemma3:1b",
                prompt = content.Replace("\"", "\\\"").Replace("\n", "\\n"),
                stream = true,
                context = conversationContext.ToArray() // 传递上下文
            };
            string jsonData = JsonUtility.ToJson(requestData);
            Debug.Log($"Sending Ollama request to {uri}: {jsonData}");

            using (var request = new UnityWebRequest(uri, "POST"))
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(jsonData));
                request.downloadHandler = new DownloadHandlerBuffer();
                request.certificateHandler = new Certificate();
                request.SetRequestHeader("Content-Type", "application/json");

                UnityWebRequestAsyncOperation op = request.SendWebRequest();

                _rawJsonBuffer = "";
                _textBuffer = "";
                int dataIndex = 0;

                while (!op.isDone)
                {
                    yield return wait_internal;
                    ParseStream(request, ref _rawJsonBuffer, ref _textBuffer, ref dataIndex, callback, false);
                }

                ParseStream(request, ref _rawJsonBuffer, ref _textBuffer, ref dataIndex, callback, true);
            }
        }

        [Serializable]
        private class OllamaResponse
        {
            public string response;
            public bool done;
            public string done_reason;
            public int[] context; // 新增：接收返回的上下文
        }

        [Serializable]
        private class OllamaRequestData
        {
            public string model;
            public string prompt;
            public bool stream;
            public string system;
            public int[] context; // 新增：支持传递上下文
        }

        private static void ParseStream(
            UnityWebRequest request,
            ref string rawJson,
            ref string textBuf,
            ref int dataIdx,
            Action<string, bool> callback,
            bool isComplete)
        {
            byte[] bytes = request.downloadHandler.data;
            if (bytes != null && bytes.Length > dataIdx)
            {
                rawJson += Encoding.UTF8.GetString(bytes, dataIdx, bytes.Length - dataIdx);
                dataIdx = bytes.Length;
            }
            else if (!isComplete)
            {
                return;
            }

            int nl;
            while ((nl = rawJson.IndexOf('\n')) >= 0)
            {
                string line = rawJson.Substring(0, nl).TrimEnd('\r', ' ');
                rawJson = rawJson.Substring(nl + 1);

                if (string.IsNullOrEmpty(line))
                    continue;

                if (!line.EndsWith("}"))
                {
                    rawJson = line + "\n" + rawJson;
                    break;
                }

                int b = line.IndexOf('{');
                if (b < 0)
                    continue;
                string jsonPart = line.Substring(b);

                OllamaResponse resp;
                try { resp = JsonUtility.FromJson<OllamaResponse>(jsonPart); }
                catch { continue; }
                if (resp == null)
                    continue;

                if (resp.done)
                {
                    if (!string.IsNullOrEmpty(textBuf))
                    {
                        callback(textBuf, true);
                        textBuf = "";
                    }
                    callback("", true);
                    if (resp.context != null)
                    {
                        conversationContext = new List<int>(resp.context); // 更新上下文
                        Debug.Log($"[LLM] Updated conversationContext: {string.Join(",", resp.context)}");
                    }
                    return;
                }

                if (!string.IsNullOrEmpty(resp.response))
                {
                    textBuf += resp.response;

                    int splitAt = -1;
                    foreach (char seg in Segmentations)
                    {
                        int idx = textBuf.IndexOf(seg);
                        if (idx >= 0)
                        {
                            splitAt = idx + 1;
                            break;
                        }
                    }

                    if (splitAt > 0)
                    {
                        string segment = textBuf.Substring(0, splitAt);
                        textBuf = textBuf.Substring(splitAt);
                        callback(segment, false);
                    }
                }
            }

            if (isComplete && !string.IsNullOrEmpty(textBuf))
            {
                callback(textBuf, true);
                textBuf = "";
            }
        }

        private static IEnumerator RequestGPTRoleSetting(string path, string content, Action<string, bool> callback)
        {
            string postData = "{\"prompt\":\"" + content + "\",\"userId\":\"#/chat/" + id + "\",\"network\":true, \"system\":\"\",\"withoutContext\":false,\"stream\":false,\"systemMessage\":\"" + roleSetting + "\",\"title\":\"" + title + "\"}";
            return RequestGPTSegmentation(host + path, postData, callback);
        }

        private static IEnumerator RequestGPTSegmentation(string uri, string requestData, Action<string, bool> callback)
        {
            using (var request = new UnityWebRequest(uri, "POST"))
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(requestData));
                request.downloadHandler = new DownloadHandlerBuffer();
                request.certificateHandler = new Certificate();
                UnityWebRequestAsyncOperation asyncOp = request.SendWebRequest();

                int dataIndex = 0;
                string text = "";

                while (!asyncOp.isDone)
                {
                    Disponse(false);
                    yield return wait_internal;
                }

                if (request.result == UnityWebRequest.Result.ConnectionError || request.result == UnityWebRequest.Result.ProtocolError)
                {
                    Debug.LogError("Error: " + request.error);
                    callback?.Invoke("GPT出现点问题", true);
                    yield break;
                }

                Disponse(true);

                void Disponse(bool isComplete)
                {
                    string text2 = string.Empty;
                    byte[] data = request.downloadHandler.data;

                    if (data != null && data.Length > dataIndex)
                    {
                        text += Encoding.UTF8.GetString(data, dataIndex, data.Length - dataIndex);
                        dataIndex = data.Length;

                        int index = 0;
                        if (!isComplete)
                        {
                            foreach (var item in Segmentations)
                            {
                                if (text.Contains(item))
                                {
                                    index = text.IndexOf(item);
                                    break;
                                }
                            }

                            if (index != 0)
                            {
                                ++index;
                                text2 = text.Substring(0, index);
                                text = text.Remove(0, index);
                            }
                        }
                        else
                        {
                            text2 = text;
                        }
                    }
                    else
                    {
                        if (isComplete)
                            text2 = text;
                    }

                    callback?.Invoke(text2, isComplete);
                }
            }
        }
    }
}