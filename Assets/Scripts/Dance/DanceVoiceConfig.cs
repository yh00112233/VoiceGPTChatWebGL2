using LKZ.DependencyInject;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace LKZ.Dance
{
    [CreateAssetMenu(fileName = "DanceVoiceConfig", menuName = "创建舞蹈音频配置表")]
    internal sealed class DanceVoiceConfig : DIScriptableObject
    {
        [SerializeField,TextArea]
        private string[] voiceUri;

        private AudioClip[] clips;
        public override void InjectBinding(IRegisterBinding registerBinding)
        {
            registerBinding.Binding<DanceVoiceConfig>().To(this);

            clips = new AudioClip[voiceUri.Length];
        }

        public IEnumerator GetAudioClip(int index)
        {
            if (clips[index] == null)
            { 
                using (var request = UnityWebRequestMultimedia.GetAudioClip(voiceUri[index], AudioType.MPEG))
                {
                    var resultResult = request.SendWebRequest();
                    while (!resultResult.isDone)
                    {
                        yield return null;
                    } 
                    clips[index] = DownloadHandlerAudioClip.GetContent(request);
                }
            }

            yield return clips[index];
        }
    }
}
