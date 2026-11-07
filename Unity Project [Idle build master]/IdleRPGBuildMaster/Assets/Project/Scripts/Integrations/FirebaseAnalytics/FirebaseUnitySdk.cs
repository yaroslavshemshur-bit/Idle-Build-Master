using System;
using System.Collections.Generic;
using Firebase;
using Firebase.Analytics;
using Firebase.Crashlytics;
using Firebase.Extensions;
using UnityEngine;

namespace IBM.Integrations.Firebase
{
    public sealed class FirebaseUnitySdk : IFirebaseAnalyticsSdk
    {
        public void Initialize(Action<bool> completion) => FirebaseRuntime.Initialize(completion);
        public void SetCollectionEnabled(bool enabled) => FirebaseAnalytics.SetAnalyticsCollectionEnabled(enabled);
        public void ResetAnalyticsData() => FirebaseAnalytics.ResetAnalyticsData();
        public void LogEvent(string name, IReadOnlyDictionary<string, object> values)
        {
            var parameters = new Parameter[values.Count];
            int index = 0;
            foreach (var field in values)
            {
                if (field.Value is string text) parameters[index++] = new Parameter(field.Key, text);
                else if (field.Value is long integer) parameters[index++] = new Parameter(field.Key, integer);
                else if (field.Value is double number) parameters[index++] = new Parameter(field.Key, number);
                else throw new ArgumentException("Unsupported Firebase parameter type: " + field.Key);
            }
            FirebaseAnalytics.LogEvent(name, parameters);
        }
    }

    public static class FirebaseRuntime
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        static FirebaseApp app;
#endif
        static bool initializing, ready, failed;
        static readonly List<Action<bool>> waiting = new List<Action<bool>>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void StartAndroid()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Initialize(null);
#endif
        }

        public static void Initialize(Action<bool> completion)
        {
            // Native SDKs must never collect Editor, bot, or Windows test runs.
#if UNITY_ANDROID && !UNITY_EDITOR
            if (ready || failed) { completion?.Invoke(ready); return; }
            if (completion != null) waiting.Add(completion);
            if (initializing) return;
            initializing = true;
            try
            {
                FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
                {
                    try
                    {
                        if (task.IsCanceled || task.IsFaulted || task.Result != DependencyStatus.Available)
                        { Complete(false); return; }
                        app = FirebaseApp.DefaultInstance;
                        Crashlytics.IsCrashlyticsCollectionEnabled = true;
                        Crashlytics.ReportUncaughtExceptionsAsFatal = true;
                        Crashlytics.SetCustomKey("environment", Debug.isDebugBuild ? "dev" : "prod");
                        Complete(true);
                    }
                    catch (Exception error) { Debug.LogWarning("[Firebase] Initialization failed: " + error.GetType().Name); Complete(false); }
                });
            }
            catch (Exception error) { Debug.LogWarning("[Firebase] Dependencies failed: " + error.GetType().Name); Complete(false); }
#else
            completion?.Invoke(false);
#endif
        }

        static void Complete(bool success)
        {
            initializing = false; ready = success; failed = !success;
            if (!success) Debug.LogWarning("[Firebase] Unavailable; gameplay continues without remote telemetry.");
            var callbacks = waiting.ToArray(); waiting.Clear();
            foreach (var callback in callbacks)
                try { callback(success); } catch (Exception error) { Debug.LogWarning("[Firebase] Callback failed: " + error.GetType().Name); }
        }
    }
}
