using System;
using System.Collections.Generic;
using System.Text;

namespace Kaddumi.UnityTools.Notifications.Core
{
    /// <summary>
    /// Helpers for the string IDs the system uses. Android identifies notifications by int, so
    /// string IDs are mapped with a stable hash: the same string gives the same int in every
    /// session, which is what lets <c>Cancel("daily_reward")</c> work after a restart.
    /// </summary>
    public static class NotificationIds
    {
        /// <summary>Payload key that carries the string ID through platforms that only keep an int.</summary>
        public const string IdKey = "__kid";

        public static string NewId() => Guid.NewGuid().ToString("N");

        /// <summary>Stable, positive 31-bit FNV-1a hash of <paramref name="id"/>.</summary>
        public static int ToInt(string id)
        {
            if (string.IsNullOrEmpty(id)) return 0;
            unchecked
            {
                uint hash = 2166136261;
                foreach (char c in id)
                {
                    hash ^= c;
                    hash *= 16777619;
                }
                int result = (int)(hash & 0x7FFFFFFF);
                return result == 0 ? 1 : result;
            }
        }

        /// <summary>Encodes a payload as a URL-style query string (a=1&amp;b=2), for single-string fields.</summary>
        public static string EncodeData(IDictionary<string, string> data)
        {
            if (data == null || data.Count == 0) return string.Empty;
            var sb = new StringBuilder();
            foreach (var pair in data)
            {
                if (pair.Key == null) continue;
                if (sb.Length > 0) sb.Append('&');
                sb.Append(Uri.EscapeDataString(pair.Key)).Append('=').Append(Uri.EscapeDataString(pair.Value ?? string.Empty));
            }
            return sb.ToString();
        }

        /// <summary>Reverses <see cref="EncodeData"/>. Anything not in that format comes back under the "data" key.</summary>
        public static Dictionary<string, string> DecodeData(string encoded)
        {
            var result = new Dictionary<string, string>();
            if (string.IsNullOrEmpty(encoded)) return result;

            foreach (var part in encoded.Split('&'))
            {
                int eq = part.IndexOf('=');
                if (eq <= 0)
                {
                    result.Clear();
                    result["data"] = encoded;
                    return result;
                }
                try
                {
                    result[Uri.UnescapeDataString(part.Substring(0, eq))] = Uri.UnescapeDataString(part.Substring(eq + 1));
                }
                catch (UriFormatException)
                {
                    result.Clear();
                    result["data"] = encoded;
                    return result;
                }
            }
            return result;
        }
    }
}
