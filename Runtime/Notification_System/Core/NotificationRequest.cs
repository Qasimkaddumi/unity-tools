using System.Collections.Generic;

namespace Kaddumi.UnityTools.Notifications.Core
{
    /// <summary>
    /// Everything needed to schedule one local notification, independent of the platform.
    /// Fields left empty are filled from <c>NotificationConfig</c> defaults by the service.
    /// </summary>
    public class NotificationRequest
    {
        /// <summary>
        /// Stable string ID. Scheduling a request with an ID that is already pending replaces it,
        /// so use fixed IDs ("daily_reward") for notifications that should only exist once.
        /// Left empty, a unique ID is generated.
        /// </summary>
        public string Id;

        public string Title;
        public string Subtitle;
        public string Body;

        /// <summary>Android channel ID (iOS thread identifier). Empty uses the config's default channel.</summary>
        public string ChannelId;

        public NotificationTrigger Trigger = NotificationTrigger.Immediate();

        /// <summary>Custom key/value payload handed back in <see cref="ReceivedNotification.Data"/>.</summary>
        public Dictionary<string, string> Data = new Dictionary<string, string>();

        /// <summary>App icon badge to set when delivered. Null leaves the badge as it is.</summary>
        public int? Badge;

        /// <summary>Android small icon ID from Mobile Notifications settings. Empty uses the config default.</summary>
        public string SmallIcon;

        /// <summary>Android large icon ID from Mobile Notifications settings. Empty uses the config default.</summary>
        public string LargeIcon;

        /// <summary>Android group key; notifications with the same group stack together.</summary>
        public string Group;

        /// <summary>Show it while the app is in the foreground. Null uses the config default.</summary>
        public bool? ShowInForeground;

        /// <summary>Move the first fire out of the config's quiet hours.</summary>
        public bool RespectQuietHours = true;

        public NotificationRequest() { }

        public NotificationRequest(string id, string title, string body, NotificationTrigger trigger = null)
        {
            Id = id;
            Title = title;
            Body = body;
            Trigger = trigger ?? NotificationTrigger.Immediate();
        }

        /// <summary>Adds a payload entry and returns this request, for chaining.</summary>
        public NotificationRequest WithData(string key, string value)
        {
            Data ??= new Dictionary<string, string>();
            Data[key] = value;
            return this;
        }

        /// <summary>A shallow copy with its own data dictionary, so the service can fill defaults safely.</summary>
        public NotificationRequest Clone()
        {
            var copy = (NotificationRequest)MemberwiseClone();
            copy.Data = Data != null ? new Dictionary<string, string>(Data) : new Dictionary<string, string>();
            return copy;
        }

        public override string ToString() => $"'{Id}' \"{Title}\" ({Trigger})";
    }
}
