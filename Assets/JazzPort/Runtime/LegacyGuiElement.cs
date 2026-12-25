// Stand-ins for GUIText and GUITexture. The scene converter rewrites the old components to these, keeping their saved fields.
using UnityEngine;

namespace JazzShim
{
    public abstract class LegacyGuiElement : MonoBehaviour
    {
        // Unity 4 drew these before any OnGUI code, higher z first.
        protected void Begin() { GUI.depth = 1000 + Mathf.RoundToInt(transform.position.z * 10f); }
        protected static bool Painting { get { return Event.current != null && Event.current.type == EventType.Repaint; } }
    }
}
