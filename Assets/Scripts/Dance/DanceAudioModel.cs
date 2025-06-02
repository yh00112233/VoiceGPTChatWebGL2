using LKZ.Commands.Dance;
using LKZ.Commands.Mode;
using LKZ.DependencyInject;
using LKZ.TypeEventSystem;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Audio;

namespace LKZ.Dance
{
    internal sealed class DanceAudioModel : MonoBehaviour
    {
        [Serializable]
        public sealed class AudioStruct
        {
            public int danceIndex;
            [Tooltip("这个从表里面取的")]
            public int voiceIndex;
        }

        [Inject]
        private IRegisterCommand RegisterCommand { get; set; }

        [Inject]
        private DanceVoiceConfig voiceConfig { get; set; }

        public AudioStruct[] audioStructs;

        private AudioSource audioSource;

        private int currentDanceIndex;
        private void Start()
        {
            RegisterCommand.Register<SwitchShuZiRenModeCommand>(SwitchShuZiRenModeCommandCallback);
            RegisterCommand.Register<SwitchShuZiRenDanceCommand>(SwitchShuZiRenDanceCommandCallback);
            audioSource = GetComponent<AudioSource>();
            audioSource.loop = true;
            audioSource.volume = 0;
        }

        private void SwitchShuZiRenDanceCommandCallback(SwitchShuZiRenDanceCommand command)
        {
            StopAllCoroutines();
            currentDanceIndex = command.danceValue;
            for (int i = 0; i < audioStructs.Length; i++)
            {
                if (audioStructs[i].danceIndex == currentDanceIndex)
                {
                    StartCoroutine(PlayAudio(audioStructs[i].voiceIndex));
                    break;
                }
            }
        }

        private void SwitchShuZiRenModeCommandCallback(SwitchShuZiRenModeCommand command)
        {
            switch (command.modeType)
            {
                case Enum.ShuZiRenModeType.biaoqing:
                case Enum.ShuZiRenModeType.dongzuo:
                case Enum.ShuZiRenModeType.Chat:
                    StartCoroutine(AudioVolumeSizeCoroutine(0, audioSource.Stop)); 
                    break;
                case Enum.ShuZiRenModeType.Dance:
                    SwitchShuZiRenDanceCommandCallback(new SwitchShuZiRenDanceCommand { danceValue = this.currentDanceIndex });
                    break;
            }
        }

        private IEnumerator PlayAudio(int voiceIndex)
        {
            var ie = voiceConfig.GetAudioClip(voiceIndex);
            yield return ie;

            audioSource.clip = ie.Current as AudioClip;
            audioSource.Play();
            StartCoroutine(AudioVolumeSizeCoroutine(1, null));
        }

        private IEnumerator AudioVolumeSizeCoroutine(float targetValue,Action finishCallback)
        {
            var currentVolume = audioSource.volume;
            float t = 0;
            while (t<1f)
            {
                t += Time.deltaTime;
                t = Mathf.Clamp01(t);
                audioSource.volume= Mathf.Lerp(currentVolume, targetValue, t);
                yield return null;;
            }
            finishCallback?.Invoke();
        }
    }
}
