using LKZ.GPT;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace LKZ.UI.RoleSetting
{
    internal class RoleSettingPanel : MonoBehaviour
    {
        private IEnumerator Start()
        {
            yield return null;
            var id = LLM.GetRoleSetting(out var role, out var title);

            if (id)
            {
                bool isInvoke = false;
                foreach (Transform item in base.transform.GetChild(0))
                {
                    var temp = item.GetComponent<RoleSettingToggleButton>();
                    if (title == temp.title)
                    {
                        var toogle = item.GetComponent<Toggle>();
                        toogle.isOn = true;
                        toogle.onValueChanged.Invoke(true);
                        isInvoke = true;
                    }
                }

                if (!isInvoke)
                    SetDefault();
            }
            else
            {
                SetDefault();
            }

        }

        void SetDefault()
        {
            foreach (Transform item in base.transform.GetChild(0))
            {
                var temp = item.GetComponent<RoleSettingToggleButton>();
                if (temp.defaultSelect)
                {
                    var toogle = item.GetComponent<Toggle>();

                    toogle.isOn = true;
                    toogle.onValueChanged.Invoke(true);
                }
            }
        }
    }
}
