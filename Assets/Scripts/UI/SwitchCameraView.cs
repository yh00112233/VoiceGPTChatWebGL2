using LKZ.Commands.Camera;
using LKZ.DependencyInject;
using LKZ.TypeEventSystem;
using UnityEngine;
using UnityEngine.UI;

namespace LKZ.UI
{
    public sealed class SwitchCameraView : MonoBehaviour
    {

        [Inject]
        private ISendCommand SendCommand { get; set; }

        private void Start()
        {
            GetComponent<Button>().onClick.AddListener(() => SendCommand.Send(new SwitchCameraCommand()));
        }
    }
}
