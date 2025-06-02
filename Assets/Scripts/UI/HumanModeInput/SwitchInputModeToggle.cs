using LKZ.Commands.Mode;
using LKZ.DependencyInject;
using LKZ.TypeEventSystem;
using UnityEngine;
using UnityEngine.UI;

namespace LKZ.UI.HumanModeInput
{
    [RequireComponent(typeof(Button))]
    internal sealed class SwitchInputModeToggle : MonoBehaviour, DIAwakeInterface
    {
        [Inject]
        private ISendCommand SendCommand { get; set; }

        public SwitchShuZiRenInputModeType switchShuZiRenInputModeType;
        public void OnAwake()
        {
            GetComponent<Button>().onClick.AddListener(ButtonClickCallback);
        }

        private void ButtonClickCallback()
        {
            SendCommand.Send(new SwitchShuZiRenInputModeCommand { switchShuZiRenInputModeType = switchShuZiRenInputModeType });
        }

    }
}
