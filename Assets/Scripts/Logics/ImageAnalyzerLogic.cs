using LKZ.Commands.Chat;
using LKZ.Commands.Image;
using LKZ.DependencyInject;
using LKZ.Models;
using LKZ.TypeEventSystem;
using System;
using System.Collections;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace LKZ.Logics
{
    public sealed class ImageAnalyzerLogic
    {
        [Inject]
        private ImageCaptureModel imageCaptureModel { get; set; }

        [Inject]
        private MonoBehaviour mono { get; set; }

        [Inject]
        private ISendCommand SendCommand { get; set; }

        [Inject]
        private IRegisterCommand RegisterCommand { get; set; }
        private bool isInitialized = false;
        private readonly string url = "http://192.168.1.10:11434/api/generate";
        private readonly string model = "gemma3:4b";
        private bool isFirstImage = true;
        private Coroutine recognitionCoroutine;
        private bool isStopCreate;
        private string lastTrackId;
        private float lastMessageTime;
        private Coroutine processImageCoroutine;
        
        // 用于避免频繁分析的时间阈值（单位：秒）
        private float timeThresholdSameUser = 120f; // 同一用户在2分钟内不重复打招呼
        private float timeThresholdBackgroundAnalysis = 60f; // 后台分析间隔1分钟
        // 记录上次打招呼的时间，避免频繁触发
        private float lastGreetingTime = 0f;
        // 记录用户是否需要打招呼（主动询问"你能看到我吗"等）
        private bool userRequestedGreeting = false;

        // 自定义提示词
        private string customPrompt = null;
        // 自定义提示词使用后是否保存到聊天历史
        private bool saveToHistory = false;
        // 用户的原始查询
        private string pendingUserQuery = null;

        // 添加保存图片路径
        private string imageSaveFolder = "CapturedImages";
        private bool shouldSaveImageLocally = false; // 是否应该保存图片到本地

        public void Initialized()
        {
            if (isInitialized)
            {
                Debug.LogWarning("[ImageAnalyzerLogic] Already initialized, skipping");
                return;
            }
            isInitialized = true;

            Debug.Log("[ImageAnalyzerLogic] Initializing");
            isStopCreate = false;

            if (imageCaptureModel == null)
            {
                Debug.LogError("[ImageAnalyzerLogic] imageCaptureModel is null. Check dependency injection.");
                return;
            }
            imageCaptureModel.Initialize();
            RegisterCommand.Register<StopGenerateCommand>(StopGenerateCommandCallback);
            RegisterCommand.Register<ImageRecognitionResultCommand>(ImageRecognitionResultCommandCallback);
            RegisterCommand.Register<ImageAnalysisRequestCommand>(ImageAnalysisRequestCommandCallback);
            recognitionCoroutine = mono.StartCoroutine(ImageRecognitionCoroutine());
            Debug.Log("[ImageAnalyzerLogic] Started ImageRecognitionCoroutine");
        }

        private void StopGenerateCommandCallback(StopGenerateCommand obj)
        {
            Debug.Log("[ImageAnalyzerLogic] Received StopGenerateCommand");
            if (recognitionCoroutine != null)
            {
                mono.StopCoroutine(recognitionCoroutine);
                recognitionCoroutine = null;
                Debug.Log("[ImageAnalyzerLogic] Stopped ImageRecognitionCoroutine");
            }
            isStopCreate = true;
            Debug.Log("[ImageAnalyzerLogic] Set isStopCreate to true");
        }

        private void ImageRecognitionResultCommandCallback(ImageRecognitionResultCommand command)
        {
            string timestamp = DateTime.Now.ToString("yyyyMMdd HH:mm:ss.fff");
            Debug.Log($"[{timestamp}] [ImageRecognitionResultCommandCallback] Received result: {command.result}, success={command.isSuccess}, trackId={command.trackId}, isFirstImage={command.isFirstImage}");

            if (command.errorMessage == "human_left")
            {
                Debug.Log($"[{timestamp}] [ImageRecognitionResultCommandCallback] Human left, trackId={command.trackId}");
                return;
            }

            if (command.isSuccess && !string.IsNullOrEmpty(command.result))
            {
                Debug.Log($"[{timestamp}] [ImageRecognitionResultCommandCallback] Processed image description: {command.result}");
            }
            else
            {
                Debug.LogError($"[{timestamp}] [ImageRecognitionResultCommandCallback] Error: {command.errorMessage}, trackId={command.trackId}");
            }
        }

        // 处理自定义图像分析请求
        private void ImageAnalysisRequestCommandCallback(ImageAnalysisRequestCommand command)
        {
            string timestamp = DateTime.Now.ToString("yyyyMMdd HH:mm:ss.fff");
            Debug.Log($"[{timestamp}] [ImageAnalysisRequestCommandCallback] 收到图像分析请求: userQuery={command.userQuery}, customPrompt={command.customPrompt}");

            // 保存自定义提示词和用户查询
            customPrompt = command.customPrompt;
            saveToHistory = command.saveToHistory;
            pendingUserQuery = command.userQuery;
            
            // 设置保存图片标志 - 当用户主动触发时，保存图片到本地
            shouldSaveImageLocally = true;

            // 检查是否包含关键词，如"你能看到我吗"等主动请求看到用户的词语
            bool isGreetingRequest = IsGreetingRequest(command.userQuery);
            if (isGreetingRequest)
            {
                userRequestedGreeting = true;  // 标记用户请求打招呼
                Debug.Log($"[{timestamp}] [ImageAnalysisRequestCommandCallback] 检测到用户请求打招呼: {command.userQuery}");
            }
            
            // 强制触发图像处理，无论是否有时间或trackId限制
            isFirstImage = isGreetingRequest; // 仅当用户请求打招呼时才设置为首次图像
            
            // 临时暂停背景监控，避免重复回复
            bool wasBackgroundRunning = false;
            if (recognitionCoroutine != null)
            {
                wasBackgroundRunning = true;
                mono.StopCoroutine(recognitionCoroutine);
                recognitionCoroutine = null;
                Debug.Log($"[{timestamp}] [ImageAnalysisRequestCommandCallback] 暂停背景监控");
            }
            
            // 手动触发一次图像捕获和处理
            if (processImageCoroutine != null)
            {
                mono.StopCoroutine(processImageCoroutine);
            }
            
            processImageCoroutine = mono.StartCoroutine(CaptureAndProcessSingleImage(wasBackgroundRunning));
            Debug.Log($"[{timestamp}] [ImageAnalysisRequestCommandCallback] 已触发图像捕获处理");
        }

        // 检查是否是打招呼请求的辅助方法
        private bool IsGreetingRequest(string query)
        {
            if (string.IsNullOrEmpty(query))
                return false;
            
            // 转换为小写便于比较
            query = query.ToLower();
            
            // 检查常见的询问是否能看到的表达方式
            string[] greetingKeywords = new string[] { 
                "看到我", "能看到", "看得到", "能看见", "看见我",
                "你能看", "看一下", "瞧得见", "能瞧见", "认出我"
            };
            
            foreach (var keyword in greetingKeywords)
            {
                if (query.Contains(keyword))
                    return true;
            }
            
            return false;
        }

        // 捕获并处理单张图像，添加参数控制是否需要重启背景监控
        private IEnumerator CaptureAndProcessSingleImage(bool restartBackgroundMonitor = false)
        {
            string timestamp = DateTime.Now.ToString("yyyyMMdd HH:mm:ss.fff");
            Debug.Log($"[{timestamp}] [CaptureAndProcessSingleImage] 开始捕获图像");
            
            // 增加重试次数，提高检测成功率
            int maxRetries = 3;
            int retryCount = 0;
            bool humanDetected = false;
            Texture2D capturedImage = null;
            string trackId = null;

            // 多次尝试捕获和检测人
            while (retryCount < maxRetries && !humanDetected)
            {
                retryCount++;
                Debug.Log($"[{timestamp}] [CaptureAndProcessSingleImage] 尝试捕获图像 (第{retryCount}次/{maxRetries})");
                
                bool captureFailed = false;
                
                yield return CaptureImageAsyncWrapper((image, detected, id) =>
                {
                    if (image == null)
                    {
                        captureFailed = true;
                    }
                    else
                    {
                        capturedImage = image;
                        humanDetected = detected;
                        trackId = id;
                    }
                });

                if (captureFailed)
                {
                    Debug.LogWarning($"[{timestamp}] [CaptureAndProcessSingleImage] 图像捕获失败 (尝试 {retryCount}/{maxRetries})");
                    
                    // 如果这是最后一次尝试，则报告错误
                    if (retryCount >= maxRetries)
                    {
                        SendCommand.Send(new ImageRecognitionResultCommand
                        {
                            result = "很抱歉，我无法访问摄像头或未能捕获到图像。",
                            isSuccess = false,
                            errorMessage = "capture_failed",
                            trackId = null,
                            isFirstImage = true
                        });
                        break;
                    }
                    
                    // 等待一段时间再重试
                    yield return new WaitForSeconds(0.3f);
                    continue;
                }

                if (humanDetected)
                {
                    Debug.Log($"[{timestamp}] [CaptureAndProcessSingleImage] 检测到人，开始处理图像，trackId={trackId}");
                    break; // 成功检测到人，跳出循环
                }
                
                // 检测不到人，如果不是最后一次尝试，则等待一段时间再重试
                if (retryCount < maxRetries)
                {
                    Debug.Log($"[{timestamp}] [CaptureAndProcessSingleImage] 第{retryCount}次尝试未检测到人，等待后重试");
                    
                    // 释放当前捕获的图像
                    if (capturedImage != null)
                    {
                        UnityEngine.Object.Destroy(capturedImage);
                        capturedImage = null;
                    }
                    
                    // 等待一段时间再重试，给用户调整姿势的机会
                    yield return new WaitForSeconds(0.5f);
                }
            }

            // 检测最终结果
            if (humanDetected && capturedImage != null)
            {
                // 如果需要保存图片到本地
                if (shouldSaveImageLocally)
                {
                    SaveImageLocally(capturedImage, pendingUserQuery);
                    shouldSaveImageLocally = false; // 重置标志
                }
                
                yield return ProcessImage(capturedImage, trackId, true);  // 设置标志表示这是主动请求
                lastTrackId = trackId;
                lastMessageTime = Time.time;
            }
            else
            {
                Debug.Log($"[{timestamp}] [CaptureAndProcessSingleImage] 经过{maxRetries}次尝试，未检测到人");
                SendCommand.Send(new ImageRecognitionResultCommand
                {
                    result = "我没有在摄像头画面中检测到人。请确保您在摄像头前并有足够的光线。",
                    isSuccess = false,
                    errorMessage = "no_human_detected",
                    trackId = null,
                    isFirstImage = true
                });
            }

            if (capturedImage != null)
            {
                UnityEngine.Object.Destroy(capturedImage);
            }
            
            // 处理完毕后清除自定义提示词
            customPrompt = null;
            pendingUserQuery = null;
            
            // 处理完毕后，如果需要，重启背景监控
            if (restartBackgroundMonitor && recognitionCoroutine == null && !isStopCreate)
            {
                Debug.Log($"[{timestamp}] [CaptureAndProcessSingleImage] 重启背景监控");
                recognitionCoroutine = mono.StartCoroutine(ImageRecognitionCoroutine());
            }
        }

        // 保存图片到本地
        private void SaveImageLocally(Texture2D image, string userQuery)
        {
            try
            {
                // 保存到项目根目录
                string folderPath = imageSaveFolder;
                
                if (!Directory.Exists(folderPath))
                {
                    Directory.CreateDirectory(folderPath);
                }
                
                // 创建一个唯一的文件名，包含时间戳
                string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                string fileName = $"Image_{timestamp}.jpg";
                
                // 如果有用户查询，将其作为文件名的一部分（处理文件名中的非法字符）
                if (!string.IsNullOrEmpty(userQuery))
                {
                    // 删除文件名中不允许的字符
                    string safeQuery = string.Join("_", userQuery.Split(Path.GetInvalidFileNameChars()));
                    // 限制长度
                    if (safeQuery.Length > 30)
                        safeQuery = safeQuery.Substring(0, 30);
                    fileName = $"{safeQuery}_{timestamp}.jpg";
                }
                
                string filePath = Path.Combine(folderPath, fileName);
                
                // 将图片编码为JPG并保存
                byte[] jpgData = image.EncodeToJPG(85); // 85%质量
                File.WriteAllBytes(filePath, jpgData);
                
                Debug.Log($"[SaveImageLocally] 图片已保存至项目根目录: {Path.GetFullPath(filePath)}");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveImageLocally] 保存图片失败: {ex.Message}");
            }
        }

        private IEnumerator ImageRecognitionCoroutine()
        {
            Debug.Log("[ImageAnalyzerLogic] ImageRecognitionCoroutine started");
            bool personWasDetected = false; // 添加记录上一次是否检测到人的标志
            int frameWithoutPerson = 0; // 添加计数器，需要连续多帧没有检测到人才判定离开
            float lastProcessTime = 0; // 上次处理图像的时间
            string lastImageHash = string.Empty; // 用于存储上一次图像的特征哈希
            int significantChangeThreshold = 15; // 图像变化阈值，用于判断场景是否有显著变化
            float backgroundAnalysisInterval = 5f; // 后台分析间隔时间（秒）
            
            // 启用自动第一次打招呼，新检测到人时会打招呼
            isFirstImage = true;
            
            while (!isStopCreate)
            {
                Texture2D capturedImage = null;
                bool humanDetected = false;
                string trackId = null;
                bool captureFailed = false;

                yield return CaptureImageAsyncWrapper((image, detected, id) =>
                {
                    if (image == null && !detected && id == null)
                    {
                        captureFailed = true;
                    }
                    else
                    {
                        capturedImage = image;
                        humanDetected = detected;
                        trackId = id;
                    }
                });

                if (captureFailed)
                {
                    Debug.LogWarning("[ImageAnalyzerLogic] CaptureImage failed, waiting before retry");
                    yield return new WaitForSeconds(1f);
                    continue;
                }

                float now = Time.time;
                
                if (humanDetected)
                {
                    // 重置无人计数器
                    frameWithoutPerson = 0;
                    
                    // 这个人是新来的还是已经在场的？
                    bool isNewPerson = trackId != lastTrackId && lastTrackId != null;
                    
                    // 计算当前图像的特征哈希
                    string currentImageHash = string.Empty;
                    if (capturedImage != null)
                    {
                        currentImageHash = CalculateImageHash(capturedImage);
                    }
                    
                    // 计算图像变化程度
                    int imageDifference = 0;
                    if (!string.IsNullOrEmpty(lastImageHash) && !string.IsNullOrEmpty(currentImageHash))
                    {
                        imageDifference = CalculateHashDifference(lastImageHash, currentImageHash);
                        Debug.Log($"[ImageAnalyzerLogic] 图像哈希差异: {imageDifference}, threshold: {significantChangeThreshold}");
                    }
                    
                    // 用图像哈希辅助判断是否真的是新用户
                    // 如果trackId变了但图像非常相似，可能是同一个人
                    if (isNewPerson && !string.IsNullOrEmpty(lastImageHash) && imageDifference < 8) 
                    {
                        Debug.Log($"[ImageAnalyzerLogic] trackId变化但图像非常相似，可能是同一个人误判: {trackId}, 之前: {lastTrackId}");
                        isNewPerson = false; // 修正判断，认为是同一个人
                    }
                    
                    // 判断条件:
                    // 1. 首次检测到人或确认是新人(isFirstImage || isNewPerson) -> 打招呼
                    // 2. 定期后台分析(now - lastProcessTime >= backgroundAnalysisInterval) -> 分析但不直接显示
                    bool shouldProcessAsFirstImage = (isFirstImage || isNewPerson) && now - lastProcessTime >= 3f; // 打招呼
                    bool shouldProcessAsBackground = now - lastProcessTime >= backgroundAnalysisInterval; // 每5秒进行一次后台分析
                    
                    if (shouldProcessAsFirstImage)
                    {
                        string debugInfo = isFirstImage ? "首次检测" : "新的人物ID";
                        Debug.Log($"[ImageAnalyzerLogic] 处理图像并打招呼 ({debugInfo}), trackId={trackId}, lastTrackId={lastTrackId}");

                        if (processImageCoroutine != null)
                            mono.StopCoroutine(processImageCoroutine);
                        
                        // 确保设置isFirstImage为true，进行打招呼
                        yield return ProcessImage(capturedImage, trackId, true);
                        
                        // 处理完成后重置isFirstImage状态
                        isFirstImage = false;
                        
                        lastProcessTime = now;
                        lastMessageTime = now;
                        lastTrackId = trackId;
                        lastImageHash = currentImageHash; // 更新图像哈希
                    }
                    else if (shouldProcessAsBackground)
                    {
                        Debug.Log($"[ImageAnalyzerLogic] 进行后台图像分析 (常规后台分析), trackId={trackId}");

                        if (processImageCoroutine != null)
                            mono.StopCoroutine(processImageCoroutine);
                        
                        // 不是第一张图片，作为背景分析，不直接显示在对话中
                        yield return ProcessImage(capturedImage, trackId);
                        
                        lastProcessTime = now;
                        lastImageHash = currentImageHash; // 更新图像哈希
                    }
                    else if (string.IsNullOrEmpty(lastTrackId))
                    {
                        // 系统刚启动检测到第一个人，记录trackId并准备在下次循环中打招呼
                        Debug.Log($"[ImageAnalyzerLogic] 首次检测到人，记录trackId={trackId}并准备打招呼");
                        lastTrackId = trackId;
                        lastMessageTime = now;
                        
                        // 初始化图像哈希
                        if (capturedImage != null)
                        {
                            lastImageHash = CalculateImageHash(capturedImage);
                        }
                        
                        // 保持isFirstImage为true，下一次循环会打招呼
                    }
                    else
                    {
                        // 记录当前检测到的ID，暂不处理图像
                        string skipReason = "时间间隔过短";
                        Debug.Log($"[ImageAnalyzerLogic] 暂不处理图像 ({skipReason}), trackId={trackId}, timeSinceLastProcess={now - lastProcessTime}秒");
                    }
                    
                    // 标记已检测到人
                    personWasDetected = true;

                    if (capturedImage != null)
                        UnityEngine.Object.Destroy(capturedImage);
                }
                else // 未检测到人
                {
                    if (personWasDetected) 
                    {
                        // 之前检测到人但现在没有，增加计数器
                        frameWithoutPerson++;
                        
                        // 只有连续多帧都未检测到人，才判定为离开
                        // 增加帧数，从10帧增加到30帧，大约3秒
                        if (frameWithoutPerson >= 30) 
                        {
                            if (lastTrackId != null)
                            {
                                Debug.Log($"[ImageAnalyzerLogic] 确认人已离开(连续{frameWithoutPerson}帧未检测到)，发送human_left信号");
                                SendCommand.Send(new ImageRecognitionResultCommand
                                {
                                    result = null,
                                    isSuccess = true,
                                    errorMessage = "human_left",
                                    trackId = lastTrackId,
                                    isFirstImage = false
                                });
                                lastTrackId = null;  // 人离开后，重置lastTrackId
                                Debug.Log("[ImageAnalyzerLogic] Sent human_left command, reset lastTrackId");
                                
                                // 人离开后，下一个人需要打招呼，设置isFirstImage=true
                                isFirstImage = true;
                            }
                            
                            // 重置状态
                            personWasDetected = false;
                            frameWithoutPerson = 0;
                        }
                    }

                    if (capturedImage != null)
                        UnityEngine.Object.Destroy(capturedImage);
                }

                yield return new WaitForSeconds(0.1f);
            }

            Debug.Log("[ImageAnalyzerLogic] ImageRecognitionCoroutine stopped");
        }

        private IEnumerator CaptureImageAsyncWrapper(System.Action<Texture2D, bool, string> callback)
        {
            Task<(Texture2D Image, bool HumanDetected, string TrackId)> task = imageCaptureModel.CaptureImage();
            yield return new WaitUntil(() => task.IsCompleted);

            if (task.IsFaulted)
            {
                Debug.LogError($"[ImageAnalyzerLogic] CaptureImage failed: {task.Exception?.InnerException?.Message}");
                callback(null, false, null);
            }
            else
            {
                var result = task.Result;
                callback(result.Image, result.HumanDetected, result.TrackId);
            }
        }

        [Serializable]
        private class ImageRequestPayload
        {
            public string model;
            public string prompt;
            public string[] images;
            public bool stream;
        }

        private IEnumerator ProcessImage(Texture2D image, string trackId, bool isActiveRequest = false)
        {
            string timestamp = DateTime.Now.ToString("yyyyMMdd HH:mm:ss.fff");

            if (image == null)
            {
                Debug.LogError($"[{timestamp}] [ImageAnalyzerLogic] ProcessImage received null image for trackId={trackId}");
                yield break;
            }
            
            // 记录请求类型
            string requestType = isActiveRequest ? "主动请求或首次打招呼" : "后台分析";
            Debug.Log($"[{timestamp}] [ImageAnalyzerLogic] Start ProcessImage ({requestType}), trackId={trackId}");

            byte[] imageBytes = image.EncodeToJPG(50);
            string base64Image = Convert.ToBase64String(imageBytes).Replace("\n", "").Replace("\r", "");
            Debug.Log($"[{timestamp}] [ImageAnalyzerLogic] Base64 length: {base64Image.Length}");

            // 如果有自定义提示词则使用，否则使用默认提示词
            string prompt;
            if (!string.IsNullOrEmpty(customPrompt))
            {
                prompt = customPrompt;
                if (!string.IsNullOrEmpty(pendingUserQuery))
                {
                    prompt += $"\n\n用户的请求是：\"{pendingUserQuery}\"";
                }
                Debug.Log($"[{timestamp}] [ImageAnalyzerLogic] Using custom prompt: {prompt}");
            }
            else
            {
                // 恢复原有的默认提示词
                prompt = isActiveRequest
                    ? "你是一个热爱聊天的小美，识别这张图片的内容，然后根据图片里人物的特征来与ta进行打招呼。注意：需要直接打招呼，不需要出现除此之外的其他内容"
                    : "使用中文描述一下这张图片里的主体。包括动作，表情，特征。总字数不超过30字";
                Debug.Log($"[{timestamp}] [ImageAnalyzerLogic] Using default prompt: {prompt}");
            }

            var payloadObj = new ImageRequestPayload
            {
                model = model,
                prompt = prompt,
                images = new[] { base64Image },
                stream = false
            };
            string jsonPayload = JsonUtility.ToJson(payloadObj);
            //Debug.Log($"[{timestamp}] [ImageAnalyzerLogic] JSON payload: {jsonPayload}");
            if (string.IsNullOrEmpty(jsonPayload) || jsonPayload == "{}")
            {
                Debug.LogError($"[{timestamp}] [ImageAnalyzerLogic] JSON payload is empty or invalid");
                yield break;
            }
            byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonPayload);

            const int maxRetries = 3;
            string result = string.Empty;
            string errorMessage = null;

            for (int attempt = 1; attempt <= maxRetries; attempt++)
            {
                using (var request = new UnityWebRequest(url, "POST"))
                {
                    Debug.Log($"[{timestamp}] [ImageAnalyzerLogic] Request URL: {url}");
                    request.uploadHandler = new UploadHandlerRaw(bodyRaw);
                    request.downloadHandler = new DownloadHandlerBuffer();
                    request.SetRequestHeader("Content-Type", "application/json");
                    Debug.Log($"[{timestamp}] [ImageAnalyzerLogic] Headers: Content-Type=application/json");
                    request.timeout = 60;

                    Debug.Log($"[{timestamp}] [ImageAnalyzerLogic] HTTP request attempt {attempt}/{maxRetries}");
                    yield return request.SendWebRequest();

                    Debug.Log($"[{timestamp}] [ImageAnalyzerLogic] HTTP result={request.result}, responseCode={request.responseCode}, error={request.error}");
                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        Debug.LogError($"[{timestamp}] [ImageAnalyzerLogic] HTTP raw response: {request.downloadHandler?.text}");
                    }

                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        string responseText = request.downloadHandler.text;
                        Debug.Log($"[{timestamp}] [ImageAnalyzerLogic] HTTP response text:\n{responseText}");

                        foreach (var line in responseText.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            try
                            {
                                var rsp = JsonUtility.FromJson<ImageApiResponse>(line);
                                if (!string.IsNullOrEmpty(rsp.response))
                                {
                                    result += rsp.response;
                                }
                                else if (!string.IsNullOrEmpty(rsp.error))
                                {
                                    errorMessage = rsp.error;
                                    Debug.LogError($"[{timestamp}] [ImageAnalyzerLogic] API error field: {errorMessage}");
                                    break;
                                }
                            }
                            catch (Exception ex)
                            {
                                errorMessage = ex.Message;
                                Debug.LogError($"[{timestamp}] [ImageAnalyzerLogic] JSON parse error: {ex.Message}");
                                break;
                            }
                        }
                        break;
                    }
                    else
                    {
                        errorMessage = request.error;
                        Debug.LogWarning($"[{timestamp}] [ImageAnalyzerLogic] HTTP attempt {attempt} failed: {errorMessage}");
                        if (attempt < maxRetries)
                            yield return new WaitForSeconds(1f);
                    }
                }
            }

            bool isSuccess = string.IsNullOrEmpty(errorMessage) && !string.IsNullOrEmpty(result);
            if (isSuccess)
            {
                if (isFirstImage || isActiveRequest)  // 主动请求始终通过对话显示
                {
                    // 第一张图片结果或主动请求直接显示在对话中
                    SendCommand.Send(new ImageRecognitionResultCommand
                    {
                        result = result,
                        isSuccess = true,
                        errorMessage = null,
                        trackId = trackId,
                        isFirstImage = true
                    });
                    isFirstImage = false;  // 重置状态
                }
                else
                {
                    // 非第一张图片，将结果作为上下文发送给LLM参考，不显示在对话中
                    SendCommand.Send(new ImageContextCommand
                    {
                        context = result,
                        userQuery = pendingUserQuery,
                        isSuccess = true
                    });
                }
            }
            else if (isFirstImage || isActiveRequest)  // 主动请求出错也需要回复
            {
                string fallback = "你好！很高兴见到你！";
                SendCommand.Send(new ImageRecognitionResultCommand
                {
                    result = fallback,
                    isSuccess = false,
                    errorMessage = errorMessage,
                    trackId = trackId,
                    isFirstImage = true
                });
                isFirstImage = false;  // 重置状态
            }
            else
            {
                SendCommand.Send(new ImageRecognitionResultCommand
                {
                    result = null,
                    isSuccess = false,
                    errorMessage = errorMessage,
                    trackId = trackId,
                    isFirstImage = false
                });
            }

            Debug.Log($"[{timestamp}] [ImageAnalyzerLogic] ProcessImage ({requestType}) completed, trackId={trackId}, isSuccess={isSuccess}, resultLength={result?.Length}, error={errorMessage}");
        }

        public void OnDestroy()
        {
            imageCaptureModel.OnDestroy();
            if (recognitionCoroutine != null)
            {
                mono.StopCoroutine(recognitionCoroutine);
            }
        }

        [Serializable]
        private class ImageApiResponse
        {
            public string response;
            public string error;
        }

        // 计算图像特征哈希的方法
        private string CalculateImageHash(Texture2D image)
        {
            try
            {
                // 将图像缩小到8x8，这样更容易比较差异
                Texture2D resized = new Texture2D(8, 8, TextureFormat.RGB24, false);
                
                // 创建临时RT进行缩放
                RenderTexture rt = RenderTexture.GetTemporary(8, 8);
                RenderTexture.active = rt;
                Graphics.Blit(image, rt);
                
                // 从RT读取到缩小的纹理
                resized.ReadPixels(new Rect(0, 0, 8, 8), 0, 0);
                resized.Apply();
                RenderTexture.active = null;
                RenderTexture.ReleaseTemporary(rt);
                
                // 计算均值
                Color32[] pixels = resized.GetPixels32();
                int sum = 0;
                foreach (Color32 px in pixels)
                {
                    // 只使用亮度比较，减小颜色变化的影响
                    sum += (px.r + px.g + px.b) / 3;
                }
                int average = sum / pixels.Length;
                
                // 生成二进制哈希字符串，高于均值为1，低于为0
                System.Text.StringBuilder hashBuilder = new System.Text.StringBuilder();
                foreach (Color32 px in pixels)
                {
                    int brightness = (px.r + px.g + px.b) / 3;
                    hashBuilder.Append(brightness > average ? "1" : "0");
                }
                
                // 清理资源
                UnityEngine.Object.Destroy(resized);
                
                return hashBuilder.ToString();
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[ImageAnalyzerLogic] 计算图像哈希出错: {ex.Message}");
                return string.Empty;
            }
        }

        // 计算两个哈希字符串之间的汉明距离（不同位的数量）
        private int CalculateHashDifference(string hash1, string hash2)
        {
            if (string.IsNullOrEmpty(hash1) || string.IsNullOrEmpty(hash2) || hash1.Length != hash2.Length)
            {
                return int.MaxValue; // 返回最大值，表示无法比较
            }
            
            int diffCount = 0;
            for (int i = 0; i < hash1.Length; i++)
            {
                if (hash1[i] != hash2[i])
                {
                    diffCount++;
                }
            }
            
            return diffCount;
        }
    }
}