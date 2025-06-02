using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace LKZ.Animation
{
    public class TriggerAnimation : MonoBehaviour 
    {
        [Serializable]
        public sealed class AnimationStruct
        {
            public RectTransform rectTransform;
            public Vector3 StartPos;
            public Vector3 EndPos;
        }

        public AnimationStruct animationStructs;

        public float speed = 2;

        public void ToEnd()
        {
            StopAllCoroutines();
            StartCoroutine(AnimationCoroutine(animationStructs.EndPos));
        }

        public void ToStart()
        {
            StopAllCoroutines();
            StartCoroutine(AnimationCoroutine(animationStructs.StartPos));
        }

        IEnumerator AnimationCoroutine(Vector3 target)
        {
            float t = 0;
            var currentPos = animationStructs.rectTransform.anchoredPosition;
            while (t < 1f)
            {
                t += Time.deltaTime*speed;
                t = Mathf.Clamp01(t);
                animationStructs.rectTransform.anchoredPosition = Vector3.Lerp(currentPos, target,Mathf.SmoothStep(0,1, t));
                yield return null;
                 
            }
        }
    }
}
