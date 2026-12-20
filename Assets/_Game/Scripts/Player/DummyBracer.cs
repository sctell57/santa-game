using UnityEngine;

namespace EvilSanta.Player
{
    /// <summary>
    /// Dev tools only: a practice elf that is always bracing, so one player can test the co-op boost
    /// alone. Only exists on your own screen (not networked); ElfMotor treats it like a bracing teammate.
    /// Made by DevTools (F2), built from primitives at runtime.
    /// </summary>
    public class DummyBracer : MonoBehaviour
    {
        GUIStyle style;

        public static DummyBracer Create(Vector3 feet, Quaternion facing)
        {
            var root = new GameObject("Practice Dummy (always bracing)");
            root.transform.SetPositionAndRotation(feet, facing);

            // Squashed like a bracing elf: 0.34 m tall, hands cupped.
            var col = root.AddComponent<CapsuleCollider>();
            col.radius = 0.15f;
            col.height = 0.34f;
            col.center = new Vector3(0f, 0.17f, 0f);
            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;

            Material mat = MakeMaterial(new Color(0.45f, 0.42f, 0.38f));
            Material hat = MakeMaterial(new Color(0.54f, 0.23f, 0.23f));
            Piece(PrimitiveType.Capsule, root.transform, new Vector3(0f, 0.17f, 0f), new Vector3(0.3f, 0.17f, 0.3f), mat);
            Piece(PrimitiveType.Sphere, root.transform, new Vector3(0f, 0.33f, 0.02f), Vector3.one * 0.16f, mat);
            Piece(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.42f, 0.02f), new Vector3(0.13f, 0.04f, 0.13f), hat);
            Piece(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.2f, 0.16f), new Vector3(0.18f, 0.04f, 0.08f), mat); // cupped hands
            return root.AddComponent<DummyBracer>();
        }

        static void Piece(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        static Material MakeMaterial(Color c)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(shader);
            m.SetColor("_BaseColor", c);
            m.color = c;
            return m;
        }

        void OnGUI()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 sp = cam.WorldToScreenPoint(transform.position + Vector3.up * 0.6f);
            if (sp.z <= 0f || sp.z > 10f) return;
            style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            style.fontSize = Mathf.RoundToInt(Screen.height / 1080f * 18f);
            style.normal.textColor = new Color(0.95f, 0.9f, 0.81f, 0.9f);
            var text = new GUIContent("practice dummy (bracing)");
            Vector2 size = style.CalcSize(text);
            GUI.Label(new Rect(sp.x - size.x * 0.5f, Screen.height - sp.y - size.y * 0.5f, size.x, size.y), text, style);
        }
    }
}
