using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace NextDroid.UnityPort
{
    /// <summary>
    /// Samsung Galaxy A72 (Snapdragon 720G / Adreno 618) runtime bootstrap for Digimon World: Next Order.
    /// Runs before the first scene loads:
    ///  - Defaults to 30 FPS and optionally targets the display refresh rate
    ///  - Configures balanced 1.5x (1440x816) resolution scaling on Adreno 618
    ///  - Passes Android persistentDataPath to libSavedGames.so & libcri_ware_unity.so
    ///  - Manages 16:9 native vs 20:9 widescreen camera aspect ratio
    /// </summary>
    public sealed class NextDroidBootstrap : MonoBehaviour
    {
        public static NextDroidBootstrap Instance { get; private set; }

        [Header("Samsung Galaxy A72 Profile")]
        [SerializeField] private int targetFps = 30;
        [SerializeField] private float resolutionScale = 1.5f; // 960x544 * 1.5 = 1440x816
        [SerializeField] private bool widescreen20x9 = false;
        [SerializeField] private bool showTouchOverlay = true;

        private const int VitaNativeWidth = 960;
        private const int VitaNativeHeight = 544;

#if UNITY_ANDROID && !UNITY_EDITOR
        [DllImport("SavedGames")]
        private static extern void NextDroid_SetSaveDataRoot(string path);

        [DllImport("cri_ware_unity")]
        private static extern void NextDroid_SetVfsDataRoot(string path);
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AutoCreate()
        {
            if (Instance != null) return;
            var go = new GameObject("NextDroidBootstrap");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<NextDroidBootstrap>();
        }

        private int unlockedRate;
        private void ReadFramePreference()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var intent = activity.Call<AndroidJavaObject>("getIntent"))
                {
                    int requested = intent.Call<int>("getIntExtra", "nextdroid.maxRefresh", 0);
                    if (requested > 30) unlockedRate = requested;
                }
            }
            catch (Exception e) { Debug.LogWarning("[NextDroid] FPS preference: " + e.Message); }
#endif
        }

        // Some legacy scene transitions reapply 30 or 60 FPS.
        private void LateUpdate()
        {
            if (unlockedRate > 0 && Application.targetFrameRate != unlockedRate)
                Application.targetFrameRate = unlockedRate;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            ReadFramePreference();
            ApplyGalaxyA72PerformanceProfile();
            BindNativeAndroidPaths();
            ApplyCameraAspect();
            Input.multiTouchEnabled = true;
            NextDroid.NextDroidShaderResolver.Initialize();

            if (showTouchOverlay && GetComponent<NextDroidTouchOverlay>() == null)
            {
                gameObject.AddComponent<NextDroidTouchOverlay>();
            }
        }

        private float _shaderSweepTimer = 0f;

        private void Update()
        {
            _shaderSweepTimer += Time.unscaledDeltaTime;
            if (_shaderSweepTimer >= 0.15f)
            {
                _shaderSweepTimer = 0f;
                NextDroid.NextDroidShaderResolver.SweepActiveScene();
            }
        }

        private void ApplyGalaxyA72PerformanceProfile()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = unlockedRate > 0 ? unlockedRate : targetFps;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            int renderW = Mathf.RoundToInt(VitaNativeWidth * Mathf.Clamp(resolutionScale, 1.0f, 2.0f));
            int renderH = Mathf.RoundToInt(VitaNativeHeight * Mathf.Clamp(resolutionScale, 1.0f, 2.0f));
            if (widescreen20x9)
            {
                renderW = Mathf.RoundToInt(renderH * (20.0f / 9.0f));
            }
            Screen.SetResolution(renderW, renderH, FullScreenMode.FullScreenWindow);
        }

        private void BindNativeAndroidPaths()
        {
            string saveRoot = System.IO.Path.Combine(Application.persistentDataPath, "savedata");
            System.IO.Directory.CreateDirectory(saveRoot);
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                NextDroid_SetSaveDataRoot(saveRoot);
                NextDroid_SetVfsDataRoot(Application.persistentDataPath);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[NextDroid] Native plugin path bind skipped: " + ex.Message);
            }
#endif
        }

        public void ToggleAspectMode()
        {
            widescreen20x9 = !widescreen20x9;
            ReadFramePreference();
            ApplyGalaxyA72PerformanceProfile();
            ApplyCameraAspect();
        }

        public void ApplyCameraAspect()
        {
            var cam = Camera.main;
            if (cam == null) return;

            if (widescreen20x9)
            {
                cam.rect = new Rect(0f, 0f, 1f, 1f);
                return;
            }

            float targetAspect = (float)VitaNativeWidth / VitaNativeHeight;
            float windowAspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            float scaleHeight = windowAspect / targetAspect;

            if (scaleHeight < 1.0f)
            {
                cam.rect = new Rect(0f, (1.0f - scaleHeight) * 0.5f, 1f, scaleHeight);
            }
            else
            {
                float scaleWidth = 1.0f / scaleHeight;
                cam.rect = new Rect((1.0f - scaleWidth) * 0.5f, 0f, scaleWidth, 1f);
            }
        }
    }
}
