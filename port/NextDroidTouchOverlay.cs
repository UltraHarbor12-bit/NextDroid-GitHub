using UnityEngine;

namespace NextDroid.UnityPort
{
    /// <summary>
    /// Stylized PS Vita / Digivice on-screen touch controller with dual virtual analog sticks
    /// (Left Stick movement + Right Stick 360 camera) and physical Bluetooth/USB gamepad bridge,
    /// tuned for Samsung Galaxy A72 (2400x1080 20:9 Super AMOLED).
    /// </summary>
    public sealed class NextDroidTouchOverlay : MonoBehaviour
    {
        public static uint ActiveButtonsMask { get; private set; }
        public static Vector2 LeftStick { get; private set; }
        public static Vector2 RightStick { get; private set; }

        public const uint BtnSelect   = 1u << 0;
        public const uint BtnStart    = 1u << 3;
        public const uint BtnUp       = 1u << 4;
        public const uint BtnRight    = 1u << 5;
        public const uint BtnDown     = 1u << 6;
        public const uint BtnLeft     = 1u << 7;
        public const uint BtnL        = 1u << 8;
        public const uint BtnR        = 1u << 9;
        public const uint BtnTriangle = 1u << 12;
        public const uint BtnCircle   = 1u << 13;
        public const uint BtnCross    = 1u << 14;
        public const uint BtnSquare   = 1u << 15;

        [SerializeField] private bool overlayVisible = true;

        private uint touchButtonsMask;
        private Vector2 touchLeftStick;
        private Vector2 touchRightStick;

        // Multi-touch finger tracking for independent Left & Right analog sticks
        private int leftStickFingerId = -1;
        private int rightStickFingerId = -1;

        // Cached layout geometry (recomputed on screen resize / every frame in GUI coordinates: Y-down)
        private Vector2 leftStickCenter;
        private float leftStickRadius;
        private Vector2 rightStickCenter;
        private float rightStickRadius;

        private Rect dpadUpRect, dpadDownRect, dpadLeftRect, dpadRightRect;
        private Rect btnTriRect, btnCrossRect, btnSqRect, btnCirRect;
        private Rect btnLRect, btnRRect, btnSelRect, btnStaRect;
        private Rect togglePadRect, toggleAspectRect;

        // Procedural anti-aliased Digivice textures (zero external dependencies)
        private static Texture2D s_CircleNormal;
        private static Texture2D s_CirclePressed;
        private static Texture2D s_StickBase;
        private static Texture2D s_StickKnob;
        private static Texture2D s_StickKnobActive;
        private static Texture2D s_PillNormal;
        private static Texture2D s_PillPressed;

        private GUIStyle s_SymbolStyle;
        private GUIStyle s_SmallLabelStyle;
        private GUIStyle s_MiniPillStyle;

        // PlayStation signature accent colors
        private static readonly Color ColCyan     = new Color(0.28f, 0.88f, 1.00f, 0.95f);
        private static readonly Color ColTriangle = new Color(0.30f, 0.92f, 0.66f, 0.95f);
        private static readonly Color ColCircle   = new Color(1.00f, 0.44f, 0.48f, 0.95f);
        private static readonly Color ColCross    = new Color(0.42f, 0.76f, 1.00f, 0.95f);
        private static readonly Color ColSquare   = new Color(0.88f, 0.54f, 1.00f, 0.95f);

        private void Awake()
        {
            EnsureTextures();
        }

        private void Update()
        {
            ComputeLayout();
            if (overlayVisible)
            {
                SampleMultiTouch();
            }
            else
            {
                touchButtonsMask = 0u;
                touchLeftStick = Vector2.zero;
                touchRightStick = Vector2.zero;
                leftStickFingerId = -1;
                rightStickFingerId = -1;
            }

            uint padMask = PollPhysicalGamepad();
            ActiveButtonsMask = padMask | touchButtonsMask;

            LeftStick = touchLeftStick;
            RightStick = touchRightStick;
        }

        private void ComputeLayout()
        {
            float w = Screen.width;
            float h = Screen.height;
            float unit = Mathf.Min(w * 0.059f, Mathf.Clamp(h * 0.106f, 56f, 128f));
            float edge = Mathf.Clamp(w * 0.016f, 16f, 44f);
            float bottomMargin = Mathf.Clamp(h * 0.045f, 24f, 54f);

            // Top-right compact utility pills (clear of minimap)
            float pillW = Mathf.Clamp(w * 0.072f, 96f, 148f);
            float pillH = Mathf.Clamp(h * 0.048f, 34f, 52f);
            toggleAspectRect = new Rect(w - edge - pillW, 12f, pillW, pillH);
            togglePadRect    = new Rect(toggleAspectRect.x - 10f - pillW, 12f, pillW, pillH);

            // Top-center SELECT / START pills (never obstruct bottom Digimon portraits!)
            float sysW = Mathf.Clamp(w * 0.068f, 84f, 134f);
            float sysH = Mathf.Clamp(h * 0.046f, 32f, 48f);
            btnSelRect = new Rect(w * 0.5f - sysW - 14f, 12f, sysW, sysH);
            btnStaRect = new Rect(w * 0.5f + 14f, 12f, sysW, sysH);

            // Upper-side L / R shoulder bumpers (clear of top-left clock & top-right minimap)
            float shW = unit * 1.45f;
            float shH = unit * 0.68f;
            btnLRect = new Rect(edge, h * 0.27f, shW, shH);
            btnRRect = new Rect(w - edge - shW, h * 0.31f, shW, shH);

            // Left Analog Stick (primary bottom-left thumb zone)
            leftStickRadius = unit * 1.23f;
            leftStickCenter = new Vector2(edge + leftStickRadius + unit * 0.25f, h - bottomMargin - leftStickRadius - unit * 0.10f);

            // Sleek compact D-Pad positioned cleanly to the upper-inner right of Left Stick (for menus/Digivice)
            float dp = unit * 0.71f;
            float dpadCx = leftStickCenter.x + leftStickRadius + dp * 1.35f;
            float dpadCy = h - bottomMargin - dp * 1.55f;
            dpadUpRect    = new Rect(dpadCx - dp * 0.5f, dpadCy - dp * 1.45f, dp, dp);
            dpadDownRect  = new Rect(dpadCx - dp * 0.5f, dpadCy + dp * 0.45f, dp, dp);
            dpadLeftRect  = new Rect(dpadCx - dp * 1.45f, dpadCy - dp * 0.5f, dp, dp);
            dpadRightRect = new Rect(dpadCx + dp * 0.45f, dpadCy - dp * 0.5f, dp, dp);

            // Right PlayStation Face Buttons (classic diamond on outer-right thumb arc)
            float fb = unit * 0.94f;
            float faceSpread = fb * 0.96f;
            float faceCx = w - edge - faceSpread - fb * 0.65f;
            float faceCy = h - bottomMargin - faceSpread - fb * 0.65f;
            btnTriRect   = new Rect(faceCx - fb * 0.5f, faceCy - faceSpread - fb * 0.5f, fb, fb);
            btnCrossRect = new Rect(faceCx - fb * 0.5f, faceCy + faceSpread - fb * 0.5f, fb, fb);
            btnSqRect    = new Rect(faceCx - faceSpread - fb * 0.5f, faceCy - fb * 0.5f, fb, fb);
            btnCirRect   = new Rect(faceCx + faceSpread - fb * 0.5f, faceCy - fb * 0.5f, fb, fb);

            // Right Analog Stick (Camera orbit stick, positioned cleanly inside-left of Face Buttons)
            rightStickRadius = unit * 1.08f;
            rightStickCenter = new Vector2(faceCx - faceSpread - fb * 0.55f - rightStickRadius * 1.15f, h - bottomMargin - rightStickRadius - unit * 0.25f);
        }

        private void SampleMultiTouch()
        {
            touchButtonsMask = 0u;
            bool leftSeen = false;
            bool rightSeen = false;
            const float deadzone = 0.12f;

            for (int i = 0; i < Input.touchCount; ++i)
            {
                Touch t = Input.GetTouch(i);
                Vector2 gp = new Vector2(t.position.x, Screen.height - t.position.y);
                bool ended = (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled);

                // 1. Track already-captured Left Stick finger
                if (t.fingerId == leftStickFingerId)
                {
                    if (ended)
                    {
                        leftStickFingerId = -1;
                        touchLeftStick = Vector2.zero;
                    }
                    else
                    {
                        leftSeen = true;
                        touchLeftStick = ComputeStickVector(gp, leftStickCenter, leftStickRadius, deadzone);
                    }
                    continue;
                }

                // 2. Track already-captured Right Stick finger
                if (t.fingerId == rightStickFingerId)
                {
                    if (ended)
                    {
                        rightStickFingerId = -1;
                        touchRightStick = Vector2.zero;
                    }
                    else
                    {
                        rightSeen = true;
                        touchRightStick = ComputeStickVector(gp, rightStickCenter, rightStickRadius, deadzone);
                    }
                    continue;
                }

                if (ended) continue;

                // 3. Capture new finger on Left Stick or Right Stick
                if (leftStickFingerId == -1 && t.phase == TouchPhase.Began &&
                    Vector2.Distance(gp, leftStickCenter) <= leftStickRadius * 1.22f)
                {
                    leftStickFingerId = t.fingerId;
                    leftSeen = true;
                    touchLeftStick = ComputeStickVector(gp, leftStickCenter, leftStickRadius, deadzone);
                    continue;
                }

                if (rightStickFingerId == -1 && t.phase == TouchPhase.Began &&
                    Vector2.Distance(gp, rightStickCenter) <= rightStickRadius * 1.22f)
                {
                    rightStickFingerId = t.fingerId;
                    rightSeen = true;
                    touchRightStick = ComputeStickVector(gp, rightStickCenter, rightStickRadius, deadzone);
                    continue;
                }

                // 4. Sample digital buttons for all non-stick fingers
                SamplePointButtons(gp);
            }

            if (!leftSeen && leftStickFingerId != -1)
            {
                leftStickFingerId = -1;
                touchLeftStick = Vector2.zero;
            }
            if (!rightSeen && rightStickFingerId != -1)
            {
                rightStickFingerId = -1;
                touchRightStick = Vector2.zero;
            }

            // Desktop editor mouse fallback when no touches active
            if (Input.touchCount == 0 && Input.GetMouseButton(0))
            {
                Vector2 mp = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
                if (Vector2.Distance(mp, leftStickCenter) <= leftStickRadius * 1.15f)
                {
                    touchLeftStick = ComputeStickVector(mp, leftStickCenter, leftStickRadius, deadzone);
                }
                else if (Vector2.Distance(mp, rightStickCenter) <= rightStickRadius * 1.15f)
                {
                    touchRightStick = ComputeStickVector(mp, rightStickCenter, rightStickRadius, deadzone);
                }
                else
                {
                    touchLeftStick = Vector2.zero;
                    touchRightStick = Vector2.zero;
                    SamplePointButtons(mp);
                }
            }
            else if (Input.touchCount == 0)
            {
                touchLeftStick = Vector2.zero;
                touchRightStick = Vector2.zero;
            }
        }

        private static Vector2 ComputeStickVector(Vector2 touchPos, Vector2 center, float radius, float deadzone)
        {
            Vector2 delta = touchPos - center;
            float dist = delta.magnitude;
            if (dist < radius * deadzone) return Vector2.zero;
            float norm = Mathf.Clamp01((dist - radius * deadzone) / (radius * (1f - deadzone)));
            return (delta / dist) * norm;
        }

        private void SamplePointButtons(Vector2 p)
        {
            if (HitExpanded(dpadUpRect, p, 8f))    touchButtonsMask |= BtnUp;
            if (HitExpanded(dpadDownRect, p, 8f))  touchButtonsMask |= BtnDown;
            if (HitExpanded(dpadLeftRect, p, 8f))  touchButtonsMask |= BtnLeft;
            if (HitExpanded(dpadRightRect, p, 8f)) touchButtonsMask |= BtnRight;

            if (HitCircle(btnTriRect, p))   touchButtonsMask |= BtnTriangle;
            if (HitCircle(btnCrossRect, p)) touchButtonsMask |= BtnCross;
            if (HitCircle(btnSqRect, p))    touchButtonsMask |= BtnSquare;
            if (HitCircle(btnCirRect, p))   touchButtonsMask |= BtnCircle;

            if (HitExpanded(btnLRect, p, 8f))   touchButtonsMask |= BtnL;
            if (HitExpanded(btnRRect, p, 8f))   touchButtonsMask |= BtnR;
            if (HitExpanded(btnSelRect, p, 6f)) touchButtonsMask |= BtnSelect;
            if (HitExpanded(btnStaRect, p, 6f)) touchButtonsMask |= BtnStart;
        }

        private static bool HitCircle(Rect r, Vector2 p)
        {
            Vector2 c = r.center;
            float rad = Mathf.Max(r.width, r.height) * 0.56f;
            return (p - c).sqrMagnitude <= rad * rad;
        }

        private static bool HitExpanded(Rect r, Vector2 p, float pad)
        {
            return p.x >= r.xMin - pad && p.x <= r.xMax + pad && p.y >= r.yMin - pad && p.y <= r.yMax + pad;
        }

        private uint PollPhysicalGamepad()
        {
            uint m = 0;
            if (Input.GetKey(KeyCode.JoystickButton0)) m |= BtnCross;
            if (Input.GetKey(KeyCode.JoystickButton1)) m |= BtnCircle;
            if (Input.GetKey(KeyCode.JoystickButton2)) m |= BtnSquare;
            if (Input.GetKey(KeyCode.JoystickButton3)) m |= BtnTriangle;
            if (Input.GetKey(KeyCode.JoystickButton4)) m |= BtnL;
            if (Input.GetKey(KeyCode.JoystickButton5)) m |= BtnR;
            if (Input.GetKey(KeyCode.JoystickButton6)) m |= BtnSelect;
            if (Input.GetKey(KeyCode.JoystickButton7)) m |= BtnStart;
            return m;
        }

        private void EnsureStyles()
        {
            int symSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height * 0.036f), 22, 46);
            int lblSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height * 0.022f), 14, 28);
            int miniSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height * 0.019f), 12, 22);

            if (s_SymbolStyle == null)
            {
                s_SymbolStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontStyle = FontStyle.Bold
                };
            }
            s_SymbolStyle.fontSize = symSize;

            if (s_SmallLabelStyle == null)
            {
                s_SmallLabelStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontStyle = FontStyle.Bold
                };
            }
            s_SmallLabelStyle.fontSize = lblSize;

            if (s_MiniPillStyle == null)
            {
                s_MiniPillStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontStyle = FontStyle.Bold
                };
            }
            s_MiniPillStyle.fontSize = miniSize;
        }

        private void OnGUI()
        {
            EnsureTextures();
            EnsureStyles();

            // Top-right sleek utility pills
            if (DrawInteractivePill(togglePadRect, overlayVisible ? "PAD: ON" : "PAD: OFF"))
            {
                overlayVisible = !overlayVisible;
            }
            if (DrawInteractivePill(toggleAspectRect, "16:9 / 20:9"))
            {
                NextDroidBootstrap.Instance?.ToggleAspectMode();
            }

            if (!overlayVisible) return;

            // Left & Right Virtual Analog Sticks
            DrawVirtualStick(leftStickCenter, leftStickRadius, touchLeftStick, leftStickFingerId != -1, "L");
            DrawVirtualStick(rightStickCenter, rightStickRadius, touchRightStick, rightStickFingerId != -1, "CAM");

            // Compact D-Pad
            DrawCircleButton(dpadUpRect,    "▲", ColCyan, (touchButtonsMask & BtnUp) != 0u, true);
            DrawCircleButton(dpadDownRect,  "▼", ColCyan, (touchButtonsMask & BtnDown) != 0u, true);
            DrawCircleButton(dpadLeftRect,  "◀", ColCyan, (touchButtonsMask & BtnLeft) != 0u, true);
            DrawCircleButton(dpadRightRect, "▶", ColCyan, (touchButtonsMask & BtnRight) != 0u, true);

            // PlayStation Face Buttons (colored glowing rims + crisp symbols)
            DrawCircleButton(btnTriRect,   "△", ColTriangle, (touchButtonsMask & BtnTriangle) != 0u, false);
            DrawCircleButton(btnCirRect,   "○", ColCircle,   (touchButtonsMask & BtnCircle) != 0u, false);
            DrawCircleButton(btnCrossRect, "✕", ColCross,    (touchButtonsMask & BtnCross) != 0u, false);
            DrawCircleButton(btnSqRect,    "□", ColSquare,   (touchButtonsMask & BtnSquare) != 0u, false);

            // L / R Shoulder Bumpers
            DrawPillButton(btnLRect, "L", ColCyan, (touchButtonsMask & BtnL) != 0u);
            DrawPillButton(btnRRect, "R", ColCyan, (touchButtonsMask & BtnR) != 0u);

            // Top-center SELECT / START pills
            DrawPillButton(btnSelRect, "SELECT", ColCyan, (touchButtonsMask & BtnSelect) != 0u);
            DrawPillButton(btnStaRect, "START",  ColCyan, (touchButtonsMask & BtnStart) != 0u);
        }

        private bool DrawInteractivePill(Rect r, string text)
        {
            Color prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.85f);
            GUI.DrawTexture(r, s_PillNormal, ScaleMode.StretchToFill);
            GUI.color = ColCyan;
            GUI.Label(r, text, s_MiniPillStyle);
            GUI.color = prev;
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        private void DrawPillButton(Rect r, string label, Color accent, bool pressed)
        {
            Color prev = GUI.color;
            GUI.color = pressed ? new Color(accent.r, accent.g, accent.b, 0.95f) : new Color(1f, 1f, 1f, 0.78f);
            GUI.DrawTexture(r, pressed ? s_PillPressed : s_PillNormal, ScaleMode.StretchToFill);
            GUI.color = pressed ? Color.white : accent;
            GUI.Label(r, label, s_SmallLabelStyle);
            GUI.color = prev;
        }

        private void DrawCircleButton(Rect r, string symbol, Color accent, bool pressed, bool smallFont)
        {
            Color prev = GUI.color;
            GUI.color = pressed
                ? new Color(accent.r, accent.g, accent.b, 0.95f)
                : new Color(Mathf.Lerp(1f, accent.r, 0.45f), Mathf.Lerp(1f, accent.g, 0.45f), Mathf.Lerp(1f, accent.b, 0.45f), 0.82f);
            GUI.DrawTexture(r, pressed ? s_CirclePressed : s_CircleNormal, ScaleMode.ScaleToFit);
            GUI.color = pressed ? Color.white : accent;
            GUI.Label(r, symbol, smallFont ? s_SmallLabelStyle : s_SymbolStyle);
            GUI.color = prev;
        }

        private void DrawVirtualStick(Vector2 center, float radius, Vector2 value, bool active, string tag)
        {
            Color prev = GUI.color;
            Rect baseRect = new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f);
            GUI.color = active ? new Color(0.45f, 0.95f, 1.0f, 0.92f) : new Color(0.85f, 0.95f, 1.0f, 0.58f);
            GUI.DrawTexture(baseRect, s_StickBase, ScaleMode.ScaleToFit);

            // Subtle label inside the stick well when centered
            if (!active)
            {
                GUI.color = new Color(0.42f, 0.88f, 1.0f, 0.42f);
                GUI.Label(new Rect(center.x - radius * 0.5f, center.y - radius * 0.88f, radius, radius * 0.45f), tag, s_MiniPillStyle);
            }

            float knobR = radius * 0.44f;
            Vector2 knobPos = center + value * (radius * 0.56f);
            Rect knobRect = new Rect(knobPos.x - knobR, knobPos.y - knobR, knobR * 2f, knobR * 2f);
            GUI.color = active ? new Color(0.65f, 0.98f, 1.0f, 0.96f) : new Color(0.9f, 0.96f, 1.0f, 0.68f);
            GUI.DrawTexture(knobRect, active ? s_StickKnobActive : s_StickKnob, ScaleMode.ScaleToFit);
            GUI.color = prev;
        }

        private static void EnsureTextures()
        {
            if (s_CircleNormal != null) return;
            s_CircleNormal    = MakeCircleTex(128, new Color(0.04f, 0.08f, 0.14f, 0.34f), new Color(0.32f, 0.88f, 1.00f, 0.78f), 0.055f, false);
            s_CirclePressed   = MakeCircleTex(128, new Color(0.14f, 0.55f, 0.78f, 0.68f), new Color(0.75f, 0.98f, 1.00f, 0.98f), 0.075f, true);
            s_StickBase       = MakeStickBaseTex(192);
            s_StickKnob       = MakeCircleTex(128, new Color(0.08f, 0.16f, 0.26f, 0.72f), new Color(0.35f, 0.90f, 1.00f, 0.88f), 0.085f, true);
            s_StickKnobActive = MakeCircleTex(128, new Color(0.18f, 0.62f, 0.86f, 0.82f), new Color(0.80f, 0.99f, 1.00f, 1.00f), 0.10f, true);
            s_PillNormal      = MakePillTex(160, 64, new Color(0.04f, 0.08f, 0.14f, 0.50f), new Color(0.30f, 0.85f, 1.00f, 0.72f));
            s_PillPressed     = MakePillTex(160, 64, new Color(0.14f, 0.58f, 0.82f, 0.72f), new Color(0.78f, 0.98f, 1.00f, 0.98f));
        }

        private static float SmoothEdge(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static Texture2D MakeCircleTex(int size, Color fill, Color rim, float rimWidth, bool innerHighlight)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color[] px = new Color[size * size];
            float inv = 2f / (size - 1);
            float outer = 0.94f;
            float inner = outer - rimWidth;
            float aa = 3.0f / size;

            for (int y = 0; y < size; y++)
            {
                float ny = y * inv - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = x * inv - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r >= outer + aa)
                    {
                        px[y * size + x] = Color.clear;
                        continue;
                    }
                    float outerMask = 1f - SmoothEdge(outer - aa, outer + aa, r);
                    float rimMask = SmoothEdge(inner - aa, inner + aa, r);
                    Color c = Color.Lerp(fill, rim, rimMask);
                    if (innerHighlight && r < inner)
                    {
                        float sheen = Mathf.Clamp01(1f - r / inner) * 0.22f;
                        c.r = Mathf.Clamp01(c.r + sheen * 0.5f);
                        c.g = Mathf.Clamp01(c.g + sheen * 0.85f);
                        c.b = Mathf.Clamp01(c.b + sheen);
                    }
                    c.a *= outerMask;
                    px[y * size + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D MakeStickBaseTex(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color[] px = new Color[size * size];
            Color fill = new Color(0.03f, 0.08f, 0.15f, 0.44f);
            Color rim  = new Color(0.30f, 0.88f, 1.00f, 0.82f);
            Color tick = new Color(0.35f, 0.90f, 1.00f, 0.42f);
            float inv = 2f / (size - 1);
            float outer = 0.95f;
            float inner = 0.89f;
            float aa = 2.8f / size;

            for (int y = 0; y < size; y++)
            {
                float ny = y * inv - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = x * inv - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r >= outer + aa)
                    {
                        px[y * size + x] = Color.clear;
                        continue;
                    }
                    float outerMask = 1f - SmoothEdge(outer - aa, outer + aa, r);
                    float rimMask = SmoothEdge(inner - aa, inner + aa, r);
                    Color c = Color.Lerp(fill, rim, rimMask);

                    // Subtle inner dashed ring + 4 cardinal ticks for Digivice look
                    if (r > 0.47f && r < 0.51f)
                    {
                        c = Color.Lerp(c, tick, 0.60f);
                    }
                    if (r > 0.66f && r < 0.86f && (Mathf.Abs(nx) < 0.028f || Mathf.Abs(ny) < 0.028f))
                    {
                        c = Color.Lerp(c, tick, 0.80f);
                    }
                    c.a *= outerMask;
                    px[y * size + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D MakePillTex(int w, int h, Color fill, Color rim)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color[] px = new Color[w * h];
            float rad = h * 0.45f;
            float border = 2.8f;
            float aa = 1.4f;
            float leftCx = rad + 2f;
            float rightCx = w - rad - 2f;
            float cy = h * 0.5f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float cx = Mathf.Clamp(x, leftCx, rightCx);
                    float dx = x - cx;
                    float dy = y - cy;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist >= rad + aa)
                    {
                        px[y * w + x] = Color.clear;
                        continue;
                    }
                    float outerMask = 1f - SmoothEdge(rad - aa, rad + aa, dist);
                    float rimMask = SmoothEdge(rad - border - aa, rad - border + aa, dist);
                    Color c = Color.Lerp(fill, rim, rimMask);
                    c.a *= outerMask;
                    px[y * w + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, false);
            return tex;
        }
    }
}
