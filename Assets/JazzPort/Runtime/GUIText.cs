// Stand-in for the removed GUIText component; field names match the old saved data.
using UnityEngine;

namespace JazzShim
{
    public class GUIText : LegacyGuiElement
    {
        public string m_Text = "";
        public int m_Anchor, m_Alignment;
        public Vector2 m_PixelOffset;
        public float m_LineSpacing = 1f, m_TabSize = 4f;
        public Font m_Font;
        public Material m_Material;
        public int m_FontSize, m_FontStyle;
        public Color32 m_Color = new Color32(255, 255, 255, 255);
        public bool m_PixelCorrect, m_RichText = true;
        Material own;
        GUIStyle style;

        public string text { get { return m_Text; } set { m_Text = value ?? ""; } }
        public Vector2 pixelOffset { get { return m_PixelOffset; } set { m_PixelOffset = value; } }
        public int fontSize { get { return m_FontSize; } set { m_FontSize = value; } }
        // Scripts only use the material to change or fade the text colour.
        public Material material
        {
            get
            {
                if (own == null)
                {
                    Material src = m_Material != null ? m_Material : (m_Font != null ? m_Font.material : null);
                    own = src != null ? new Material(src) : new Material(Shader.Find("GUI/Text Shader"));
                    if (!own.HasProperty("_Color")) own = new Material(Shader.Find("GUI/Text Shader"));
                    if (m_Material == null) own.color = Color.white;
                }
                return own;
            }
            set { own = value; }
        }

        void OnGUI()
        {
            if (!Painting || string.IsNullOrEmpty(m_Text)) return;
            Begin();
            if (style == null) style = new GUIStyle();
            style.font = m_Font; style.fontSize = m_FontSize; style.fontStyle = (FontStyle)m_FontStyle; style.richText = m_RichText;
            style.alignment = (TextAnchor)(m_Anchor / 3 * 3 + Mathf.Clamp(m_Alignment, 0, 2)); style.wordWrap = false;
            Color c = material.color * (Color)m_Color; style.normal.textColor = c;
            var content = new GUIContent(m_Text.Replace("\t", new string(' ', Mathf.Max(1, (int)m_TabSize))));
            Vector2 size = style.CalcSize(content);
            Vector3 p = transform.position;
            float x = p.x * Screen.width + m_PixelOffset.x, y = Screen.height - (p.y * Screen.height + m_PixelOffset.y);
            x -= size.x * 0.5f * (m_Anchor % 3); y -= size.y * 0.5f * (m_Anchor / 3);
            GUI.Label(new Rect(x, y, size.x, size.y), content, style);
        }
    }
}
