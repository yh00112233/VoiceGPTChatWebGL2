using LKZ.DependencyInject;
using System;
using UnityEngine;
using UnityEngine.UI;

namespace LKZ.UI
{
    public class TogglePanelSwitch : MonoBehaviour, DIStartInterface
    {
        [Serializable]
        public sealed class ToggleStruct
        {
            public Toggle toggle;
            public GameObject go;
            public bool isDefault;
        }

        public ToggleStruct[] toggleStructs;
        public void OnStart()
        {
            Toggle defaultToggle = null;
            for (int i = 0; i < toggleStructs.Length; i++)
            {
                int temp = i;
                toggleStructs[temp].toggle.onValueChanged.AddListener(toggleStructs[temp].go.SetActive);

                if (toggleStructs[temp].isDefault)
                    defaultToggle = toggleStructs[temp].toggle;
            }
            if (defaultToggle != null)
            {
                if (defaultToggle.isOn)
                    defaultToggle.onValueChanged.Invoke(true);
                else
                {
                    defaultToggle.isOn = true;
                }
            }
        }
    }
}
