// Assets/Scripts/Commands/Image/ImageRecognitionResultCommand.cs
using UnityEngine;
using LKZ.TypeEventSystem; // 添加对 ITypeEvent 的命名空间引用

namespace LKZ.Commands.Image
{
    public struct ImageRecognitionResultCommand // 改为 struct
    {
        public string result;
        public bool isSuccess;
        public string errorMessage;
        public string trackId;
        public bool isFirstImage;
        public bool disableTTS; // 添加控制是否进行TTS的标志
    }
}