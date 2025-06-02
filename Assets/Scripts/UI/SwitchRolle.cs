using LKZ.Commands.Rolle;
using LKZ.DependencyInject;
using LKZ.Rolle;
using LKZ.TypeEventSystem;
using UnityEngine;
using UnityEngine.UI;

namespace LKZ.UI
{
    public sealed class SwitchRolle : MonoBehaviour
    {
        public string roleName;

        [Inject]
        private ISendCommand SendCommand { get; set; }

        [Inject]
        private IRegisterCommand RegisterCommand { get; set; }
         

        private void Start()
        {
            if (string.IsNullOrEmpty(roleName))
                return;

            GetComponent<Toggle>().onValueChanged.AddListener(ison =>
            {
                if (ison)
                    SendCommand.Send(new SwitchRolleCommand { roleName = this.roleName });
            });

        }
    }
}
