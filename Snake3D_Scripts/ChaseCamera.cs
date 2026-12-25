using UnityEngine;

namespace Snake3D
{
    /// <summary>Sinematik üçüncü şahıs takip kamerası + Perlin sarsıntı + açılı tepeden görünüm (C tuşu).</summary>
    [RequireComponent(typeof(Camera))]
    public class ChaseCamera : MonoBehaviour
    {
        public float distance = 8.4f;
        public float height = 5.8f;
        public float smoothTime = 0.20f;
        public float bankAngle = 4.2f;
        public float fieldOfView = 58f;

        private SnakeController snake;
        private ArenaBuilder arena;
        private Camera cam;
        private Vector3 position, velocity, lookPoint;
        private float roll, punch, fov;
        private float shakeStrength, shakeTime;
        private bool topDown;

        public void Init(SnakeController snakeRef, ArenaBuilder arenaRef)
        {
            snake = snakeRef;
            arena = arenaRef;
            cam = GetComponent<Camera>();
            cam.orthographic = false;
            cam.nearClipPlane = 0.15f;
            cam.farClipPlane = 300f;
            cam.clearFlags = CameraClearFlags.Skybox;
            fov = fieldOfView;
        }

        public void Toggle() { topDown = !topDown; }

        public void Punch(float strength)
        {
            punch = Mathf.Max(punch, strength);
            if (strength >= 12f) Shake(strength * 0.015f, 0.25f);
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
                float fit = Mathf.Max(1f, 1.3f / Mathf.Max(0.3f, cam.aspect));
                float h = arena.HalfSize;
                look = new Vector3(head.x * 0.15f, 0f, head.z * 0.15f - 1.5f);
                pos = look + new Vector3(0f, h * 1.9f, -h * 1.15f) * fit;
            }
            else
            {
                pos = head - snake.Forward * distance + Vector3.up * height;
                look = head + snake.Forward * 3.2f + Vector3.up * 0.25f;
            }
        }

        private void LateUpdate()
        {
            if (snake == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;

            Vector3 targetPos, targetLook;
            GetTargets(out targetPos, out targetLook);
            position = Vector3.SmoothDamp(position, targetPos, ref velocity, smoothTime, Mathf.Infinity, dt);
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
            float boostFov = snake.Boosting ? 7.5f : 0f;
            float k = 1f - Mathf.Exp(-7f * dt);
            fov = Mathf.Lerp(fov, fieldOfView + boostFov, k);
            cam.fieldOfView = fov - punch * 0.28f;
        }
    }
}
