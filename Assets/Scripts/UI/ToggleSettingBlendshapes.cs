using LKZ.DependencyInject;
using LKZ.Rolle;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace LKZ.UI
{
    internal sealed class ToggleSettingBlendshapes : MonoBehaviour, DIStartInterface
    {
        public int[] bsIndex;
        RolleManager rolleManager;

        public void OnStart()
        {
            GetComponent<Toggle>().onValueChanged.AddListener(ToggleValueCallback);

            rolleManager = Object.FindFirstObjectByType<RolleManager>();

        }

        private void ToggleValueCallback(bool arg0)
        {
            StopAllCoroutines();

            foreach (var item in bsIndex)
            {
                if (item == -1)
                    return;
                StartCoroutine(SettingBlendshapes(item, arg0 ? 100 : 0));
            }
           
        }

        IEnumerator SettingBlendshapes(int index, float target)
        {
            var body = rolleManager.RolleControl .body;
            var weight = body.GetBlendShapeWeight(index);
            float t = 0;
            while (t < 1f)
            {
                t += Time.deltaTime;
                t = Mathf.Clamp01(t);
                body.SetBlendShapeWeight(index, Mathf.Lerp(weight, target, t));

                yield return null;
            }
        }
    }
}
