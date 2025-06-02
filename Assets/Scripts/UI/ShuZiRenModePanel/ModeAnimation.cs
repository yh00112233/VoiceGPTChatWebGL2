using LKZ.Commands.Mode;
using LKZ.DependencyInject;
using LKZ.Enum;
using LKZ.TypeEventSystem;
using System.Collections;
using UnityEngine;

namespace LKZ.UI.ShuZiRenModePanel
{
    [RequireComponent(typeof(CanvasGroup))]
    internal sealed  class ModeAnimation : MonoBehaviour, DIAwakeInterface
    { 
        [Inject]
        private IRegisterCommand RegisterCommand { get; set; }

        public float speed = 1f;

        public Vector2 showPos, hidePos;

        public ShuZiRenModeType showMode;

        CanvasGroup canvasGroup;
        RectTransform rectTransform;
        public void OnAwake()
        {
            rectTransform = transform as RectTransform;
            canvasGroup = GetComponent<CanvasGroup>();

            RegisterCommand.Register<SwitchShuZiRenModeCommand>(SwitchShuZiRenModeCommandCallback); 
        }

        private void SwitchShuZiRenModeCommandCallback(SwitchShuZiRenModeCommand command)
        {
            StopAllCoroutines();
            if (command.modeType == this.showMode)
            {
                StartCoroutine(AnimationCoroutine(showPos, 1f));
            }
            else
            {
                StartCoroutine(AnimationCoroutine(hidePos, 0f)); 
            }
        }

        private IEnumerator AnimationCoroutine(Vector2 targetPos,float targetAlpha)
        {
            var currentPos = rectTransform.anchoredPosition;
            var currentAlpha = canvasGroup.alpha;

            float t = 0;
            while (t<1f)
            {
                t += Time.deltaTime *  speed;
                t = Mathf.Clamp01(t);

                currentPos = Vector3.Lerp(currentPos, targetPos, t);
                rectTransform.anchoredPosition = currentPos;
                canvasGroup.alpha = Mathf.SmoothStep(currentAlpha, targetAlpha, t);

                yield return null;
            }
        }
    }
}
