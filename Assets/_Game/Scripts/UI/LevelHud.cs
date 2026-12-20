using System;
using System.Collections.Generic;
using EvilSanta.Level;
using EvilSanta.Player;
using UnityEngine;

namespace EvilSanta.UI
{
    /// <summary>
    /// Throwaway playtest HUD (IMGUI, like ControlsHint): interaction prompt with a hold bar,
    /// short toasts, a big banner, a full-screen document (the criminal record), a NOISE flash,
    /// a co-op hint line, and what's in the team's pockets. Call the static methods from anywhere;
    /// they only touch this player's screen (LevelNet sends things to everyone).
    /// </summary>
    public class LevelHud : MonoBehaviour
    {
        static LevelHud instance;

        string prompt;
        float promptProgress = -1f;
        int promptFrame = -1;
        string hint;
        int hintFrame = -1;

        readonly List<(string text, float until)> toasts = new();
        string banner;
        float bannerUntil;

        string docTitle, docBody, docFooter;
        Action docClosed;

        float noiseUntil;
        float fadeStart, fadeUntil;

        GUIStyle promptStyle, toastStyle, bannerStyle, docTitleStyle, docBodyStyle, smallStyle;
        Texture2D white;

        static LevelHud Instance
        {
            get
            {
                if (instance == null) instance = FindAnyObjectByType<LevelHud>();
                if (instance == null) instance = new GameObject("Level HUD").AddComponent<LevelHud>();
                return instance;
            }
        }

        public static bool IsDocumentOpen => instance != null && instance.docBody != null;

        /// <summary>Show an interaction prompt this frame. progress 0..1 draws a hold bar.</summary>
        public static void SetPrompt(string text, float progress = -1f)
        {
            LevelHud h = Instance;
            h.prompt = text;
            h.promptProgress = progress;
            h.promptFrame = Time.frameCount;
        }

        /// <summary>Show a smaller hint line under the prompt this frame (co-op boost tips).</summary>
        public static void SetHint(string text)
        {
            LevelHud h = Instance;
            h.hint = text;
            h.hintFrame = Time.frameCount;
        }

        public static void Toast(string text, float seconds = 3f)
        {
            if (string.IsNullOrEmpty(text)) return;
            var list = Instance.toasts;
            list.Add((text, Time.time + seconds));
            if (list.Count > 4) list.RemoveAt(0);
        }

        public static void Banner(string text, float seconds = 3f)
        {
            LevelHud h = Instance;
            h.banner = text;
            h.bannerUntil = Time.time + seconds;
        }

        /// <summary>Screen goes black, then fades back in over this many seconds (caught, team wipe).</summary>
        public static void FadeFromBlack(float seconds)
        {
            LevelHud h = Instance;
            h.fadeStart = Time.time;
            h.fadeUntil = Time.time + Mathf.Max(0.1f, seconds);
        }

        public static void ShowDocument(string title, string body, string footer, Action onClosed)
        {
            LevelHud h = Instance;
            h.docTitle = title;
            h.docBody = body ?? "";
            h.docFooter = footer;
            h.docClosed = onClosed;
        }

        public static void CloseDocument()
        {
            if (instance == null || instance.docBody == null) return;
            Action closed = instance.docClosed;
            instance.docBody = null;
            instance.docClosed = null;
            closed?.Invoke();
        }

        void OnEnable() => NoiseSystem.Feedback += OnNoise;
        void OnDisable() => NoiseSystem.Feedback -= OnNoise;
        void OnDestroy() { if (white != null) Destroy(white); }

        void OnNoise(Vector3 _) => noiseUntil = Time.time + 0.7f;

        void OnGUI()
        {
            EnsureStyles();
            float scale = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float w = Screen.width / scale;
            const float h = 1080f;
            float now = Time.time;

            // Crosshair dot for first person aiming (hidden while reading).
            if (docBody == null)
            {
                bool aiming = promptFrame >= Time.frameCount - 1 && !string.IsNullOrEmpty(prompt);
                float size = aiming ? 10f : 6f;
                DrawRect(new Rect(w * 0.5f - size * 0.5f, h * 0.5f - size * 0.5f, size, size),
                         aiming ? new Color(1f, 0.71f, 0.35f, 0.95f) : new Color(0.95f, 0.9f, 0.81f, 0.5f));
            }

            // Who you are and the team's pockets, top left.
            ElfNetwork me = ElfNetwork.Local;
            if (me != null && me.Slot >= 0)
            {
                Color old = smallStyle.normal.textColor;
                smallStyle.normal.textColor = me.SlotColor;
                GUI.Label(new Rect(28, 20, 400, 34), $"You are {me.DisplayName}", smallStyle);
                smallStyle.normal.textColor = old;
            }
            string summary = TeamInventory.Summary();
            if (me != null && me.HasFlashlight) summary = summary.Length > 0 ? summary + "   ·   Flashlight (yours)" : "Flashlight (yours)";
            if (summary.Length > 0) GUI.Label(new Rect(28, 54, 1100, 40), "Team pockets:  " + summary, smallStyle);

            // Who's in the cells (jail rescue), under the pockets.
            string jailedLine = JailSystem.StatusLine;
            if (!string.IsNullOrEmpty(jailedLine))
            {
                Color old = smallStyle.normal.textColor;
                smallStyle.normal.textColor = new Color(0.56f, 0.65f, 0.88f); // Moonlight
                GUI.Label(new Rect(28, 88, 1100, 40), jailedLine, smallStyle);
                smallStyle.normal.textColor = old;
            }

            // NOISE flash, top centre.
            if (now < noiseUntil)
            {
                Color c = GUI.color;
                GUI.color = new Color(1f, 0.45f, 0.35f, Mathf.Clamp01((noiseUntil - now) / 0.7f));
                GUI.Label(new Rect(w * 0.5f - 200, 60, 400, 60), "* NOISE *", bannerStyle);
                GUI.color = c;
            }

            // Toasts, above the prompt.
            toasts.RemoveAll(t => now > t.until);
            float y = h - 330f;
            for (int i = toasts.Count - 1; i >= 0; i--)
            {
                GUI.Label(new Rect(w * 0.5f - 450, y, 900, 56), toasts[i].text, toastStyle);
                y -= 62f;
            }

            // Prompt and hold bar, bottom centre.
            if (promptFrame >= Time.frameCount - 1 && !string.IsNullOrEmpty(prompt) && docBody == null)
            {
                var r = new Rect(w * 0.5f - 300, h - 250, 600, 56);
                GUI.Box(r, prompt, promptStyle);
                if (promptProgress >= 0f)
                {
                    DrawRect(new Rect(r.x + 12, r.yMax - 10, r.width - 24, 6), new Color(0f, 0f, 0f, 0.6f));
                    DrawRect(new Rect(r.x + 12, r.yMax - 10, (r.width - 24) * Mathf.Clamp01(promptProgress), 6),
                             new Color(1f, 0.71f, 0.35f, 1f)); // Candlelight
                }
            }

            // Co-op hint, under the prompt.
            if (hintFrame >= Time.frameCount - 1 && !string.IsNullOrEmpty(hint) && docBody == null)
                GUI.Label(new Rect(w * 0.5f - 450, h - 186, 900, 40), hint, toastStyle);

            // Fade from black (drawn under the banner so "CAUGHT" reads on black).
            if (now < fadeUntil)
            {
                float t = (now - fadeStart) / Mathf.Max(0.01f, fadeUntil - fadeStart);
                // Hold full black for the first third, then fade in.
                float a = t < 0.33f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (t - 0.33f) / 0.67f);
                DrawRect(new Rect(0, 0, w, h), new Color(0f, 0f, 0f, a));
            }

            // Banner, centre.
            if (banner != null && now < bannerUntil)
                GUI.Label(new Rect(0, h * 0.5f - 140, w, 200), banner, bannerStyle);

            // Document, full screen.
            if (docBody != null)
            {
                DrawRect(new Rect(0, 0, w, h), new Color(0f, 0f, 0f, 0.65f));
                var page = new Rect(w * 0.5f - 380, 70, 760, 940);
                DrawRect(page, new Color(0.95f, 0.9f, 0.81f, 1f)); // Paper #F2E6CF
                // Long titles wrap onto a second line, so measure the title and push the body down to fit it.
                float textWidth = page.width - 100;
                float titleHeight = Mathf.Max(60f, docTitleStyle.CalcHeight(new GUIContent(docTitle), textWidth));
                GUI.Label(new Rect(page.x + 50, page.y + 40, textWidth, titleHeight), docTitle, docTitleStyle);
                float bodyTop = page.y + 40 + titleHeight + 20;
                GUI.Label(new Rect(page.x + 50, bodyTop, textWidth, page.yMax - 100 - bodyTop), docBody, docBodyStyle);
                GUI.Label(new Rect(page.x + 50, page.yMax - 80, page.width - 100, 50), docFooter, docBodyStyle);
            }
        }

        void EnsureStyles()
        {
            if (promptStyle != null) return;
            white = new Texture2D(1, 1);
            white.SetPixel(0, 0, Color.white);
            white.Apply();

            var ink = new Color(0.118f, 0.133f, 0.208f); // Ink #1E2235
            promptStyle = new GUIStyle(GUI.skin.box) { fontSize = 26, alignment = TextAnchor.MiddleCenter };
            promptStyle.normal.textColor = Color.white;
            toastStyle = new GUIStyle(GUI.skin.label) { fontSize = 24, alignment = TextAnchor.MiddleCenter, wordWrap = true, richText = true };
            toastStyle.normal.textColor = new Color(0.95f, 0.9f, 0.81f);
            bannerStyle = new GUIStyle(GUI.skin.label) { fontSize = 52, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            bannerStyle.normal.textColor = new Color(1f, 0.71f, 0.35f);
            docTitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperCenter, wordWrap = true };
            docTitleStyle.normal.textColor = ink;
            docBodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 24, wordWrap = true, richText = true };
            docBodyStyle.normal.textColor = ink;
            smallStyle = new GUIStyle(GUI.skin.label) { fontSize = 22 };
            smallStyle.normal.textColor = new Color(0.95f, 0.9f, 0.81f);
        }

        void DrawRect(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, white);
            GUI.color = old;
        }
    }
}
