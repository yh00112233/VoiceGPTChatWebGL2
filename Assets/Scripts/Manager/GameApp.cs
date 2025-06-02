using LKZ.Chat.Commands;
using LKZ.Commands.Chat;
using LKZ.Commands.Dance;
using LKZ.Commands.Mode;
using LKZ.Commands.Voice;
using LKZ.DependencyInject;
using LKZ.Logics;
using LKZ.Models;
using LKZ.TypeEventSystem;
using LKZ.Voice;
using System;
using System.Collections;
using UnityEngine;

namespace LKZ.Manager
{

    public sealed class GameApp : MonoBehaviour, DIAwakeInterface, IDRegisterBindingInterface
    {
        [SerializeField, TextArea]
        private string StartContent =
@"我是一个由留白开发的GPT聊天机器人
你可以语音和我聊天
如果你有其他需求，请联系";

        private ImageAnalyzerLogic imageAnalyzerLogic;
        private VoiceRecognizerModel voiceRecognizer;
        private LLMLogic llgLogic;

        [Inject]
        private ISendCommand SendCommand { get; set; }
        private bool isStarted = false;
        public void DIRegisterBinding(IRegisterBinding registerBinding)
        {
            registerBinding.Binding<MonoBehaviour>().To(this);


            voiceRecognizer = new VoiceRecognizerModel();
            registerBinding.Binding<VoiceRecognizerModel>().To(voiceRecognizer);

            llgLogic = new LLMLogic();
            registerBinding.Binding<LLMLogic>().To(llgLogic);
            imageAnalyzerLogic = new ImageAnalyzerLogic(); // 新增
            registerBinding.Binding<ImageAnalyzerLogic>().To(imageAnalyzerLogic);
            var imageCaptureModel = new ImageCaptureModel();
            registerBinding.Binding<ImageCaptureModel>().To(imageCaptureModel);

        }

        void DIAwakeInterface.OnAwake()
        {
            Application.runInBackground = true;

            Input.backButtonLeavesApp = true;

            Screen.sleepTimeout = SleepTimeout.NeverSleep;


            Screen.fullScreen = false;


        }

        private IEnumerator Start()
        {
            //调用js通知Unity启动完成
#if !UNITY_EDITOR && UNITY_WEBGL
            Application.ExternalCall("UnityStartCallback");
#endif


            if (isStarted)
            {
                Debug.LogWarning("[GameApp] Start already called, skipping");
                yield break;
            }
            try
            {
                System.Diagnostics.Process.Start("python", "init_respeaker.py");
            }
            catch (Exception ex)
            {
                Debug.LogWarning("启动 ReSpeaker 初始化脚本失败: " + ex.Message);
            }
            isStarted = true;
            SceneDependencyInjectContextManager.Instance.InjectProperty(voiceRecognizer);
            SceneDependencyInjectContextManager.Instance.InjectProperty(llgLogic);
            SceneDependencyInjectContextManager.Instance.InjectProperty(imageAnalyzerLogic);
            voiceRecognizer.Initialized();
            Debug.Log("ASR Model Initialized");
            llgLogic.Initialized();
            imageAnalyzerLogic.Initialized();
            SendCommand.Send(new AddChatContentCommand { infoType = Enum.InfoType.ChatGPT, _addTextAction = value => value.Invoke(StartContent) });
            SendCommand.Send(new GenerateFinishCommand { });//生成完成命令

            SendCommand.Send(new SwitchShuZiRenModeCommand { modeType = Enum.ShuZiRenModeType.Chat });
            yield return null;
            yield return null;
            SendCommand.Send(new SwitchShuZiRenInputModeCommand { switchShuZiRenInputModeType = SwitchShuZiRenInputModeType.Voice });

        }
        private void OnDestroy()
        {
            voiceRecognizer.OnDestroy();
            //imageAnalyzerLogic.OnDestroy();
        }
    }
}
