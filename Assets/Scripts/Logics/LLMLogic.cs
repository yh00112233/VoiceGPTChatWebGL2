using LKZ.Chat.Commands;
using LKZ.Commands.Chat;
using LKZ.Commands.Mode;
using LKZ.Commands.Image;
using LKZ.Commands.Voice;
using LKZ.DependencyInject;
using LKZ.GPT;
using LKZ.Models;
using LKZ.TypeEventSystem;
using LKZ.VoiceSynthesis;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using OpenCvSharp.Flann;

namespace LKZ.Logics
{
    public sealed class LLMLogic
    {
        private sealed class ResultData : IEnumerator
        {
            public string result;
            public object currentResult;

            public object Current => currentResult;

            public bool MoveNext()
            {
                if (currentResult is AudioClip)
                    return false;
                else if (currentResult is string str)
                    return str != VoiceTTS.ErrorMess;
                return true;
            }

            public void Reset()
            {
            }
        }

        private sealed class TtsRequest
        {
            public string text;
            public ResultData resultData;
        }

        [Inject]
        private AudioModel audioModel { get; set; }

        [Inject]
        private MonoBehaviour _mono { get; set; }

        [Inject]
        private ISendCommand SendCommand { get; set; }

        [Inject]
        private IRegisterCommand RegisterCommand { get; set; }

        Queue<ResultData> gptVoice = new Queue<ResultData>();
        private Queue<TtsRequest> activeTtsQueue = new Queue<TtsRequest>();
        private Queue<TtsRequest> pendingTtsQueue = new Queue<TtsRequest>();
        private const int MAX_ACTIVE_TTS_REQUESTS = 3;
        private List<string> vlmHistory = new List<string>();
        private string lastTrackId;

        Action<string> _showUITextAction;

        private string onceResult;

        private bool isRequestChatGPTContent;
        private bool isStopCreate = false;

        private Coroutine _titleSynchronization_Cor;
        private Coroutine _requestGPTSegmentationCor;
        private Coroutine _processTtsQueueCor;

        SwitchShuZiRenInputModeType switchShuZiRenInputModeType = SwitchShuZiRenInputModeType.Voice; // 默认语音模式

        // 检查字符是否为表情符号
        private bool IsEmoji(char c)
        {
            // 基本表情符号范围
            return 
                (c >= 0x1F600 && c <= 0x1F64F) || // 表情符号
                (c >= 0x1F300 && c <= 0x1F5FF) || // 杂项符号和象形文字
                (c >= 0x1F680 && c <= 0x1F6FF) || // 交通和地图符号
                (c >= 0x2600 && c <= 0x26FF) ||   // 杂项符号
                (c >= 0x2700 && c <= 0x27BF) ||   // 装饰符号
                (c >= 0xFE00 && c <= 0xFE0F) ||   // 变体选择器
                (c >= 0x1F900 && c <= 0x1F9FF) || // 补充符号和象形文字
                (c >= 0x1F1E6 && c <= 0x1F1FF) || // 国旗区域指示符
                (c == 0x200D) ||                  // 零宽连接符
                (c == 0x2B50) ||                  // 星星
                (c == 0x2B55);                    // 圆圈
        }
        
        // 移除表情符号的方法 - 改进版本
        private string RemoveEmojis(string text)
        {
            if (string.IsNullOrEmpty(text))
                return text;
            
            // 使用StringBuilder提升性能
            System.Text.StringBuilder result = new System.Text.StringBuilder(text.Length);
            
            // 逐个字符检查
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                
                // 检查是否是代理对(四字节Unicode，包括大多数表情符号)
                if (char.IsSurrogatePair(text, i))
                {
                    // 大多数表情符号是代理对，跳过这两个字符
                    i++;  // 跳过下一个字符，因为它是代理对的一部分
                    continue;
                }
                
                // 检查是否是基本表情符号
                if (!IsEmoji(c))
                {
                    result.Append(c);
                }
            }
            
            return result.ToString();
        }

        public void Initialized()
        {
            string timestamp = DateTime.Now.ToString("yyyyMMdd HH:mm:ss.fff");
            Debug.Log($"[{timestamp}] [Initialized] Starting initialization, switchShuZiRenInputModeType={switchShuZiRenInputModeType}");
            isStopCreate = false;
            RegisterCommand.Register<VoiceRecognitionResultCommand>(VoiceRecognitionResultCommandCallback);
            RegisterCommand.Register<RoleSettingCommand>(RoleSettingCommandCommandCallback);
            RegisterCommand.Register<SwitchShuZiRenModeCommand>(SwitchShuZiRenModeCommandCallback);
            RegisterCommand.Register<SwitchShuZiRenInputModeCommand>(SwitchShuZiRenInputModeCommandCallback);
            RegisterCommand.Register<StopGenerateCommand>(StopGenerateCommandCallback);
            ClearTtsQueues();
            _processTtsQueueCor = _mono.StartCoroutine(ProcessTtsQueueCoroutine());
            RegisterCommand.Register<ImageRecognitionResultCommand>(ImageRecognitionResultCommandCallback);
            // 显式启动语音识别
            SendCommand.Send(new SettingVoiceRecognitionCommand { IsStartVoiceRecognition = true });
            Debug.Log($"[{timestamp}] [Initialized] Initialization completed, sent SettingVoiceRecognitionCommand");
        }

        // ----------------------------------------------------------------------
        // ----------------------------------------------------------------------
        // 2. 完整可编译的 ImageRecognitionResultCommandCallback
        //    首次识别暂停 ASR，合成打招呼 TTS；播放完毕后自动由 PlayFinish 恢复。
        //    同一人后续进来时直接保持 ASR 开启。
        // ----------------------------------------------------------------------
        // ----------------------------------------------------------------------
        // 1. 完整可编译的 TitleSynchronizationCoroutine
        //    依次取出 gptVoice 队列里的语音结果，整段显示字幕，播放完就销毁，最后恢复 ASR
        // ----------------------------------------------------------------------
        private IEnumerator TitleSynchronizationCoroutine()
        {
            // 进入"GPT 说话"状态
            SendCommand.Send(new ChatGPTStartTalkCommand());

            float startTime = Time.time;
            const float TIMEOUT_SECONDS = 60f;

            // 不断消费 gptVoice 队列，直到空或超时
            while (Time.time - startTime < TIMEOUT_SECONDS)
            {
                if (gptVoice.Count == 0)  // 队列空了就退出
                    break;

                // 取出下一段合成结果
                var resultData = gptVoice.Dequeue();
                // 等待 TTS 音频生成完毕
                yield return new WaitUntil(() => resultData.currentResult != null);

                // 播放并显示整段字幕
                if (resultData.currentResult is AudioClip clip)
                {
                    // 确保字幕中没有表情符号
                    string cleanResult = RemoveEmojis(resultData.result);
                    _showUITextAction?.Invoke(cleanResult);      // 整段显示
                    audioModel.Play(clip);                       // 播放音频

                    // 等待播放结束
                    yield return new WaitUntil(() => !audioModel.IsPlaying || audioModel.Time >= clip.length);

                    GameObject.Destroy(clip);                    // 销毁 Clip
                }
            }

            // 如果超时也要恢复
            if (Time.time - startTime >= TIMEOUT_SECONDS)
                Debug.LogWarning("[TitleSynchronizationCoroutine] 播放超时，强制恢复 ASR");

            // 播完了，恢复语音识别并结束
            PlayFinish();
        }

        private void ImageRecognitionResultCommandCallback(ImageRecognitionResultCommand command)
        {
            string timestamp = DateTime.Now.ToString("yyyyMMdd HH:mm:ss.fff");
            
            // 如果人离开，重置状态
            if (command.errorMessage == "human_left")
            {
                Debug.Log($"[{timestamp}] [ImageRecognitionResultCommandCallback] 检测到人离开，trackId={command.trackId}");
                lastTrackId = null;
                return;
            }
            
            // 处理错误情况
            if (!command.isSuccess)
            {
                Debug.LogError($"[{timestamp}] [ImageRecognitionResultCommandCallback] 识别失败：{command.errorMessage}");
                
                string errorMessage = "很抱歉，我暂时无法访问摄像头。";
                if (command.errorMessage == "no_human_detected")
                {
                    errorMessage = "我没有在摄像头画面中检测到人。请确保您在摄像头前并有足够的光线。";
                }
                else if (command.errorMessage == "capture_failed")
                {
                    errorMessage = "很抱歉，我无法访问摄像头或未能成功捕获图像。请确保摄像头已连接并正常工作。";
                }
                
                // 显示错误消息
                if (_showUITextAction != null)
                {
                    _showUITextAction.Invoke(errorMessage);
                }
                
                // 恢复语音输入
                SendCommand.Send(new SettingVoiceRecognitionCommand { IsStartVoiceRecognition = true });
                return;
            }
            
            // 成功获取图像分析结果
            if (!string.IsNullOrEmpty(command.result))
            {
                // 移除表情符号
                string cleanResult = RemoveEmojis(command.result);
                
                Debug.Log($"[{timestamp}] [ImageRecognitionResultCommandCallback] 收到图像分析结果: {cleanResult.Substring(0, Math.Min(50, cleanResult.Length))}...");
                
                // 暂停 ASR，避免把 TTS 当成用户语音
                SendCommand.Send(new SettingVoiceRecognitionCommand { IsStartVoiceRecognition = false });
                
                // 确保字幕 Action 已初始化
                if (_showUITextAction == null)
                {
                    SendCommand.Send(new AddChatContentCommand
                    {
                        infoType = Enum.InfoType.ChatGPT,
                        _addTextAction = action => _showUITextAction = action
                    });
                }
                
                // 将图像分析结果显示为AI回复
                _showUITextAction?.Invoke(cleanResult);
                
                // 保存对话历史记录（用于后续的上下文）
                vlmHistory.Add("[System]: 用户通过摄像头展示了一幅图像");
                vlmHistory.Add("[Assistant]: " + cleanResult);
                
                // 无论是否主动请求，只要是第一张图像都进行TTS
                Debug.Log($"[{timestamp}] [ImageRecognitionResultCommandCallback] 执行TTS语音合成");
                _mono.StartCoroutine(SynthesisCoroutine(cleanResult));
                
                // 记录trackId
                lastTrackId = command.trackId;
            }
            else
            {
                Debug.LogWarning($"[{timestamp}] [ImageRecognitionResultCommandCallback] 图像分析结果为空");
                
                // 显示错误消息
                if (_showUITextAction != null)
                {
                    _showUITextAction.Invoke("很抱歉，我无法理解图像内容，请再试一次。");
                }
                
                // 恢复语音输入
                SendCommand.Send(new SettingVoiceRecognitionCommand { IsStartVoiceRecognition = true });
            }
        }

        private void SwitchShuZiRenInputModeCommandCallback(SwitchShuZiRenInputModeCommand command)
        {
            string timestamp = DateTime.Now.ToString("yyyyMMdd HH:mm:ss.fff");
            Debug.Log($"[{timestamp}] [SwitchShuZiRenInputModeCommandCallback] Received command: {command.switchShuZiRenInputModeType}");
            switchShuZiRenInputModeType = command.switchShuZiRenInputModeType;
            SendCommand.Send(new SettingVoiceRecognitionCommand { IsStartVoiceRecognition = switchShuZiRenInputModeType == SwitchShuZiRenInputModeType.Voice });
            Debug.Log($"[{timestamp}] [SwitchShuZiRenInputModeCommandCallback] Sent SettingVoiceRecognitionCommand, switchShuZiRenInputModeType={switchShuZiRenInputModeType}");
        }

        private void RoleSettingCommandCommandCallback(RoleSettingCommand command)
        {
            string timestamp = DateTime.Now.ToString("yyyyMMdd HH:mm:ss.fff");
            Debug.Log($"[{timestamp}] [RoleSettingCommandCommandCallback] Received RoleSettingCommand");
            if (!object.ReferenceEquals(null, _titleSynchronization_Cor))
            {
                _mono.StopCoroutine(_titleSynchronization_Cor);
            }
            if (!object.ReferenceEquals(null, _requestGPTSegmentationCor))
            {
                _mono.StopCoroutine(_requestGPTSegmentationCor);
            }
            if (!object.ReferenceEquals(null, _processTtsQueueCor))
            {
                _mono.StopCoroutine(_processTtsQueueCor);
            }

            _titleSynchronization_Cor = null;
            _requestGPTSegmentationCor = null;
            _processTtsQueueCor = null;
            isStopCreate = true;
            ClearGPTVoice();
            ClearTtsQueues();
            vlmHistory.Clear();
            lastTrackId = null;
            isStopCreate = false;
            SendCommand.Send(new GenerateFinishCommand { });
            SendCommand.Send(new SettingVoiceRecognitionCommand { IsStartVoiceRecognition = true });
            _showUITextAction = null;
            audioModel.Stop();
            LLM.RoleSetting(command);
            _processTtsQueueCor = _mono.StartCoroutine(ProcessTtsQueueCoroutine());
            Debug.Log($"[{timestamp}] [RoleSettingCommandCommandCallback] Initialization completed");
        }

        private void SwitchShuZiRenModeCommandCallback(SwitchShuZiRenModeCommand command)
        {
            string timestamp = DateTime.Now.ToString("yyyyMMdd HH:mm:ss.fff");
            Debug.Log($"[{timestamp}] [SwitchShuZiRenModeCommandCallback] Received SwitchShuZiRenModeCommand");
            if (!object.ReferenceEquals(null, _titleSynchronization_Cor))
            {
                _mono.StopCoroutine(_titleSynchronization_Cor);
            }
            if (!object.ReferenceEquals(null, _requestGPTSegmentationCor))
            {
                _mono.StopCoroutine(_requestGPTSegmentationCor);
            }
            if (!object.ReferenceEquals(null, _processTtsQueueCor))
            {
                _mono.StopCoroutine(_processTtsQueueCor);
            }

            _titleSynchronization_Cor = null;
            _requestGPTSegmentationCor = null;
            _processTtsQueueCor = null;
            isStopCreate = true;
            ClearGPTVoice();
            ClearTtsQueues();
            vlmHistory.Clear();
            lastTrackId = null;
            isStopCreate = false;
            SendCommand.Send(new GenerateFinishCommand { });
            _showUITextAction = null;
            audioModel.Stop();
            _processTtsQueueCor = _mono.StartCoroutine(ProcessTtsQueueCoroutine());
            Debug.Log($"[{timestamp}] [SwitchShuZiRenModeCommandCallback] Initialization completed");
        }

        private void StopGenerateCommandCallback(StopGenerateCommand obj)
        {
            string timestamp = DateTime.Now.ToString("yyyyMMdd HH:mm:ss.fff");
            Debug.Log($"[{timestamp}] [StopGenerateCommandCallback] Received StopGenerateCommand");
            if (!object.ReferenceEquals(null, _titleSynchronization_Cor))
            {
                _mono.StopCoroutine(_titleSynchronization_Cor);
            }
            if (!object.ReferenceEquals(null, _requestGPTSegmentationCor))
            {
                _mono.StopCoroutine(_requestGPTSegmentationCor);
            }
            if (!object.ReferenceEquals(null, _processTtsQueueCor))
            {
                _mono.StopCoroutine(_processTtsQueueCor);
            }

            _titleSynchronization_Cor = null;
            _requestGPTSegmentationCor = null;
            _processTtsQueueCor = null;
            isRequestChatGPTContent = false;
            PlayFinish();
            ClearTtsQueues();
            isStopCreate = false;
            _processTtsQueueCor = _mono.StartCoroutine(ProcessTtsQueueCoroutine());
            Debug.Log($"[{timestamp}] [StopGenerateCommandCallback] Initialization completed");
        }

        void ClearTtsQueues()
        {
            string timestamp = DateTime.Now.ToString("yyyyMMdd HH:mm:ss.fff");
            Debug.Log($"[{timestamp}] [ClearTtsQueues] Clearing TTS queues");
            activeTtsQueue.Clear();
            pendingTtsQueue.Clear();
            Debug.Log($"[{timestamp}] [ClearTtsQueues] Cleared activeTtsQueue and pendingTtsQueue");
        }

        private IEnumerator ProcessTtsQueueCoroutine()
        {
            string timestamp = DateTime.Now.ToString("yyyyMMdd HH:mm:ss.fff");
            Debug.Log($"[{timestamp}] [ProcessTtsQueueCoroutine] Started, isStopCreate={isStopCreate}");

            while (!isStopCreate)
            {
                if (activeTtsQueue.Count > 0)
                {
                    TtsRequest request = activeTtsQueue.Peek();
                    Debug.Log($"[{timestamp}] [ProcessTtsQueueCoroutine] Processing TTS request: {request.text}");

                    if (request.resultData.currentResult == null)
                    {
                        Debug.Log($"[{timestamp}] [ProcessTtsQueueCoroutine] Starting SendTtsRequest for text: {request.text}");
                        float startTime = Time.time;
                        _mono.StartCoroutine(SendTtsRequest(request));

                        float deadline = Time.time + 60f;
                        while (request.resultData.currentResult == null && Time.time < deadline)
                            yield return null;

                        if (request.resultData.currentResult == null)
                        {
                            Debug.LogError($"[{timestamp}] [ProcessTtsQueueCoroutine] TTS request timed out for text '{request.text}' after 60 seconds");
                            request.resultData.currentResult = "TTS Timeout Error";
                        }
                    }

                    if (request.resultData.currentResult != null)
                    {
                        activeTtsQueue.Dequeue();
                        Debug.Log($"[{timestamp}] [ProcessTtsQueueCoroutine] TTS request completed: {request.text}, Active queue count: {activeTtsQueue.Count}");

                        if (pendingTtsQueue.Count > 0 && activeTtsQueue.Count < MAX_ACTIVE_TTS_REQUESTS)
                        {
                            TtsRequest nextRequest = pendingTtsQueue.Dequeue();
                            activeTtsQueue.Enqueue(nextRequest);
                            Debug.Log($"[{timestamp}] [ProcessTtsQueueCoroutine] Moved TTS request from pending to active: {nextRequest.text}");
                        }
                    }
                    else
                    {
                        Debug.LogWarning($"[{timestamp}] [ProcessTtsQueueCoroutine] TTS request for text '{request.text}' did not complete, waiting");
                        yield return new WaitForSeconds(1f);
                    }
                }

                yield return null;
            }

            Debug.Log($"[{timestamp}] [ProcessTtsQueueCoroutine] Exiting due to isStopCreate={isStopCreate}");
        }

        private IEnumerator SendTtsRequest(TtsRequest request)
        {
            string timestamp = DateTime.Now.ToString("yyyyMMdd HH:mm:ss.fff");
            Debug.Log($"[{timestamp}] [SendTtsRequest] Starting TTS synthesis for text: {request.text}");

            yield return VoiceTTS.Synthesis(request.text, (result) =>
            {
                Debug.Log($"[{timestamp}] [SendTtsRequest] TTS Synthesis callback for text '{request.text}' with result type: {result?.GetType()}");

                if (result is string error)
                {
                    Debug.LogError($"[{timestamp}] [SendTtsRequest] TTS Synthesis Failed for text '{request.text}': {error}");
                    request.resultData.currentResult = error;
                }
                else if (result is byte[] audioData)
                {
                    Debug.Log($"[{timestamp}] [SendTtsRequest] Received audio data for text: {request.text}");
                    AudioClip clip = VoiceTTS.ConvertToAudioClip(audioData, "tts_clip");

                    if (clip == null)
                    {
                        Debug.LogError($"[{timestamp}] [SendTtsRequest] Failed to convert audio data to AudioClip for text '{request.text}'");
                        request.resultData.currentResult = VoiceTTS.ErrorMess;
                    }
                    else
                    {
                        request.resultData.currentResult = clip;
                        Debug.Log($"[{timestamp}] [SendTtsRequest] TTS Synthesis succeeded, AudioClip created");
                    }
                }
                else
                {
                    Debug.LogError($"[{timestamp}] [SendTtsRequest] Unexpected TTS result type for text '{request.text}': {result?.GetType()}");
                    request.resultData.currentResult = VoiceTTS.ErrorMess;
                }
            });

            Debug.Log($"[{timestamp}] [SendTtsRequest] Finished TTS synthesis for text: {request.text}");
        }

        private void VoiceRecognitionResultCommandCallback(VoiceRecognitionResultCommand obj)
        {
            string timestamp = DateTime.Now.ToString("yyyyMMdd HH:mm:ss.fff");
            Debug.Log($"[{timestamp}] [VoiceRecognitionResultCommandCallback] Received voice input: '{obj.text}'");

            if (string.IsNullOrEmpty(obj.text))
            {
                Debug.LogWarning($"[{timestamp}] [VoiceRecognitionResultCommandCallback] Received empty text. Ignoring.");
                return;
            }

            // 检测是否是请求使用摄像头的询问
            bool isCameraRequest = CheckIfCameraRequest(obj.text);
            
            if (isCameraRequest)
            {
                Debug.Log($"[{timestamp}] [VoiceRecognitionResultCommandCallback] Detected camera request: '{obj.text}'");
                
                // 显示用户输入
                if (_showUITextAction != null)
                {
                    _showUITextAction.Invoke(obj.text);
                }
                else
                {
                    Debug.LogError($"[{timestamp}] [VoiceRecognitionResultCommandCallback] Failed to display text: _showUITextAction is null");
                    SendCommand.Send(new AddChatContentCommand { infoType = Enum.InfoType.My, _addTextAction = value => value(obj.text) });
                }
                
                // 触发一次立即的图像采集和分析
                SendCommand.Send(new AddChatContentCommand { infoType = Enum.InfoType.ChatGPT, _addTextAction = value => _showUITextAction = value });
                _showUITextAction?.Invoke("正在分析图像...");
                
                // 将用户请求添加到VLM历史记录中
                vlmHistory.Add("[User]: " + obj.text);
                
                // 触发图像采集和处理
                TriggerImageCapture(obj.text);
                return;
            }
            
            // 普通语音对话处理（原有逻辑）
            isRequestChatGPTContent = true;

            SendCommand.Send(new AddChatContentCommand { infoType = Enum.InfoType.My, _addTextAction = value => value(obj.text) });

            if (_showUITextAction != null)
            {
                Debug.Log($"[{timestamp}] [VoiceRecognitionResultCommandCallback] Displaying user text: '{obj.text}'");
                _showUITextAction.Invoke(obj.text);
                Debug.Log($"[{timestamp}] [VoiceRecognitionResultCommandCallback] _showUITextAction invoked, delegate target: {_showUITextAction.Target}");
            }
            else
            {
                Debug.LogError($"[{timestamp}] [VoiceRecognitionResultCommandCallback] Failed to display text: _showUITextAction is null");
            }

            // 准备 LLM 输入
            SendCommand.Send(new AddChatContentCommand { infoType = Enum.InfoType.ChatGPT, _addTextAction = value => _showUITextAction = value });
            Debug.Log($"[{timestamp}] [VoiceRecognitionResultCommandCallback] Sent AddChatContentCommand for ChatGPT response");
            ClearGPTVoice();

            string context = string.Join("\n", vlmHistory);
            string input = $"{context}\n[User]: {obj.text}";
            _requestGPTSegmentationCor = _mono.StartCoroutine(LLM.RequestGPT(input, ChatGPTRequestCallback));
            Debug.Log($"[{timestamp}] [VoiceRecognitionResultCommandCallback] Started RequestGPT coroutine with context and input: {input}");
            isRequestChatGPTContent = false;
        }
        
        // 检测是否是与摄像头相关的请求 - 使用语义分析而不是简单关键词匹配
        private bool CheckIfCameraRequest(string text)
        {
            if (string.IsNullOrEmpty(text))
                return false;
                
            string lowerText = text.ToLower();
            
            // 常见视觉相关动词
            string[] visualVerbs = new string[] { "看", "瞧", "望", "视", "观", "瞅", "瞄", "瞧", "盯" };
            
            // 常见视觉相关名词
            string[] visualNouns = new string[] { "摄像头", "相机", "镜头", "眼睛", "目光", "视觉", "视力", "视野" };
            
            // 常见视觉场景词汇
            string[] visualContexts = new string[] { "手里", "拿", "举", "穿", "戴", "背", "抱", "抓", "拿着", "举着", "手中", "头上", "身上" };
            
            // 常见视觉相关问题模式
            string[] questionPatterns = new string[] { 
                "能.*看.*我", 
                "看.*到.*我", 
                "看.*见.*我",
                ".*看.*得到.*我",
                ".*看.*得见.*我",
                "能.*观察.*我",
                "能.*识别.*我",
                ".*了解.*我.*样子",
                ".*知道.*我.*长相",
                ".*描述.*我.*外表",
                ".*看.*我.*手里",
                ".*看.*一下.*",
                ".*看看.*",
                ".*瞧.*一下.*",
                ".*拍.*照.*",
                ".*手里.*是.*",
                ".*拿.*是.*",
                ".*拿着.*什么.*"
            };
            
            // 1. 检查是否包含直接询问看到/看见的问题
            foreach (var pattern in questionPatterns)
            {
                if (System.Text.RegularExpressions.Regex.IsMatch(lowerText, pattern))
                {
                    string timestamp = DateTime.Now.ToString("yyyyMMdd HH:mm:ss.fff");
                    Debug.Log($"[{timestamp}] [CheckIfCameraRequest] 检测到视觉相关请求，匹配模式: {pattern}");
                    return true;
                }
            }
            
            // 2. 如果包含视觉相关动词和场景词汇一起出现，很可能是视觉请求
            foreach (var verb in visualVerbs)
            {
                if (lowerText.Contains(verb))
                {
                    // 检查是否包含视觉场景词汇
                    foreach (var context in visualContexts)
                    {
                        if (lowerText.Contains(context))
                        {
                            string timestamp = DateTime.Now.ToString("yyyyMMdd HH:mm:ss.fff");
                            Debug.Log($"[{timestamp}] [CheckIfCameraRequest] 检测到视觉相关请求，动词: {verb}, 场景词: {context}");
                            return true;
                        }
                    }
                    
                    // 检查是否是疑问句 + 视觉动词
                    if (lowerText.Contains("什么") || lowerText.Contains("吗") || lowerText.Contains("?") || lowerText.Contains("？"))
                    {
                        string timestamp = DateTime.Now.ToString("yyyyMMdd HH:mm:ss.fff");
                        Debug.Log($"[{timestamp}] [CheckIfCameraRequest] 检测到视觉相关请求，疑问句+视觉动词: {verb}");
                        return true;
                    }
                }
            }
            
            // 3. 如果明确提到摄像头等视觉设备
            foreach (var noun in visualNouns)
            {
                if (lowerText.Contains(noun))
                {
                    string timestamp = DateTime.Now.ToString("yyyyMMdd HH:mm:ss.fff");
                    Debug.Log($"[{timestamp}] [CheckIfCameraRequest] 检测到视觉相关请求，提及视觉设备: {noun}");
                    return true;
                }
            }
            
            // 4. 语义分析：检测手部动作相关内容
            bool mentionsHand = false;
            foreach (var context in visualContexts)
            {
                if (lowerText.Contains(context))
                {
                    mentionsHand = true;
                    break;
                }
            }
            
            // 如果提到了手部动作，且包含疑问词，很可能是询问手中物品
            if (mentionsHand && (lowerText.Contains("什么") || lowerText.Contains("谁") || lowerText.Contains("哪") || 
                lowerText.Contains("怎么") || lowerText.Contains("如何")))
            {
                string timestamp = DateTime.Now.ToString("yyyyMMdd HH:mm:ss.fff");
                Debug.Log($"[{timestamp}] [CheckIfCameraRequest] 检测到视觉相关请求，手部动作+疑问词");
                return true;
            }
            
            string timestamp2 = DateTime.Now.ToString("yyyyMMdd HH:mm:ss.fff");
            Debug.Log($"[{timestamp2}] [CheckIfCameraRequest] Text '{lowerText}' not detected as camera request");
            return false;
        }
        
        // 触发图像采集和处理
        private void TriggerImageCapture(string userQuery)
        {
            string timestamp = DateTime.Now.ToString("yyyyMMdd HH:mm:ss.fff");
            Debug.Log($"[{timestamp}] [TriggerImageCapture] Processing camera request: {userQuery}");
            
            // 暂停语音识别，避免将回复识别为新的语音输入
            SendCommand.Send(new SettingVoiceRecognitionCommand { IsStartVoiceRecognition = false });
            
            // 直接使用用户的原始问题作为VLM的提示词
            // 不再构建复杂的自定义提示词
            
            // 发送图像分析请求
            SendCommand.Send(new ImageAnalysisRequestCommand
            {
                userQuery = userQuery,
                customPrompt = userQuery, // 直接使用用户的问题作为提示词
                saveToHistory = true
            });
            
            Debug.Log($"[{timestamp}] [TriggerImageCapture] 已发送图像分析请求，直接使用用户问题作为提示词：{userQuery}");
        }

        private void ChatGPTRequestCallback(string arg1, bool arg2)
        {
            string timestamp = DateTime.Now.ToString("yyyyMMdd HH:mm:ss.fff");
            
            // 移除表情符号
            string cleanText = RemoveEmojis(arg1);
            
            Debug.Log($"[{timestamp}] [ChatGPTRequestCallback] 原始回复: '{arg1}', 清理后: '{cleanText}', isDone={arg2}");
            
            if (!string.IsNullOrEmpty(cleanText))
            {
                Debug.Log($"[{timestamp}] [ChatGPTRequestCallback] Starting SynthesisCoroutine for non-empty response");
                _mono.StartCoroutine(SynthesisCoroutine(cleanText));
            }

            isRequestChatGPTContent = arg2;
            Debug.Log($"[{timestamp}] [ChatGPTRequestCallback] Updated isRequestChatGPTContent: {isRequestChatGPTContent}");
        }

        private IEnumerator SynthesisCoroutine(string text)
        {
            string timestamp = DateTime.Now.ToString("yyyyMMdd HH:mm:ss.fff");
            
            // 再次过滤表情符号，确保万无一失
            string cleanText = RemoveEmojis(text);
            
            Debug.Log($"[{timestamp}] [SynthesisCoroutine] Starting synthesis for text: {cleanText}");
            ResultData resultData = new ResultData { result = cleanText };
            gptVoice.Enqueue(resultData);
            Debug.Log($"[{timestamp}] [SynthesisCoroutine] Enqueued ResultData to gptVoice, count: {gptVoice.Count}");

            TtsRequest ttsRequest = new TtsRequest { text = cleanText, resultData = resultData };
            Debug.Log($"[{timestamp}] [SynthesisCoroutine] Created TtsRequest for text: {cleanText}");
            AddTtsRequestToQueue(ttsRequest);

            if (_titleSynchronization_Cor == null)
            {
                Debug.Log($"[{timestamp}] [SynthesisCoroutine] Starting TitleSynchronizationCoroutine");
                _titleSynchronization_Cor = _mono.StartCoroutine(TitleSynchronizationCoroutine());
            }
            yield break;
        }

        private void AddTtsRequestToQueue(TtsRequest request)
        {
            string timestamp = DateTime.Now.ToString("yyyyMMdd HH:mm:ss.fff");
            Debug.Log($"[{timestamp}] [AddTtsRequestToQueue] Adding TTS request for text: {request.text}");

            if (_processTtsQueueCor == null)
            {
                Debug.Log($"[{timestamp}] [AddTtsRequestToQueue] Restarting ProcessTtsQueueCoroutine");
                isStopCreate = false;
                _processTtsQueueCor = _mono.StartCoroutine(ProcessTtsQueueCoroutine());
            }

            if (activeTtsQueue.Count < MAX_ACTIVE_TTS_REQUESTS)
            {
                activeTtsQueue.Enqueue(request);
                Debug.Log($"[{timestamp}] [AddTtsRequestToQueue] Added to activeTtsQueue, count: {activeTtsQueue.Count}");
            }
            else
            {
                pendingTtsQueue.Enqueue(request);
                Debug.Log($"[{timestamp}] [AddTtsRequestToQueue] Added to pendingTtsQueue, count: {pendingTtsQueue.Count}");
            }
        }

        // ----------------------------------------------------------------------
        // 1. 完整可编译的 TitleSynchronizationCoroutine
        //    依次取出 gptVoice 队列里的语音结果，整段显示字幕，播放完就销毁，最后恢复 ASR
        // ----------------------------------------------------------------------
        



        void ClearGPTVoice()
        {
            string timestamp = DateTime.Now.ToString("yyyyMMdd HH:mm:ss.fff");
            Debug.Log($"[{timestamp}] [ClearGPTVoice] Clearing gptVoice queue, initial count: {gptVoice.Count}");
            while (gptVoice.Count > 0)
            {
                var item = gptVoice.Dequeue();
                if (item.currentResult is AudioClip clip)
                {
                    GameObject.Destroy(clip);
                }
            }
            Debug.Log($"[{timestamp}] [ClearGPTVoice] Cleared gptVoice queue");
        }

        private void PlayFinish()
        {
            string timestamp = DateTime.Now.ToString("yyyyMMdd HH:mm:ss.fff");
            Debug.Log($"[{timestamp}] [PlayFinish] Starting play finish, switchShuZiRenInputModeType={switchShuZiRenInputModeType}");
            _titleSynchronization_Cor = null;
            ClearGPTVoice();

            if (switchShuZiRenInputModeType == SwitchShuZiRenInputModeType.Voice)
            {
                Debug.Log($"[{timestamp}] [PlayFinish] Sending SettingVoiceRecognitionCommand to restart voice recognition");
                SendCommand.Send(new SettingVoiceRecognitionCommand { IsStartVoiceRecognition = true });
                // 添加调试日志以确认命令发送
                Debug.Log($"[{timestamp}] [PlayFinish] Sent SettingVoiceRecognitionCommand, waiting for VoiceRecognitionResultCommand");
            }
            else
            {
                Debug.LogWarning($"[{timestamp}] [PlayFinish] Voice recognition not restarted due to input mode: {switchShuZiRenInputModeType}");
            }
            SendCommand.Send(new GenerateFinishCommand { });
            _showUITextAction = null;
            audioModel.Stop();
            Debug.Log($"[{timestamp}] [PlayFinish] Completed");
        }
    }
}