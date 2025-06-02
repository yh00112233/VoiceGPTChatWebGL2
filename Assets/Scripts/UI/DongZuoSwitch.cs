using LKZ.DependencyInject;
using LKZ.Rolle;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace LKZ.UI
{
    internal class DongZuoSwitch : MonoBehaviour, DIStartInterface
    {
        public int dongzuo;
        RolleManager rolleManager;

        public void OnStart()
        {
            GetComponent<Toggle>().onValueChanged.AddListener(ToggleValueCallback);

            rolleManager = Object.FindFirstObjectByType<RolleManager>();

        }

        private void ToggleValueCallback(bool arg0)
        {
            if (arg0)
                rolleManager.RolleControl .SetDongZuo(dongzuo);
        }
         
    }
}
