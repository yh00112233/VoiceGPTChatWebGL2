using UnityEditor;
using UnityEngine;

namespace LKZ.DependencyInject
{
    public class CreateSceneDependencyInjectManager
    {
        [UnityEditor.MenuItem("GameObject/LKZ/��������ע�볡������", priority = 11)]
        private static void CreateEventSystemManager()
        {
            if (UnityEngine.Object.FindFirstObjectByType<SceneDependencyInjectContextManager>() != null)
            {
                Debug.LogError("ѾһעģҪ");
            }
            else
            {
                GameObject DIContext = new GameObject(nameof(SceneDependencyInjectContextManager));
                DIContext.AddComponent<SceneDependencyInjectContextManager>();
                Selection.activeObject = DIContext;
            }
        }
    }
}
