# Unity Tools

A modular set of drop-in tools and services for any Unity project.

- **Package:** `com.kaddumi.unity-tools`
- **Version:** `0.2.0`
- **Unity:** `6000.3` or newer
- **Dependencies:** `com.unity.ugui` (2.0.0), `com.unity.timeline` (1.8.12), `com.unity.modules.video` (1.0.0)
- **Author:** [Qasim Kaddumi](https://qasimkaddumi.github.io/portfolio/)

Two assemblies: `KaddumiUnityTools.Runtime` (`Runtime/`) for gameplay services, and `KaddumiUnityTools.Editor` (`Editor/`) for editor-only tooling.

## Installation

Add via Package Manager (`Add package from git URL...`) or reference it in `Packages/manifest.json`. Both assemblies are picked up automatically.

Most runtime systems follow the same pattern: a singleton **Manager** (`IService`, resolved via `ServiceLocator`) delegates to an SDK-agnostic **provider** — a `ScriptableObject` asset you assign in the inspector, created via **Assets ▸ Create ▸ Kaddumi ▸ …**. This keeps game code SDK-agnostic and lets you swap backends without touching gameplay code.

## Runtime Systems

| System | Location | What it does |
| --- | --- | --- |
| Service Locator | `Serivces_System/` | Resolves `IService` components; the backbone the other managers register with. |
| Ads | `Ads_System/` | `AdManager` + providers for AdMob, LevelPlay/ironSource, AppLovin MAX, Unity Ads. |
| Analytics | `Analytics_System/` | `AnalyticsManager` fans events out to Firebase, Unity Analytics, GameAnalytics, Amplitude, Mixpanel, or a debug logger. |
| Authentication | `Authentication_System/` | `AuthManager` routes sign-in to Firebase, Unity Gaming Services, or PlayFab. |
| Consent | `ConsentService/` | `ConsentService` gates personalized ads/analytics behind GDPR/CCPA consent (Google UMP or a built-in manual dialog). |
| Loading | `LoadingSystem/` | `LoadingManager` drives scene transitions and loading-screen UI from a `SceneCatalog`. |
| Audio | `Audio_System/` | `AudioManager` — pooled SFX, crossfaded music, mixer buses with ducking; plays `SoundDefinition` assets by reference or string ID. Includes a `GameAudioTrack`/`GameAudioClip` Timeline track (with ease/blend, clip-in, speed, loop, volume and a waveform preview) that routes sounds through the audio system instead of Timeline's built-in Audio Track. **Layered music:** a `MusicStemSet` (same-length stems, e.g. drums/bass/melody) plays sample-locked via `PlayStems`, and `SetStemVolume` fades layers in and out (`PlayStems("music_childhood", 2f)` then `SetStemVolume("percussion", 1f, 4f)`); stems need matching length and sample rate, and Vorbis + Compressed In Memory import. `FadeVoice` fades any playing handle. **Per-play control:** `PlaySfxWithOptions` overrides clip, volume, pitch, loop and position for one play; `Follow` (or `AttachVoice`) makes a voice track a moving object, which needs `Spatial` too for the movement to be heard. `IsVoicePlaying` and `VoiceFinished` report voice state, `PlaySfxScheduled` and `SetVoiceScheduledEnd` give gapless start, loop and end clips, and `MusicTime`, `MusicLength` and `MusicLoopCount` report music progress. `LoadSounds`/`UnloadSounds` reference-count clip data (tick Load In Background on clips to avoid blocking the main thread). `SoundDefinition.LimitMode` and `AudioConfig.PriorityStealing` control what happens at voice limits. Drop a `VideoAudioRouter` next to a `VideoPlayer` to route a video's audio through any mixer bus, so bus volume, mute, and ducking apply to it too. |
| Save | `Save_System/` | `SaveManager` persists `ISaveable` objects across several named stores at once — each saveable picks one via `StorageId`, so settings can sit in a local file while progression goes to a remote API. Backends: PlayerPrefs, JSON file, encrypted file, or cloud. A store can declare itself a **mirror** of another (a local cache in front of a cloud backend), which makes saves work offline and get reconciled by `Sync()` with timestamp/playtime/manual conflict resolution. Binary **blobs** — screenshots and other images — ride alongside a slot without going into its JSON. |
| Notifications | `Notification_System/` | `NotificationManager` schedules local notifications on Android and iOS and receives push notifications through one API. Local scheduling goes to the first provider that supports it; push operations (topics, user ID, tags) go to every push provider. Providers: Unity Mobile Notifications (local on both platforms, plus APNs push on iOS), Firebase Cloud Messaging (push token and topics), OneSignal (subscription ID, external user ID via `Login`/`Logout`, and tags), and a Debug provider that simulates delivery, pushes, taps and token changes in the editor. With `RequireConsentForPush`, push providers get the `ConsentService` decision before they initialize and don't register until consent is given (for FCM, also turn off its native auto-init, since it registers on first launch before C# runs). With `SyncAuthUserId`, the `AuthManager` user is linked as the push external user ID and cleared on sign-out. Schedule a `NotificationRequest` with a `NotificationTrigger` (`In`, `At`, `DailyAt`, with optional repeat), or author `NotificationDefinition` assets with `{placeholder}` text and schedule them by ID from a `NotificationLibrary` (`Schedule("daily_reward", args)`). Scheduling an existing ID replaces it. `NotificationConfig` holds Android channels, default icons, foreground display, quiet hours (fire times inside them move to the end) and a comeback reminder that is scheduled when the app goes to the background and cancelled when the player returns. `OnNotificationOpened` holds the notification that launched the app until the first subscriber arrives, so cold-start deep links aren't lost. Received, opened and push-token events are also raised on `GlobalEventSystem` (`NotificationReceivedEvent`, `NotificationOpenedEvent`, `PushTokenChangedEvent`). |
| Api | `Api_System/` | `ApiManager`/`ApiClient` — async HTTP client with auth-token handling, no coroutine host needed. |
| Game Statistics | `Game_Statistics_System/` | `StatisticsManager` tracks per-player metrics (counters, FPS, per-run data) with debounced JSON persistence. |
| Global Events | `GlobalEventsSystem/` | Static type-based pub/sub bus (`Listen<T>`/`Unlisten<T>`/`Raise<T>`). |

## Editor Tools

Enable/disable any of these from **Tools ▸ Unity Tools ▸ Tool Manager** (choices persist via `EditorPrefs`).

| Tool | Location | What it does |
| --- | --- | --- |
| Folder Generation | `Editor/FolderGenerationService.cs` | Generates a project folder structure from a list of paths. |
| SO Reset System | `Editor/SOResetSystem/` | Resets tracked ScriptableObjects when Play Mode stops. |
| Multi-Sprite Icon Preview | `Editor/MultipleSpriteProjectIcons.cs` | Shows per-sprite thumbnails (incl. sub-sprites) in the Project window's list view, with hover zoom. |
| Model Icon Preview | `Editor/ModelProjectIcons.cs` | Shows 3D model previews over the generic model icon in the Project window's list view. |
| Prefab Icon Preview | `Editor/PrefabPreviewProjectIcons.cs` | Shows actual previews of prefabs over the generic prefab icon in the Project window's list view. |
| Material Icon Preview | `Editor/MaterialProjectIcons.cs` | Shows material previews over the generic material icon in the Project window's list view. |
| iOS Post-Process Build | `Editor/IosPostProcessBuild.cs` | Adds User Tracking usage description and SKAdNetwork IDs to the built Xcode `Info.plist`. With Firebase Messaging or OneSignal defined, also adds the Push Notifications capability and the remote-notification background mode. |

## Scripting Define Symbols

Third-party providers compile against optional SDKs. Add the matching define under **Project Settings ▸ Player ▸ Scripting Define Symbols** once you've imported that SDK — without it, the provider still compiles but its calls are stubbed/no-op.

| Define | SDK |
| --- | --- |
| `AdMob_SDK_INSTALLED` | Google Mobile Ads (also enables UMP consent, iOS tracking plist entry) |
| `MetaAds_SDK_INSTALLED` | Meta Audience Network (SKAdNetwork plist entries) |
| `AppLovin_Adapter_INSTALLED` | AppLovin mediation adapter |
| `Liftoff_Adapter_INSTALLED` | Liftoff/Vungle mediation adapter |
| `UNITY_ADS_Adapter_INSTALLED` | Unity Ads mediation adapter |
| `LevelPlay_SDK_INSTALLED` | Unity LevelPlay / ironSource (`com.unity.services.levelplay`) |
| `AppLovinMAX_SDK_INSTALLED` | AppLovin MAX Unity plugin |
| `UnityAds_SDK_INSTALLED` | Unity Ads (`com.unity.ads`) |
| `FIREBASE_SDK_INSTALLED` | Firebase Analytics |
| `UNITY_ANALYTICS_SDK_INSTALLED` | Unity Gaming Services Analytics |
| `GAMEANALYTICS_SDK_INSTALLED` | GameAnalytics |
| `AMPLITUDE_SDK_INSTALLED` | Amplitude |
| `MIXPANEL_SDK_INSTALLED` | Mixpanel (`com.mixpanel.unity`) |
| `FIREBASE_AUTH_SDK_INSTALLED` | Firebase Authentication |
| `UNITY_AUTHENTICATION_SDK_INSTALLED` | Unity Gaming Services Authentication |
| `PLAYFAB_SDK_INSTALLED` | PlayFab |
| `UNITY_MOBILE_NOTIFICATIONS_INSTALLED` | Unity Mobile Notifications (`com.unity.mobile.notifications`) |
| `FIREBASE_MESSAGING_SDK_INSTALLED` | Firebase Cloud Messaging (also adds the iOS push capability) |
| `ONESIGNAL_SDK_INSTALLED` | OneSignal Unity SDK v5 (also adds the iOS push capability) |

## License

See the repository for license details.
