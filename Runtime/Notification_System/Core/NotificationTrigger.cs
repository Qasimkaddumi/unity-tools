using System;

namespace Kaddumi.UnityTools.Notifications.Core
{
    /// <summary>
    /// When a local notification fires, and whether it repeats. Build one with the factory methods:
    /// <c>NotificationTrigger.In(TimeSpan.FromHours(2))</c>, <c>NotificationTrigger.At(date)</c>,
    /// <c>NotificationTrigger.DailyAt(9, 0)</c>.
    /// </summary>
    public sealed class NotificationTrigger
    {
        public enum TriggerKind
        {
            Immediate, // Fire as soon as possible
            Delay,     // Fire after Delay
            DateTime   // Fire at FireAt (local time)
        }

        public TriggerKind Kind { get; private set; }

        /// <summary>Used when <see cref="Kind"/> is <see cref="TriggerKind.Delay"/>.</summary>
        public TimeSpan Delay { get; private set; }

        /// <summary>Local time; used when <see cref="Kind"/> is <see cref="TriggerKind.DateTime"/>.</summary>
        public DateTime FireAt { get; private set; }

        /// <summary>Repeat every interval after the first fire, or null for a one-shot.</summary>
        public TimeSpan? RepeatInterval { get; private set; }

        public bool Repeats => RepeatInterval.HasValue;

        private NotificationTrigger() { }

        public static NotificationTrigger Immediate() => new NotificationTrigger { Kind = TriggerKind.Immediate };

        public static NotificationTrigger In(TimeSpan delay, TimeSpan? repeatInterval = null) => new NotificationTrigger
        {
            Kind = TriggerKind.Delay,
            Delay = delay < TimeSpan.Zero ? TimeSpan.Zero : delay,
            RepeatInterval = repeatInterval
        };

        public static NotificationTrigger At(DateTime fireAt, TimeSpan? repeatInterval = null) => new NotificationTrigger
        {
            Kind = TriggerKind.DateTime,
            FireAt = fireAt.Kind == DateTimeKind.Utc ? fireAt.ToLocalTime() : fireAt,
            RepeatInterval = repeatInterval
        };

        /// <summary>Every day at the given local time, starting with the next occurrence.</summary>
        public static NotificationTrigger DailyAt(int hour, int minute, DateTime? now = null) =>
            At(NextOccurrence(hour, minute, now ?? DateTime.Now), TimeSpan.FromDays(1));

        /// <summary>The next time the local clock reads hour:minute, strictly after <paramref name="now"/>.</summary>
        public static DateTime NextOccurrence(int hour, int minute, DateTime now)
        {
            var candidate = now.Date.AddHours(hour).AddMinutes(minute);
            return candidate > now ? candidate : candidate.AddDays(1);
        }

        /// <summary>The local time of the first fire.</summary>
        public DateTime ResolveFireTime(DateTime now)
        {
            switch (Kind)
            {
                case TriggerKind.Delay: return now + Delay;
                case TriggerKind.DateTime: return FireAt;
                default: return now;
            }
        }

        /// <summary>A copy of this trigger that first fires at <paramref name="fireAt"/>, keeping the repeat.</summary>
        public NotificationTrigger WithFireTime(DateTime fireAt) => At(fireAt, RepeatInterval);

        public override string ToString()
        {
            string when = Kind == TriggerKind.Delay ? $"in {Delay}" :
                          Kind == TriggerKind.DateTime ? $"at {FireAt:u}" : "now";
            return Repeats ? $"{when}, every {RepeatInterval}" : when;
        }
    }
}
