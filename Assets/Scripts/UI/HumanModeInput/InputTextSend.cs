using LKZ.Chat.Commands;
using LKZ.Commands.Chat;
using LKZ.Commands.Mode;
using LKZ.Commands.Voice;
using LKZ.DependencyInject;
using LKZ.TypeEventSystem;
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace LKZ.UI.HumanModeInput
{
    internal class InputTextSend : MonoBehaviour, DIAwakeInterface
    {
        [Inject]
        private ISendCommand SendCommand { get; set; }

        [Inject]
        private IRegisterCommand RegisterCommand { get; set; }

        public InputField inputField;

        private VoiceRecognitionResultCommand voiceRecognitionResult = new VoiceRecognitionResultCommand();

        bool isSend;

        public Button sendButton;
        public void OnAwake()
        {  
            RegisterCommand.Register<GenerateFinishCommand>(GenerateFinishCommandCallback);
            RegisterCommand.Register<AddChatContentCommand>(AddChatContentCommandCallback);

            inputField.onSubmit.AddListener(InputFieldSubmitCallback);

            sendButton.onClick.AddListener(ButtonClickCallBack);
        } 

        private void AddChatContentCommandCallback(AddChatContentCommand command)
        {
            if (command.infoType == Enum.InfoType.ChatGPT)
            {
                isSend = false;
            }
        }

        private void GenerateFinishCommandCallback(GenerateFinishCommand command)
        {
            isSend = true;
        }

        private void InputFieldSubmitCallback(string arg0)
        {
            if (isSend)
                ButtonClickCallBack();
        }
         
        private void ButtonClickCallBack()
        {
            if (string.IsNullOrWhiteSpace(inputField.text))
                return;

            StopAllCoroutines();
            StartCoroutine(SendCoroutine());
        }

        IEnumerator SendCoroutine()
        {
            isSend = false;

            voiceRecognitionResult.text = inputField.text;
            voiceRecognitionResult.IsComplete = false;

            inputField.text = string.Empty;

            SendCommand.Send(voiceRecognitionResult);

            yield return null;
            yield return null;
            yield return null;

            voiceRecognitionResult.text = string.Empty;
            voiceRecognitionResult.IsComplete = true;

            SendCommand.Send(voiceRecognitionResult);

        }
    }
}
