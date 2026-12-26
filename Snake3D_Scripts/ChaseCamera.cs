using UnityEngine;

namespace Snake3D
{
    /// <summary>
    /// Geniş av haritasına uyarlanmış sinematik takip kamerası + Perlin sarsıntı +
    /// atılma FOV vurgusu + taktik keşif açısı (C tuşu).
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class ChaseCamera : MonoBehaviour
    {
        public float distance = 9.0f;
        public float height = 6.2f;
        public float smoothTime = 0.20f;
        public float bankAngle = 4.2f;
        public float fieldOfView = 60f;

        private SnakeController snake;
        private ArenaBuilder arena;
        private Camera cam;
        private Vector3 position, velocity, lookPoint;
        private float roll, punch, fov;
        private float shakeStrength, shakeTime;
        private bool topDown;
        public bool PhotoMode { get; private set; }
        public float PhotoFovOffset { get; set; }
        private float photoYaw;
        private float photoPitch = 22f;
        private float photoDist = 8.5f;

        public void Init(SnakeController snakeRef, ArenaBuilder arenaRef)
        {
            snake = snakeRef;
            arena = arenaRef;
            cam = GetComponent<Camera>();
            cam.orthographic = false;
            cam.nearClipPlane = 0.15f;
            cam.farClipPlane = 600f;
            cam.clearFlags = CameraClearFlags.Skybox;
            fov = fieldOfView;
        }

        public void Toggle() { topDown = !topDown; }

        public void TogglePhotoMode()
        {
            PhotoMode = !PhotoMode;
            if (PhotoMode && snake != null && snake.Head != null)
            {
                Vector3 fwd = snake.Forward.sqrMagnitude > 0.01f ? snake.Forward : Vector3.forward;
                photoYaw = Mathf.Atan2(-fwd.x, -fwd.z) * Mathf.Rad2Deg;
                photoPitch = 22f;
                photoDist = 8.5f;
            }
        }

        public void TickPhotoMode(float dt, float yawInput, float pitchInput, float zoomInput)
        {
            if (!PhotoMode || snake == null || snake.Head == null) return;
            photoYaw += yawInput * 78f * dt;
            photoPitch = Mathf.Clamp(photoPitch + pitchInput * 45f * dt, 6f, 68f);
            photoDist = Mathf.Clamp(photoDist - zoomInput * 10f * dt, 3.5f, 24f);
            Quaternion q = Quaternion.Euler(photoPitch, photoYaw, 0f);
            Vector3 anchor = snake.Head.position + Vector3.up * 0.6f;
            Vector3 desired = anchor + q * new Vector3(0f, 0f, -photoDist);
            desired.y = ClampAboveTerrain(desired, anchor, 1.5f);
            position = Vector3.Lerp(position, desired, 1f - Mathf.Exp(-10f * dt));
            lookPoint = Vector3.Lerp(lookPoint, anchor, 1f - Mathf.Exp(-12f * dt));
            transform.position = position;
            transform.rotation = Quaternion.LookRotation(lookPoint - position, Vector3.up);
        }

        public void Punch(float strength)
        {
            punch = Mathf.Max(punch, strength);
            if (strength >= 10f) Shake(strength * 0.016f, 0.25f);
        }

        public void Shake(float strength, float duration)
        {
            shakeStrength = Mathf.Max(shakeStrength, strength);
            shakeTime = Mathf.Max(shakeTime, duration);
        }

        public void Snap()
        {
            if (snake == null) return;
            GetTargets(out position, out lookPoint);
            velocity = Vector3.zero;
            roll = 0f;
            punch = 0f;
            shakeTime = 0f;
            shakeStrength = 0f;
            Apply(0.016f);
        }

        private void GetTargets(out Vector3 pos, out Vector3 look)
        {
            Vector3 head = snake.Head.position;
            if (topDown)
            {
                // Geniş engebeli haritada tepeleri aşan okunaklı keşif açısı
                float fit = Mathf.Max(1f, 1.15f / Mathf.Max(0.35f, cam.aspect));
                look = head + snake.Forward * 5.0f;
                pos = look + new Vector3(0f, 42f, -22f) * fit;
            }
            else if (snake.IsConstricting || snake.IsSwallowing)
            {
                // Boğma/yutma sırasında kamera dönmeden sabit bir açıyla sarmalı çerçeveler.
                Vector3 approach = snake.ConstrictionApproachDir.sqrMagnitude > 0.001f ? snake.ConstrictionApproachDir.normalized : Vector3.forward;
                look = snake.ConstrictionAnchor + Vector3.up * 0.45f;
                pos = look - approach * (distance * 0.74f) + Vector3.up * (height * 0.86f);
            }
            else if (snake.IsPerched)
            {
                look = head + snake.Forward * 7.5f - Vector3.up * 1.2f;
                pos = head - snake.Forward * (distance * 1.05f) + Vector3.up * (height * 1.28f);
            }
            else
            {
                pos = head - snake.Forward * distance + Vector3.up * height;
                look = head + snake.Forward * 3.8f + Vector3.up * 0.35f;
            }

            // Kamera hedefi asla tepelerin altına girmesin (ara noktalar dahil).
            pos.y = ClampAboveTerrain(pos, snake.Head.position, 2.3f);
        }

        private float ClampAboveTerrain(Vector3 camPos, Vector3 headPos, float clearance)
        {
            if (arena == null) return camPos.y;
            float gCam = arena.GetHeightAt(camPos.x, camPos.z) + clearance;
            Vector3 p1 = Vector3.Lerp(camPos, headPos, 0.33f);
            Vector3 p2 = Vector3.Lerp(camPos, headPos, 0.66f);
            float g1 = arena.GetHeightAt(p1.x, p1.z) + (clearance * 0.85f);
            float g2 = arena.GetHeightAt(p2.x, p2.z) + (clearance * 0.65f);
            float minY = Mathf.Max(gCam, Mathf.Max(g1, g2));
            return camPos.y < minY ? minY : camPos.y;
        }

        private void LateUpdate()
        {
            if (snake == null || PhotoMode) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (dt <= 0f) return;

            fieldOfView = GameSettings.Current.Data.cameraFov;
            smoothTime = GameSettings.Current.Data.cameraSmooth;

            Vector3 targetPos, targetLook;
            GetTargets(out targetPos, out targetLook);
            position = Vector3.SmoothDamp(position, targetPos, ref velocity, smoothTime, Mathf.Infinity, dt);
            // SmoothDamp sonrası tekrar tepe altı koruması uygula (hızlı dönüşlerde clipping önlenir).
            position.y = ClampAboveTerrain(position, snake.Head.position, 2.3f);
            lookPoint = Vector3.Lerp(lookPoint, targetLook, 1f - Mathf.Exp(-10f * dt));
            float targetRoll = topDown ? 0f : -snake.SmoothedTurn * bankAngle;
            roll = Mathf.Lerp(roll, targetRoll, 1f - Mathf.Exp(-6f * dt));
            punch = Mathf.Lerp(punch, 0f, 1f - Mathf.Exp(-8f * dt));
            if (shakeTime > 0f)
            {
                shakeTime -= dt;
                if (shakeTime <= 0f) shakeStrength = 0f;
            }
            Apply(dt);
        }

        private void Apply(float dt)
        {
            Vector3 shakeOffset = Vector3.zero;
            if (shakeTime > 0f)
            {
                float t = Time.unscaledTime * 38f;
                float s = shakeStrength * Mathf.Clamp01(shakeTime * 3f);
                shakeOffset = new Vector3(
                    (Mathf.PerlinNoise(t, 1.3f) - 0.5f) * s,
                    (Mathf.PerlinNoise(2.7f, t) - 0.5f) * s,
                    0f);
            }

            transform.position = position + shakeOffset;
            transform.rotation = Quaternion.LookRotation(lookPoint - position) * Quaternion.Euler(0f, 0f, roll);
            float boostFov = snake.StrikeActive ? 13f : (snake.Boosting ? 7f : 0f);
            float k = 1f - Mathf.Exp(-8f * dt);
            fov = Mathf.Lerp(fov, fieldOfView + boostFov + (PhotoMode ? PhotoFovOffset : 0f), k);
            cam.fieldOfView = fov - punch * 0.28f;
        }
    }
}
