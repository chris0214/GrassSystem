using System;
using UnityEditor;
using UnityEngine;

namespace MeadowGrass.Editor
{
    internal static class MeadowEditorUI
    {
        // SceneView 3D handle color (distinct against green/brown terrain).
        public static readonly Color SceneAccent = new Color(0.30f, 0.78f, 0.52f, 0.95f);

        private static GUIStyle sectionBodyStyle;
        private static GUIStyle inspectorBodyStyle;
        private static GUIStyle compactBodyStyle;
        private static GUIStyle emptyStateBodyStyle;
        private static GUIStyle mutedLabelStyle;
        private static GUIStyle rightMiniStyle;
        private static GUIStyle headerTitleStyle;
        private static GUIStyle tabNormalStyle;
        private static GUIStyle tabActiveStyle;
        private static GUIStyle activePresetBtnStyle;
        private static GUIStyle toolbarWarnStyle;
        private static bool cachedDark;

        private static bool IsDark => EditorGUIUtility.isProSkin;

        public static Color SplitterColor => IsDark
            ? new Color(0.13f, 0.13f, 0.13f, 1f) : new Color(0.56f, 0.56f, 0.56f, 1f);

        public static Color SubtleLineColor => IsDark
            ? new Color(0.18f, 0.18f, 0.18f, 1f) : new Color(0.68f, 0.68f, 0.68f, 1f);

        private static Color SectionHeaderBg => IsDark
            ? new Color(0.200f, 0.200f, 0.200f, 1f) : new Color(0.775f, 0.775f, 0.775f, 1f);

        private static Color SectionHeaderHoverBg => IsDark
            ? new Color(0.232f, 0.232f, 0.232f, 1f) : new Color(0.735f, 0.735f, 0.735f, 1f);

        private static Color TabBarBg => IsDark
            ? new Color(0.180f, 0.180f, 0.180f, 1f) : new Color(0.745f, 0.745f, 0.745f, 1f);

        private static Color TabActiveBg => IsDark
            ? new Color(0.245f, 0.245f, 0.245f, 1f) : new Color(0.840f, 0.840f, 0.840f, 1f);

        public static Color SelectionBlue => IsDark
            ? new Color(0.245f, 0.515f, 0.820f, 1f) : new Color(0.200f, 0.455f, 0.760f, 1f);

        public static Color ActiveButtonTint => IsDark
            ? new Color(0.62f, 0.83f, 1.00f, 1f) : new Color(0.70f, 0.85f, 1.00f, 1f);

        public static Color RowAltBg => IsDark
            ? new Color(1f, 1f, 1f, 0.035f) : new Color(0f, 0f, 0f, 0.040f);

        private static Color MutedTextColor => IsDark
            ? new Color(0.60f, 0.60f, 0.60f, 1f) : new Color(0.36f, 0.36f, 0.36f, 1f);

        private static Color WarnTextColor => IsDark
            ? new Color(0.92f, 0.74f, 0.36f, 1f) : new Color(0.62f, 0.38f, 0.05f, 1f);

        public sealed class WideModeScope : GUI.Scope
        {
            private readonly bool previousWideMode;
            private readonly float previousLabelWidth;

            public WideModeScope(float width)
            {
                previousWideMode = EditorGUIUtility.wideMode;
                previousLabelWidth = EditorGUIUtility.labelWidth;
                EditorGUIUtility.wideMode = true;
                EditorGUIUtility.labelWidth = Mathf.Clamp(width * 0.39f, 114f, 148f);
            }

            protected override void CloseScope()
            {
                EditorGUIUtility.wideMode = previousWideMode;
                EditorGUIUtility.labelWidth = previousLabelWidth;
            }
        }

        public sealed class SectionBodyScope : GUI.Scope
        {
            public SectionBodyScope() : this(6, 8, 10) { }

            public SectionBodyScope(int top, int bottom, int horizontal)
            {
                EnsureStyles();
                GUIStyle style = sectionBodyStyle;
                if (horizontal <= 2) style = inspectorBodyStyle;
                else if (horizontal == 8 && top <= 6 && bottom <= 6) style = compactBodyStyle;
                else if (top >= 12) style = emptyStateBodyStyle;
                EditorGUILayout.BeginVertical(style);
            }

            protected override void CloseScope()
            {
                EditorGUILayout.EndVertical();
            }
        }

        private static void EnsureStyles()
        {
            if (sectionBodyStyle != null && cachedDark == IsDark) return;
            cachedDark = IsDark;

            sectionBodyStyle = new GUIStyle
            {
                padding = new RectOffset(10, 10, 6, 8),
                margin = new RectOffset(0, 0, 0, 0)
            };

            inspectorBodyStyle = new GUIStyle
            {
                padding = new RectOffset(2, 2, 6, 8),
                margin = new RectOffset(0, 0, 0, 0)
            };

            compactBodyStyle = new GUIStyle
            {
                padding = new RectOffset(8, 8, 6, 6),
                margin = new RectOffset(0, 0, 0, 0)
            };

            emptyStateBodyStyle = new GUIStyle
            {
                padding = new RectOffset(10, 10, 12, 12),
                margin = new RectOffset(0, 0, 0, 0)
            };

            mutedLabelStyle = new GUIStyle(EditorStyles.wordWrappedMiniLabel)
            {
                normal = { textColor = MutedTextColor }
            };

            rightMiniStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = MutedTextColor }
            };

            headerTitleStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0)
            };

            tabNormalStyle = new GUIStyle(EditorStyles.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 11,
                normal = { textColor = MutedTextColor },
                hover = { textColor = EditorStyles.label.normal.textColor },
                padding = new RectOffset(4, 4, 0, 0),
                margin = new RectOffset(0, 0, 0, 0)
            };

            tabActiveStyle = new GUIStyle(tabNormalStyle)
            {
                fontStyle = FontStyle.Bold,
                normal = { textColor = EditorStyles.boldLabel.normal.textColor },
                hover = { textColor = EditorStyles.boldLabel.normal.textColor }
            };

            activePresetBtnStyle = new GUIStyle(GUI.skin.button)
            {
                fontStyle = FontStyle.Bold
            };

            toolbarWarnStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = WarnTextColor },
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0)
            };
        }

        public static GUIStyle MutedStyle { get { EnsureStyles(); return mutedLabelStyle; } }
        public static GUIStyle RightMiniStyle { get { EnsureStyles(); return rightMiniStyle; } }
        public static GUIStyle ToolbarWarnStyle { get { EnsureStyles(); return toolbarWarnStyle; } }

        private static Rect FullWidthBarRect(float height)
        {
            Rect r = EditorGUILayout.GetControlRect(false, height, GUIStyle.none);
            if (r.x <= 4f)
            {
                r.width += r.x;
                r.x = 0f;
            }
            else
            {
                float padLeft = Mathf.Min(r.x, 14f);
                r.x -= padLeft;
                r.width += padLeft + 4f;
            }
            return r;
        }

        public static void DrawSplitter()
        {
            Rect r = FullWidthBarRect(1f);
            if (Event.current.type == EventType.Repaint)
                EditorGUI.DrawRect(r, SplitterColor);
        }

        public static int TabBar(int selected, string[] labels, float height = 24f)
        {
            EnsureStyles();
            int next = selected;
            Rect full = FullWidthBarRect(height);

            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(full, TabBarBg);
                EditorGUI.DrawRect(new Rect(full.x, full.y, full.width, 1f), SplitterColor);
                EditorGUI.DrawRect(new Rect(full.x, full.yMax - 1f, full.width, 1f), SplitterColor);
            }

            float tabW = full.width / Mathf.Max(1, labels.Length);
            for (int i = 0; i < labels.Length; i++)
            {
                Rect cell = new Rect(full.x + i * tabW, full.y + 1f, tabW, height - 2f);
                bool active = i == selected;

                if (Event.current.type == EventType.Repaint)
                {
                    if (active)
                    {
                        EditorGUI.DrawRect(cell, TabActiveBg);
                        EditorGUI.DrawRect(new Rect(cell.x, cell.yMax - 2f, cell.width, 2f), SelectionBlue);
                    }
                    else if (cell.Contains(Event.current.mousePosition))
                    {
                        EditorGUI.DrawRect(cell, SectionHeaderHoverBg);
                    }

                    if (i > 0)
                        EditorGUI.DrawRect(new Rect(cell.x, cell.y + 3f, 1f, cell.height - 6f), SubtleLineColor);
                }

                if (GUI.Button(cell, labels[i], active ? tabActiveStyle : tabNormalStyle))
                    next = i;
            }
            return next;
        }

        public static bool DrawSectionHeader(ref bool open, string title, string rightNote = null,
            string menuButtonLabel = null, Action onMenuClick = null)
        {
            EnsureStyles();
            Rect rect = FullWidthBarRect(22f);

            float rightReserved = 8f;
            Rect menuRect = default;
            bool hasMenu = !string.IsNullOrEmpty(menuButtonLabel) && onMenuClick != null;
            if (hasMenu)
            {
                float mw = Mathf.Max(48f, EditorStyles.miniButton.CalcSize(new GUIContent(menuButtonLabel)).x + 6f);
                menuRect = new Rect(rect.xMax - mw - 6f, rect.y + 3f, mw, 16f);
                rightReserved = mw + 12f;
            }
            else if (!string.IsNullOrEmpty(rightNote))
            {
                rightReserved = Mathf.Min(132f, rightMiniStyle.CalcSize(new GUIContent(rightNote)).x + 14f);
            }

            Rect clickRect = new Rect(rect.x, rect.y, Mathf.Max(0f, rect.width - (hasMenu ? rightReserved : 0f)), rect.height);
            bool hovered = clickRect.Contains(Event.current.mousePosition);

            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(rect, hovered ? SectionHeaderHoverBg : SectionHeaderBg);
                EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, 1f), SplitterColor);
                EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - 1f, rect.width, 1f), SubtleLineColor);
            }

            // Native Unity disclosure triangle (crisp at all DPI scales)
            Rect foldRect = new Rect(rect.x + 8f, rect.y + 3f, 14f, 16f);
            if (Event.current.type == EventType.Repaint)
                EditorStyles.foldout.Draw(foldRect, false, false, open, false);

            Rect labelRect = new Rect(rect.x + 23f, rect.y, Mathf.Max(0f, rect.width - 23f - rightReserved), rect.height);
            GUI.Label(labelRect, title, headerTitleStyle);

            if (!hasMenu && !string.IsNullOrEmpty(rightNote))
            {
                float noteW = Mathf.Max(40f, rightReserved - 8f);
                Rect noteRect = new Rect(rect.xMax - noteW - 8f, rect.y, noteW, rect.height);
                GUI.Label(noteRect, rightNote, rightMiniStyle);
            }

            if (hasMenu && GUI.Button(menuRect, menuButtonLabel, EditorStyles.miniButton))
                onMenuClick();

            Event e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && clickRect.Contains(e.mousePosition))
            {
                open = !open;
                e.Use();
            }

            return open;
        }

        public static void DrawStaticHeader(string title, string rightNote = null)
        {
            EnsureStyles();
            Rect rect = FullWidthBarRect(22f);

            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(rect, SectionHeaderBg);
                EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, 1f), SplitterColor);
                EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - 1f, rect.width, 1f), SubtleLineColor);
            }

            float noteW = string.IsNullOrEmpty(rightNote) ? 0f : Mathf.Min(132f, rightMiniStyle.CalcSize(new GUIContent(rightNote)).x + 14f);
            GUI.Label(new Rect(rect.x + 10f, rect.y, Mathf.Max(0f, rect.width - 16f - noteW), rect.height), title, headerTitleStyle);
            if (noteW > 0f)
                GUI.Label(new Rect(rect.xMax - noteW - 8f, rect.y, noteW, rect.height), rightNote, rightMiniStyle);
        }

        public static void SubSection(string title)
        {
            GUILayout.Space(6f);
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
        }

        private static GUIStyle MiniSegmentStyle(int index, int count)
        {
            if (count <= 1) return EditorStyles.miniButton;
            if (index == 0) return EditorStyles.miniButtonLeft;
            if (index == count - 1) return EditorStyles.miniButtonRight;
            return EditorStyles.miniButtonMid;
        }

        public static int SegmentedField(string label, int selected, string[] options, string tooltip = null)
        {
            int next = selected;
            Rect row = EditorGUILayout.GetControlRect(true, EditorGUIUtility.singleLineHeight + 2f);
            Rect fieldRect = EditorGUI.PrefixLabel(row, new GUIContent(label, tooltip));
            float segW = fieldRect.width / Mathf.Max(1, options.Length);
            Color prevBg = GUI.backgroundColor;
            for (int i = 0; i < options.Length; i++)
            {
                Rect seg = new Rect(fieldRect.x + i * segW, fieldRect.y, segW, fieldRect.height);
                bool active = i == selected;
                GUI.backgroundColor = active ? ActiveButtonTint : prevBg;
                if (GUI.Button(seg, options[i], MiniSegmentStyle(i, options.Length)))
                    next = i;
            }
            GUI.backgroundColor = prevBg;
            return next;
        }

        public static bool SegmentedActionField(string label, string[] options, out int clickedIndex, int activeIndex = -1, string tooltip = null)
        {
            clickedIndex = -1;
            Rect row = EditorGUILayout.GetControlRect(true, EditorGUIUtility.singleLineHeight + 2f);
            Rect fieldRect = EditorGUI.PrefixLabel(row, new GUIContent(label, tooltip));
            float segW = fieldRect.width / Mathf.Max(1, options.Length);
            Color prevBg = GUI.backgroundColor;
            for (int i = 0; i < options.Length; i++)
            {
                Rect seg = new Rect(fieldRect.x + i * segW, fieldRect.y, segW, fieldRect.height);
                bool active = i == activeIndex;
                GUI.backgroundColor = active ? ActiveButtonTint : prevBg;
                if (GUI.Button(seg, options[i], MiniSegmentStyle(i, options.Length)))
                    clickedIndex = i;
            }
            GUI.backgroundColor = prevBg;
            return clickedIndex >= 0;
        }

        public static int SegmentedButtons(int selected, string[] options, float height = 21f)
        {
            int next = selected;
            Color prevBg = GUI.backgroundColor;
            using (new EditorGUILayout.HorizontalScope())
            {
                for (int i = 0; i < options.Length; i++)
                {
                    GUI.backgroundColor = i == selected ? ActiveButtonTint : prevBg;
                    if (GUILayout.Button(options[i], MiniSegmentStyle(i, options.Length), GUILayout.Height(height)))
                        next = i;
                }
            }
            GUI.backgroundColor = prevBg;
            return next;
        }

        public static bool PresetButton(string label, bool active, string tooltip = null, float height = 24f)
        {
            EnsureStyles();
            Color prevBg = GUI.backgroundColor;
            if (active) GUI.backgroundColor = ActiveButtonTint;
            bool clicked = GUILayout.Button(new GUIContent(label, tooltip), active ? activePresetBtnStyle : GUI.skin.button, GUILayout.Height(height));
            GUI.backgroundColor = prevBg;
            return clicked;
        }

        public static bool TintedButton(GUIContent content, bool highlighted, float height = 25f, params GUILayoutOption[] options)
        {
            Color prevBg = GUI.backgroundColor;
            if (highlighted) GUI.backgroundColor = ActiveButtonTint;
            var opts = new GUILayoutOption[options.Length + 1];
            opts[0] = GUILayout.Height(height);
            Array.Copy(options, 0, opts, 1, options.Length);
            bool clicked = GUILayout.Button(content, opts);
            GUI.backgroundColor = prevBg;
            return clicked;
        }

        public static bool TintedButton(string label, bool highlighted, string tooltip = null, float height = 25f, params GUILayoutOption[] options)
            => TintedButton(new GUIContent(label, tooltip), highlighted, height, options);

        public static Vector2 InlineVector2(string label, Vector2 value, string firstLabel = "X", string secondLabel = "Y", string tooltip = null)
        {
            Rect row = EditorGUILayout.GetControlRect(true, EditorGUIUtility.singleLineHeight);
            Rect fieldRect = EditorGUI.PrefixLabel(row, new GUIContent(label, tooltip));
            float gap = 6f;
            float half = Mathf.Max(40f, (fieldRect.width - gap) * 0.5f);
            float prevLabel = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = Mathf.Clamp(firstLabel.Length * 13f + 4f, 14f, 34f);
            value.x = EditorGUI.FloatField(new Rect(fieldRect.x, fieldRect.y, half, fieldRect.height), firstLabel, value.x);
            EditorGUIUtility.labelWidth = Mathf.Clamp(secondLabel.Length * 13f + 4f, 14f, 34f);
            value.y = EditorGUI.FloatField(new Rect(fieldRect.x + half + gap, fieldRect.y, half, fieldRect.height), secondLabel, value.y);
            EditorGUIUtility.labelWidth = prevLabel;
            return value;
        }

        public static void InlineMinMaxProperty(SerializedProperty property, string label, string firstLabel = "最小", string secondLabel = "最大")
        {
            if (property == null) return;
            Vector2 current = property.vector2Value;
            EditorGUI.BeginChangeCheck();
            Vector2 updated = InlineVector2(label, current, firstLabel, secondLabel);
            if (EditorGUI.EndChangeCheck()) property.vector2Value = updated;
        }
    }
}
