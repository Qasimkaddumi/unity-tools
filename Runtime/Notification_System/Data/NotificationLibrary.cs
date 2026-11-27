using System.Collections.Generic;
using UnityEngine;

namespace Kaddumi.UnityTools.Notifications.Data
{
    /// <summary>
    /// ScriptableObject catalog mapping stable string IDs to <see cref="NotificationDefinition"/>s.
    /// Assign one asset in the NotificationManager inspector; game code then schedules by ID
    /// (e.g. <c>NotificationManager.Instance.Schedule("daily_reward")</c>). Mirrors <c>SoundLibrary</c>.
    /// </summary>
    [CreateAssetMenu(fileName = "NotificationLibrary", menuName = "Kaddumi/Notifications/NotificationLibrary")]
    public class NotificationLibrary : ScriptableObject
    {
        [Tooltip("Notifications this library exposes. Each is looked up by its Id (or asset name when the Id is " +
                 "blank), which must be unique within this library.")]
        [SerializeField] private List<NotificationDefinition> notifications = new List<NotificationDefinition>();

        private Dictionary<string, NotificationDefinition> _lookup;

        public IReadOnlyList<NotificationDefinition> Notifications => notifications;

        public bool TryGet(string id, out NotificationDefinition definition)
        {
            EnsureLookup();
            if (string.IsNullOrEmpty(id))
            {
                definition = null;
                return false;
            }
            return _lookup.TryGetValue(id, out definition);
        }

        private void EnsureLookup()
        {
            if (_lookup != null) return;
            _lookup = new Dictionary<string, NotificationDefinition>(notifications != null ? notifications.Count : 0);
            if (notifications == null) return;
            foreach (var n in notifications)
            {
                if (n == null) continue;
                _lookup[n.ResolvedId] = n; // last one wins on duplicates; OnValidate warns about them
            }
        }

        private void OnDisable() => _lookup = null;

#if UNITY_EDITOR
        private void OnValidate()
        {
            _lookup = null;
            if (notifications == null) return;
            var seen = new HashSet<string>();
            foreach (var n in notifications)
            {
                if (n == null) continue;
                if (!seen.Add(n.ResolvedId))
                {
                    Debug.LogWarning($"[NotificationLibrary] '{name}' has a duplicate notification Id '{n.ResolvedId}'. " +
                                     "Only the last entry with this Id can be scheduled.", this);
                }
            }
        }
#endif
    }
}
