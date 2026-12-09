using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace TheCookedWorks
{
    /// <summary>
    /// Keeps the demo scenes working in projects that use the Input System package only:
    /// when the old Input Manager is disabled it swaps the EventSystem's StandaloneInputModule
    /// for the Input System UI module before the first frame. Projects with the old Input Manager are left alone.
    /// </summary>
    [AddComponentMenu("The Cooked Works/Input Module Fix")]
    [DefaultExecutionOrder(-1000)]
    public class TCWInputFix : MonoBehaviour
    {
        void Awake()
        {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            var legacy = GetComponent<StandaloneInputModule>();
            if (legacy == null) return;
            var type = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (type == null) return;
            DestroyImmediate(legacy);
            gameObject.AddComponent(type);
#endif
        }
    }
}
