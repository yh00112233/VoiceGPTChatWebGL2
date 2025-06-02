using LKZ.DependencyInject;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace LKZ.UI.Info
{
    public interface IInfo
    {
        public void Show(string mes);
    }
    internal class Info : MonoBehaviour, IDRegisterBindingInterface, IInfo, DIStartInterface
    {
        [Tooltip("底图扩展大小，就是多多少大小")]
        public Vector2 imageAddSize;
        public RectTransform image;
        public Text text;

        public float delayHide = 3f;

        public CanvasGroup image_CanvasGroup;

        private WaitForSeconds delayHide_Wait;

        void IDRegisterBindingInterface.DIRegisterBinding(IRegisterBinding registerBinding)
        {
            registerBinding.Binding<IInfo>().To(this);
        }

        void DIStartInterface.OnStart()
        {
            delayHide_Wait = new WaitForSeconds(delayHide);
        }

        void IInfo.Show(string mes)
        {
            StopAllCoroutines();
            StartCoroutine(ShowMes(mes));
        }

        private IEnumerator ShowMes(string mes)
        {
            text.text = mes;
            StartCoroutine(AlphaAnimation(0, 1));
            yield return null;
            var size = text.rectTransform.rect.size;
            image.sizeDelta = size + imageAddSize;

            yield return delayHide_Wait;
            StartCoroutine(AlphaAnimation(image_CanvasGroup.alpha, 0));
        }

        private IEnumerator AlphaAnimation(float currentValue, float target)
        {
            float t = 0;
            while (t < 1f)
            {
                t += Time.deltaTime * 2;
                t = Mathf.Clamp01(t);

                image_CanvasGroup.alpha = Mathf.Lerp(currentValue, target, t);
                yield return null;
            }
        }


    }
}
