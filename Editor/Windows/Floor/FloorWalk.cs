using System.Collections.Generic;
using UnityEngine;

namespace GameStudioKit.Editor.Windows.Floor
{
    /// <summary>
    /// A walk to a colleague's desk and back: the character carries papers there and returns without them.
    /// </summary>
    public sealed class FloorWalk
    {
        #region Constants
        private const float Speed = 260f;
        private const float HandoverSeconds = 0.7f;
        #endregion

        #region ReadonlyFields
        private readonly string _from;
        private readonly string _to;
        #endregion

        #region Getters
        /// <summary>Agent that walks.</summary>
        public string From => _from;
        /// <summary>Agent that is visited.</summary>
        public string To => _to;
        /// <summary>Clock time at which the walk began; null while it waits for an earlier walk.</summary>
        public double? Started { get; set; }
        #endregion

        #region Constructor
        public FloorWalk(string from, string to)
        {
            _from = from;
            _to = to;
        }
        #endregion

        #region Executes
        /// <summary>Where the character is <paramref name="seconds"/> after it left.</summary>
        public static FloorWalkStep Sample(IReadOnlyList<Vector2> path, float seconds)
        {
            float length = 0f;

            for (int index = 1; index < path.Count; index++)
                length += Vector2.Distance(path[index - 1], path[index]);

            float oneWay = length / Speed;

            if (seconds < oneWay)
                return Along(path, seconds * Speed, true);

            if (seconds < oneWay + HandoverSeconds)
                return new FloorWalkStep(path[path.Count - 1], Vector2.zero, seconds < oneWay + HandoverSeconds * 0.5f, false);

            float back = seconds - oneWay - HandoverSeconds;

            return back < oneWay
                ? Along(path, length - back * Speed, false)
                : new FloorWalkStep(path[0], Vector2.zero, false, true);
        }
        #endregion

        #region Utilities
        private static FloorWalkStep Along(IReadOnlyList<Vector2> path, float distance, bool isGoing)
        {
            for (int index = 1; index < path.Count; index++)
            {
                Vector2 segment = path[index] - path[index - 1];
                float length = segment.magnitude;

                if (distance <= length && length > 0f)
                {
                    Vector2 direction = segment / length;

                    return new FloorWalkStep(path[index - 1] + direction * distance, isGoing ? direction : -direction, isGoing, false);
                }

                distance -= length;
            }

            return new FloorWalkStep(path[path.Count - 1], Vector2.zero, isGoing, false);
        }
        #endregion
    }

    /// <summary>
    /// One moment of a <see cref="FloorWalk"/>.
    /// </summary>
    public readonly struct FloorWalkStep
    {
        #region ReadonlyFields
        private readonly Vector2 _position;
        private readonly Vector2 _direction;
        private readonly bool _isCarrying;
        private readonly bool _isDone;
        #endregion

        #region Getters
        /// <summary>Feet of the character.</summary>
        public Vector2 Position => _position;
        /// <summary>Walking direction; zero while standing.</summary>
        public Vector2 Direction => _direction;
        /// <summary>True until the papers are handed over.</summary>
        public bool IsCarrying => _isCarrying;
        /// <summary>True once the character is back at its desk.</summary>
        public bool IsDone => _isDone;
        #endregion

        #region Constructor
        public FloorWalkStep(Vector2 position, Vector2 direction, bool isCarrying, bool isDone)
        {
            _position = position;
            _direction = direction;
            _isCarrying = isCarrying;
            _isDone = isDone;
        }
        #endregion
    }
}
