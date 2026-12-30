using UnityEngine;

namespace MingCounty.Gameplay.CameraControl
{
    /// <summary>
    /// 2.5D 斜俯视镜头纯数学与边界约束辅助类（供 IsometricCameraController 运行时及 EditMode 自动化单测共用）。
    /// </summary>
    public static class IsometricCameraMath
    {
        public static void ComputeHorizontalBasis(float yawDegrees, out Vector3 forward, out Vector3 right)
        {
            Quaternion yawRot = Quaternion.Euler(0f, yawDegrees, 0f);
            forward = yawRot * Vector3.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude > 0.0001f) forward.Normalize();

            right = yawRot * Vector3.right;
            right.y = 0f;
            if (right.sqrMagnitude > 0.0001f) right.Normalize();
        }

        public static Vector3 ClampFocus(Vector3 focus, Vector2 boundsMin, Vector2 boundsMax)
        {
            float minX = Mathf.Min(boundsMin.x, boundsMax.x);
            float maxX = Mathf.Max(boundsMin.x, boundsMax.x);
            float minZ = Mathf.Min(boundsMin.y, boundsMax.y);
            float maxZ = Mathf.Max(boundsMin.y, boundsMax.y);

            return new Vector3(
                Mathf.Clamp(focus.x, minX, maxX),
                0f,
                Mathf.Clamp(focus.z, minZ, maxZ));
        }

        public static float ClampDistance(float distance, float minDistance, float maxDistance)
        {
            float min = Mathf.Min(minDistance, maxDistance);
            float max = Mathf.Max(minDistance, maxDistance);
            return Mathf.Clamp(distance, Mathf.Max(1f, min), Mathf.Max(1f, max));
        }

        public static float ComputeScaledPanSpeed(float basePanSpeed, float currentDistance, float defaultDistance)
        {
            float safeDefault = Mathf.Max(1f, defaultDistance);
            float factor = Mathf.Clamp(currentDistance / safeDefault, 0.45f, 2.5f);
            return basePanSpeed * factor;
        }

        /// <summary>
        /// 拉近镜头时略降俯角增强代入感，拉远镜头时略增俯角提升总览清晰度；默认距离处严格等于 defaultPitch。
        /// </summary>
        public static float ComputePitchForDistance(
            float distance,
            float minDistance,
            float maxDistance,
            float defaultDistance,
            float defaultPitch,
            float minPitch,
            float maxPitch)
        {
            float clampedDist = ClampDistance(distance, minDistance, maxDistance);
            if (Mathf.Approximately(clampedDist, defaultDistance) || maxDistance <= minDistance)
            {
                return defaultPitch;
            }

            if (clampedDist < defaultDistance)
            {
                float t = Mathf.InverseLerp(minDistance, defaultDistance, clampedDist);
                return Mathf.Lerp(minPitch, defaultPitch, t);
            }
            else
            {
                float t = Mathf.InverseLerp(defaultDistance, maxDistance, clampedDist);
                return Mathf.Lerp(defaultPitch, maxPitch, t);
            }
        }

        public static float WrapYaw(float yawDegrees)
        {
            float wrapped = yawDegrees % 360f;
            return wrapped < 0f ? wrapped + 360f : wrapped;
        }

        public static void ComputeCameraPose(
            Vector3 focus,
            float yawDegrees,
            float pitchDegrees,
            float distance,
            out Vector3 position,
            out Quaternion rotation)
        {
            rotation = Quaternion.Euler(pitchDegrees, yawDegrees, 0f);
            Vector3 offset = rotation * new Vector3(0f, 0f, -Mathf.Max(1f, distance));
            position = focus + offset;
        }

        public static float ExpDamp(float current, float target, float damping, float deltaTime)
        {
            if (deltaTime <= 0f) return current;
            if (damping <= 0f) return target;
            float t = 1f - Mathf.Exp(-damping * deltaTime);
            return Mathf.Lerp(current, target, t);
        }

        public static float ExpDampAngle(float current, float target, float damping, float deltaTime)
        {
            if (deltaTime <= 0f) return current;
            if (damping <= 0f) return target;
            float t = 1f - Mathf.Exp(-damping * deltaTime);
            return Mathf.LerpAngle(current, target, t);
        }

        public static Vector3 ExpDampVector3(Vector3 current, Vector3 target, float damping, float deltaTime)
        {
            if (deltaTime <= 0f) return current;
            if (damping <= 0f) return target;
            float t = 1f - Mathf.Exp(-damping * deltaTime);
            return Vector3.Lerp(current, target, t);
        }
    }
}
