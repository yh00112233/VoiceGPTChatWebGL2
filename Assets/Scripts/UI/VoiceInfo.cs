using LKZ.Commands.Voice;
using LKZ.DependencyInject;
using LKZ.TypeEventSystem;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LKZ.UI
{
    public sealed class VoiceInfo : MonoBehaviour
    {
        [SerializeField]
        private Text text;

        [Inject]
        private IRegisterCommand RegisterCommand { get; set; }
        void Start()
        {
            RegisterCommand.Register<SettingVoiceRecognitionCommand>(SettingVoiceRecognitionCommandCallback);
        }

        private void OnDestroy()
        {
            RegisterCommand.UnRegister<SettingVoiceRecognitionCommand>(SettingVoiceRecognitionCommandCallback);

        }
        private void SettingVoiceRecognitionCommandCallback(SettingVoiceRecognitionCommand obj)
        {
            text.text= obj.IsStartVoiceRecognition ? "正在识别" : "正在回答";
        }
    }
}