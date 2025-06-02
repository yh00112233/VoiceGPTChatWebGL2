using LKZ.Utilitys;
using System;
using System.Collections;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace LKZ.VoiceSynthesis
{
    public static class VoiceTTS
    {
        public const string ErrorMess = "语音合成出错了";
        private const string TTS_URL = "http://192.168.1.10:9880";
        private const int MAX_RETRIES = 3;
        private const float RETRY_DELAY = 2f;
        static int voiceID;
        public static int VoiceID
        {
            get => voiceID;
            set
            {
                voiceID = value;
                DataSave.SetVoiceID(voiceID);
            }
        }

        static VoiceTTS()
        {
            voiceID = DataSave.GetVoiceID();
        }

        public static IEnumerator Synthesis(string content, Action<object> callback)
        {
            // 构造 payload 对象
            var payload = new TtsPayload
            {
                prompt_text = "钟离先生不在这儿，多少有些可惜，他是位相当懂行的观众，又欣赏得来辛焱的演出...",
                text = content
            };

            // 自动转 JSON，并且会帮你处理所有引号、换行等转义
            string jsonPayload = JsonUtility.ToJson(payload);
            Debug.Log($"[VoiceTTS] JSON payload: {jsonPayload}");

            // 发请求
            object ttsResult = null;
            yield return SendTTSRequest(jsonPayload, result => ttsResult = result);

            // 返回结果
            callback?.Invoke(ttsResult);
        }


        private static IEnumerator SendTTSRequest(string jsonPayload, Action<object> resultCallback)
        {
            int retryCount = 0;
            while (retryCount < MAX_RETRIES)
            {
                using (var request = new UnityWebRequest(TTS_URL, "POST"))
                {
                    var bodyRaw = Encoding.UTF8.GetBytes(jsonPayload);
                    request.uploadHandler = new UploadHandlerRaw(bodyRaw);
                    request.downloadHandler = new DownloadHandlerBuffer();
                    request.SetRequestHeader("Content-Type", "application/json");
                    request.timeout = 60;

                    Debug.Log($"[VoiceTTS] Sending TTS request (Attempt {retryCount + 1}): {jsonPayload}");
                    yield return request.SendWebRequest();

                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        var data = request.downloadHandler.data;
                        if (data == null || data.Length == 0)
                        {
                            Debug.LogError($"[VoiceTTS] Empty response, code={request.responseCode}");
                            retryCount++;
                        }
                        else
                        {
                            Debug.Log($"[VoiceTTS] Received audio data: {data.Length} bytes");
                            resultCallback(data);
                            yield break;
                        }
                    }
                    else
                    {
                        Debug.LogError($"[VoiceTTS] Error: {request.error}, code={request.responseCode}, body={request.downloadHandler.text}");
                        retryCount++;
                    }

                    if (retryCount < MAX_RETRIES)
                    {
                        Debug.Log($"[VoiceTTS] Retrying in {RETRY_DELAY}s...");
                        yield return new WaitForSeconds(RETRY_DELAY);
                    }
                }
            }

            // 多次失败后返回错误
            resultCallback(ErrorMess);
        }

        [Serializable]
        class TtsPayload
        {
            public string refer_wav_path = "cute_voice.wav";
            public string prompt_text;
            public string prompt_language = "zh";
            public string text;
            public string text_language = "auto";
            public int top_k = 15;
            public double top_p = 1.0;
            public double temperature = 1.0;
            public string cut_punc = "";
            public double speed = 1.0;
            public int sample_steps = 32;
            public bool if_sr = false;
        }
        public static AudioClip ConvertToAudioClip(byte[] audioData, string clipName)
        {
            if (audioData == null || audioData.Length < 44)   // 44 = WAV 头部最小长度
            {
                Debug.LogError("TTS 返回的音频数据为空或不足一个 WAV 头");
                return null;
            }

            try
            {
                var clip = WavUtility.ToAudioClip(audioData, clipName);
                if (clip == null || clip.samples == 0)
                {
                    Debug.LogError("解析得到的 AudioClip 样本数为 0");
                    if (clip != null) UnityEngine.Object.Destroy(clip);
                    return null;
                }
                return clip;
            }
            catch (Exception e)
            {
                Debug.LogError($"ConvertToAudioClip 失败: {e}");
                return null;
            }
        }
        private static string ToUnicodeEscape(string input)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in input)
            {
                if (c > 127)
                {
                    sb.Append($"\\u{(int)c:X4}");
                }
                else
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }
    }
}