// Stand-in for the removed GUITexture component; field names match the old saved data.
using UnityEngine;

namespace JazzShim
{
    public class GUITexture : LegacyGuiElement
    {
        public Texture m_Texture;
        public Color m_Color = new Color(0.5f, 0.5f, 0.5f, 0.5f);
        public Rect m_PixelInset;
        public int m_LeftBorder, m_RightBorder, m_TopBorder, m_BottomBorder;

        public Texture texture { get { return m_Texture; } set { m_Texture = value; } }
        public Color color { get { return m_Color; } set { m_Color = value; } }
        public Rect pixelInset { get { return m_PixelInset; } set { m_PixelInset = value; } }

        // position is the centre in 0..1 screen units, scale adds size in screen units, the inset adds pixels
        public static Rect Place(Vector3 pos, Vector3 scale, Rect inset, float w, float h)
        {
            float rw = scale.x * w + inset.width, rh = scale.y * h + inset.height;
            float left = (pos.x - scale.x * 0.5f) * w + inset.x, bottom = (pos.y - scale.y * 0.5f) * h + inset.y;
            return new Rect(left, h - bottom - rh, rw, rh);
        }

        void OnGUI()
        {
            if (!Painting || m_Texture == null) return;
            Begin();
            Color old = GUI.color;
            GUI.color = new Color(m_Color.r * 2f, m_Color.g * 2f, m_Color.b * 2f, m_Color.a * 2f); // 0.5 was neutral
            GUI.DrawTexture(Place(transform.position, transform.lossyScale, m_PixelInset, Screen.width, Screen.height), m_Texture, ScaleMode.StretchToFill, true);
            GUI.color = old;
        }
    }
}
