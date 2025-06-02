using UnityEngine;

namespace LKZ.Utilitys
{
    internal static  class Log
    {
        public static void Print(string mess)
        {
            Debug.Log(mess + "frameCount" + Time.frameCount);
        }
    }
}
