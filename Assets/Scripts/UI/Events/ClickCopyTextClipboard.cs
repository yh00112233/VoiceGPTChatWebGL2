using LKZ.DependencyInject;
using LKZ.UI.Info;
using UnityEngine;
using UnityEngine.UI;

namespace LKZ.UI.Events
{
    [RequireComponent(typeof(Button))]
    internal sealed class ClickCopyTextClipboard : MonoBehaviour
    {
        public Text copyText;

        [Inject]
        private IInfo Info { get; set; }
        public void Start()
        {
            SceneDependencyInjectContextManager.Instance.InjectProperty(this);
            GetComponent<Button>().onClick.AddListener(ButtonClick);
        }

        private void ButtonClick()
        {
            Utilitys.Clipboard.CopyClipboard(copyText.text);
            Info.Show("复制成功");
        }
    }
}
