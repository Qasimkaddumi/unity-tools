using System.Collections.Generic;

namespace Kaddumi.UnityTools.Notifications.Core
{
    /// <summary>
    /// A notification that reached the app: delivered while it was in the foreground, or tapped
    /// by the user (<see cref="OpenedByUser"/>), possibly launching the app from a cold start.
    /// </summary>
    public class ReceivedNotification
    {
        /// <summary>The string ID it was scheduled with (for pushes, whatever the payload carried).</summary>
        public string Id;

        public string Title;
        public string Subtitle;
        public string Body;
        public string ChannelId;

        public NotificationSource Source;

        /// <summary>True when the user tapped it; false when it arrived while the app was in the foreground.</summary>
        public bool OpenedByUser;

        /// <summary>ID of the action button the user pressed, or null for a plain tap.</summary>
        public string ActionId;

        /// <summary>Name of the provider that reported it.</summary>
        public string ProviderName;

        public Dictionary<string, string> Data = new Dictionary<string, string>();

        public string GetData(string key, string fallback = null) =>
            Data != null && key != null && Data.TryGetValue(key, out var value) ? value : fallback;

        public override string ToString() =>
            $"[{Source}{(OpenedByUser ? ", opened" : "")}] '{Id}' \"{Title}\" via {ProviderName}";
    }
}
