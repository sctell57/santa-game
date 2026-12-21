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
        Vector2 docScroll;

        float noiseUntil;
        float fadeStart, fadeUntil;

        GUIStyle promptStyle, toastStyle, bannerStyle, docTitleStyle, docBodyStyle, docFooterStyle, smallStyle, smallWrapStyle;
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
            h.docScroll = Vector2.zero;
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
                Color old = smallWrapStyle.normal.textColor;
                smallWrapStyle.normal.textColor = me.SlotColor;
                WrappedLabel(28, 20, Mathf.Min(1100f, w - 56f), $"You are {me.DisplayName}", smallWrapStyle);
                smallWrapStyle.normal.textColor = old;
            }
            string summary = TeamInventory.Summary();
            if (me != null && me.HasFlashlight) summary = summary.Length > 0 ? summary + "   ·   Flashlight (yours)" : "Flashlight (yours)";
            // These lines wrap (long pockets on a narrow screen) and stack under each other.
            float infoWidth = Mathf.Min(1100f, w - 56f);
            float infoY = 54f;
            if (summary.Length > 0) infoY += WrappedLabel(28, infoY, infoWidth, "Team pockets:  " + summary, smallWrapStyle) + 6f;

            // Who's in the cells (jail rescue), under the pockets.
            string jailedLine = JailSystem.StatusLine;
            if (!string.IsNullOrEmpty(jailedLine))
            {
                Color old = smallWrapStyle.normal.textColor;
                smallWrapStyle.normal.textColor = new Color(0.56f, 0.65f, 0.88f); // Moonlight
                WrappedLabel(28, infoY, infoWidth, jailedLine, smallWrapStyle);
                smallWrapStyle.normal.textColor = old;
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
            // Newest sits just above the prompt; each toast is as tall as its text needs, older ones stack upward.
            float toastWidth = Mathf.Min(900f, w - 80f);
            float y = h - 274f;
            for (int i = toasts.Count - 1; i >= 0; i--)
            {
                float th = Mathf.Max(56f, toastStyle.CalcHeight(new GUIContent(toasts[i].text), toastWidth));
                y -= th;
                GUI.Label(new Rect(w * 0.5f - toastWidth * 0.5f, y, toastWidth, th), toasts[i].text, toastStyle);
                y -= 6f;
            }

            // Prompt and hold bar, bottom centre.
            float promptBottom = h - 250f;
            if (promptFrame >= Time.frameCount - 1 && !string.IsNullOrEmpty(prompt) && docBody == null)
            {
                // At least 600 wide, wider for long prompts, wrapping only if it still won't fit the screen.
                var content = new GUIContent(prompt);
                float pw = Mathf.Clamp(promptStyle.CalcSize(content).x + 40f, 600f, Mathf.Min(1200f, w - 80f));
                float ph = Mathf.Max(56f, promptStyle.CalcHeight(content, pw));
                var r = new Rect(w * 0.5f - pw * 0.5f, h - 250, pw, ph);
                GUI.Box(r, prompt, promptStyle);
                promptBottom = r.yMax + 8f;
                if (promptProgress >= 0f)
                {
                    DrawRect(new Rect(r.x + 12, r.yMax - 10, r.width - 24, 6), new Color(0f, 0f, 0f, 0.6f));
                    DrawRect(new Rect(r.x + 12, r.yMax - 10, (r.width - 24) * Mathf.Clamp01(promptProgress), 6),
                             new Color(1f, 0.71f, 0.35f, 1f)); // Candlelight
                }
            }

            // Co-op hint, under the prompt.
            if (hintFrame >= Time.frameCount - 1 && !string.IsNullOrEmpty(hint) && docBody == null)
            {
                float hw = Mathf.Min(900f, w - 80f);
                float hy = promptBottom;
                float hh = Mathf.Max(40f, toastStyle.CalcHeight(new GUIContent(hint), hw));
                GUI.Label(new Rect(w * 0.5f - hw * 0.5f, Mathf.Min(hy, h - 10f - hh), hw, hh), hint, toastStyle);
            }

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
            {
                float bw = w - 80f;
                float bh = Mathf.Max(200f, bannerStyle.CalcHeight(new GUIContent(banner), bw));
                GUI.Label(new Rect(40f, h * 0.5f - 40f - bh * 0.5f, bw, bh), banner, bannerStyle);
            }

            // Document, full screen.
            if (docBody != null) DrawDocument(w, h);
        }

        /// <summary>
        /// The paper page. Long titles wrap and push the body down. A long body first gets a wider page, then
        /// a smaller font, and if it still doesn't fit it scrolls (mouse wheel, right stick, or arrow keys).
        /// </summary>
        void DrawDocument(float w, float h)
        {
            DrawRect(new Rect(0, 0, w, h), new Color(0f, 0f, 0f, 0.65f));
            const float top = 40f, bottom = 40f, margin = 50f, footerH = 50f, gap = 20f;

            float pageW = 760f;
            float textW = pageW - margin * 2f;
            float titleH = TitleHeight(textW);
            float bodyAvail = h - top - bottom - 40f - titleH - gap - footerH - 30f - 40f;
            float bodyH = BodyHeight(24, textW);
            if (bodyH > bodyAvail)
            {
                pageW = Mathf.Min(1100f, w - 80f);
                textW = pageW - margin * 2f;
                titleH = TitleHeight(textW);
                bodyAvail = h - top - bottom - 40f - titleH - gap - footerH - 30f - 40f;
            }
            int font = 24;
            while (font > 18 && (bodyH = BodyHeight(font, textW)) > bodyAvail) font--;
            bodyH = BodyHeight(font, textW);

            var page = new Rect(w * 0.5f - pageW * 0.5f, top, pageW, h - top - bottom);
            DrawRect(page, new Color(0.95f, 0.9f, 0.81f, 1f)); // Paper #F2E6CF
            float x = page.x + margin;
            GUI.Label(new Rect(x, page.y + 40f, textW, titleH), docTitle, docTitleStyle);
            float bodyTop = page.y + 40f + titleH + gap;
            var bodyRect = new Rect(x, bodyTop, textW, bodyAvail);

            if (bodyH <= bodyAvail)
            {
                GUI.Label(bodyRect, docBody, docBodyStyle);
            }
            else
            {
                // Still too long at the smallest font: scroll it. Gamepad/keyboard nudge it too, since the cursor is locked.
                float maxScroll = bodyH - bodyAvail;
                docScroll.y = Mathf.Clamp(docScroll.y + ScrollInput() * 900f * Time.unscaledDeltaTime, 0f, maxScroll);
                docScroll = GUI.BeginScrollView(bodyRect, docScroll, new Rect(0, 0, textW - 20f, bodyH), false, false,
                                                GUIStyle.none, GUI.skin.verticalScrollbar);
                GUI.Label(new Rect(0, 0, textW - 20f, bodyH), docBody, docBodyStyle);
                GUI.EndScrollView();
                docScroll.y = Mathf.Clamp(docScroll.y, 0f, maxScroll);
                string more = docScroll.y < maxScroll - 1f ? "  (more below: scroll)" : "";
                GUI.Label(new Rect(x, page.yMax - 40f - footerH - 26f, textW, 26f), more, docFooterStyle);
            }
            GUI.Label(new Rect(x, page.yMax - 30f - footerH, textW, footerH), docFooter, docBodyStyle);
        }

        float TitleHeight(float width) => Mathf.Max(60f, docTitleStyle.CalcHeight(new GUIContent(docTitle), width));

        float BodyHeight(int fontSize, float width)
        {
            docBodyStyle.fontSize = fontSize;
            return docBodyStyle.CalcHeight(new GUIContent(docBody), width - 20f);
        }

        /// <summary>Only matters during Repaint/Layout; mouse wheel is handled by the scroll view itself.</summary>
        static float ScrollInput()
        {
            if (Event.current == null || Event.current.type != EventType.Repaint) return 0f;
            float v = 0f;
            var pad = UnityEngine.InputSystem.Gamepad.current;
            if (pad != null) v -= pad.rightStick.ReadValue().y;
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null)
            {
                if (kb.downArrowKey.isPressed || kb.pageDownKey.isPressed) v += 1f;
                if (kb.upArrowKey.isPressed || kb.pageUpKey.isPressed) v -= 1f;
            }
            return Mathf.Clamp(v, -1f, 1f);
        }

        /// <summary>Draws a word-wrapped label at its natural height and returns that height.</summary>
        static float WrappedLabel(float x, float y, float width, string text, GUIStyle style)
        {
            float lh = style.CalcHeight(new GUIContent(text), width);
            GUI.Label(new Rect(x, y, width, lh), text, style);
            return lh;
        }

        void EnsureStyles()
        {
            if (promptStyle != null) return;
            white = new Texture2D(1, 1);
            white.SetPixel(0, 0, Color.white);
            white.Apply();

            var ink = new Color(0.118f, 0.133f, 0.208f); // Ink #1E2235
            promptStyle = new GUIStyle(GUI.skin.box) { fontSize = 26, alignment = TextAnchor.MiddleCenter, wordWrap = true, padding = new RectOffset(20, 20, 12, 16) };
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
            smallWrapStyle = new GUIStyle(smallStyle) { wordWrap = true, richText = true };
            docFooterStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Italic, alignment = TextAnchor.MiddleRight };
            docFooterStyle.normal.textColor = new Color(0.118f, 0.133f, 0.208f, 0.7f);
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
