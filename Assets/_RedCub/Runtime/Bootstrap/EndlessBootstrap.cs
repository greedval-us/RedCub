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
            store=new SessionFileStore(directory);
            view.CloudCheckpoint += ScheduleCloud;
            var options=new PlayerOptions();
            var provider = adProvider as IAdProvider;
            if (adProvider != null && provider == null)
                Debug.LogWarning("The advertising component must implement IAdProvider.", this);
            view.Initialize(localization.CreateCatalog(), options, store, () => Guid.NewGuid().GetHashCode(),
                new AdPlacements(provider, e => Debug.LogWarning(e.Message, this)));
        }

        private float cloudNext = 3f, cloudPoll;
        private bool cloudBusy;
        private void TickCloud()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            float now = UnityEngine.Time.realtimeSinceStartup;
            if (now < cloudPoll || (!cloudBusy && now < cloudNext)) return;
            cloudPoll = now + .5f;
            try
            {
                using var api = new UnityEngine.AndroidJavaClass("com.asteriagroup.play.GameApplication");
                if (!cloudBusy)
                {
                    cloudNext = now + 90f;
                    using var unity = new UnityEngine.AndroidJavaClass("com.unity3d.player.UnityPlayer");
                    using var activity = unity.GetStatic<UnityEngine.AndroidJavaObject>("currentActivity");
                    api.CallStatic("startCloud", activity);
                    cloudBusy = true;
                    return;
                }
                string message = api.CallStatic<string>("pollCloud");
                if (message == "idle") { cloudBusy = false; return; }
                if (string.IsNullOrEmpty(message)) return;
                string[] parts = message.Split('\n');
                int token = int.Parse(parts[0]);
                string answer = "";
                try
                {
                    if (parts.Length == 3) answer = MergeCloud(parts[1], parts[2]);
                }
                finally { api.CallStatic("answerCloud", token, answer); }
            }
            catch (System.Exception e)
            {
                cloudBusy = false;
                cloudNext = now + 60f;
                UnityEngine.Debug.LogWarning("Cloud save deferred: " + e.GetType().Name);
            }
#endif
        }

        private SessionFileStore store;
        private void Update() { if (store != null) TickCloud(); }
        private void ScheduleCloud() { cloudNext = Time.realtimeSinceStartup + 1f; }
        private string MergeCloud(string left, string right)
        {
            var result = store.MergeCloud(left, right, view.CanRestoreCloud, out bool changed);
            if (changed) view.RefreshCloud();
            return result;
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused) { ApplyMobileFrameRate(); ScheduleCloud(); }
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
