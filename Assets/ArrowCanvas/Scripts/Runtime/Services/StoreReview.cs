using System;
using ArrowCanvas.Analytics;
using ArrowCanvas.Economy;
using UnityEngine;

namespace ArrowCanvas.Services
{
    /// <summary>
    /// "Rate ArrowCanvas" prompt timing (<see cref="ReviewPromptRules"/>) and the hand-off to Google Play's in-app
    /// review sheet (Play Review library, com.google.android.play:review). If the sheet cannot be requested the Play
    /// Store listing opens instead. Play decides by itself whether its sheet actually appears (it has a quota and
    /// shows nothing for builds that were not installed from Play), so "Rate now" ends the prompting either way.
    /// </summary>
    public sealed class StoreReview
    {
        private readonly SaveManager _save;
        private readonly GameAnalytics _analytics;

        public StoreReview(SaveManager save, GameAnalytics analytics)
        {
            _save = save;
            _analytics = analytics;
        }

        public bool IsDue => ReviewPromptRules.IsDue(_save.Data.profile);

        public void LevelCompleted()
        {
            ReviewPromptRules.OnLevelCompleted(_save.Data.profile);
            _save.MarkDirty();
        }

        public void Shown() => _analytics?.ReviewPrompt("shown", _save.Data.profile.reviewLevelsCompleted);

        public void Later()
        {
            ReviewPromptRules.OnLater(_save.Data.profile);
            _save.Save();
            _analytics?.ReviewPrompt("later", _save.Data.profile.reviewLevelsCompleted);
        }

        public void RateNow()
        {
            ReviewPromptRules.OnRated(_save.Data.profile);
            _save.Save();
            _analytics?.ReviewPrompt("rate", _save.Data.profile.reviewLevelsCompleted);
            LaunchReviewFlow();
        }

        private static string StoreUrl(bool market) =>
            (market ? "market://details?id=" : "https://play.google.com/store/apps/details?id=") + Application.identifier;

#if UNITY_ANDROID && !UNITY_EDITOR
        private static AndroidJavaObject Activity()
        {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                return player.GetStatic<AndroidJavaObject>("currentActivity");
        }

        private static void LaunchReviewFlow()
        {
            try
            {
                var activity = Activity();
                AndroidJavaObject manager;
                using (var factory = new AndroidJavaClass("com.google.android.play.core.review.ReviewManagerFactory"))
                    manager = factory.CallStatic<AndroidJavaObject>("create", activity);
                var request = manager.Call<AndroidJavaObject>("requestReviewFlow");
                request.Call<AndroidJavaObject>("addOnCompleteListener", new TaskListener(task =>
                {
                    // Runs on the Android UI thread; only JNI calls here, no Unity API.
                    try
                    {
                        if (!task.Call<bool>("isSuccessful"))
                        {
                            Debug.LogWarning("[Review] In-app review unavailable; opening the store listing.");
                            OpenStoreFromJava(activity);
                            return;
                        }
                        var info = task.Call<AndroidJavaObject>("getResult");
                        var flow = manager.Call<AndroidJavaObject>("launchReviewFlow", activity, info);
                        flow.Call<AndroidJavaObject>("addOnCompleteListener", new TaskListener(_ => Debug.Log("[Review] In-app review flow finished.")));
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning("[Review] " + e.Message);
                        OpenStoreFromJava(activity);
                    }
                }));
            }
            catch (Exception e)
            {
                // Play Review library missing or Play services unavailable.
                Debug.LogWarning("[Review] In-app review failed (" + e.Message + "); opening the store listing.");
                Application.OpenURL(StoreUrl(true));
            }
        }

        /// <summary>Opens the listing with an Intent (callable from the UI thread, unlike Application.OpenURL).</summary>
        private static void OpenStoreFromJava(AndroidJavaObject activity)
        {
            foreach (bool market in new[] { true, false })
            {
                try
                {
                    using (var uriClass = new AndroidJavaClass("android.net.Uri"))
                    using (var uri = uriClass.CallStatic<AndroidJavaObject>("parse", StoreUrl(market)))
                    using (var intent = new AndroidJavaObject("android.content.Intent", "android.intent.action.VIEW", uri))
                    {
                        intent.Call<AndroidJavaObject>("addFlags", 0x10000000); // FLAG_ACTIVITY_NEW_TASK
                        activity.Call("startActivity", intent);
                    }
                    return;
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[Review] Could not open " + StoreUrl(market) + ": " + e.Message);
                }
            }
        }

        private sealed class TaskListener : AndroidJavaProxy
        {
            private readonly Action<AndroidJavaObject> _onComplete;

            public TaskListener(Action<AndroidJavaObject> onComplete) : base("com.google.android.gms.tasks.OnCompleteListener") =>
                _onComplete = onComplete;

            // ReSharper disable once InconsistentNaming, UnusedMember.Local (called from Java)
            public void onComplete(AndroidJavaObject task) => _onComplete(task);
        }
#else
        private static void LaunchReviewFlow()
        {
            Debug.Log("[Review] Editor: would open the in-app review sheet (" + StoreUrl(false) + ").");
        }
#endif
    }
}
