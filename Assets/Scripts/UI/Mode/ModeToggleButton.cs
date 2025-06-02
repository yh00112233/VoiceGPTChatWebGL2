using LKZ.Commands.Mode;
using LKZ.DependencyInject;
using LKZ.Enum;
using LKZ.TypeEventSystem;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace LKZ.UI.Mode
{
    internal sealed class ModeToggleButton : MonoBehaviour
    {
        [Inject]
        private ISendCommand SendCommand { get; set; }

        public ShuZiRenModeType modeType;

        private bool _ison;
        private IEnumerator Start()
        {
            Toggle toggle = GetComponent<Toggle>();
            toggle.onValueChanged.AddListener(ison =>
            {
                if (ison)
                {
                    if (!_ison)
                    {
                        SendCommand.Send(new SwitchShuZiRenModeCommand { modeType = modeType });
                        _ison = ison;
                    }
                }
                else
                {
                    _ison = false;
                }
            });

            yield return null;
            _ison = toggle.isOn;
        }
    }
}
