#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using System.Text.RegularExpressions;
using UnityEngine;

internal static class AndroidCrashReports
{
    // Report only exception type and managed method names. Messages and file paths
    // can contain player input, local paths and network responses.
    private static readonly Regex Type = new Regex(@"^[A-Za-z_][A-Za-z0-9_.+]{0,150}Exception\b");
    private static readonly Regex Method = new Regex(@"^\s*(?:at )?([A-Za-z0-9_.$+<>:\x60]+)\s*\(");
    private static AndroidJavaObject client;
    private static int remaining;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Start()
    {
        try
        {
            using var sdk = new AndroidJavaClass("com.google.firebase.crashlytics.FirebaseCrashlytics");
            client = sdk.CallStatic<AndroidJavaObject>("getInstance");
            client.Call("setCustomKey", "unity_version", UnityEngine.Application.unityVersion);
            remaining = 8;
            UnityEngine.Application.logMessageReceived += Report;
        }
        catch (Exception) { Debug.LogWarning("Crash reporting unavailable. Continuing locally."); }
    }

    private static void Report(string condition, string stack, LogType kind)
    {
        if (kind != LogType.Exception || remaining <= 0) return;
        remaining--;
        try
        {
            string type = Type.Match(condition ?? "").Value;
            using var error = new AndroidJavaObject("java.lang.RuntimeException",
                "Unity: " + (type.Length == 0 ? "Exception" : type));
            int index = 0;
            foreach (string line in (stack ?? "").Split('\n'))
            {
                var match = Method.Match(line);
                if (!match.Success) continue;
                string method = match.Groups[1].Value;
                if (index == 0) client.Call("setCustomKey", "managed_origin", method);
                client.Call("log", "C# " + method);
                if (++index == 12) break;
            }
            client.Call("recordException", error);
            client.Call("setCustomKey", "managed_origin", "");
        }
        catch (Exception) { remaining = 0; }
    }
}
#endif
