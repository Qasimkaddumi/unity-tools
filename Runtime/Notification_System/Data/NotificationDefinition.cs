using Kaddumi.UnityTools.Notifications.Core;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Kaddumi.UnityTools.Notifications.Data
{
    /// <summary>
    /// A single authored notification, as its own asset so designers can write and tune
    /// notifications without touching code. Create one via
    /// <b>Assets ▸ Create ▸ Kaddumi ▸ Notifications ▸ Notification</b>.
    ///
    /// <para>Text may contain {placeholders} filled from the args passed when scheduling:
    /// a body of "Your {item} is ready!" with <c>args["item"] = "chest"</c> becomes
    /// "Your chest is ready!". Schedule it directly, or list it in a <see cref="NotificationLibrary"/>
    /// and schedule it by <see cref="Id"/>.</para>
    /// </summary>
    [CreateAssetMenu(fileName = "Notification", menuName = "Kaddumi/Notifications/Notification")]
    public class NotificationDefinition : ScriptableObject
    {
        public enum TimingMode
        {
            AfterDelay, // Fire DelayHours + DelayMinutes after scheduling
            AtTimeOfDay // Fire at the next Hour:Minute local time
        }

        [Serializable]
        public struct DataEntry
        {
            public string Key;
            public string Value;
        }

        [Tooltip("Stable ID used to schedule and cancel this notification by string (e.g. \"daily_reward\"). " +
                 "Also the scheduled notification's ID, so scheduling it again replaces the pending one. " +
                 "Leave blank to default to the asset name.")]
        public string Id;

        [Header("Content")]
        public string Title;
        [Tooltip("Shown under the title on iOS. Ignored on Android.")]
        public string Subtitle;
        [TextArea(2, 5)] public string Body;

        [Tooltip("Channel ID from the NotificationConfig. Empty uses the default channel.")]
        public string ChannelId;

        [Tooltip("Android large icon ID. Empty uses the config default.")]
        public string LargeIcon;

        [Tooltip("App icon badge to set when delivered. -1 leaves the badge as it is.")]
        [Min(-1)] public int Badge = -1;

        [Header("Timing")]
        public TimingMode Timing = TimingMode.AfterDelay;

        [Min(0)] public int DelayHours = 24;
        [Range(0, 59)] public int DelayMinutes = 0;

        [Range(0, 23)] public int Hour = 9;
        [Range(0, 59)] public int Minute = 0;

        public NotificationRepeat Repeat = NotificationRepeat.None;

        [Tooltip("Move the fire time out of the config's quiet hours.")]
        public bool RespectQuietHours = true;

        [Header("Payload")]
        [Tooltip("Key/value data handed back in ReceivedNotification.Data when the player opens it, e.g. " +
                 "screen = shop for deep links. Values may contain {placeholders}.")]
        public List<DataEntry> Data = new List<DataEntry>();

        public string ResolvedId => string.IsNullOrEmpty(Id) ? name : Id;

        public TimeSpan? RepeatInterval => ToInterval(Repeat);

        public TimeSpan Delay => new TimeSpan(DelayHours, DelayMinutes, 0);

        /// <summary>A request using this definition's own timing.</summary>
        public NotificationRequest CreateRequest(IDictionary<string, string> args = null, DateTime? now = null)
        {
            var trigger = Timing == TimingMode.AtTimeOfDay
                ? NotificationTrigger.At(NotificationTrigger.NextOccurrence(Hour, Minute, now ?? DateTime.Now), RepeatInterval)
                : NotificationTrigger.In(Delay, RepeatInterval);
            return Build(trigger, args);
        }

        /// <summary>A request that fires after <paramref name="delay"/>, keeping this definition's repeat.</summary>
        public NotificationRequest CreateRequest(TimeSpan delay, IDictionary<string, string> args = null) =>
            Build(NotificationTrigger.In(delay, RepeatInterval), args);

        private NotificationRequest Build(NotificationTrigger trigger, IDictionary<string, string> args)
        {
            var request = new NotificationRequest
            {
                Id = ResolvedId,
                Title = Format(Title, args),
                Subtitle = Format(Subtitle, args),
                Body = Format(Body, args),
                ChannelId = ChannelId,
                LargeIcon = LargeIcon,
                Badge = Badge >= 0 ? Badge : (int?)null,
                Trigger = trigger,
                RespectQuietHours = RespectQuietHours
            };

            if (Data != null)
            {
                foreach (var entry in Data)
                {
                    if (!string.IsNullOrEmpty(entry.Key)) request.Data[entry.Key] = Format(entry.Value, args);
                }
            }
            return request;
        }

        public static TimeSpan? ToInterval(NotificationRepeat repeat)
        {
            switch (repeat)
            {
                case NotificationRepeat.Hourly: return TimeSpan.FromHours(1);
                case NotificationRepeat.Daily: return TimeSpan.FromDays(1);
                case NotificationRepeat.Weekly: return TimeSpan.FromDays(7);
                default: return null;
            }
        }

        /// <summary>Replaces each {key} in <paramref name="template"/> with args[key]. Unknown keys are left as they are.</summary>
        public static string Format(string template, IDictionary<string, string> args)
        {
            if (string.IsNullOrEmpty(template) || args == null || args.Count == 0 || template.IndexOf('{') < 0)
                return template;

            var sb = new StringBuilder(template.Length);
            int i = 0;
            while (i < template.Length)
            {
                char c = template[i];
                if (c == '{')
                {
                    int close = template.IndexOf('}', i + 1);
                    if (close > i + 1 && args.TryGetValue(template.Substring(i + 1, close - i - 1), out var value))
                    {
                        sb.Append(value);
                        i = close + 1;
                        continue;
                    }
                }
                sb.Append(c);
                i++;
            }
            return sb.ToString();
        }
    }
}
