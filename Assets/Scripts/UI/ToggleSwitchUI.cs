using System;
using UnityEngine;
using UnityEngine.UI;

namespace LKZ.UI
{
    internal sealed  class ToggleSwitchUI:MonoBehaviour
    {
        public static  int  TexID = Shader.PropertyToID("_MainTex");

        [Serializable]
        public sealed class SpriteItem
        {
            public Image image;
            public Sprite sprite;
        }

        [Serializable]
        public sealed class MaterialItem
        {
            public Material  material;
            public Texture2D texture;
        }

        public SpriteItem[] spriteItems;
        public MaterialItem[]  materialItems;

        private void Start()
        {
            Toggle toggle = GetComponent<Toggle>();
           toggle.onValueChanged.AddListener(ison =>
            {
                if (ison)
                {
                    foreach (var item in spriteItems) {

                        item.image.sprite = item.sprite;
                    }

                    foreach (var item in materialItems)
                    {
                        item.material.SetTexture(TexID, item.texture);
                    }
                }
            });

            if(toggle.isOn)
            {
                toggle.onValueChanged.Invoke(true);
            }
        }

    }
}
