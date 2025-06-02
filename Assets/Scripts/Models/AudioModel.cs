using LKZ.DependencyInject;
using LKZ.Rolle;
using LKZ.TypeEventSystem;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace LKZ.Models
{
    /// <summary>
    /// 音频模块
    /// </summary> 
    public sealed class AudioModel : MonoBehaviour, IDRegisterBindingInterface
    {
        private RolleManager rolleManager;
         

        public bool IsPlaying => rolleManager.AudioSource.isPlaying;
        public float Time => rolleManager.AudioSource.time;
         

        private void Awake()
        {
            rolleManager = UnityEngine.Object.FindFirstObjectByType<RolleManager>(); 
        }

        void IDRegisterBindingInterface.DIRegisterBinding(IRegisterBinding registerBinding)
        {
            registerBinding.Binding<AudioModel>().To(this);
        }

        public void Play(AudioClip clip)
        {
            rolleManager.AudioSource.clip = clip;
            rolleManager.AudioSource.Play();
        }

        public void Stop() => rolleManager.AudioSource.Stop();

#if UNITY_EDITOR
        AudioSource _noneAudioSource;
        AudioSource AudioSource
        {
            get
            {
                if (object.ReferenceEquals(_noneAudioSource, null))
                {
                    _noneAudioSource = UnityEngine.Object.FindFirstObjectByType<AudioSource>();
                }
                return _noneAudioSource;
            }
        }
#endif
    }
}
