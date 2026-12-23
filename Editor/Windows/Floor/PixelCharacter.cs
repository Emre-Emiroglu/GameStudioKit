using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameStudioKit.Editor.Windows.Floor
{
    /// <summary>
    /// What a character is drawn doing.
    /// </summary>
    public enum CharacterPose { Stand, WalkA, WalkB, TypeA, TypeB, WaveA, WaveB, Cheer }

    /// <summary>
    /// Where a character looks.
    /// </summary>
    public enum CharacterFacing { Front, Back, Left, Right }

    /// <summary>
    /// Pixel-art characters drawn in code, so the package ships no image files. Skin, hair colour and hair style
    /// come from the agent's name and stay the same on every machine; the shirt shows the department and a tie
    /// marks its lead. Owns its textures: dispose it with the window.
    /// </summary>
    public sealed class PixelCharacter : IDisposable
    {
        #region Constants
        /// <summary>Sprite width in pixels.</summary>
        public const int Width = 16;
        /// <summary>Sprite height in pixels.</summary>
        public const int Height = 20;
        private const int HairStyles = 4;
        #endregion

        #region StaticReadonlyFields
        private static readonly string[] Body =
        {
            "................",
            ".....HHHHHH.....",
            "....HHHHHHHH....",
            "....HHHHHHHH....",
            "....HSSSSSSH....",
            "....SSESSESS....",
            "....SSSSSSSS....",
            ".....SSSSSS.....",
            "......SSSS......",
            "....TTTTTTTT....",
            "...TTTTTTTTTT...",
            "...TtTTTTTTtT...",
            "...TtTTTTTTtT...",
            "...StTTTTTTtS...",
            "....TTTTTTTT....",
            "....PPPPPPPP....",
            "....PPP..PPP....",
            "....PPP..PPP....",
            "....PPP..PPP....",
            "....BBB..BBB...."
        };

        private static readonly Color32[] Skins =
        {
            new Color32(255, 219, 188, 255), new Color32(241, 194, 150, 255), new Color32(208, 150, 105, 255),
            new Color32(155, 103, 68, 255), new Color32(106, 68, 46, 255)
        };

        private static readonly Color32[] Hairs =
        {
            new Color32(44, 34, 32, 255), new Color32(92, 58, 36, 255), new Color32(158, 98, 48, 255),
            new Color32(222, 180, 96, 255), new Color32(168, 62, 44, 255), new Color32(150, 150, 158, 255)
        };
        #endregion

        #region ReadonlyFields
        private readonly Dictionary<(string agent, CharacterPose pose, CharacterFacing facing), Texture2D> _textures =
            new Dictionary<(string agent, CharacterPose pose, CharacterFacing facing), Texture2D>();
        #endregion

        #region Executes
        /// <summary>The sprite of <paramref name="agent"/>, drawn on first use.</summary>
        public Texture2D Get(string agent, Color shirt, bool isLead, CharacterPose pose, CharacterFacing facing)
        {
            (string agent, CharacterPose pose, CharacterFacing facing) key = (agent, pose, facing);

            if (_textures.TryGetValue(key, out Texture2D texture) && texture != null)
                return texture;

            uint hash = Hash(agent);
            char[][] rows = Draw((int)(hash % HairStyles), isLead, pose, facing);
            Color32 skin = Skins[hash / 7 % Skins.Length];
            Color32 hair = Hairs[hash / 61 % Hairs.Length];
            Color32[] pixels = new Color32[Width * Height];

            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                    pixels[(Height - 1 - y) * Width + x] = ColorOf(rows[y][x], skin, hair, shirt);
            }

            texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            _textures[key] = texture;

            return texture;
        }

        /// <summary>Destroys the textures.</summary>
        public void Dispose()
        {
            foreach (Texture2D texture in _textures.Values)
                UnityEngine.Object.DestroyImmediate(texture);

            _textures.Clear();
        }

        /// <summary>
        /// Sprite rows from top to bottom: <c>H</c> hair, <c>S</c> skin, <c>E</c> eye, <c>T</c>/<c>t</c> shirt,
        /// <c>R</c> tie, <c>P</c> trousers, <c>B</c> shoes, <c>.</c> nothing.
        /// </summary>
        public static char[][] Draw(int hairStyle, bool isLead, CharacterPose pose, CharacterFacing facing)
        {
            char[][] rows = Array.ConvertAll(Body, row => row.ToCharArray());

            DrawHair(rows, hairStyle);
            DrawFace(rows, facing);

            if (isLead && facing != CharacterFacing.Back)
            {
                for (int y = 9; y < 13; y++)
                    rows[y][7] = rows[y][8] = 'R';
            }

            switch (pose)
            {
                case CharacterPose.WalkA:
                    LiftLeg(rows, 4);
                    break;
                case CharacterPose.WalkB:
                    LiftLeg(rows, 9);
                    break;
                case CharacterPose.TypeA:
                    Hands(rows, 11, 12);
                    break;
                case CharacterPose.TypeB:
                    Hands(rows, 12, 11);
                    break;
                case CharacterPose.WaveA:
                    RaiseArm(rows, 12, 13, 13);
                    break;
                case CharacterPose.WaveB:
                    RaiseArm(rows, 12, 13, 14);
                    break;
                case CharacterPose.Cheer:
                    RaiseArm(rows, 12, 13, 14);
                    RaiseArm(rows, 3, 2, 1);
                    break;
            }

            return rows;
        }

        /// <summary>FNV-1a: unlike <c>string.GetHashCode</c>, the same in every session.</summary>
        public static uint Hash(string text)
        {
            uint hash = 2166136261;

            foreach (char character in text)
                hash = unchecked((hash ^ character) * 16777619);

            return hash;
        }
        #endregion

        #region Utilities
        private static void DrawHair(char[][] rows, int style)
        {
            switch (style)
            {
                case 1: // long
                    for (int y = 3; y < 10; y++)
                        rows[y][3] = rows[y][12] = 'H';
                    break;
                case 2: // bun
                    for (int x = 6; x < 10; x++)
                        rows[0][x] = 'H';
                    break;
                case 3: // curly
                    for (int y = 1; y < 5; y++)
                        rows[y][3] = rows[y][12] = 'H';
                    rows[0][5] = rows[0][7] = rows[0][8] = rows[0][10] = 'H';
                    break;
            }
        }

        private static void DrawFace(char[][] rows, CharacterFacing facing)
        {
            switch (facing)
            {
                case CharacterFacing.Back:
                    for (int y = 4; y < 7; y++)
                        Write(rows[y], 4, "HHHHHHHH");
                    break;
                case CharacterFacing.Left:
                    Write(rows[4], 4, "SSSSSHHH");
                    Write(rows[5], 4, "SESSESHH");
                    break;
                case CharacterFacing.Right:
                    Write(rows[4], 4, "HHHSSSSS");
                    Write(rows[5], 4, "HHSESSES");
                    break;
            }
        }

        private static void LiftLeg(char[][] rows, int x)
        {
            Write(rows[18], x, "BBB");
            Write(rows[19], x, "...");
        }

        private static void Hands(char[][] rows, int left, int right)
        {
            Write(rows[left], 5, "SS");
            Write(rows[right], 9, "SS");
        }

        private static void RaiseArm(char[][] rows, int shoulder, int elbow, int hand)
        {
            for (int y = 10; y < 14; y++)
                rows[y][shoulder] = '.';

            rows[10][shoulder] = rows[9][shoulder] = 'T';
            rows[8][elbow] = rows[7][elbow] = 'T';
            rows[6][hand] = rows[5][hand] = 'S';
        }

        private static void Write(char[] row, int start, string text)
        {
            for (int index = 0; index < text.Length; index++)
                row[start + index] = text[index];
        }

        private static Color32 ColorOf(char pixel, Color32 skin, Color32 hair, Color shirt)
        {
            switch (pixel)
            {
                case 'H': return hair;
                case 'S': return skin;
                case 'E': return new Color32(28, 28, 36, 255);
                case 'T': return shirt;
                case 't': return Color.Lerp(shirt, Color.black, 0.25f);
                case 'R': return new Color32(190, 44, 52, 255);
                case 'P': return new Color32(58, 66, 92, 255);
                case 'B': return new Color32(34, 32, 38, 255);
                default: return new Color32(0, 0, 0, 0);
            }
        }
        #endregion
    }
}
