using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Snake3D
{
    /// <summary>Eski ve yeni Input System ile çalışan tek giriş noktası.</summary>
    public static class InputReader
    {
        /// <summary>Sağ üstteki arayüz alanı (piksel); buradaki tıklamalar oyuna gitmez.</summary>
        public static Vector2 BlockedCorner;

        private static bool OverUI(Vector2 p)
        {
            return p.x > Screen.width - BlockedCorner.x && p.y > Screen.height - BlockedCorner.y;
        }

        /// <summary>-1 sol, +1 sağ. Klavye veya ekranın sol/sağ yarısına basma.</summary>
        public static float Turn()
        {
            float turn = 0f;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) turn -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) turn += 1f;
            }
            if (turn == 0f)
            {
                var touch = Touchscreen.current;
                var mouse = Mouse.current;
                if (touch != null && touch.primaryTouch.press.isPressed)
                    turn = Side(touch.primaryTouch.position.ReadValue());
                else if (mouse != null && mouse.leftButton.isPressed)
                    turn = Side(mouse.position.ReadValue());
            }
#else
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) turn -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) turn += 1f;
            if (turn == 0f && Input.GetMouseButton(0)) turn = Side(Input.mousePosition);
#endif
            return turn;
        }

        private static float Side(Vector2 p)
        {
            if (OverUI(p)) return 0f;
            return p.x < Screen.width * 0.5f ? -1f : 1f;
        }

        public static bool Boost()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            var touch = Touchscreen.current;
            int fingers = 0;
            if (touch != null)
                foreach (var finger in touch.touches)
                    if (finger.press.isPressed) fingers++;
            return fingers >= 2
                   || (kb != null && (kb.spaceKey.isPressed || kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed));
#else
            return Input.touchCount >= 2 || Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
#endif
        }

        public static bool ConfirmPressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var touch = Touchscreen.current;
            return (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame
                                   || kb.numpadEnterKey.wasPressedThisFrame))
                   || (mouse != null && mouse.leftButton.wasPressedThisFrame && !OverUI(mouse.position.ReadValue()))
                   || (touch != null && touch.primaryTouch.press.wasPressedThisFrame
                       && !OverUI(touch.primaryTouch.position.ReadValue()));
#else
            return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)
                   || Input.GetKeyDown(KeyCode.KeypadEnter)
                   || (Input.GetMouseButtonDown(0) && !OverUI(Input.mousePosition));
#endif
        }

        public static bool MutePressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.mKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.M);
#endif
        }

        public static bool PausePressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && (kb.pKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.P) || Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        public static bool CameraTogglePressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.cKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.C);
#endif
        }

        public static bool TimeOfDayTogglePressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.tKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.T);
#endif
        }

        public static bool SkinTogglePressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.kKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.K);
#endif
        }

        public static bool ViperVisionPressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && (kb.qKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.E);
#endif
        }

        public static bool VenomModeTogglePressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.vKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.V);
#endif
        }

        public static bool InteractPressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.fKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.F);
#endif
        }

        public static bool WeatherTogglePressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.oKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.O);
#endif
        }

        /// <summary>Deri değişimi avantaj seçimi için 1..4 döner; basılmadıysa 0.</summary>
        public static int PerkChoicePressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return 0;
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) return 1;
            if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) return 2;
            if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) return 3;
            if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) return 4;
            return 0;
#else
            if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) return 1;
            if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) return 2;
            if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) return 3;
            if (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4)) return 4;
            return 0;
#endif
        }

        public static bool JournalTogglePressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && (kb.tabKey.wasPressedThisFrame || kb.jKey.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.J);
#endif
        }

        public static bool WorldEventTogglePressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.uKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.U);
#endif
        }

        public static bool BroodTogglePressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.bKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.B);
#endif
        }

        public static bool PerchTogglePressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.xKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.X);
#endif
        }

        public static bool PhotoModePressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && (kb.hKey.wasPressedThisFrame || kb.f2Key.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.H) || Input.GetKeyDown(KeyCode.F2);
#endif
        }

        public static bool SettingsTogglePressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && (kb.gKey.wasPressedThisFrame || kb.f1Key.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.G) || Input.GetKeyDown(KeyCode.F1);
#endif
        }

        public static bool TunnelTransitPressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.zKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Z);
#endif
        }

        public static float VerticalAxis()
        {
            float v = 0f;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v -= 1f;
            }
#else
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) v += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) v -= 1f;
#endif
            return v;
        }
    }
}
