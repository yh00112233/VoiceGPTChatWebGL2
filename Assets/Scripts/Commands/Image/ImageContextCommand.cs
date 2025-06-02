using UnityEngine;
using LKZ.TypeEventSystem;

namespace LKZ.Commands.Image
{
    // 定义一个命令类型，用于将图像分析结果作为上下文传递给对话系统
    // 不直接显示在对话界面中
    public struct ImageContextCommand
    {
        // 图像分析的结果作为上下文信息
        public string context;
        
        // 用户的原始查询
        public string userQuery;
        
        // 分析是否成功
        public bool isSuccess;
    }
} 