using LKZ.DependencyInject;
using LKZ.UI.Info;
using LKZ.Utilitys;
using UnityEngine;
using UnityEngine.UI;

namespace LKZ.UI.Events
{
    [RequireComponent(typeof(Button))]
    internal sealed class ButtonCopyTextClipboard : MonoBehaviour, DIStartInterface
    {
        public string copyText;

        [Inject]
        private IInfo Info { get;set; }
        public void OnStart()
        {
            GetComponent<Button>().onClick.AddListener(ButtonClick);
        }

        private void ButtonClick()
        {
            Clipboard.CopyClipboard(copyText);
            Info.Show("复制成功");
        }
    }
}
