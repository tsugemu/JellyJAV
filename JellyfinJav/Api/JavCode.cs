namespace JellyfinJav.Api
{
    using System.Globalization;
    using System.Text.RegularExpressions;

    /// <summary>Helpers to normalize jav codes and DMM content ids.</summary>
    public static class JavCode
    {
        private static readonly Regex CodeRx = new Regex(@"^([A-Za-z]+)-?(\d+)$", RegexOptions.Compiled);

        // DMM content ids look like "ssis00001", "118abp00001" or "h_1234abc00123".
        private static readonly Regex ContentIdRx = new Regex(@"^(?:h_)?\d*([a-z]+)(\d+)[a-z]?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <summary>Normalizes a jav code so it can be compared. Ex: "abp-01" and "ABP001" become "ABP-001".</summary>
        /// <param name="code">The jav code.</param>
        /// <returns>The normalized code, or null if it doesn't look like a jav code.</returns>
        public static string? Normalize(string? code)
        {
            var match = CodeRx.Match(code?.Trim() ?? string.Empty);
            if (!match.Success)
            {
                return null;
            }

            var number = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
            return $"{match.Groups[1].Value.ToUpperInvariant()}-{number:D3}";
        }

        /// <summary>Derives the jav code from a DMM content id. Ex: "118abp00001" becomes "ABP-001".</summary>
        /// <param name="contentId">The DMM content id.</param>
        /// <returns>The jav code, or null if it can't be derived.</returns>
        public static string? FromContentId(string? contentId)
        {
            var match = ContentIdRx.Match(contentId ?? string.Empty);
            if (!match.Success)
            {
                return null;
            }

            return Normalize(match.Groups[1].Value + "-" + match.Groups[2].Value);
        }

        /// <summary>Guesses the most common DMM content id for a code. Ex: "SSIS-001" becomes "ssis00001".</summary>
        /// <param name="code">A normalized jav code.</param>
        /// <returns>The guessed content id.</returns>
        public static string GuessContentId(string code)
        {
            var parts = code.Split('-');
            var number = int.Parse(parts[1], CultureInfo.InvariantCulture);
            return parts[0].ToLowerInvariant() + number.ToString("D5", CultureInfo.InvariantCulture);
        }
    }
}
