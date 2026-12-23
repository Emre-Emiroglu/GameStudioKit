using System;
using System.Collections.Generic;
using System.Linq;
using GameStudioKit.Editor.Live;
using UnityEditor;
using UnityEngine;

namespace GameStudioKit.Editor.Windows.Floor
{
    /// <summary>
    /// Draws the living floor: rooms, desks, characters that type, raise a hand or carry work to a colleague, and
    /// the celebration of a passed gate. Holds only what is needed for the animation; who does what comes from
    /// <see cref="StudioFloor"/>.
    /// </summary>
    public sealed class FloorView : IDisposable
    {
        #region Constants
        private const string GuestsRoom = "Guests";
        private const float PixelSize = 2f;
        private const float WallWidth = 2f;
        private const float DeskTop = 34f;
        private const double CelebrationSeconds = 7;
        private const int WalkLimit = 3;
        private const int ConfettiCount = 90;
        #endregion

        #region StaticReadonlyFields
        /// <summary>A hand-off older than this is history and is not acted out.</summary>
        private static readonly TimeSpan HandoffAge = TimeSpan.FromSeconds(10);
        private static readonly Color WorkingColor = new Color(0.16f, 0.47f, 0.80f);
        private static readonly Color WaitingColor = new Color(0.98f, 0.72f, 0.16f);
        private static readonly Color WoodColor = new Color(0.55f, 0.38f, 0.24f);
        private static readonly Color DarkWoodColor = new Color(0.40f, 0.27f, 0.17f);
        private static readonly Color LaptopColor = new Color(0.20f, 0.21f, 0.25f);
        private static readonly Color ScreenColor = new Color(0.45f, 0.85f, 1f);

        private static readonly Dictionary<string, Color> DepartmentColors = new Dictionary<string, Color>(StringComparer.Ordinal)
        {
            { "Management", new Color(0.36f, 0.40f, 0.52f) },
            { "Game Design", new Color(0.55f, 0.36f, 0.75f) },
            { "Engineering", new Color(0.20f, 0.50f, 0.78f) },
            { "Art", new Color(0.86f, 0.40f, 0.36f) },
            { "Technical Art", new Color(0.86f, 0.55f, 0.22f) },
            { "Audio", new Color(0.20f, 0.62f, 0.56f) },
            { "QA", new Color(0.42f, 0.64f, 0.28f) },
            { "Publishing & LiveOps", new Color(0.80f, 0.36f, 0.60f) },
            { "Narrative & Localization", new Color(0.70f, 0.60f, 0.24f) }
        };
        #endregion

        #region ReadonlyFields
        private readonly PixelCharacter _characters = new PixelCharacter();
        private readonly Dictionary<string, List<FloorWalk>> _walks = new Dictionary<string, List<FloorWalk>>(StringComparer.Ordinal);
        private readonly List<Actor> _actors = new List<Actor>();
        #endregion

        #region Fields
        private FloorLayout _layout;
        private bool _animate = true;
        private string _celebration;
        private double _celebrationStart;
        private GUIStyle _name;
        private GUIStyle _badge;
        private GUIStyle _banner;
        #endregion

        #region Getters
        /// <summary>Move the characters. Off: everyone stays seated, states are still shown.</summary>
        public bool Animate
        {
            get => _animate;
            set
            {
                _animate = value;

                if (!value)
                    _walks.Clear();
            }
        }

        /// <summary>Somebody walks or the studio celebrates, so the window should repaint smoothly.</summary>
        public bool IsMoving => _animate && (_walks.Count > 0 || IsCelebrating);
        private bool IsCelebrating => _celebration != null && Clock - _celebrationStart < CelebrationSeconds;
        private static double Clock => EditorApplication.timeSinceStartup;
        #endregion

        #region Executes
        /// <summary>Lets the character that hands over walk to its colleague; old hand-offs are skipped.</summary>
        public void Add(LiveHandoff handoff, DateTime now)
        {
            if (!_animate || now - handoff.Time > HandoffAge)
                return;

            if (!_walks.TryGetValue(handoff.From, out List<FloorWalk> walks))
            {
                walks = new List<FloorWalk>();
                _walks.Add(handoff.From, walks);
            }

            if (walks.Count < WalkLimit)
                walks.Add(new FloorWalk(handoff.From, handoff.To));
        }

        /// <summary>Celebrates for a few seconds under <paramref name="title"/>.</summary>
        public void Celebrate(string title)
        {
            _celebration = title;
            _celebrationStart = Clock;
        }

        /// <summary>Draws the floor with the layout system; returns the agent that was clicked, or null.</summary>
        public string Draw(StudioFloor floor, DateTime now, float width, string selected, Func<StudioDesk, bool> isOff)
        {
            BuildStyles();

            if (_layout == null || Event.current.type == EventType.Layout)
            {
                _layout = new FloorLayout(Rooms(floor, now), width);
                AdvanceWalks();
            }

            Rect area = GUILayoutUtility.GetRect(width, _layout.Height);
            GUI.BeginGroup(area);

            if (Event.current.type == EventType.Repaint)
                DrawFloor(floor, now, selected, isOff);

            string clicked = DrawButtons(floor, now, isOff);
            GUI.EndGroup();

            return clicked;
        }

        /// <summary>Draws the banner and confetti over <paramref name="area"/> while the studio celebrates.</summary>
        public void DrawCelebration(Rect area)
        {
            if (!IsCelebrating || Event.current.type != EventType.Repaint)
                return;

            BuildStyles();
            float seconds = (float)(Clock - _celebrationStart);

            if (_animate)
            {
                GUI.BeginClip(area);
                DrawConfetti(area.size, seconds);
                GUI.EndClip();
            }

            Vector2 size = _banner.CalcSize(new GUIContent(_celebration));
            Rect banner = new Rect(area.center.x - size.x * 0.5f - 14f, area.y + 14f, size.x + 28f, 30f);
            EditorGUI.DrawRect(banner, new Color(0.16f, 0.42f, 0.22f));
            GUI.Label(banner, _celebration, _banner);
        }

        /// <summary>Destroys the sprites.</summary>
        public void Dispose() => _characters.Dispose();
        #endregion

        #region Drawing
        private void DrawFloor(StudioFloor floor, DateTime now, string selected, Func<StudioDesk, bool> isOff)
        {
            EditorGUI.DrawRect(new Rect(0f, 0f, 10000f, _layout.Height), Shade(0.27f, 0.62f));
            _actors.Clear();

            foreach (FloorRoom room in _layout.Rooms)
            {
                DrawRoom(room);

                foreach (FloorSeat seat in room.Seats)
                    AddActor(floor, now, seat, seat.Desk.Agent == selected, isOff(seat.Desk));
            }

            // Whoever stands further down is in front.
            foreach (Actor actor in _actors.OrderBy(actor => actor.Position.y))
                DrawActor(actor);
        }

        private static void DrawRoom(FloorRoom room)
        {
            Rect rect = room.Rect;
            Color color = ColorOf(room.Department.Name);
            Color ground = Color.Lerp(Shade(0.23f, 0.80f), color, 0.14f);
            EditorGUI.DrawRect(rect, Color.Lerp(Shade(0.12f, 0.45f), color, 0.35f));
            EditorGUI.DrawRect(new Rect(rect.x + WallWidth, rect.y + WallWidth, rect.width - WallWidth * 2f, rect.height - WallWidth * 2f), ground);
            EditorGUI.DrawRect(new Rect(room.LaneX - 11f, rect.yMax - WallWidth, 22f, WallWidth), ground);
            EditorGUI.DrawRect(new Rect(rect.x + WallWidth, rect.y + WallWidth, rect.width - WallWidth * 2f, FloorLayout.RoomHeader - 4f),
                Color.Lerp(Shade(0.18f, 0.70f), color, 0.40f));
            GUI.Label(new Rect(rect.x + 8f, rect.y + 2f, rect.width - 16f, 18f), room.Department.Name, EditorStyles.boldLabel);
        }

        private void AddActor(StudioFloor floor, DateTime now, FloorSeat seat, bool isSelected, bool isModuleOff)
        {
            string name = seat.Desk.Agent;
            List<LiveAgent> present = floor.At(name, now);
            LiveAgentState state = present.Count == 0 ? LiveAgentState.Idle : floor.StateOf(present[0], now);
            int active = present.Count(instance => floor.StateOf(instance, now) != LiveAgentState.Idle);
            FloorWalkStep? step = StepOf(name);
            bool isEmpty = step.HasValue || (isModuleOff && present.Count == 0);

            _actors.Add(new Actor(seat, seat.Position, state, step, active, !isEmpty, true, isSelected, isModuleOff && present.Count == 0));

            if (step.HasValue)
                _actors.Add(new Actor(seat, step.Value.Position, state, step, active, true, false, false, false));
        }

        private void DrawActor(Actor actor)
        {
            FloorSeat seat = actor.Seat;

            if (actor.IsSelected)
                EditorGUI.DrawRect(new Rect(seat.Rect.x + 2f, seat.Rect.y, seat.Rect.width - 4f, seat.Rect.height - 2f),
                    new Color(WorkingColor.r, WorkingColor.g, WorkingColor.b, 0.35f));

            if (actor.HasCharacter)
                DrawCharacter(actor);

            if (!actor.IsAtDesk)
                return;

            DrawDesk(seat, actor);
            Color previous = GUI.color;

            if (actor.IsOff)
                GUI.color = new Color(previous.r, previous.g, previous.b, 0.45f);

            GUI.Label(new Rect(seat.Rect.x, seat.Rect.y + 56f, seat.Rect.width, 28f), seat.Desk.Agent.Replace('-', ' '), _name);
            GUI.color = previous;

            if (actor.Active > 1)
                GUI.Label(new Rect(seat.Position.x + 24f, seat.Rect.y + 38f, 24f, 14f), $"×{actor.Active}", EditorStyles.miniLabel);
        }

        private void DrawCharacter(Actor actor)
        {
            string name = actor.Seat.Desk.Agent;
            CharacterFacing facing = CharacterFacing.Front;
            CharacterPose pose = PoseOf(actor, name, ref facing);
            Texture2D sprite = _characters.Get(name, ColorOf(actor.Seat.Room.Department.Name), actor.Seat.IsLead, pose, facing);
            Vector2 size = new Vector2(PixelCharacter.Width, PixelCharacter.Height) * PixelSize;
            Rect rect = new Rect(Mathf.Round(actor.Position.x - size.x * 0.5f), Mathf.Round(actor.Position.y - size.y), size.x, size.y);
            GUI.DrawTexture(rect, sprite, ScaleMode.StretchToFill, true);

            if (!actor.IsAtDesk && actor.Step.Value.IsCarrying)
            {
                Rect paper = new Rect(rect.center.x - 5f, rect.y + 22f, 10f, 12f);
                EditorGUI.DrawRect(paper, Color.white);
                EditorGUI.DrawRect(new Rect(paper.x + 2f, paper.y + 3f, 6f, 1f), Color.gray);
                EditorGUI.DrawRect(new Rect(paper.x + 2f, paper.y + 6f, 6f, 1f), Color.gray);
                EditorGUI.DrawRect(new Rect(paper.x + 2f, paper.y + 9f, 4f, 1f), Color.gray);
            }

            if (actor.State == LiveAgentState.Idle)
                return;

            bool isWaiting = actor.State == LiveAgentState.Waiting;
            Rect bubble = new Rect(rect.x - 12f, rect.y - 1f, 18f, 14f);
            EditorGUI.DrawRect(bubble, isWaiting ? WaitingColor : WorkingColor);
            EditorGUI.DrawRect(new Rect(bubble.xMax - 4f, bubble.yMax, 4f, 3f), isWaiting ? WaitingColor : WorkingColor);
            _badge.normal.textColor = isWaiting ? Color.black : Color.white;
            GUI.Label(bubble, isWaiting ? "!" : new string('.', _animate ? 1 + Frame(2f, name, 3) : 3), _badge);
        }

        private CharacterPose PoseOf(Actor actor, string name, ref CharacterFacing facing)
        {
            if (!actor.IsAtDesk)
            {
                Vector2 direction = actor.Step.Value.Direction;

                if (direction == Vector2.zero)
                    return CharacterPose.Stand;

                facing = Mathf.Abs(direction.x) > Mathf.Abs(direction.y)
                    ? direction.x > 0f ? CharacterFacing.Right : CharacterFacing.Left
                    : direction.y < 0f ? CharacterFacing.Back : CharacterFacing.Front;

                return Frame(7f, name, 2) == 0 ? CharacterPose.WalkA : CharacterPose.WalkB;
            }

            if (actor.State == LiveAgentState.Waiting)
                return _animate && Frame(3f, name, 2) == 1 ? CharacterPose.WaveB : CharacterPose.WaveA;

            if (IsCelebrating)
                return !_animate || Frame(3f, name, 2) == 0 ? CharacterPose.Cheer : CharacterPose.Stand;

            if (actor.State == LiveAgentState.Working)
                return _animate && Frame(6f, name, 2) == 1 ? CharacterPose.TypeB : CharacterPose.TypeA;

            return CharacterPose.Stand;
        }

        private static void DrawDesk(FloorSeat seat, Actor actor)
        {
            float x = Mathf.Round(seat.Position.x);
            float y = seat.Rect.y + DeskTop;

            if (!actor.HasCharacter)
                EditorGUI.DrawRect(new Rect(x - 9f, y - 14f, 18f, 16f), LaptopColor);

            EditorGUI.DrawRect(new Rect(x - 26f, y, 52f, 6f), WoodColor);
            EditorGUI.DrawRect(new Rect(x - 26f, y + 6f, 52f, 14f), DarkWoodColor);

            if (actor.IsOff)
                return;

            // The back of an open laptop while working, a closed one otherwise.
            if (actor.State == LiveAgentState.Working && actor.HasCharacter)
            {
                EditorGUI.DrawRect(new Rect(x + 8f, y - 9f, 16f, 11f), LaptopColor);
                EditorGUI.DrawRect(new Rect(x + 14f, y - 5f, 4f, 3f), ScreenColor);
            }
            else
            {
                EditorGUI.DrawRect(new Rect(x + 8f, y, 16f, 3f), LaptopColor);
            }
        }

        private static void DrawConfetti(Vector2 size, float seconds)
        {
            for (int index = 0; index < ConfettiCount; index++)
            {
                uint hash = PixelCharacter.Hash("confetti" + index);
                float speed = 90f + hash % 90;
                float y = (seconds - hash / 97 % 200 / 100f) * speed;

                if (y < 0f || y > size.y)
                    continue;

                float x = hash / 31 % 1000 / 1000f * size.x + Mathf.Sin(seconds * 3f + index) * 8f;
                Color color = Color.HSVToRGB(hash / 13 % 100 / 100f, 0.7f, 1f);
                EditorGUI.DrawRect(new Rect(Mathf.Round(x), Mathf.Round(y), 5f, index % 2 == 0 ? 5f : 3f), color);
            }
        }

        private string DrawButtons(StudioFloor floor, DateTime now, Func<StudioDesk, bool> isOff)
        {
            string clicked = null;

            foreach (FloorSeat seat in _layout.Rooms.SelectMany(room => room.Seats))
            {
                LiveAgent agent = floor.At(seat.Desk.Agent, now).FirstOrDefault();
                string tooltip = agent != null ? agent.Activity : isOff(seat.Desk) ? "Optional module, off in the Head of Studio profile" : "Not called yet";

                if (GUI.Button(seat.Rect, new GUIContent(string.Empty, $"{seat.Desk.Agent}\n{tooltip}"), GUIStyle.none))
                    clicked = seat.Desk.Agent;
            }

            return clicked;
        }
        #endregion

        #region Utilities
        private static List<StudioDepartment> Rooms(StudioFloor floor, DateTime now)
        {
            List<StudioDepartment> rooms = StudioRoster.Departments.ToList();
            List<string> guests = floor.Guests(now);

            if (guests.Count > 0)
                rooms.Add(new StudioDepartment(GuestsRoom, guests.Select(guest => new StudioDesk(guest)).ToArray()));

            return rooms;
        }

        private void AdvanceWalks()
        {
            foreach (string name in _walks.Keys.ToList())
            {
                List<FloorWalk> walks = _walks[name];

                while (walks.Count > 0)
                {
                    walks[0].Started ??= Clock;
                    List<Vector2> path = _layout.FindPath(walks[0].From, walks[0].To);

                    if (path != null && !FloorWalk.Sample(path, (float)(Clock - walks[0].Started.Value)).IsDone)
                        break;

                    walks.RemoveAt(0);
                }

                if (walks.Count == 0)
                    _walks.Remove(name);
            }
        }

        private FloorWalkStep? StepOf(string name)
        {
            if (!_walks.TryGetValue(name, out List<FloorWalk> walks) || !walks[0].Started.HasValue)
                return null;

            List<Vector2> path = _layout.FindPath(walks[0].From, walks[0].To);

            if (path == null)
                return null;

            FloorWalkStep step = FloorWalk.Sample(path, (float)(Clock - walks[0].Started.Value));

            return step.IsDone ? (FloorWalkStep?)null : step;
        }

        /// <summary>Animation frame; the name shifts it so that characters do not move in step.</summary>
        private static int Frame(float perSecond, string name, int count) =>
            (int)((long)(Clock * perSecond) + PixelCharacter.Hash(name) % count) % count;

        private static Color ColorOf(string department) =>
            DepartmentColors.TryGetValue(department, out Color color) ? color : new Color(0.55f, 0.55f, 0.58f);

        private static Color Shade(float dark, float light)
        {
            float value = EditorGUIUtility.isProSkin ? dark : light;

            return new Color(value, value, value);
        }

        private void BuildStyles()
        {
            if (_name != null)
                return;

            _name = new GUIStyle(EditorStyles.miniLabel) { wordWrap = true, richText = false, alignment = TextAnchor.UpperCenter, padding = new RectOffset() };
            _badge = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter, padding = new RectOffset() };
            _banner = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 14, richText = false };
            _banner.normal.textColor = Color.white;
        }
        #endregion

        #region Nested
        private readonly struct Actor
        {
            public readonly FloorSeat Seat;
            public readonly Vector2 Position;
            public readonly LiveAgentState State;
            public readonly FloorWalkStep? Step;
            public readonly int Active;
            public readonly bool HasCharacter;
            public readonly bool IsAtDesk;
            public readonly bool IsSelected;
            public readonly bool IsOff;

            public Actor(FloorSeat seat, Vector2 position, LiveAgentState state, FloorWalkStep? step, int active,
                bool hasCharacter, bool isAtDesk, bool isSelected, bool isOff)
            {
                Seat = seat;
                Position = position;
                State = state;
                Step = step;
                Active = active;
                HasCharacter = hasCharacter;
                IsAtDesk = isAtDesk;
                IsSelected = isSelected;
                IsOff = isOff;
            }
        }
        #endregion
    }
}
