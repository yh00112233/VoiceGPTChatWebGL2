using LKZ.DependencyInject;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace LKZ.UI
{
    /// <summary>
    /// ×ÊÖúÃæ°å
    /// </summary>
    public sealed class SubsidizePanel : MonoBehaviour, DIAwakeInterface
    {
        public AnimationCurve animationCurve;
        public float speed = 0.05f;

        private Vector3 showPos, noShowPos;
        private CanvasGroup canvasGroup;


        void DIAwakeInterface.OnAwake()
        {
            noShowPos = new Vector3(-Screen.width / 2, -Screen.height / 2, 0);

            canvasGroup = GetComponent<CanvasGroup>();
        }

        public void Show()
        {
            gameObject.SetActive(true);

            StopAllCoroutines();
            StartCoroutine(AnimationCoroutine(showPos,Vector3.one, 1, () => this.canvasGroup.interactable = true)); ;
        }

        public void Cancel()
        {
            this.canvasGroup.interactable = false; 

            StopAllCoroutines();
            StartCoroutine(AnimationCoroutine(noShowPos,Vector3.zero, 0, () => gameObject.SetActive(false)));
        }

        private IEnumerator AnimationCoroutine(Vector3 targetPos,Vector3 targetScale, float alpha, Action finishCallback)
        {
            float t = 0;
            Vector3 currentPos = transform.localPosition;
            Vector3 currentScale = transform.localScale;
            float currentAhpla = this.canvasGroup.alpha;

            while (t <= 1f)
            {
                t += speed;

                float value = animationCurve.Evaluate(t);
                this.canvasGroup.alpha = Mathf.Lerp(currentAhpla, alpha, value);
                this.transform.localPosition = Vector3.Lerp(currentPos, targetPos, value);
                this.transform.localScale = Vector3.Lerp(currentScale, targetScale, value);

                yield return null;
            }

            finishCallback.Invoke();
        }


    }
}