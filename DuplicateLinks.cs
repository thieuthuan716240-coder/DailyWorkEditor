using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DailyWorkEditor
{
    internal static class DuplicateLinks
    {
        internal static List<List<DailyWorkEntry>> Find(IEnumerable<DailyWorkEntry> entries)
        {
            return entries.GroupBy(Key, StringComparer.Ordinal).Where(group => group.Count() > 1)
                .Select(group => group.ToList()).ToList();
        }

        private static string Key(DailyWorkEntry entry)
        {
            string target = DailyWorkStore.TrimPath(entry.Target);
            if (entry.Kind != EntryKind.Website)
                return entry.Kind + "|" + Path.GetFullPath(target).ToUpperInvariant();

            // Only normalize scheme, authority and the missing root slash. A path,
            // query, fragment or explicitly chosen browser can change the result.
            var uri = new Uri(target, UriKind.Absolute);
            int suffix = target.IndexOfAny(new[] { '/', '?', '#' }, target.IndexOf("://", StringComparison.Ordinal) + 3);
            string tail = suffix < 0 ? "/" : target.Substring(suffix);
            if (tail[0] != '/') tail = "/" + tail;
            return entry.Kind + "|" + entry.Browser + "|" + uri.GetLeftPart(UriPartial.Authority).ToLowerInvariant() + tail;
        }

        internal static bool Remove(List<DailyWorkEntry> entries, List<List<DailyWorkEntry>> groups, IEnumerable<DailyWorkEntry> selected)
        {
            var remove = new HashSet<DailyWorkEntry>(selected);
            if (remove.Count == 0 || !remove.IsSubsetOf(groups.SelectMany(group => group)) ||
                !remove.IsSubsetOf(entries) || groups.Any(group => group.All(remove.Contains))) return false;
            entries.RemoveAll(remove.Contains);
            return true;
        }
    }
}
