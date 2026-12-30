using System;
using MingCounty.Data.Configs;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MingCounty.Gameplay.CameraControl
{
    /// <summary>
    /// 通用 2.5D 斜俯视镜头控制组件（PC 键鼠，可直接复用于 Sandbox_SystemTest / CountyGameplay / Sandbox_ArtTest）：
    /// 支持 WASD/方向键平移、右键/中键拖拽平移、滚轮缩放、Q/E 与 Alt+拖拽旋转、地图边界限位、平滑阻尼、一键复位及 UI 防穿透。
    /// </summary>
    [RequireComponent(typeof(UnityEngine.Camera))]
    public sealed class IsometricCameraController : MonoBehaviour
    {
        public const float RightDragStartThresholdPixels = 6.0f;

        [Header("Camera Baselines")]
        [SerializeField] private float fov = 35.0f;
        [SerializeField] private float defaultPitchAngle = 45.0f;
        [SerializeField] private float minPitchAngle = 38.0f;
        [SerializeField] private float maxPitchAngle = 54.0f;
        [SerializeField] private float defaultYawAngle = 0.0f;
        [SerializeField] private bool allowYawRotation = false;
        [SerializeField] private float defaultDistance = 40.0f;
        [SerializeField] private float minDistance = 15.0f;
        [SerializeField] private float maxDistance = 80.0f;

        [Header("Bounds & Focus")]
        [SerializeField] private Vector3 initialFocus = Vector3.zero;
        [SerializeField] private Vector2 boundsMin = new Vector2(-50f, -50f);
        [SerializeField] private Vector2 boundsMax = new Vector2(50f, 50f);

        [Header("Input & Damping")]
        [SerializeField] private float panSpeed = 28.0f;
        [SerializeField] private float dragPanSensitivity = 0.06f;
        [SerializeField] private float zoomSpeed = 6.0f;
        [SerializeField] private float keyRotateSpeed = 90.0f;
        [SerializeField] private float dragRotateSensitivity = 0.25f;
        [SerializeField] private float moveDamping = 12.0f;
        [SerializeField] private float zoomDamping = 12.0f;
        [SerializeField] private float rotateDamping = 14.0f;

        private UnityEngine.Camera _camera;

        private Vector3 _targetFocus;
        private Vector3 _currentFocus;
        private float _targetDistance;
        private float _currentDistance;
        private float _targetYaw;
        private float _currentYaw;
        private float _currentPitch;

        private bool _isMouseDragging;
        private bool _dragStartedOnUi;
        private bool _dragExceededThreshold;
        private int _dragMouseButton = -1;
        private Vector3 _dragStartScreenPos;
        private Vector3 _lastDragScreenPos;

        /// <summary>
        /// 可选的 UI 悬停判定覆盖钩子（便于 PlayMode 自动化测试验证 UI 防穿透）。
        /// </summary>
        public Func<bool> PointerOverUiOverride { get; set; }

        public Vector3 TargetFocus => _targetFocus;
        public Vector3 CurrentFocus => _currentFocus;
        public float TargetDistance => _targetDistance;
        public float CurrentDistance => _currentDistance;
        public float TargetYaw => _targetYaw;
        public float CurrentYaw => _currentYaw;
        public float CurrentPitch => _currentPitch;
        public float DefaultPitchAngle => defaultPitchAngle;
        public float DefaultDistance => defaultDistance;
        public bool AllowYawRotation
        {
            get => allowYawRotation;
            set => allowYawRotation = value;
        }
        public Vector2 BoundsMin => boundsMin;
        public Vector2 BoundsMax => boundsMax;

        private void Awake()
        {
            _camera = GetComponent<UnityEngine.Camera>();
            SnapToInitialPose();
        }

        public void ApplyRules(CameraControlRulesDto rules)
        {
            if (rules == null) return;

            fov = rules.fov > 5f ? rules.fov : 35.0f;
            defaultPitchAngle = rules.defaultPitchAngle > 5f ? rules.defaultPitchAngle : 45.0f;
            minPitchAngle = rules.minPitchAngle > 5f ? rules.minPitchAngle : 38.0f;
            maxPitchAngle = rules.maxPitchAngle > minPitchAngle ? rules.maxPitchAngle : 54.0f;
            defaultYawAngle = rules.defaultYawAngle;
            allowYawRotation = rules.allowYawRotation;
            minDistance = Mathf.Max(5f, rules.minDistance);
            maxDistance = Mathf.Max(minDistance + 5f, rules.maxDistance);
            defaultDistance = IsometricCameraMath.ClampDistance(rules.defaultDistance, minDistance, maxDistance);

            panSpeed = Mathf.Max(1f, rules.panSpeed);
            dragPanSensitivity = Mathf.Max(0.005f, rules.dragPanSensitivity);
            zoomSpeed = Mathf.Max(0.5f, rules.zoomSpeed);
            keyRotateSpeed = Mathf.Max(10f, rules.keyRotateSpeed);
            dragRotateSensitivity = Mathf.Max(0.05f, rules.dragRotateSensitivity);
            moveDamping = Mathf.Max(0f, rules.moveDamping);
            zoomDamping = Mathf.Max(0f, rules.zoomDamping);
            rotateDamping = Mathf.Max(0f, rules.rotateDamping);

            boundsMin = new Vector2(rules.boundsMinX, rules.boundsMinZ);
            boundsMax = new Vector2(rules.boundsMaxX, rules.boundsMaxZ);

            ApplyFov();
            SnapToInitialPose();
        }

        public void ApplySceneCameraConfig(CameraConfigDto config, bool snapImmediately = true)
        {
            if (config == null) return;

            fov = config.fov > 5f ? config.fov : fov;
            defaultPitchAngle = config.pitchAngle > 5f ? config.pitchAngle : defaultPitchAngle;
            defaultYawAngle = config.yawAngle;
            minDistance = config.minDistance > 1f ? config.minDistance : minDistance;
            maxDistance = config.maxDistance > minDistance ? config.maxDistance : maxDistance;
            defaultDistance = IsometricCameraMath.ClampDistance(
                config.defaultDistance > 1f ? config.defaultDistance : defaultDistance,
                minDistance,
                maxDistance);
            initialFocus = new Vector3(config.initialFocus.x, 0f, config.initialFocus.z);
            boundsMin = config.boundsMin.ToVector2();
            boundsMax = config.boundsMax.ToVector2();

            ApplyFov();
            if (snapImmediately)
            {
                SnapToInitialPose();
            }
            else
            {
                ResetCamera();
            }
        }

        public void SnapToInitialPose()
        {
            _targetFocus = IsometricCameraMath.ClampFocus(initialFocus, boundsMin, boundsMax);
            _currentFocus = _targetFocus;
            _targetDistance = IsometricCameraMath.ClampDistance(defaultDistance, minDistance, maxDistance);
            _currentDistance = _targetDistance;
            _targetYaw = IsometricCameraMath.WrapYaw(defaultYawAngle);
            _currentYaw = _targetYaw;
            _currentPitch = defaultPitchAngle;

            ApplyFov();
            ApplyTransformPose();
        }

        /// <summary>
        /// 平滑复位至默认初始焦点、距离与 45° 斜俯视角度。
        /// </summary>
        public void ResetCamera()
        {
            _targetFocus = IsometricCameraMath.ClampFocus(initialFocus, boundsMin, boundsMax);
            _targetDistance = IsometricCameraMath.ClampDistance(defaultDistance, minDistance, maxDistance);
            _targetYaw = IsometricCameraMath.WrapYaw(defaultYawAngle);
        }

        /// <summary>
        /// 编程方式执行水平平移（支持单测与脚本驱动）。
        /// </summary>
        public void ApplyPanInput(float horizontalAxis, float verticalAxis, float deltaTime)
        {
            if (Mathf.Approximately(horizontalAxis, 0f) && Mathf.Approximately(verticalAxis, 0f))
            {
                return;
            }

            IsometricCameraMath.ComputeHorizontalBasis(_targetYaw, out Vector3 forward, out Vector3 right);
            Vector3 moveDir = (forward * verticalAxis) + (right * horizontalAxis);
            if (moveDir.sqrMagnitude > 1f)
            {
                moveDir.Normalize();
            }

            float speed = IsometricCameraMath.ComputeScaledPanSpeed(panSpeed, _targetDistance, defaultDistance);
            _targetFocus = IsometricCameraMath.ClampFocus(_targetFocus + moveDir * (speed * deltaTime), boundsMin, boundsMax);
        }

        /// <summary>
        /// 编程方式执行缩放（受 UI 悬停防穿透保护）。
        /// </summary>
        public bool ApplyZoomInput(float scrollDelta)
        {
            if (Mathf.Approximately(scrollDelta, 0f) || IsPointerOverUi())
            {
                return false;
            }

            _targetDistance = IsometricCameraMath.ClampDistance(
                _targetDistance - scrollDelta * zoomSpeed,
                minDistance,
                maxDistance);
            return true;
        }

        /// <summary>
        /// 编程方式执行水平旋转（受 allowYawRotation 开关保护：HD-2D 默认锁定固定 45° 朝向）。
        /// </summary>
        public bool ApplyYawDelta(float yawDeltaDegrees)
        {
            if (!allowYawRotation)
            {
                return false;
            }

            _targetYaw = IsometricCameraMath.WrapYaw(_targetYaw + yawDeltaDegrees);
            return true;
        }

        public void StepSimulation(float deltaTime)
        {
            _currentFocus = IsometricCameraMath.ExpDampVector3(_currentFocus, _targetFocus, moveDamping, deltaTime);
            _currentFocus = IsometricCameraMath.ClampFocus(_currentFocus, boundsMin, boundsMax);
            _currentDistance = IsometricCameraMath.ExpDamp(_currentDistance, _targetDistance, zoomDamping, deltaTime);
            _currentYaw = IsometricCameraMath.WrapYaw(
                IsometricCameraMath.ExpDampAngle(_currentYaw, _targetYaw, rotateDamping, deltaTime));

            float targetPitch = IsometricCameraMath.ComputePitchForDistance(
                _currentDistance,
                minDistance,
                maxDistance,
                defaultDistance,
                defaultPitchAngle,
                minPitchAngle,
                maxPitchAngle);
            _currentPitch = IsometricCameraMath.ExpDamp(_currentPitch, targetPitch, zoomDamping, deltaTime);

            ApplyTransformPose();
        }

        private void Update()
        {
            float dt = UnityEngine.Time.unscaledDeltaTime;
            if (dt <= 0f) return;

            HandleKeyboardInput(dt);
            HandleMouseInput();
            StepSimulation(dt);
        }

        private void HandleKeyboardInput(float dt)
        {
            if (IsTypingInUiInputField())
            {
                return;
            }

            float horizontal = 0f;
            float vertical = 0f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) vertical += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) vertical -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) horizontal += 1f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) horizontal -= 1f;

            ApplyPanInput(horizontal, vertical, dt);

            float yawInput = 0f;
            if (Input.GetKey(KeyCode.Q)) yawInput -= 1f;
            if (Input.GetKey(KeyCode.E)) yawInput += 1f;
            if (!Mathf.Approximately(yawInput, 0f))
            {
                ApplyYawDelta(yawInput * keyRotateSpeed * dt);
            }

            if (Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.Home))
            {
                ResetCamera();
            }
        }

        private void HandleMouseInput()
        {
            bool pointerOverUi = IsPointerOverUi();

            // 鼠标滚轮缩放（悬停 UI 时严格屏蔽穿透）
            float scroll = Input.mouseScrollDelta.y;
            if (!pointerOverUi && !Mathf.Approximately(scroll, 0f))
            {
                ApplyZoomInput(scroll);
            }

            // 右键（1）或中键（2）拖拽：支持平移或 Alt + 拖拽水平旋转；右键短按 (<6px) 留给建造取消，不误触发平移
            if (!_isMouseDragging)
            {
                if (Input.GetMouseButtonDown(1))
                {
                    BeginMouseDrag(1, pointerOverUi);
                }
                else if (Input.GetMouseButtonDown(2))
                {
                    BeginMouseDrag(2, pointerOverUi);
                }
            }
            else
            {
                if (Input.GetMouseButtonUp(_dragMouseButton) || !Input.GetMouseButton(_dragMouseButton))
                {
                    _isMouseDragging = false;
                    _dragMouseButton = -1;
                    _dragStartedOnUi = false;
                    _dragExceededThreshold = false;
                    return;
                }

                if (_dragStartedOnUi)
                {
                    return;
                }

                Vector3 currentPos = Input.mousePosition;
                if (!_dragExceededThreshold)
                {
                    if ((currentPos - _dragStartScreenPos).magnitude < RightDragStartThresholdPixels)
                    {
                        return;
                    }

                    _dragExceededThreshold = true;
                    _lastDragScreenPos = currentPos;
                    return;
                }

                Vector3 delta = currentPos - _lastDragScreenPos;
                _lastDragScreenPos = currentPos;

                bool altHeld = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
                if (altHeld)
                {
                    if (allowYawRotation)
                    {
                        ApplyYawDelta(delta.x * dragRotateSensitivity);
                    }
                }
                else
                {
                    IsometricCameraMath.ComputeHorizontalBasis(_targetYaw, out Vector3 forward, out Vector3 right);
                    float distScale = Mathf.Clamp(_targetDistance / Mathf.Max(1f, defaultDistance), 0.45f, 2.5f);
                    Vector3 worldDelta = (-right * delta.x - forward * delta.y) * (dragPanSensitivity * distScale);
                    _targetFocus = IsometricCameraMath.ClampFocus(_targetFocus + worldDelta, boundsMin, boundsMax);
                }
            }
        }

        private void BeginMouseDrag(int button, bool startedOnUi)
        {
            _isMouseDragging = true;
            _dragMouseButton = button;
            _dragStartedOnUi = startedOnUi;
            _dragExceededThreshold = false;
            _dragStartScreenPos = Input.mousePosition;
            _lastDragScreenPos = _dragStartScreenPos;
        }

        public bool IsPointerOverUi()
        {
            if (PointerOverUiOverride != null)
            {
                return PointerOverUiOverride();
            }

            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        private static bool IsTypingInUiInputField()
        {
            if (EventSystem.current == null || EventSystem.current.currentSelectedGameObject == null)
            {
                return false;
            }

            return EventSystem.current.currentSelectedGameObject.GetComponent<InputField>() != null;
        }

        private void ApplyFov()
        {
            if (_camera == null) _camera = GetComponent<UnityEngine.Camera>();
            if (_camera != null)
            {
                _camera.fieldOfView = fov;
            }
        }

        private void ApplyTransformPose()
        {
            IsometricCameraMath.ComputeCameraPose(
                _currentFocus,
                _currentYaw,
                _currentPitch,
                _currentDistance,
                out Vector3 pos,
                out Quaternion rot);

            transform.position = pos;
            transform.rotation = rot;
        }
    }
}
