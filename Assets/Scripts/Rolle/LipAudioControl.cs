using System;
using UnityEngine;

namespace LKZ.Rolle
{
    internal sealed class LipAudioControl : MonoBehaviour
    {
        [Serializable]
        public sealed class SkinnedStruct
        {
            public SkinnedMeshRenderer SkinnedMeshRenderer;
            public int index;

            public float min, max;

            private float currentValue;
            private float targetValue;

            public void SetTargetValue(float value)
            {
                value = Mathf.Clamp01(value);
                targetValue = Mathf.Lerp(min, max, value);
            }

            public void Update(in float switchSpeed)
            {
                currentValue = Mathf.Lerp(currentValue, targetValue, Time.deltaTime * switchSpeed);
                SkinnedMeshRenderer.SetBlendShapeWeight(index, currentValue);
            }
        }

        public SkinnedStruct[] skinneds;

        public float switchSpeed;

        static readonly float[] spectrumData = new float[1024 * 1024];
         
        int lastSamplesPos;

        AudioSource audioSource;

        private AudioClip currnetClip;
        private void Awake()
        {
            audioSource = GetComponent<AudioSource>();
        }

        private void Update()
        {
            for (int i = 0; i < skinneds.Length; i++)
            {
                skinneds[i].Update(switchSpeed);
            }

            if (audioSource.clip == null)
                return;

            if (currnetClip != audioSource.clip)
            {
                currnetClip = audioSource.clip;
                currnetClip.GetData(spectrumData, 0);
                lastSamplesPos = 0;
            }
            int timeSamples = audioSource.timeSamples;

            int count = Mathf.Abs(timeSamples - lastSamplesPos);

            if (count > 0)
            {
                float sum = 0f;
                for (int i = lastSamplesPos; i < timeSamples; i++)
                {
                    if (i >= spectrumData.Length)
                        break;

                    spectrumData[i] *= 5;
                    // 计算振幅（绝对值）
                    sum += Mathf.Abs(spectrumData[i]);
                }
                lastSamplesPos = timeSamples;


                // 计算平均振幅
                float averageAmplitude = sum / count;

                for (int i = 0; i < skinneds.Length; i++)
                {
                    skinneds[i].SetTargetValue(averageAmplitude);
                }
            }


        }
    }
}
