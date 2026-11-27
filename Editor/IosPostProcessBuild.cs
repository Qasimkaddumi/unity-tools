#if UNITY_EDITOR && UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace Kaddumi.UnityTools.IosBuild.Editor
{
    public static class IosPostProcessBuild
    {
        [PostProcessBuild(1)]
        public static void OnPostProcessBuild(BuildTarget target, string pathToBuiltProject)
        {
            if (target != BuildTarget.iOS)
            {
                return;
            }

            ProcessInfoPlist(pathToBuiltProject);
        }

        /// <summary>
        /// Push providers (Firebase Messaging, OneSignal) need the Push Notifications capability
        /// (aps-environment entitlement) and the remote-notification background mode. Unity Mobile
        /// Notifications sets these itself from Project Settings > Mobile Notifications, so this only
        /// runs for the other push SDKs. Runs after <see cref="OnPostProcessBuild"/> so both edit the
        /// final Info.plist.
        /// </summary>
        [PostProcessBuild(2)]
        public static void OnPostProcessBuildPush(BuildTarget target, string pathToBuiltProject)
        {
#if FIREBASE_MESSAGING_SDK_INSTALLED || ONESIGNAL_SDK_INSTALLED
            if (target != BuildTarget.iOS)
            {
                return;
            }

            string projectPath = PBXProject.GetPBXProjectPath(pathToBuiltProject);
            var project = new PBXProject();
            project.ReadFromFile(projectPath);
            string mainTarget = project.GetUnityMainTargetGuid();

            // Reuse an entitlements file another plugin already set up, so we add to it instead of replacing it.
            string entitlements = project.GetBuildPropertyForAnyConfig(mainTarget, "CODE_SIGN_ENTITLEMENTS");
            if (string.IsNullOrEmpty(entitlements))
            {
                entitlements = "Unity-iPhone/Unity-iPhone.entitlements";
            }

            var capabilities = new ProjectCapabilityManager(projectPath, entitlements, null, mainTarget);
            // Development builds use the APNs sandbox; Xcode switches to production when exporting for distribution.
            capabilities.AddPushNotifications(EditorUserBuildSettings.development);
            capabilities.AddBackgroundModes(BackgroundModesOptions.RemoteNotifications);
            capabilities.WriteToFile();
#endif
        }

        private static void ProcessInfoPlist(string pathToBuiltProject)
        {
            string infoPlistPath = Path.Combine(pathToBuiltProject, "Info.plist");
            PlistDocument plistDocument = new PlistDocument();

            plistDocument.ReadFromString(File.ReadAllText(infoPlistPath));
            PlistElementDict rootDictionary = plistDocument.root;


#if AdMob_SDK_INSTALLED
            AddUserTrackingDescription(rootDictionary);
#endif

#if MetaAds_SDK_INSTALLED
            AddSkAdNetworkIdentifiers(rootDictionary);
#endif
            File.WriteAllText(infoPlistPath, plistDocument.WriteToString());
        }

        private static void AddUserTrackingDescription(PlistElementDict rootDictionary)
        {
            string trackingDescriptionKey = "NSUserTrackingUsageDescription";
            string trackingDescription = "We use tracking data to provide personalized ads and improve game performance.";

            rootDictionary.SetString(trackingDescriptionKey, trackingDescription);
        }

        private static void AddSkAdNetworkIdentifiers(PlistElementDict rootDictionary)
        {
            string skAdNetworkItemsKey = "SKAdNetworkItems";
            PlistElementArray skAdNetworkItemsArray;

            // Check if the array already exists to prevent overwriting other SDKs
            if (rootDictionary.values.TryGetValue(skAdNetworkItemsKey, out PlistElement existingElement))
            {
                skAdNetworkItemsArray = existingElement as PlistElementArray;
            }
            else
            {
                skAdNetworkItemsArray = rootDictionary.CreateArray(skAdNetworkItemsKey);
            }

            string[] skAdNetworkIds = new string[]
            {
                "v9wttpbfk9.skadnetwork",
                "n38lu8286q.skadnetwork"
            };

            foreach (string skAdId in skAdNetworkIds)
            {
                PlistElementDict skAdDict = skAdNetworkItemsArray.AddDict();
                skAdDict.SetString("SKAdNetworkIdentifier", skAdId);
            }
        }
    }
}
#endif