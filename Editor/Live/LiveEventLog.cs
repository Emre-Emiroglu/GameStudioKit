using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using GameStudioKit.Editor.Installation;

namespace GameStudioKit.Editor.Live
{
    /// <summary>
    /// Reads the live log piece by piece while hooks append to it. When the log is rotated, the rest of the old
    /// file is read before the new one starts.
    /// </summary>
    public sealed class LiveEventLog
    {
        #region Constants
        /// <summary>Folder of the live log relative to the repository root.</summary>
        public const string FolderPath = ".claude/gamestudiokit/live";
        /// <summary>Log file name.</summary>
        public const string FileName = "events.jsonl";
        /// <summary>The log before the last rotation.</summary>
        public const string PreviousFileName = "events.previous.jsonl";
        #endregion

        #region ReadonlyFields
        private readonly string _path;
        private readonly string _previousPath;
        #endregion

        #region Fields
        private long _position;
        private bool _started;
        #endregion

        #region Constructor
        public LiveEventLog(string repositoryRoot)
        {
            string folder = StudioPaths.ToAbsolute(repositoryRoot, FolderPath);
            _path = Path.Combine(folder, FileName);
            _previousPath = Path.Combine(folder, PreviousFileName);
        }
        #endregion

        #region Executes
        /// <summary>Events added since the last call (every logged event on the first call), oldest first.</summary>
        public List<LiveEvent> ReadNew()
        {
            List<LiveEvent> events = new List<LiveEvent>();
            FileInfo file = new FileInfo(_path);
            long length = file.Exists ? file.Length : 0;

            if (!_started)
            {
                _started = true;
                Read(_previousPath, 0, events);
            }
            else if (length < _position)
            {
                Read(_previousPath, _position, events);
                _position = 0;
            }

            if (length > _position)
                _position = Read(_path, _position, events);

            return events;
        }
        #endregion

        #region Utilities
        private static long Read(string path, long position, List<LiveEvent> events)
        {
            if (!File.Exists(path))
                return position;

            byte[] bytes;

            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (stream.Length <= position)
                    return position;

                stream.Seek(position, SeekOrigin.Begin);
                bytes = new byte[stream.Length - position];
                int filled = 0;

                while (filled < bytes.Length)
                {
                    int count = stream.Read(bytes, filled, bytes.Length - filled);

                    if (count == 0)
                        break;

                    filled += count;
                }

                Array.Resize(ref bytes, filled);
            }

            // A line without its newline is still being written: leave it for the next call.
            int end = Array.LastIndexOf(bytes, (byte)'\n') + 1;

            foreach (string line in Encoding.UTF8.GetString(bytes, 0, end).Split('\n'))
            {
                if (LiveEvent.TryParse(line, out LiveEvent liveEvent))
                    events.Add(liveEvent);
            }

            return position + end;
        }
        #endregion
    }
}
