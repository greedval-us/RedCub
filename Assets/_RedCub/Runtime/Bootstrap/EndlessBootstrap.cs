using System;
using RedCub.Application;
using RedCub.Infrastructure;
using RedCub.Presentation;
using UnityEngine;
namespace RedCub.Bootstrap
{
    public sealed class EndlessBootstrap:MonoBehaviour
    {
        public EndlessView view;public LocalizationResources localization;
        [Tooltip("Optional component implementing IAdProvider for the menu banner and replay interstitial.")]
        [SerializeField] private MonoBehaviour adProvider;
        public bool HasAdProvider => adProvider != null && adProvider is IAdProvider;
#if UNITY_EDITOR
        public static string TestDirectory;
#endif
        private void Awake()
        {
            ApplyMobileFrameRate();
            string directory=UnityEngine.Application.persistentDataPath;
#if UNITY_EDITOR
            if(!string.IsNullOrEmpty(TestDirectory))directory=TestDirectory;
#endif
            var store=new SessionFileStore(directory);var options=new PlayerOptions();
            var provider = adProvider as IAdProvider;
            if (adProvider != null && provider == null)
                Debug.LogWarning("The advertising component must implement IAdProvider.", this);
            view.Initialize(localization.CreateCatalog(), options, store, () => Guid.NewGuid().GetHashCode(),
                new AdPlacements(provider, e => Debug.LogWarning(e.Message, this)));
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused) ApplyMobileFrameRate();
        }

        private static void ApplyMobileFrameRate()
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            // Request a display-compatible cadence up to 120 Hz, including 90 Hz phones.
            int hz = Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value);
            UnityEngine.Application.targetFrameRate = hz > 0
                ? Mathf.CeilToInt((float)hz / Mathf.CeilToInt(hz / 120f))
                : 60;
#endif
        }
    }
}
