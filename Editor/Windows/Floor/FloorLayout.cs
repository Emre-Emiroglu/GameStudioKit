using System;
using System.Collections.Generic;
using System.Linq;
using GameStudioKit.Editor.Live;
using UnityEngine;

namespace GameStudioKit.Editor.Windows.Floor
{
    /// <summary>
    /// Places the rooms and desks of the floor plan for a given width and finds the way between two desks: along the
    /// aisle behind the desks, out of the door, through the corridors and in again. Positions of characters are
    /// the point between their feet.
    /// </summary>
    public sealed class FloorLayout
    {
        #region Constants
        /// <summary>Width of the corridors between rooms.</summary>
        public const float Corridor = 20f;
        /// <summary>Height of a room's name strip.</summary>
        public const float RoomHeader = 22f;
        /// <summary>Height of a desk with its name.</summary>
        public const float DeskHeight = 86f;
        /// <summary>Width of the free lane that leads to the door.</summary>
        public const float Lane = 26f;
        /// <summary>Distance from the top of a desk's place to the feet of whoever sits there.</summary>
        public const float SeatOffset = 48f;
        private const float DeskWidth = 80f;
        private const float RoomWidth = 270f;
        private const float AisleOffset = 34f;
        private const float RoomPadding = 6f;
        private const float VisitorOffset = 24f;
        private const int MaxColumns = 4;
        #endregion

        #region ReadonlyFields
        private readonly List<FloorRoom> _rooms = new List<FloorRoom>();
        private readonly Dictionary<string, FloorSeat> _seats = new Dictionary<string, FloorSeat>(StringComparer.Ordinal);
        private readonly float _height;
        #endregion

        #region Getters
        /// <summary>Rooms in roster order.</summary>
        public IReadOnlyList<FloorRoom> Rooms => _rooms;
        /// <summary>Height of the whole floor.</summary>
        public float Height => _height;
        #endregion

        #region Constructor
        public FloorLayout(IReadOnlyList<StudioDepartment> departments, float width)
        {
            int columns = Mathf.Clamp(Mathf.FloorToInt((width - Corridor) / (RoomWidth + Corridor)), 1, MaxColumns);
            float roomWidth = Mathf.Floor((width - Corridor * (columns + 1)) / columns);
            int desksPerRow = Mathf.Max(1, Mathf.FloorToInt((roomWidth - Lane) / DeskWidth));
            float top = Corridor * 0.5f;

            for (int first = 0; first < departments.Count; first += columns)
            {
                List<StudioDepartment> row = departments.Skip(first).Take(columns).ToList();
                int deskRows = row.Max(department => Mathf.CeilToInt(department.Desks.Count / (float)desksPerRow));
                float height = RoomHeader + deskRows * DeskHeight + RoomPadding;

                for (int index = 0; index < row.Count; index++)
                {
                    Rect rect = new Rect(Corridor + index * (roomWidth + Corridor), top, roomWidth, height);
                    AddRoom(row[index], rect, desksPerRow);
                }

                top += height + Corridor;
            }

            _height = top;
        }
        #endregion

        #region Executes
        /// <summary>The place of <paramref name="agent"/>; false when the agent has no desk on this floor.</summary>
        public bool TryGetSeat(string agent, out FloorSeat seat) => _seats.TryGetValue(agent, out seat);

        /// <summary>Way from the seat of one agent to the side of another's desk; null when one of them has no desk.</summary>
        public List<Vector2> FindPath(string from, string to)
        {
            if (!_seats.TryGetValue(from, out FloorSeat start) || !_seats.TryGetValue(to, out FloorSeat end))
                return null;

            float startAisle = start.Rect.y + AisleOffset;
            float endAisle = end.Rect.y + AisleOffset;
            float side = start.Room == end.Room && start.Position.x > end.Position.x ? VisitorOffset : -VisitorOffset;
            Vector2 goal = new Vector2(end.Position.x + side, endAisle);
            List<Vector2> path = new List<Vector2> { start.Position, new Vector2(start.Position.x, startAisle) };

            if (start.Room != end.Room)
            {
                float startCorridor = start.Room.Rect.yMax + Corridor * 0.5f;
                float endCorridor = end.Room.Rect.yMax + Corridor * 0.5f;
                path.Add(new Vector2(start.Room.LaneX, startAisle));
                path.Add(new Vector2(start.Room.LaneX, startCorridor));

                if (!Mathf.Approximately(startCorridor, endCorridor))
                {
                    float crossing = start.Room.Rect.xMax + Corridor * 0.5f;
                    path.Add(new Vector2(crossing, startCorridor));
                    path.Add(new Vector2(crossing, endCorridor));
                }

                path.Add(new Vector2(end.Room.LaneX, endCorridor));
                path.Add(new Vector2(end.Room.LaneX, endAisle));
            }
            else if (!Mathf.Approximately(startAisle, endAisle))
            {
                path.Add(new Vector2(start.Room.LaneX, startAisle));
                path.Add(new Vector2(start.Room.LaneX, endAisle));
            }

            path.Add(goal);

            return path;
        }
        #endregion

        #region Utilities
        private void AddRoom(StudioDepartment department, Rect rect, int desksPerRow)
        {
            FloorRoom room = new FloorRoom(department, rect, rect.xMax - Lane * 0.5f);
            float deskWidth = (rect.width - Lane) / desksPerRow;

            for (int index = 0; index < department.Desks.Count; index++)
            {
                Rect place = new Rect(rect.x + index % desksPerRow * deskWidth,
                    rect.y + RoomHeader + index / desksPerRow * DeskHeight, deskWidth, DeskHeight);
                FloorSeat seat = new FloorSeat(department.Desks[index], room, place, index == 0);
                room.Add(seat);
                _seats[seat.Desk.Agent] = seat;
            }

            _rooms.Add(room);
        }
        #endregion
    }

    /// <summary>
    /// A room on the floor.
    /// </summary>
    public sealed class FloorRoom
    {
        #region ReadonlyFields
        private readonly StudioDepartment _department;
        private readonly Rect _rect;
        private readonly float _laneX;
        private readonly List<FloorSeat> _seats = new List<FloorSeat>();
        #endregion

        #region Getters
        /// <summary>Department in the room.</summary>
        public StudioDepartment Department => _department;
        /// <summary>Outer rectangle.</summary>
        public Rect Rect => _rect;
        /// <summary>Middle of the lane that ends at the door in the lower wall.</summary>
        public float LaneX => _laneX;
        /// <summary>Desks in the room.</summary>
        public IReadOnlyList<FloorSeat> Seats => _seats;
        #endregion

        #region Constructor
        public FloorRoom(StudioDepartment department, Rect rect, float laneX)
        {
            _department = department;
            _rect = rect;
            _laneX = laneX;
        }
        #endregion

        #region Executes
        internal void Add(FloorSeat seat) => _seats.Add(seat);
        #endregion
    }

    /// <summary>
    /// The place of one agent.
    /// </summary>
    public sealed class FloorSeat
    {
        #region ReadonlyFields
        private readonly StudioDesk _desk;
        private readonly FloorRoom _room;
        private readonly Rect _rect;
        private readonly bool _isLead;
        #endregion

        #region Getters
        /// <summary>Desk and agent.</summary>
        public StudioDesk Desk => _desk;
        /// <summary>Room the desk is in.</summary>
        public FloorRoom Room => _room;
        /// <summary>Desk, character and name.</summary>
        public Rect Rect => _rect;
        /// <summary>True for the first desk of a department.</summary>
        public bool IsLead => _isLead;
        /// <summary>Feet of the seated character.</summary>
        public Vector2 Position => new Vector2(_rect.center.x, _rect.y + FloorLayout.SeatOffset);
        #endregion

        #region Constructor
        public FloorSeat(StudioDesk desk, FloorRoom room, Rect rect, bool isLead)
        {
            _desk = desk;
            _room = room;
            _rect = rect;
            _isLead = isLead;
        }
        #endregion
    }
}
