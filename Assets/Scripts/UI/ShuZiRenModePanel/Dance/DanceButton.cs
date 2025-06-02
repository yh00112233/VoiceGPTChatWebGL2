using LKZ.Commands.Dance;
using LKZ.DependencyInject;
using LKZ.TypeEventSystem;
using UnityEngine;
using UnityEngine.UI;

namespace LKZ.ShuZiRenModePanel.Dance
{
    internal sealed class DanceButton : MonoBehaviour
    {
        [Inject]
        private ISendCommand SendCommand { get; set; }

        public int danceIndex;
        private void Start()
        {
            GetComponent<Toggle>().onValueChanged.AddListener(ison =>
            {
                if (ison)
                    SendCommand.Send(new SwitchShuZiRenDanceCommand { danceValue = danceIndex });
            });
        }
    }
}
