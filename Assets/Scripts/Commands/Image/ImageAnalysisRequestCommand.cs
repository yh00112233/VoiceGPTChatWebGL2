using UnityEngine;
using LKZ.TypeEventSystem;

namespace LKZ.Commands.Image
{
    // 定义一个命令用于请求图像分析
    public struct ImageAnalysisRequestCommand
    {
        // 用户的原始查询
        public string userQuery;
        
        // 自定义的图像分析提示词
        public string customPrompt;
        
        // 是否保存处理结果到对话历史
        public bool saveToHistory;
    }
} 