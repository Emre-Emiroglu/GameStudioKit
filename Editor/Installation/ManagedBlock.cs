namespace GameStudioKit.Editor.Installation
{
    /// <summary>
    /// Inserts or replaces the GameStudioKit block inside a user-owned Markdown file (CLAUDE.md, AGENTS.md)
    /// without touching anything outside the markers.
    /// </summary>
    public static class ManagedBlock
    {
        #region Constants
        public const string BeginMarker = "<!-- GameStudioKit:begin (managed by the GameStudioKit installer; edit outside these markers) -->";
        public const string EndMarker = "<!-- GameStudioKit:end -->";
        private const string BeginPrefix = "<!-- GameStudioKit:begin";
        #endregion

        #region Executes
        /// <summary>
        /// Returns <paramref name="existing"/> with the block set to <paramref name="body"/>. A file without
        /// markers gets the block appended; a missing or empty file becomes the block alone.
        /// </summary>
        public static string Merge(string existing, string body)
        {
            string block = BeginMarker + "\n" + Normalize(body).Trim() + "\n" + EndMarker;

            if (string.IsNullOrWhiteSpace(existing))
                return block + "\n";

            string text = Normalize(existing);
            int begin = text.IndexOf(BeginPrefix, System.StringComparison.Ordinal);
            int end = begin < 0 ? -1 : text.IndexOf(EndMarker, begin, System.StringComparison.Ordinal);

            if (begin >= 0 && end > begin)
                return text.Substring(0, begin) + block + text.Substring(end + EndMarker.Length);

            return text.TrimEnd() + "\n\n" + block + "\n";
        }
        #endregion

        #region Utilities
        private static string Normalize(string text) => text.Replace("\r\n", "\n");
        #endregion
    }
}
