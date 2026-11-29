using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

/// <summary>
/// Unity 6'da sahnelerdeki yeni InputSystemUIInputModule bileşeni Unity Remote 5'ten gelen
/// dokunmatik (Input.touches) girdilerini dinlemediği için, Editör Play modunda otomatik olarak
/// hem fare hem de Unity Remote 5 çoklu-dokunmatiği (multi-touch) destekleyen StandaloneInputModule'ü devreye alır
/// ve EditorSettings.unityRemoteDevice ayarını "Any Android Device" olarak hazırlar.
/// (Gerçek Android APK / PC build çıktısını hiç etkilemez.)
/// </summary>
public static class UnityRemoteTouchBridge
{
#if UNITY_EDITOR
    private static bool sceneHookRegistered;

    [UnityEditor.InitializeOnLoadMethod]
    private static void ConfigureEditorUnityRemoteDevice()
    {
        try
        {
            var prop = typeof(UnityEditor.EditorSettings).GetProperty("unityRemoteDevice");
            if (prop != null && prop.CanRead && prop.CanWrite)
            {
                string current = prop.GetValue(null, null) as string;
                if (string.IsNullOrEmpty(current) || current == "None")
                {
                    prop.SetValue(null, "Any Android Device", null);
                }
            }
        }
        catch
        {
            // Sürüm farkı durumunda sessizce geç
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void InitBeforeScene()
    {
        Input.multiTouchEnabled = true;
        if (!sceneHookRegistered)
        {
            sceneHookRegistered = true;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InitAfterScene()
    {
        EnableUnityRemoteCompatibleEventSystems();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnableUnityRemoteCompatibleEventSystems();
    }

    private static void EnableUnityRemoteCompatibleEventSystems()
    {
        Input.multiTouchEnabled = true;
        EventSystem[] systems = Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < systems.Length; i++)
        {
            EventSystem es = systems[i];
            if (es == null) continue;

            BaseInputModule[] modules = es.GetComponents<BaseInputModule>();
            for (int m = 0; m < modules.Length; m++)
            {
                BaseInputModule mod = modules[m];
                if (mod != null && !(mod is StandaloneInputModule))
                {
                    mod.enabled = false;
                }
            }

            StandaloneInputModule standalone = es.GetComponent<StandaloneInputModule>();
            if (standalone == null)
            {
                standalone = es.gameObject.AddComponent<StandaloneInputModule>();
            }
            standalone.enabled = true;
        }
    }
#endif
}
