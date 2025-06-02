using LKZ.Commands.Mode;
using LKZ.DependencyInject;
using LKZ.TypeEventSystem;
using System.Collections;
using UnityEngine;

namespace LKZ.UI.HumanModeInput
{
    [RequireComponent(typeof(CanvasGroup))]
    internal sealed class HumanModelInputAnimation : MonoBehaviour, DIStartInterface
    {
        RectTransform rect;
        CanvasGroup canvasGroup;

        public SwitchShuZiRenInputModeType switchShuZiRenInputModeType;

        public Vector2 showPos, hidePos;

        [Inject]
        private IRegisterCommand RegisterCommand { get; set; }
        public void OnStart()
        {
            rect = transform as RectTransform;
            canvasGroup = GetComponent<CanvasGroup>();
            rect.anchoredPosition = hidePos;
            canvasGroup.alpha = 0;
            RegisterCommand.Register<SwitchShuZiRenInputModeCommand>(SwitchShuZiRenInputModeCommandCallback);
        }

        private void SwitchShuZiRenInputModeCommandCallback(SwitchShuZiRenInputModeCommand command)
        {
            StopAllCoroutines();
            var p = command.switchShuZiRenInputModeType == this.switchShuZiRenInputModeType;
            StartCoroutine(AnimationCoroutine(p ? showPos : hidePos, p ? 1 : 0));
        }

        private IEnumerator AnimationCoroutine(Vector3 targetPos, float targetAlpha)
        {
            float t = 0;
            var currentPos = rect.anchoredPosition;
            var currentAlpha = canvasGroup.alpha;
            while (t < 1f)
            {

                t += Time.deltaTime;
                t = Mathf.Clamp01(t);
                currentPos = Vector2.Lerp(currentPos, targetPos, t);
                rect.anchoredPosition = currentPos;

                currentAlpha = Mathf.Lerp(currentAlpha, targetAlpha, t);
                canvasGroup.alpha = currentAlpha;
                yield return null;
            }
        }
    }
}
