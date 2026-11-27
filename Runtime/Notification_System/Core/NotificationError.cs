namespace Kaddumi.UnityTools.Notifications.Core
{
    /// <summary>High level classification of a notification failure.</summary>
    public enum NotificationErrorType
    {
        None,
        NotInitialized,       // The provider or service isn't ready yet
        PermissionDenied,     // The user hasn't allowed notifications
        ProviderNotAvailable, // No registered provider has the needed capability
        InvalidRequest,       // Missing title/body, a fire time in the past, etc.
        Unsupported,          // The provider or platform can't do this
        Platform,             // The native SDK reported an error
        Unknown
    }

    /// <summary>
    /// Lightweight, SDK-agnostic error container returned by notification operations.
    /// Mirrors <c>AuthError</c> so failures surface uniformly across systems.
    /// </summary>
    public struct NotificationError
    {
        public NotificationErrorType Type;
        public string Message;

        public NotificationError(NotificationErrorType type, string message)
        {
            Type = type;
            Message = message;
        }

        public override string ToString() => $"[{Type}] {Message}";
    }

    /// <summary>Outcome of a notification operation. <see cref="Id"/> is set when a notification was scheduled.</summary>
    public struct NotificationResult
    {
        public bool Success;
        public string Id;
        public NotificationError Error;

        public static NotificationResult Ok(string id = null) => new NotificationResult
        {
            Success = true,
            Id = id
        };

        public static NotificationResult Fail(NotificationError error) => new NotificationResult
        {
            Success = false,
            Error = error
        };

        public static NotificationResult Fail(NotificationErrorType type, string message) =>
            Fail(new NotificationError(type, message));
    }
}
