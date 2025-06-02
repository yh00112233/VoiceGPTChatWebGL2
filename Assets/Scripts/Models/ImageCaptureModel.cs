// Assets/Scripts/Models/ImageCaptureModel.cs
using UnityEngine;
using Intel.RealSense;
using OpenCvSharp;
using System;
using System.Threading.Tasks; // 添加命名空间
using System.Linq;
using System.Collections.Generic; // 添加泛型集合支持
using Microsoft.ML.OnnxRuntime; // ONNX Runtime 依赖
using Microsoft.ML.OnnxRuntime.Tensors; // ONNX Runtime 依赖

namespace LKZ.Models
{
    // YOLO 检测结果类
    public class Detection
    {
        public int Class { get; set; }
        public float Confidence { get; set; }
        public float X1 { get; set; }
        public float Y1 { get; set; }
        public float X2 { get; set; }
        public float Y2 { get; set; }
    }

    // BYTETracker 跟踪结果类
    public class TrackerOutput
    {
        public string TrackId { get; set; }
    }

    // 简单目标跟踪实现（替代 BYTETracker）
    public class SimpleTracker
    {
        private Dictionary<int, string> trackIds = new Dictionary<int, string>();
        private int frameCounter = 0;

        public TrackerOutput[] Update(Detection[] detections)
        {
            frameCounter++;
            List<TrackerOutput> outputs = new List<TrackerOutput>();

            foreach (var detection in detections)
            {
                int classId = detection.Class;
                if (!trackIds.ContainsKey(classId))
                {
                    trackIds[classId] = Guid.NewGuid().ToString();
                }
                outputs.Add(new TrackerOutput { TrackId = trackIds[classId] });
            }

            // 清理超过一定帧数的跟踪（模拟 track_buffer）
            if (frameCounter > 30)
            {
                trackIds.Clear();
                frameCounter = 0;
            }

            return outputs.ToArray();
        }
    }

    public class ImageCaptureModel
    {
        private Pipeline pipeline;
        private bool isInitialized;
        private readonly System.Object lockObject = new System.Object();
        private Mat lastFrame;
        private bool humanDetected;
        private string trackedHumanId;
        private float lastDetectionTime;
        private float lastMessageTime;
        private InferenceSession yoloModel;
        private SimpleTracker tracker;

        public void Initialize()
        {
            try
            {
                using (var ctx = new Context())
                {
                    var devices = ctx.QueryDevices();
                    Debug.Log($"[ImageCaptureModel] RealSense 设备数量: {devices.Count}");
                    if (devices.Count == 0)
                    {
                        Debug.LogError("[ImageCaptureModel] 没有检测到 RealSense 设备，初始化中止");
                        isInitialized = false;
                        return;
                    }
                }
                if (pipeline != null)
                {
                    pipeline.Stop();
                    pipeline.Dispose();
                }
                pipeline = new Pipeline();
                var config = new Config();
                config.EnableStream(Stream.Color, 640, 480, Format.Rgb8, 15);

                var profile = pipeline.Start(config);
                Debug.Log($"[ImageCaptureModel] 只开启 Color，Streams: {string.Join(", ", profile.Streams.Select(sp => sp.Stream))}");

                isInitialized = true;
                lastFrame = new Mat();
                humanDetected = false;
                trackedHumanId = null;
                lastDetectionTime = 0;
                lastMessageTime = 0;
                yoloModel = InitializeYoloModel("yolov8n.onnx");
                tracker = InitializeByteTracker(new { track_thresh = 0.3f, track_buffer = 30, match_thresh = 0.7f, aspect_ratio_thresh = 1.6f, min_box_area = 10, mot20 = false });

                Debug.Log("[ImageCaptureModel] Initialized with RealSense");
            }
            catch (Exception e)
            {
                Debug.LogError($"[ImageCaptureModel] Initialization failed: {e.Message}");
                isInitialized = false;
            }
        }

        public async Task<(Texture2D Image, bool HumanDetected, string TrackId)> CaptureImage()
        {
            Debug.Log("[ImageCaptureModel] Starting CaptureImage");
            if (!isInitialized)
            {
                Debug.LogError("[ImageCaptureModel] Not initialized");
                return (null, false, null);
            }

            int maxRetries = 3;
            int retryCount = 0;

            while (retryCount < maxRetries)
            {
                try
                {
                    (byte[] frameData, int width, int height) = await Task.Run(() =>
                    {
                        lock (lockObject)
                        {
                            if (pipeline == null)
                            {
                                Debug.LogError("[ImageCaptureModel] Pipeline is null");
                                return (null, 0, 0);
                            }
                            Debug.Log($"[ImageCaptureModel] Waiting for RealSense frames (attempt {retryCount + 1})");
                            using (var frames = pipeline.WaitForFrames(10000))
                            {
                                var colorFrame = frames.ColorFrame;
                                if (colorFrame == null)
                                {
                                    Debug.LogWarning("[ImageCaptureModel] No color frame");
                                    return (null, 0, 0);
                                }

                                int w = colorFrame.Width;
                                int h = colorFrame.Height;
                                byte[] data = new byte[w * h * 3];
                                colorFrame.CopyTo(data);
                                colorFrame.Dispose();
                                return (data, w, h);
                            }
                        }
                    });

                    if (frameData == null)
                    {
                        retryCount++;
                        if (retryCount < maxRetries)
                        {
                            Debug.LogWarning($"[ImageCaptureModel] Frame capture failed, retrying ({retryCount}/{maxRetries})");
                            await Task.Delay(100);
                            continue;
                        }
                        Debug.LogError("[ImageCaptureModel] All retry attempts failed");
                        return (null, false, null);
                    }

                    Mat frame = new Mat(height, width, MatType.CV_8UC3);
                    System.Runtime.InteropServices.Marshal.Copy(frameData, 0, frame.Data, frameData.Length);

                    // 上下翻转图像
                    Mat flippedFrame = new Mat();
                    Cv2.Flip(frame, flippedFrame, FlipMode.X);
                    
                    // 将翻转后的图像数据复制回frameData
                    byte[] flippedData = new byte[width * height * 3];
                    System.Runtime.InteropServices.Marshal.Copy(flippedFrame.Data, flippedData, 0, flippedData.Length);
                    frameData = flippedData;

                    float currentTime = Time.time;
                    bool personDetected = false;
                    string newTrackId = null;
                    if (currentTime - lastDetectionTime >= 1f)
                    {
                        Debug.Log("[ImageCaptureModel] Running YOLO detection");
                        var startTime = Time.realtimeSinceStartup;
                        var detections = await Task.Run(() => RunYoloDetection(flippedFrame));
                        Debug.Log($"[ImageCaptureModel] YOLO detection took {Time.realtimeSinceStartup - startTime:F3}s");
                        personDetected = detections.Any(d => d.Class == 0);
                        if (personDetected)
                        {
                            var outputs = tracker.Update(detections);
                            newTrackId = outputs.FirstOrDefault()?.TrackId;
                        }
                        lastDetectionTime = currentTime;
                    }

                    if (personDetected)
                    {
                        humanDetected = true;
                        trackedHumanId = newTrackId ?? Guid.NewGuid().ToString();
                        lastMessageTime = currentTime;
                    }
                    else if (currentTime - lastMessageTime >= 1f)
                    {
                        humanDetected = false;
                        trackedHumanId = null;
                    }

                    Texture2D texture = new Texture2D(width, height, TextureFormat.RGB24, false);
                    texture.LoadRawTextureData(frameData);
                    texture.Apply();

                    frame.Dispose();
                    flippedFrame.Dispose();
                    Debug.Log("[ImageCaptureModel] CaptureImage completed successfully");
                    return (texture, humanDetected, trackedHumanId);
                }
                catch (Exception e)
                {
                    retryCount++;
                    Debug.LogError($"[ImageCaptureModel] Capture failed (attempt {retryCount}/{maxRetries}): {e.Message}");
                    if (retryCount < maxRetries)
                    {
                        await Task.Delay(100);
                        continue;
                    }
                    Debug.LogError("[ImageCaptureModel] All retry attempts failed");
                    return (null, false, null);
                }
            }

            Debug.LogError("[ImageCaptureModel] All retry attempts failed");
            return (null, false, null);
        }

        public void OnDestroy()
        {
            lock (lockObject)
            {
                if (pipeline != null)
                {
                    pipeline.Stop();
                    pipeline.Dispose();
                    pipeline = null;
                }
                if (lastFrame != null)
                {
                    lastFrame.Dispose();
                }
                isInitialized = false;
                Debug.Log("[ImageCaptureModel] Destroyed");
            }
        }

        private InferenceSession InitializeYoloModel(string modelPath)
        {
            string fullPath = System.IO.Path.Combine(Application.streamingAssetsPath, modelPath);
            if (!System.IO.File.Exists(fullPath))
            {
                Debug.LogError($"[ImageCaptureModel] YOLO model file not found: {fullPath}");
                throw new System.IO.FileNotFoundException($"YOLO model file not found: {fullPath}");
            }

            var sessionOptions = new SessionOptions();
            bool useCuda = false;

            try
            {
                sessionOptions.AppendExecutionProvider_CUDA();
                Debug.Log("[ImageCaptureModel] 🟢 成功附加 CUDA 提供器");
                useCuda = true;
            }
            catch (Exception cudaEx)
            {
                Debug.LogWarning($"[ImageCaptureModel] ⚠️ CUDA 初始化失败，将退回 CPU 执行: {cudaEx.Message}");
                // note: 不再 throw，直接退回 CPU
            }

            // 2. 创建推理会话，若 useCuda==false 就只用 CPU Provider
            //    默认 SessionOptions 已经有 CPU Provider
            var session = new InferenceSession(fullPath, sessionOptions);

            Debug.Log($"[ImageCaptureModel] 🔍 YOLO 模型加载完成，提供器：{(useCuda ? "CUDA,CPU" : "CPU")}");

            isInitialized = true;
            return session;
            //try
            //{
            //    var session = new InferenceSession(fullPath, sessionOptions);
            //    Debug.Log("[ImageCaptureModel] YOLO model initialized successfully with CUDA");
            //    return session;
            //}
            //catch (Exception ex)
            //{
            //    Debug.LogError($"[ImageCaptureModel] Failed to initialize YOLO model: {ex.Message}\nStackTrace: {ex.StackTrace}");
            //    throw;
            //}
        }
        private SimpleTracker InitializeByteTracker(dynamic args)
        {
            return new SimpleTracker();
        }

        private Detection[] RunYoloDetection(Mat frame)
        {
            // 1. 预处理：缩放到 640×640 并转换到 RGB float [0,1]
            Mat resized = frame.Resize(new Size(640, 640));
            Mat rgb = new Mat();
            Cv2.CvtColor(resized, rgb, ColorConversionCodes.BGR2RGB);
            rgb.ConvertTo(rgb, MatType.CV_32F, 1.0 / 255.0);

            // 2. 构造张量 [1,3,640,640]
            var inputTensor = new DenseTensor<float>(new[] { 1, 3, 640, 640 });
            for (int y = 0; y < 640; y++)
            {
                for (int x = 0; x < 640; x++)
                {
                    Vec3f pix = rgb.At<Vec3f>(y, x);
                    inputTensor[0, 0, y, x] = pix.Item2; // R
                    inputTensor[0, 1, y, x] = pix.Item1; // G
                    inputTensor[0, 2, y, x] = pix.Item0; // B
                }
            }

            // 3. 推理 —— 注意这里用的是字段 yoloModel
            var inputs = new List<NamedOnnxValue>
            {
                NamedOnnxValue.CreateFromTensor("images", inputTensor)
            };
            using var results = yoloModel.Run(inputs);
            var output = results.First().AsTensor<float>();

            // 4. 后处理：读取维度并遍历第三维（框数）
            int[] dims = output.Dimensions.ToArray();  // e.g. [1,84,8400]
            Debug.Log($"[ImageCaptureModel] YOLO output dims = [{string.Join(",", dims.Select(d => d.ToString()))}]");

            int numBoxes = dims[2];  // 第三维才是候选框数量
            var detections = new List<Detection>();
            for (int i = 0; i < numBoxes; i++)
            {
                float conf = output[0, 4, i];  // 通道 4 是置信度
                if (conf > 0.5f)
                {
                    float x1 = output[0, 0, i];
                    float y1 = output[0, 1, i];
                    float x2 = output[0, 2, i];
                    float y2 = output[0, 3, i];
                    detections.Add(new Detection
                    {
                        Class = 0,
                        Confidence = conf,
                        X1 = x1,
                        Y1 = y1,
                        X2 = x2,
                        Y2 = y2
                    });
                }
            }

            return detections.ToArray();
        }

    }
}