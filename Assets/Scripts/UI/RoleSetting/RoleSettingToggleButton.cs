using LKZ.Commands.Chat;
using LKZ.DependencyInject;
using LKZ.Enum;
using LKZ.TypeEventSystem;
using LKZ.UI.Info;
using UnityEngine;
using UnityEngine.UI;

namespace LKZ.UI.RoleSetting
{
    internal sealed class RoleSettingToggleButton : MonoBehaviour, DIStartInterface
    {
        [Inject]
        private ISendCommand SendCommand { get; set; }

        [TextArea]
        public string role = "你是木子李，你的职业是程序员，你来自湛江，你现在住广州，你会Unity游戏引擎和CSharp，你是一名男生。你的性格特点：智慧、睿智、耐心，善于解答问题。回答问题时请不要使用任何表情符号，保持正式语气，不要添加emoji或其他表情。";
        public string title = "你是木子李，你的职业是程序员";
        public string switchShowText;
        [Inject]
        private IInfo Info { get; set; }

        public bool defaultSelect;


        public LLMType llmType = LLMType.Kimi;

        public void OnStart()
        {
            var toggle = GetComponent<Toggle>();
            toggle.onValueChanged.AddListener(ToggleClick);
            if (toggle.isOn)
                ToggleClick(true);
        }

        private void ToggleClick(bool arg0)
        {
            if (arg0)
            {
                SendCommand.Send(new RoleSettingCommand { role = role, title = title, LLMType = llmType });
                Info.Show(switchShowText);
            }
        }
    }
}
