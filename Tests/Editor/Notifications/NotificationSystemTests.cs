using Kaddumi.UnityTools.Notifications.Core;
using Kaddumi.UnityTools.Notifications.Data;
using Kaddumi.UnityTools.Notifications.Interfaces;
using Kaddumi.UnityTools.Notifications.Providers;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kaddumi.NotificationTests
{
    /// <summary>Push-only provider with a configurable name, to test fan-out across several backends.</summary>
    public class FakePushProvider : IPushNotificationProvider
    {
        public readonly List<string> Topics = new List<string>();
        public NotificationResult NextResult = NotificationResult.Ok();

        public FakePushProvider(string name) => Name = name;

        public string Name { get; }
        public bool IsInitialized { get; private set; }
        public NotificationCapability Capabilities => NotificationCapability.Push | NotificationCapability.Topics;
        public string PushToken { get; private set; }

        public event Action<ReceivedNotification> OnReceived;
        public event Action<string> OnPushTokenChanged;

        public void Initialize(Action onComplete)
        {
            IsInitialized = true;
            onComplete?.Invoke();
        }

        public readonly List<bool> Consents = new List<bool>();
        public bool ConsentBeforeInit;

        public void SetConsent(bool granted)
        {
            if (!IsInitialized) ConsentBeforeInit = true;
            Consents.Add(granted);
        }

        public void RaiseToken(string token)
        {
            PushToken = token;
            OnPushTokenChanged?.Invoke(token);
        }

        public void RaisePush(string title) => OnReceived?.Invoke(new ReceivedNotification
        {
            Id = "push", Title = title, Source = NotificationSource.Push, ProviderName = Name
        });

        public NotificationPermission GetPermissionStatus() => NotificationPermission.Granted;
        public void RequestPermission(Action<NotificationPermission> onComplete) => onComplete?.Invoke(NotificationPermission.Granted);
        public void OpenSettings() { }
        public bool TryGetOpenedNotification(out ReceivedNotification notification) { notification = null; return false; }

        public void SubscribeToTopic(string topic, Action<NotificationResult> onComplete)
        {
            Topics.Add(topic);
            onComplete?.Invoke(NextResult);
        }

        public void UnsubscribeFromTopic(string topic, Action<NotificationResult> onComplete)
        {
            Topics.Remove(topic);
            onComplete?.Invoke(NextResult);
        }

        public void SetExternalUserId(string userId, Action<NotificationResult> onComplete) =>
            onComplete?.Invoke(NotificationResult.Fail(NotificationErrorType.Unsupported, "no tags"));

        public void SetTag(string key, string value, Action<NotificationResult> onComplete) =>
            onComplete?.Invoke(NotificationResult.Fail(NotificationErrorType.Unsupported, "no tags"));
    }

    public class NotificationSystemTests
    {
        private static readonly DateTime Noon = new DateTime(2026, 1, 15, 12, 0, 0);

        private DateTime now;
        private NotificationConfig config;
        private NotificationService service;
        private DebugNotificationProvider local;

        [SetUp]
        public void SetUp()
        {
            now = Noon;
            config = ScriptableObject.CreateInstance<NotificationConfig>();
            config.Channels = new List<NotificationChannel>
            {
                new NotificationChannel("gameplay", "Gameplay"),
                new NotificationChannel("news", "News")
            };
            config.DefaultSmallIcon = "icon_small";

            service = new NotificationService(config, () => now);
            local = new DebugNotificationProvider(autoTick: false, logToConsole: false, clock: () => now);
            service.RegisterProvider(local, null);
        }

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(config);

        private NotificationResult ScheduleSync(NotificationRequest request)
        {
            NotificationResult? result = null;
            service.Schedule(request, r => result = r);
            Assert.IsTrue(result.HasValue, "Schedule should complete synchronously with the Debug provider.");
            return result.Value;
        }

        // --- Scheduling -------------------------------------------------------

        [Test]
        public void Schedule_FillsIdChannelAndIconDefaults()
        {
            var result = ScheduleSync(new NotificationRequest(null, "Title", "Body", NotificationTrigger.In(TimeSpan.FromHours(1))));

            Assert.IsTrue(result.Success);
            Assert.IsFalse(string.IsNullOrEmpty(result.Id));
            Assert.AreEqual(NotificationStatus.Scheduled, service.GetStatus(result.Id));

            Assert.IsTrue(service.TryPrepare(new NotificationRequest("x", "T", "B"), out var prepared, out _));
            Assert.AreEqual("gameplay", prepared.ChannelId);
            Assert.AreEqual("icon_small", prepared.SmallIcon);
            Assert.AreEqual(true, prepared.ShowInForeground);
        }

        [Test]
        public void Schedule_DoesNotMutateCallerRequest()
        {
            var request = new NotificationRequest(null, "T", "B", NotificationTrigger.In(TimeSpan.FromHours(1)));
            ScheduleSync(request);
            Assert.IsNull(request.Id);
            Assert.IsNull(request.ChannelId);
        }

        [Test]
        public void Schedule_SameId_ReplacesPending()
        {
            ScheduleSync(new NotificationRequest("daily", "A", "first", NotificationTrigger.In(TimeSpan.FromHours(1))));
            ScheduleSync(new NotificationRequest("daily", "B", "second", NotificationTrigger.In(TimeSpan.FromHours(2))));

            CollectionAssert.AreEquivalent(new[] { "daily" }, local.ScheduledIds);
        }

        [Test]
        public void Schedule_WithoutTitleOrBody_Fails()
        {
            var result = ScheduleSync(new NotificationRequest("empty", null, null));
            Assert.IsFalse(result.Success);
            Assert.AreEqual(NotificationErrorType.InvalidRequest, result.Error.Type);
        }

        [Test]
        public void Schedule_OneShotInThePast_Fails()
        {
            var result = ScheduleSync(new NotificationRequest("old", "T", "B", NotificationTrigger.At(Noon.AddHours(-1))));
            Assert.IsFalse(result.Success);
            Assert.AreEqual(NotificationErrorType.InvalidRequest, result.Error.Type);
        }

        [Test]
        public void Schedule_RepeatingStartedInThePast_RollsForwardToNextOccurrence()
        {
            var start = Noon.AddDays(-3).AddHours(-3); // 09:00 three days ago, daily
            Assert.IsTrue(service.TryPrepare(
                new NotificationRequest("r", "T", "B", NotificationTrigger.At(start, TimeSpan.FromDays(1))) { RespectQuietHours = false },
                out var prepared, out _));

            Assert.AreEqual(Noon.Date.AddDays(1).AddHours(9), prepared.Trigger.FireAt);
            Assert.AreEqual(TimeSpan.FromDays(1), prepared.Trigger.RepeatInterval);
        }

        [Test]
        public void Schedule_WithNoLocalProvider_ReportsProviderNotAvailable()
        {
            var pushOnly = new NotificationService(config, () => now);
            pushOnly.RegisterProvider(new FakePushProvider("push"), null);

            NotificationResult? result = null;
            pushOnly.Schedule(new NotificationRequest("x", "T", "B"), r => result = r);

            Assert.IsFalse(result.Value.Success);
            Assert.AreEqual(NotificationErrorType.ProviderNotAvailable, result.Value.Error.Type);
        }

        [Test]
        public void CancelAndClear_UpdateStatus()
        {
            ScheduleSync(new NotificationRequest("a", "T", "B", NotificationTrigger.In(TimeSpan.FromHours(1))));
            ScheduleSync(new NotificationRequest("b", "T", "B", NotificationTrigger.In(TimeSpan.FromHours(1))));

            service.Cancel("a");
            Assert.AreEqual(NotificationStatus.NotFound, service.GetStatus("a"));
            Assert.AreEqual(NotificationStatus.Scheduled, service.GetStatus("b"));

            service.CancelAll();
            Assert.AreEqual(NotificationStatus.NotFound, service.GetStatus("b"));
        }

        // --- Quiet hours ------------------------------------------------------

        [Test]
        public void QuietHours_AcrossMidnight_MovesToEndHour()
        {
            config.QuietHoursEnabled = true;
            config.QuietStartHour = 22;
            config.QuietEndHour = 8;

            var day = Noon.Date;
            Assert.AreEqual(day.AddDays(1).AddHours(8), service.ApplyQuietHours(day.AddHours(23)));
            Assert.AreEqual(day.AddHours(8), service.ApplyQuietHours(day.AddHours(3)));
            Assert.AreEqual(day.AddHours(12), service.ApplyQuietHours(day.AddHours(12)));
            Assert.AreEqual(day.AddHours(8), service.ApplyQuietHours(day.AddHours(8)));
        }

        [Test]
        public void QuietHours_AppliedWhenScheduling_UnlessOptedOut()
        {
            config.QuietHoursEnabled = true;
            config.QuietStartHour = 22;
            config.QuietEndHour = 8;
            var trigger = NotificationTrigger.In(TimeSpan.FromHours(11)); // 23:00

            Assert.IsTrue(service.TryPrepare(new NotificationRequest("q", "T", "B", trigger), out var shifted, out _));
            Assert.AreEqual(Noon.Date.AddDays(1).AddHours(8), shifted.Trigger.ResolveFireTime(now));

            Assert.IsTrue(service.TryPrepare(new NotificationRequest("q", "T", "B", trigger) { RespectQuietHours = false },
                out var unshifted, out _));
            Assert.AreEqual(Noon.AddHours(11), unshifted.Trigger.ResolveFireTime(now));
        }

        // --- Delivery and incoming --------------------------------------------

        [Test]
        public void Tick_DeliversDueNotifications_AndRepeats()
        {
            var received = new List<ReceivedNotification>();
            service.OnNotificationReceived += received.Add;

            ScheduleSync(new NotificationRequest("once", "Once", "B", NotificationTrigger.In(TimeSpan.FromMinutes(5)))
                .WithData("screen", "shop"));
            ScheduleSync(new NotificationRequest("hourly", "Hourly", "B",
                NotificationTrigger.In(TimeSpan.FromHours(1), TimeSpan.FromHours(1))));

            local.Tick(Noon.AddMinutes(1));
            Assert.AreEqual(0, received.Count);

            local.Tick(Noon.AddMinutes(6));
            Assert.AreEqual(1, received.Count);
            Assert.AreEqual("once", received[0].Id);
            Assert.AreEqual("shop", received[0].GetData("screen"));
            Assert.IsFalse(received[0].OpenedByUser);
            Assert.AreEqual(NotificationStatus.Delivered, local.GetStatus("once"));

            local.Tick(Noon.AddHours(1));
            local.Tick(Noon.AddHours(2));
            Assert.AreEqual(3, received.Count);
            Assert.AreEqual(NotificationStatus.Scheduled, local.GetStatus("hourly"));
        }

        [Test]
        public void Tap_IsReportedAsOpened_NotReceived()
        {
            var received = new List<ReceivedNotification>();
            var opened = new List<ReceivedNotification>();
            service.OnNotificationReceived += received.Add;
            service.OnNotificationOpened += opened.Add;

            local.SimulateOpen("Tap", "B", id: "tapped", actionId: "claim");

            Assert.AreEqual(0, received.Count);
            Assert.AreEqual(1, opened.Count);
            Assert.AreEqual("claim", opened[0].ActionId);
        }

        [Test]
        public void ColdStartNotification_IsHeldForTheFirstLateSubscriber()
        {
            local.SimulateLaunch("Launch", "B", new Dictionary<string, string> { { "screen", "inbox" } }, "launch");
            service.CheckOpenedNotifications();
            service.CheckOpenedNotifications(); // polling again doesn't report it twice

            Assert.AreEqual("launch", service.LaunchNotification.Id);

            var first = new List<ReceivedNotification>();
            var second = new List<ReceivedNotification>();
            service.OnNotificationOpened += first.Add;
            service.OnNotificationOpened += second.Add;

            Assert.AreEqual(1, first.Count);
            Assert.AreEqual("inbox", first[0].GetData("screen"));
            Assert.AreEqual(0, second.Count, "The held notification goes only to the first subscriber.");
        }

        [Test]
        public void Push_FromAnyProvider_ReachesTheSharedStream()
        {
            var fcm = new FakePushProvider("fcm");
            service.RegisterProvider(fcm, null);
            var received = new List<ReceivedNotification>();
            service.OnNotificationReceived += received.Add;

            fcm.RaisePush("from fcm");
            local.SimulatePush("from debug", "B");

            Assert.AreEqual(2, received.Count);
            Assert.AreEqual(NotificationSource.Push, received[0].Source);
            Assert.AreEqual("fcm", received[0].ProviderName);
        }

        // --- Push operations --------------------------------------------------

        [Test]
        public void PushTokens_AreTrackedPerProvider_AndDeduplicated()
        {
            var fcm = new FakePushProvider("fcm");
            var changes = new List<string>();
            service.OnPushTokenChanged += (provider, token) => changes.Add($"{provider}:{token}");
            service.RegisterProvider(fcm, null);

            fcm.RaiseToken("t1");
            fcm.RaiseToken("t1");
            fcm.RaiseToken("t2");

            CollectionAssert.AreEqual(new[] { "fcm:t1", "fcm:t2" }, changes);
            Assert.AreEqual("t2", service.PushTokens["fcm"]);
            Assert.IsTrue(service.PushTokens.ContainsKey(DebugNotificationProvider.ProviderName));
        }

        [Test]
        public void SubscribeToTopic_FansOutToEveryCapableProvider()
        {
            var fcm = new FakePushProvider("fcm");
            service.RegisterProvider(fcm, null);

            NotificationResult? result = null;
            service.SubscribeToTopic("news", r => result = r);

            Assert.IsTrue(result.Value.Success);
            CollectionAssert.Contains(fcm.Topics, "news");
            CollectionAssert.Contains(local.Topics, "news");
        }

        [Test]
        public void SubscribeToTopic_ReportsTheFirstFailure()
        {
            var fcm = new FakePushProvider("fcm")
            {
                NextResult = NotificationResult.Fail(NotificationErrorType.Platform, "offline")
            };
            service.RegisterProvider(fcm, null);

            NotificationResult? result = null;
            service.SubscribeToTopic("news", r => result = r);

            Assert.IsFalse(result.Value.Success);
            Assert.AreEqual(NotificationErrorType.Platform, result.Value.Error.Type);
        }

        [Test]
        public void SetExternalUserId_SkipsProvidersWithoutTheCapability()
        {
            service.RegisterProvider(new FakePushProvider("fcm"), null); // no UserTags capability

            NotificationResult? result = null;
            service.SetExternalUserId("player-1", r => result = r);

            Assert.IsTrue(result.Value.Success);
            Assert.AreEqual("player-1", local.ExternalUserId);
        }

        // --- Push consent -----------------------------------------------------

        [Test]
        public void PushConsent_IsPassedToProvidersBeforeTheyInitialize()
        {
            var held = new NotificationService(config, () => now);
            held.SetPushConsent(false);
            var fcm = new FakePushProvider("fcm");
            held.RegisterProvider(fcm, null);

            Assert.IsTrue(fcm.ConsentBeforeInit);
            CollectionAssert.AreEqual(new[] { false }, fcm.Consents);

            held.SetPushConsent(true);
            CollectionAssert.AreEqual(new[] { false, true }, fcm.Consents);
        }

        [Test]
        public void PushConsent_HoldsTheTokenUntilGranted()
        {
            var held = new NotificationService(config, () => now);
            held.SetPushConsent(false);
            var debug = new DebugNotificationProvider(autoTick: false, logToConsole: false, clock: () => now);
            var tokens = new List<string>();
            held.OnPushTokenChanged += (_, token) => tokens.Add(token);
            held.RegisterProvider(debug, null);

            Assert.IsNull(debug.PushToken);
            Assert.AreEqual(0, held.PushTokens.Count);

            held.SetPushConsent(true);
            Assert.AreEqual(1, tokens.Count);
            Assert.AreEqual(debug.PushToken, held.PushTokens[DebugNotificationProvider.ProviderName]);
        }

        [Test]
        public void PushOperations_FailWhileConsentIsWithheld()
        {
            service.SetPushConsent(false);

            NotificationResult? result = null;
            service.SubscribeToTopic("news", r => result = r);

            Assert.IsFalse(result.Value.Success);
            Assert.AreEqual(NotificationErrorType.PermissionDenied, result.Value.Error.Type);
            CollectionAssert.IsEmpty(local.Topics);
        }

        // --- Permission -------------------------------------------------------

        [Test]
        public void RequestPermission_UpdatesStateAndRaisesEvent()
        {
            var changes = new List<NotificationPermission>();
            service.OnPermissionChanged += changes.Add;
            Assert.AreEqual(NotificationPermission.NotDetermined, service.Permission);

            NotificationPermission? answer = null;
            service.RequestPermission(p => answer = p);

            Assert.AreEqual(NotificationPermission.Granted, answer);
            Assert.AreEqual(NotificationPermission.Granted, service.Permission);
            CollectionAssert.AreEqual(new[] { NotificationPermission.Granted }, changes);
        }

        // --- Definitions and helpers ------------------------------------------

        [Test]
        public void Definition_FillsPlaceholdersAndTiming()
        {
            var definition = ScriptableObject.CreateInstance<NotificationDefinition>();
            try
            {
                definition.Id = "chest_ready";
                definition.Title = "{item} ready";
                definition.Body = "Your {item} is ready, {player}! {unknown} stays.";
                definition.Timing = NotificationDefinition.TimingMode.AtTimeOfDay;
                definition.Hour = 9;
                definition.Minute = 30;
                definition.Repeat = NotificationRepeat.Daily;
                definition.Data.Add(new NotificationDefinition.DataEntry { Key = "item", Value = "{item}" });

                var args = new Dictionary<string, string> { { "item", "Chest" }, { "player", "Sam" } };
                var request = definition.CreateRequest(args, Noon);

                Assert.AreEqual("chest_ready", request.Id);
                Assert.AreEqual("Chest ready", request.Title);
                Assert.AreEqual("Your Chest is ready, Sam! {unknown} stays.", request.Body);
                Assert.AreEqual("Chest", request.Data["item"]);
                Assert.AreEqual(Noon.Date.AddDays(1).AddHours(9).AddMinutes(30), request.Trigger.FireAt);
                Assert.AreEqual(TimeSpan.FromDays(1), request.Trigger.RepeatInterval);
                Assert.IsNull(request.Badge);

                var delayed = definition.CreateRequest(TimeSpan.FromMinutes(10), args);
                Assert.AreEqual(Noon.AddMinutes(10), delayed.Trigger.ResolveFireTime(Noon));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(definition);
            }
        }

        [Test]
        public void Ids_HashIsStableAndPositive()
        {
            Assert.AreEqual(NotificationIds.ToInt("daily_reward"), NotificationIds.ToInt("daily_reward"));
            Assert.AreNotEqual(NotificationIds.ToInt("daily_reward"), NotificationIds.ToInt("daily_rewards"));
            Assert.Greater(NotificationIds.ToInt("anything"), 0);
        }

        [Test]
        public void Ids_DataRoundTrips_AndForeignStringsFallBack()
        {
            var data = new Dictionary<string, string> { { "screen", "shop & more" }, { "a=b", "c&d" }, { "empty", "" } };
            CollectionAssert.AreEquivalent(data, NotificationIds.DecodeData(NotificationIds.EncodeData(data)));

            var foreign = NotificationIds.DecodeData("{\"json\":true}");
            Assert.AreEqual("{\"json\":true}", foreign["data"]);
            Assert.AreEqual(1, foreign.Count);
        }

        [Test]
        public void DailyAt_PicksNextOccurrence()
        {
            Assert.AreEqual(Noon.Date.AddHours(18), NotificationTrigger.NextOccurrence(18, 0, Noon));
            Assert.AreEqual(Noon.Date.AddDays(1).AddHours(9), NotificationTrigger.NextOccurrence(9, 0, Noon));
            Assert.AreEqual(Noon.Date.AddDays(1).AddHours(12), NotificationTrigger.NextOccurrence(12, 0, Noon));
        }
    }
}
