using System;
using System.Collections;
using UnityEngine;
#if UNITY_ANDROID && ARROWCANVAS_NOTIFICATIONS
using Unity.Notifications.Android;
#endif

namespace ArrowCanvas.Services
{
    /// <summary>Android share sheet (ACTION_SEND). In the editor the text is copied to the clipboard instead.</summary>
    public static class ShareService
    {
        public static void ShareText(string subject, string text)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var intentClass = new AndroidJavaClass("android.content.Intent"))
                using (var intent = new AndroidJavaObject("android.content.Intent"))
                {
                    intent.Call<AndroidJavaObject>("setAction", intentClass.GetStatic<string>("ACTION_SEND"));
                    intent.Call<AndroidJavaObject>("setType", "text/plain");
                    intent.Call<AndroidJavaObject>("putExtra", intentClass.GetStatic<string>("EXTRA_SUBJECT"), subject);
                    intent.Call<AndroidJavaObject>("putExtra", intentClass.GetStatic<string>("EXTRA_TEXT"), text);
                    using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    using (var chooser = intentClass.CallStatic<AndroidJavaObject>("createChooser", intent, subject))
                        activity.Call("startActivity", chooser);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Share] " + e.Message);
                GUIUtility.systemCopyBuffer = text;
            }
#else
            GUIUtility.systemCopyBuffer = text;
            Debug.Log($"[Share] {subject}: {text} (copied to clipboard)");
#endif
        }
    }

    /// <summary>Optional local daily reminder via Unity Mobile Notifications (no server involved).</summary>
    public sealed class NotificationService
    {
        private const string ChannelId = "daily_challenge";
        private const int ReminderId = 4101;

        public void Initialize()
        {
#if UNITY_ANDROID && ARROWCANVAS_NOTIFICATIONS && !UNITY_EDITOR
            try
            {
                AndroidNotificationCenter.RegisterNotificationChannel(new AndroidNotificationChannel
                {
                    Id = ChannelId,
                    Name = "Daily Challenge",
                    Importance = Importance.Default,
                    Description = "Optional reminder for the daily puzzle"
                });
            }
            catch (Exception e) { Debug.LogWarning("[Notifications] " + e.Message); }
#endif
        }

        /// <summary>Requests the Android 13+ permission if needed, then schedules a repeating daily reminder.</summary>
        public IEnumerator EnableDailyReminder(int hour, string title, string body, Action<bool> done)
        {
#if UNITY_ANDROID && ARROWCANVAS_NOTIFICATIONS && !UNITY_EDITOR
            var request = new PermissionRequest();
            while (request.Status == PermissionStatus.RequestPending) yield return null;
            bool granted = request.Status == PermissionStatus.Allowed;
            if (granted)
            {
                AndroidNotificationCenter.CancelNotification(ReminderId);
                var now = DateTime.Now;
                var fire = new DateTime(now.Year, now.Month, now.Day, Mathf.Clamp(hour, 0, 23), 0, 0);
                if (fire <= now) fire = fire.AddDays(1);
                var n = new AndroidNotification
                {
                    Title = title,
                    Text = body,
                    FireTime = fire,
                    RepeatInterval = TimeSpan.FromDays(1)
                };
                AndroidNotificationCenter.SendNotificationWithExplicitID(n, ChannelId, ReminderId);
            }
            done?.Invoke(granted);
#else
            yield return null;
            Debug.Log($"[Notifications] Daily reminder at {hour}:00 (editor simulation).");
            done?.Invoke(true);
#endif
        }

        public void DisableDailyReminder()
        {
#if UNITY_ANDROID && ARROWCANVAS_NOTIFICATIONS && !UNITY_EDITOR
            AndroidNotificationCenter.CancelNotification(ReminderId);
#endif
        }
    }
}
