using LKZ.DependencyInject;
using System;
using UnityEngine;
using UnityEngine.UI;

namespace LKZ.UI
{
    public sealed class ToggleSwitchValueGame : MonoBehaviour, DIStartInterface
    {
        public GameObject active, onActive;

        public void OnStart()
        {
            Toggle toggle = GetComponent<Toggle>();
            toggle.onValueChanged.AddListener(ToggleValueCallbacl);
            toggle.onValueChanged.Invoke(toggle.isOn);
        }

        private void ToggleValueCallbacl(bool arg0)
        {
            active.SetActive(arg0);
            onActive.SetActive(!arg0);
        }
    }
}
