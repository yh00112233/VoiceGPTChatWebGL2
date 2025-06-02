using LKZ.Commands.Mode;
using LKZ.DependencyInject;
using LKZ.Enum;
using LKZ.TypeEventSystem;
using System;
using System.Collections;
using UnityEngine;

namespace LKZ.UI.ShuZiRenModePanel
{
    internal sealed class ModePanel : MonoBehaviour, DIAwakeInterface
    {
        [Serializable]
        public sealed class PanelStruct
        {
            public RectTransform rectTransform;
            public float speed;

            internal CanvasGroup canvasGroup;

            public Vector2 showPos, hidePos;
        }

        [Inject]
        private IRegisterCommand RegisterCommand { get; set; }

        public PanelStruct chat, dance,biaoqing,dongzuo;

        PanelStruct lastShow;
        public void OnAwake()
        {
            chat.canvasGroup = chat.rectTransform.GetComponent<CanvasGroup>();
            dance.canvasGroup = dance.rectTransform.GetComponent<CanvasGroup>();
            biaoqing.canvasGroup = biaoqing.rectTransform.GetComponent<CanvasGroup>();
            dongzuo.canvasGroup = dongzuo.rectTransform.GetComponent<CanvasGroup>();

            RegisterCommand.Register<SwitchShuZiRenModeCommand>(SwitchShuZiRenModeCommandCallback);

            lastShow = chat;
        }
         
        private void SwitchShuZiRenModeCommandCallback(SwitchShuZiRenModeCommand command)
        {
            StopAllCoroutines();
            switch (command.modeType)
            {
                case ShuZiRenModeType.Chat:
                    StartCoroutine(ModeSwitchCoroutine(lastShow, chat));
                    lastShow = chat;
                    break;
                case ShuZiRenModeType.Dance:
                    StartCoroutine(ModeSwitchCoroutine(lastShow, dance));
                    lastShow = dance; 
                    break;
                case ShuZiRenModeType.biaoqing:
                    StartCoroutine(ModeSwitchCoroutine(lastShow, biaoqing));
                    lastShow = biaoqing; 
                    break;
                case ShuZiRenModeType.dongzuo:
                    StartCoroutine(ModeSwitchCoroutine(lastShow, dongzuo));
                    lastShow = dongzuo;
                    break;
            }
        }

        private IEnumerator ModeSwitchCoroutine(PanelStruct hide, PanelStruct show)
        {
            float t = 0;

            var currentHidePos = hide.rectTransform.anchoredPosition;
            var currentAlpha = hide.canvasGroup.alpha;
            while (t < 1f)
            {
                t += Time.deltaTime * hide.speed;
                t = Mathf.Clamp01(t);

                currentHidePos = Vector3.Slerp(currentHidePos, hide.hidePos, t);
                hide.rectTransform.anchoredPosition = currentHidePos;
                hide.canvasGroup.alpha = Mathf.SmoothStep(currentAlpha, 0, t);
                yield return null;
            }

            t = 0;

            var currentShowPos = show.rectTransform.anchoredPosition;
            var currentShowAlpha = show.canvasGroup.alpha;
            while (t < 1f)
            {
                t += Time.deltaTime * show.speed;
                t = Mathf.Clamp01(t);

                currentShowPos = Vector3.Slerp(currentShowPos, show.showPos, t);
                show.rectTransform.anchoredPosition = currentShowPos;
                show.canvasGroup.alpha = Mathf.SmoothStep(currentShowAlpha, 1, t);
                yield return null;
            }
        }

      
    }
}
