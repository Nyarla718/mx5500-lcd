using System;
using System.Collections.Generic;
using System.Globalization;

namespace Mx5500Lcd
{
    // Splits a song title into pages that each fit the display width.
    // A page ends at the most natural break near an even share of the remaining width.
    // Every title has at least one page: a title of nothing but spaces is one empty page.
    public static class TitlePager
    {
        const string Opening = "([{\u3010\uFF08\u300C\u300E\u3008\u300A";
        const string Closing = ")]},.!?:;\u3011\uFF09\u300D\u300F\u3009\u300B\u3001\u3002\uFF0C\uFF01\uFF1F";

        public static List<string> Split(string title, Func<string, int> measure, int maxWidth, int maxPages)
        {
            List<string> pages = new List<string>();
            string rest = title.Trim();
            if (rest.Length == 0) pages.Add("");
            while (rest.Length > 0)
            {
                int total = measure(rest);
                if (total <= maxWidth) { pages.Add(rest); break; }
                if (pages.Count == maxPages - 1) { pages.Add(Truncate(rest, measure, maxWidth)); break; }
                double target = total / Math.Ceiling((double)total / maxWidth);
                int best = 0, lastFit = 0; double bestValue = double.MinValue;
                // candidate breaks are the starts of whole characters (a base letter with its marks, a surrogate pair)
                int[] starts = StringInfo.ParseCombiningCharacters(rest);
                for (int k = 1; k < starts.Length; k++)
                {
                    int i = starts[k];
                    int width = measure(rest.Substring(0, i).TrimEnd());
                    if (width > maxWidth) { if (lastFit == 0) lastFit = i; break; }
                    lastFit = i;
                    int quality = BreakQuality(rest, i);
                    if (quality == 0) continue;
                    double value = quality * 30 - Math.Abs(width - target);
                    if (value > bestValue) { bestValue = value; best = i; }
                }
                // one word wider than a page: cut where it stops fitting (a single character wider than a page goes whole)
                if (best == 0) best = lastFit > 0 ? lastFit : rest.Length;
                pages.Add(rest.Substring(0, best).Trim());
                rest = rest.Substring(best).Trim();
            }
            return pages;
        }

        // Cuts text so that it fits with an ellipsis at the end.
        public static string Truncate(string text, Func<string, int> measure, int maxWidth)
        {
            if (measure(text) <= maxWidth) return text;
            int n = text.Length;
            while (n > 0 && measure(text.Substring(0, n).TrimEnd() + "\u2026") > maxWidth) n--;
            return text.Substring(0, n).TrimEnd() + "\u2026";
        }

        // How natural a page break is between rest[i-1] and rest[i]: 0 = never, 1 = between two CJK characters,
        // 2 = after a closing mark or before an opening one, 3 = at a space.
        // Never before a closing mark or after an opening one: the mark stays with the word it belongs to.
        static int BreakQuality(string rest, int i)
        {
            if (rest[i - 1] == ' ' || rest[i] == ' ') return 3;
            if (Closing.IndexOf(rest[i]) >= 0 || Opening.IndexOf(rest[i - 1]) >= 0) return 0;
            if (Closing.IndexOf(rest[i - 1]) >= 0 || Opening.IndexOf(rest[i]) >= 0) return 2;
            if (IsLatin(rest[i - 1]) && IsLatin(rest[i])) return 0;
            return 1;
        }

        static bool IsLatin(char c) { return c < 0x2E80 && c != ' '; }
    }
}
