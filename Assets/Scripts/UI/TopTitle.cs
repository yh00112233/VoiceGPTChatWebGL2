using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace LKZ.UI
{
    public sealed class TopTitle : MonoBehaviour
    {
        void Start()
        {
            (transform as RectTransform).anchoredPosition = new Vector2(0, -GetStatusBarHeight());
        }


        private int GetStatusBarHeight()
        {
#if UNITY_ANDROID&&!UNITY_EDITOR
            using (AndroidJavaClass unityPlayerClass = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            {
                AndroidJavaObject currentActivity = unityPlayerClass.GetStatic<AndroidJavaObject>("currentActivity");
                AndroidJavaObject window = currentActivity.Call<AndroidJavaObject>("getWindow");
                AndroidJavaObject decorView = window.Call<AndroidJavaObject>("getDecorView");

                // 获取系统UI可见性标志
                int uiFlags = decorView.Call<int>("getSystemUiVisibility");

                // 判断状态栏是否可见
                bool isStatusBarVisible = (uiFlags & 0x00000004) == 0;

                if (isStatusBarVisible)
                {
                    AndroidJavaObject rect = new AndroidJavaObject("android.graphics.Rect");
                    decorView.Call("getWindowVisibleDisplayFrame", rect);

                    // 计算状态栏高度
                    int statusBarHeight = rect.Get<int>("top");
                    return statusBarHeight;
                }
            }
#endif
            return 0;
        }

    }
}