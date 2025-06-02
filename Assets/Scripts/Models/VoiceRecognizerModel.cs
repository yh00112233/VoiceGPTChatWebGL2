using AOT;
using LKZ.Commands.Chat;
using LKZ.Commands.Mode;
using LKZ.Commands.Voice;
using LKZ.DependencyInject;
using LKZ.TypeEventSystem;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO.Compression;
using System.IO;
using System.Linq;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Text;
using Unity.Collections;
using UnityEngine;
using System.Threading.Tasks;

namespace LKZ.Voice
{
    public sealed class VoiceRecognizerModel
    {
        const string url = "ws://192.168.1.10:8765";


        [Inject]
        private MonoBehaviour _mono { get; set; }

        [Inject]
        private ISendCommand SendCommand { get; set; }

        [Inject]
        private IRegisterCommand RegisterCommand { get; set; }


        private VoiceRecognitionResultCommand voiceRecognitionResult = new VoiceRecognitionResultCommand();

        VoiceRecognizerBase voiceRecognizer;
        public void Initialized()
        {


            RegisterCommand.Register<SettingVoiceRecognitionCommand>(SettingVoiceRecognitionCommandCallback);
            RegisterCommand.Register<SwitchShuZiRenModeCommand>(SwitchShuZiRenModeCommandCallback);


#if !UNITY_EDITOR && UNITY_WEBGL
            voiceRecognizer = new VoiceRecognizerWebGL();
#else
            voiceRecognizer = new VoiceRecognizerNoWebGL();
#endif
            voiceRecognizer.Initialized(this._mono, url, this.DisponseRecognition);
        }

        private void SwitchShuZiRenModeCommandCallback(SwitchShuZiRenModeCommand command)
        { 
            voiceRecognizer.SetIsRecogition(command.modeType == Enum.ShuZiRenModeType.Chat);
        }

        /// <summary>
        ///         ʶ      ص 
        /// </summary>
        /// <param name="obj"></param>
        private void SettingVoiceRecognitionCommandCallback(SettingVoiceRecognitionCommand obj)
        {
            Debug.Log("[ASR]  յ SettingVoiceRecognitionCommand  IsStartVoiceRecognition=" + obj.IsStartVoiceRecognition);
            voiceRecognizer.SetIsRecogition(obj.IsStartVoiceRecognition);
        }

        /// <summary>
        ///     ʶ    
        /// </summary>
        /// <param name="count"></param>
        private void DisponseRecognition(string json)
        {
            Debug.Log("[ASR] Received raw message: " + json);
            try
            {
                var result = JsonUtility.FromJson<VoiceRecognitionResultCommand>(json);
                Debug.Log($"[ASR] Parsed text: '{result.text}', IsComplete: {result.IsComplete}");
                voiceRecognitionResult.text = result.text;
                voiceRecognitionResult.IsComplete = result.IsComplete;
                if (!string.IsNullOrEmpty(result.text))
                {
                    SendCommand.Send(voiceRecognitionResult);
                    Debug.Log("[ASR] Sent VoiceRecognitionResultCommand: text=" + result.text + ", IsComplete=" + result.IsComplete);
                }
                else
                {
                    Debug.LogWarning("[ASR] Empty text in recognition result");
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("[ASR] Failed to parse JSON: " + ex.Message + ", JSON: " + json);
            }
        }

        public void OnDestroy()
        {
        }
    }


    public abstract class VoiceRecognizerBase
    {
        protected static string url;


        public abstract void Initialized(MonoBehaviour _mono, string websocketUrl, Action<string> _recognizerCallback);

        public abstract void SetIsRecogition(bool IsRecogition);
    }

#if !UNITY_EDITOR&&UNITY_WEBGL
    public sealed class VoiceRecognizerWebGL : VoiceRecognizerBase
    {
        public delegate void OnOpenCallback(int value);
        public delegate void OnMessageCallback(IntPtr msgStrPtr); 
        public delegate void OnErrorCallback(IntPtr errorPtr);
        public delegate void OnCloseCallback(int closeCode, IntPtr reasonPtr);


        [DllImport("__Internal")]
        public static extern void StartMicrophone(string url);

        [DllImport("__Internal")]
        public static extern void WebSocketSetOnOpen(OnOpenCallback callback);

        [DllImport("__Internal")]
        public static extern void WebSocketSetOnMessage(OnMessageCallback callback);

        [DllImport("__Internal")]
        public static extern void WebSocketSetOnError(OnErrorCallback callback);

        [DllImport("__Internal")]
        public static extern void WebSocketSetOnClose(OnCloseCallback callback); 
        
        [DllImport("__Internal")]
        public static extern void SetRecogitionStart(bool _IsRecogition); 
         

        private MonoBehaviour _mono;

        private static Action<string> recognizerCallback;

        private static bool IsRecogition;

        public override void Initialized(MonoBehaviour _mono,string websocketUrl, Action<string> _recognizerCallback)
        {
            url = websocketUrl;
            this._mono = _mono;
            recognizerCallback = _recognizerCallback;

            WebSocketSetOnOpen(WebSocketOnOpenCallback);
            WebSocketSetOnMessage(WebSocketOnMessageCallback);
            WebSocketSetOnError(WebSocketOnErrorCallback);
            WebSocketSetOnClose(WebSocketOnCloseCallback); 
            StartMicrophone(url);
        }

        public override void SetIsRecogition(bool _IsRecogition)
        {
            IsRecogition = _IsRecogition;
            SetRecogitionStart(_IsRecogition);
        }


        [MonoPInvokeCallback(typeof(OnOpenCallback))]
        public static void WebSocketOnOpenCallback(int value)
        {
            Debug.Log("    WebSocket     ");
        } 
         

        [MonoPInvokeCallback(typeof(OnMessageCallback))]
        public static void WebSocketOnMessageCallback(IntPtr msgStrPtr)
        { 
            if (!IsRecogition)
                return;

            string msgStr = Marshal.PtrToStringAuto(msgStrPtr);
            recognizerCallback?.Invoke(msgStr);
        }

        [MonoPInvokeCallback(typeof(OnMessageCallback))]
        public static void WebSocketOnErrorCallback(IntPtr errorPtr)
        {
            string msgStr = Marshal.PtrToStringAuto(errorPtr);
            Debug.LogError("WebSocket    " + msgStr); 
        }

        [MonoPInvokeCallback(typeof(OnCloseCallback))]
        public static void WebSocketOnCloseCallback(int closeCode, IntPtr reasonPtr)
        {
            string msgStr = Marshal.PtrToStringAuto(reasonPtr);
            Debug.LogError("WebSocket رգ " + msgStr);

            StartMicrophone(url);
        }


    }


#endif


#if UNITY_EDITOR ||UNITY_STANDALONE || UNITY_ANDROID

    public sealed class VoiceRecognizerNoWebGL : VoiceRecognizerBase
    {
        ClientWebSocket webSocket;

        AudioClip microphoneClip;

        /// <summary>
        ///       ˷   ʱ  
        /// </summary>
        WaitForSeconds samplingInterval = new WaitForSeconds(1 / 5f);

        private MonoBehaviour _mono;

        private Action<string> recognizerCallback;
        private bool IsRecogition;


        public override void Initialized(MonoBehaviour _mono, string websocketUrl, Action<string> _recognizerCallback)
        {
            url = websocketUrl;
            this._mono = _mono;
            recognizerCallback = _recognizerCallback;

            ConnectServer();
            _mono.StartCoroutine(InitializedMicrophone());

        }

        async void ConnectServer()
        {
            Debug.Log("[ASR] ConnectServer:         ws   " + url);
            webSocket = new ClientWebSocket();
            try
            {
                await webSocket.ConnectAsync(new Uri(url), default);
                Debug.Log("[ASR] ConnectServer: ws   ӳɹ , State=" + webSocket.State);
                ReceiveData();
            }
            catch (Exception ex)
            {
                Debug.LogError("[ASR] ConnectServer: ws     쳣  " + ex);
                // catch ˽       ӵ    Լ   /    
            }
        }
       

        async void ReceiveData()
        {
            byte[] p = new byte[1024 * 1024];
            int count = 0;

            try
            {
                while (true)
                {
                    var result = await webSocket.ReceiveAsync(new ArraySegment<byte>(p, count, p.Length - count), default);
                    count += result.Count;
                    if (result.EndOfMessage)
                    {
                        var str = Encoding.UTF8.GetString(p, 0, count);
                        recognizerCallback?.Invoke(str);

                        count = 0;
                    }
                }
            }
            catch
            {
                ConnectServer();
            }

        }

        public override void SetIsRecogition(bool IsRecogition)
        {
            Debug.Log("[ASR] SetIsRecogition      ã IsRecogition=" + IsRecogition);
            this.IsRecogition = IsRecogition;
            if (IsRecogition)
                this.lastSampling = Microphone.GetPosition(null);

        }

        IEnumerator InitializedMicrophone()
        {
            yield return Application.RequestUserAuthorization(UserAuthorization.Microphone);
            if (Application.HasUserAuthorization(UserAuthorization.Microphone))
            {
                // [核心修改处] 自动选择 ReSpeaker 设备
                string respeakerMicName = null;
                foreach (var dev in Microphone.devices)
                {
                    if (dev.ToLower().Contains("respeaker"))
                    {
                        respeakerMicName = dev;
                        break;
                    }
                }
                if (respeakerMicName == null)
                {
                    Debug.LogWarning("未找到 ReSpeaker 麦克风，使用默认麦克风");
                    respeakerMicName = Microphone.devices.Length > 0 ? Microphone.devices[0] : null;
                }
                if (respeakerMicName != null)
                {
                    microphoneClip = Microphone.Start(respeakerMicName, true, 1, 16000);
                    Debug.Log("使用麦克风: " + respeakerMicName);
                }
                else
                {
                    Debug.LogError("系统未检测到任何麦克风设备！");
                    yield break;
                }

                // 后续流程不变
                do
                {
                    yield return null;
                } while (!Microphone.IsRecording(respeakerMicName));

                _mono.StartCoroutine(MicrophoneSamplingRecognition());
                Debug.Log("[ASR] 录音已启动");
            }
            else
            {
                Debug.Log("没有麦克风权限，无法录音");
            }
        }



        /// <summary>
        ///   һ β   λ  
        /// </summary>
        int lastSampling;

        float[] f = new float[16000];
        float[] f_Temp = new float[16000];

        byte[] byteArray = new byte[16000 * 4];
        IEnumerator MicrophoneSamplingRecognition()
        {
            while (true)
            {
                Debug.Log("[ASR]   ˷ ɼ ѭ    IsRecogition=" + IsRecogition + ", webSocket=" + (webSocket != null) + ", State=" + (webSocket?.State.ToString() ?? "null"));
                yield return samplingInterval;
                if (!IsRecogition || this.webSocket == null || this.webSocket.State != WebSocketState.Open)
                    continue;

                int currentPos = Microphone.GetPosition(null);
                bool isSucceed = microphoneClip.GetData(f, 0);

                if (isSucceed)
                    if (lastSampling != currentPos)
                    {
                        int count = 0;
                        if (currentPos > lastSampling)
                        {
                            count = currentPos - lastSampling;
                            Array.Copy(f, lastSampling, f_Temp, 0, count);
                        }
                        else
                        { 
                            count = 16000 - lastSampling;
                            Array.Copy(f, lastSampling, f_Temp, 0, count);

                            Array.Copy(f, 0, f_Temp, count, currentPos);

                            count += currentPos;
                        }
                        lastSampling = currentPos;
                        DisponseRecognition(f_Temp, count);
                    }

            }
        }

        private void DisponseRecognition(float[] p, int count)
        {
            var buffer = FloatArrayToByteArray(p, count, out var byteArrayCount);

            try
            {
                if (this.webSocket != null && this.webSocket.State == WebSocketState.Open)
                    this.webSocket.SendAsync(new ArraySegment<byte>(buffer, 0, byteArrayCount), WebSocketMessageType.Binary, true, default);
            }
            catch (Exception ex)
            {
                Debug.Log(ex);
            } 
        }


        byte[] FloatArrayToByteArray(in float[] floatArray, in int count, out int byteArrayCount)
        {
            byteArrayCount = count * sizeof(float);

            Buffer.BlockCopy(floatArray, 0, byteArray, 0, byteArrayCount);
            return byteArray;
        }
    }
#endif
}