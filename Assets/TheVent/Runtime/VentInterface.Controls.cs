using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        // The order matches the eight-column atlas, reading from the top left.
        private enum ControlIcon
        {
            None = -1,
            W, A, S, D, Up, Left, Down, Right,
            MouseMove, MouseLeft, MouseMiddle, MouseRight, MouseWheel, C, Shift, Ctrl,
            Space, L, G, F, E, R, T, I,
            V, X, Y, N, Q, Tab, Esc, Home,
            P, Z, F1, F2, F3, F4
        }

        private readonly struct ControlHint
        {
            public readonly string Label;
            public readonly ControlIcon Icon, Alternative;

            public ControlHint(string label, ControlIcon icon, ControlIcon alternative = ControlIcon.None)
            {
                Label = label;
                Icon = icon;
                Alternative = alternative;
            }
        }

        private static readonly ControlHint[] CrawlHints =
        {
            new("MAP", ControlIcon.Tab),
            new("LOOK BACK", ControlIcon.C), new("HIDE", ControlIcon.Q),
            new("LOW", ControlIcon.Ctrl), new("LISTEN", ControlIcon.L), new("MARK", ControlIcon.G)
        };

        private static readonly ControlHint[] ClimbHints =
        {
            new("Continue", ControlIcon.W), new("Reverse", ControlIcon.S)
        };

        private static readonly ControlHint[] GrilleHints =
        {
            new("Secure", ControlIcon.E), new("Set decoy", ControlIcon.X)
        };

        private static readonly ControlHint[] ArchiveChoiceHints =
        {
            new("Destroy the record", ControlIcon.Y), new("File the record", ControlIcon.N)
        };

        private static Texture2D controlAtlas;

        private void DrawControlIcon(Rect at, ControlIcon icon, Color tint)
        {
            if (Event.current.type != EventType.Repaint || icon == ControlIcon.None) return;
            if (controlAtlas == null)
            {
                Text(at, icon.ToString(), 11, tint, align: TextAnchor.MiddleCenter);
                return;
            }

            int index = (int)icon;
            const float cell = 1f / 8;
            const float row = 1f / 5;
            // Trim the transparent outer margin while retaining the different key and mouse silhouettes.
            const float inset = 7f / 128;
            var uv = new Rect((index % 8 + inset) * cell, (4 - index / 8 + inset) * row,
                cell * (1 - 2 * inset), row * (1 - 2 * inset));
            Color previous = GUI.color;
            GUI.color = tint;
            GUI.DrawTextureWithTexCoords(at, controlAtlas, uv, true);
            GUI.color = previous;
        }

        private float HintTextWidth(string caption, int size) => Mathf.Ceil(Measure(caption, size, Letter.Code));

        private float HintWidth(ControlHint hint, int textSize, float iconSize) =>
            iconSize * (hint.Alternative == ControlIcon.None ? 1 : 2) + 5 + HintTextWidth(hint.Label, textSize);

        private void DrawHint(float x, Rect line, ControlHint hint, Color tint, int textSize, float iconSize)
        {
            float y = line.center.y - iconSize * .5f;
            DrawControlIcon(new Rect(x, y, iconSize, iconSize), hint.Icon, tint);
            x += iconSize;
            if (hint.Alternative != ControlIcon.None)
            {
                DrawControlIcon(new Rect(x, y, iconSize, iconSize), hint.Alternative, tint);
                x += iconSize;
            }
            Print(new Rect(x + 5, line.y, HintTextWidth(hint.Label, textSize) + 2, line.height), hint.Label, textSize, tint, Letter.Code);
        }

        private void ShowHint(Rect line, string caption, ControlIcon icon, Color tint, int textSize = 14,
            float iconSize = 27, TextAnchor align = TextAnchor.MiddleCenter, ControlIcon alternative = ControlIcon.None)
        {
            if (Event.current.type != EventType.Repaint) return;
            var hint = new ControlHint(caption, icon, alternative);
            float span = HintWidth(hint, textSize, iconSize);
            float x = align == TextAnchor.MiddleRight ? line.xMax - span :
                align == TextAnchor.MiddleCenter ? line.center.x - span * .5f : line.x;
            DrawHint(x, line, hint, tint, textSize, iconSize);
        }

        private void ControlStrip(Rect line, ControlHint[] hints, Color tint, int size = 12, float icon = 23,
            float gap = 16, TextAnchor align = TextAnchor.MiddleLeft)
        {
            if (Event.current.type != EventType.Repaint) return;
            float x = line.x;
            if (align != TextAnchor.MiddleLeft)
            {
                float span = (hints.Length - 1) * gap;
                foreach (ControlHint hint in hints) span += HintWidth(hint, size, icon);
                x = align == TextAnchor.MiddleRight ? line.xMax - span : line.center.x - span * .5f;
            }
            foreach (ControlHint hint in hints)
            {
                DrawHint(x, line, hint, tint, size, icon);
                x += HintWidth(hint, size, icon) + gap;
            }
        }
    }
}
