using UnityEngine;

namespace MingCounty.Gameplay.HD2D
{
    /// <summary>
    /// HD-2D 丹青立片朝向组件：
    /// 保证 2D 透明底立片始终朝向当前 45° 斜俯视主相机（不受场景配置中 root rotationY 影响而侧片变薄），
    /// 并施加适度仰倾角减轻 45° 俯视下的垂直透视压扁。
    /// </summary>
    public sealed class HD2DSpriteCardBillboard : MonoBehaviour
    {
        [Tooltip("立片向镜头方向的轻仰倾角（度），默认 22° 兼顾 45° 俯视观感与 3D 深度排序")]
        [SerializeField] private float tiltTowardCameraDegrees = 22.0f;

        private UnityEngine.Camera _cachedCamera;

        public float TiltTowardCameraDegrees
        {
            get => tiltTowardCameraDegrees;
            set => tiltTowardCameraDegrees = value;
        }

        private void OnEnable()
        {
            AlignToCamera();
        }

        private void LateUpdate()
        {
            AlignToCamera();
        }

        public void AlignToCamera()
        {
            if (_cachedCamera == null)
            {
                _cachedCamera = UnityEngine.Camera.main;
            }

            float camYaw = _cachedCamera != null ? _cachedCamera.transform.eulerAngles.y : 0f;
            // Unity 默认 Quad 正面朝向 -Z，对齐 camYaw 后正面朝向位于 -Z 侧的主相机，绕 X 轴正倾后仰面向斜俯视镜头
            transform.rotation = Quaternion.Euler(tiltTowardCameraDegrees, camYaw, 0f);
        }
    }

    public enum HD2DCharacterMotionState
    {
        Idle = 0,
        Walking = 1,
        Working = 2
    }

    /// <summary>
    /// HD-2D 轻量人物表现动画组件（0 骨骼 / 0 Animator 开销）：
    /// 提供待机呼吸、行走微弹跳、劳作轻摆动与水平翻转 flipX 能力。
    /// </summary>
    public sealed class HD2DCharacterAnimator : MonoBehaviour
    {
        [SerializeField] private Transform visualCardTransform;
        [SerializeField] private HD2DCharacterMotionState motionState = HD2DCharacterMotionState.Idle;
        [SerializeField] private float walkBobHeight = 0.08f;
        [SerializeField] private float walkBobFrequency = 8.5f;
        [SerializeField] private float workSwayAngle = 7.5f;
        [SerializeField] private float workSwayFrequency = 4.2f;
        [SerializeField] private float idleBreatheScale = 0.018f;
        [SerializeField] private float idleBreatheFrequency = 1.8f;

        private Vector3 _baseLocalPosition;
        private Vector3 _baseLocalScale = Vector3.one;
        private bool _facingLeft;
        private float _phaseOffset;
        private bool _capturedBase;

        public HD2DCharacterMotionState MotionState => motionState;
        public bool IsFacingLeft => _facingLeft;

        private void Awake()
        {
            CaptureBaseTransform();
            _phaseOffset = (GetInstanceID() & 1023) * 0.013f;
        }

        public void SetVisualCard(Transform cardTransform)
        {
            visualCardTransform = cardTransform;
            _capturedBase = false;
            CaptureBaseTransform();
        }

        public void SetMotionState(HD2DCharacterMotionState state)
        {
            motionState = state;
        }

        public void SetFacingLeft(bool facingLeft)
        {
            _facingLeft = facingLeft;
            ApplyScaleSign();
        }

        private void CaptureBaseTransform()
        {
            if (_capturedBase) return;
            Transform target = visualCardTransform != null ? visualCardTransform : transform;
            _baseLocalPosition = target.localPosition;
            _baseLocalScale = target.localScale;
            _capturedBase = true;
        }

        private void Update()
        {
            if (visualCardTransform == null) return;
            CaptureBaseTransform();

            float t = UnityEngine.Time.time + _phaseOffset;
            float signX = _facingLeft ? -1f : 1f;

            switch (motionState)
            {
                case HD2DCharacterMotionState.Walking:
                {
                    float bob = Mathf.Abs(Mathf.Sin(t * walkBobFrequency)) * walkBobHeight;
                    visualCardTransform.localPosition = new Vector3(_baseLocalPosition.x, _baseLocalPosition.y + bob, _baseLocalPosition.z);
                    visualCardTransform.localScale = new Vector3(Mathf.Abs(_baseLocalScale.x) * signX, _baseLocalScale.y, _baseLocalScale.z);
                    break;
                }
                case HD2DCharacterMotionState.Working:
                {
                    float bob = Mathf.Abs(Mathf.Sin(t * workSwayFrequency)) * (walkBobHeight * 0.45f);
                    float scaleY = _baseLocalScale.y * (1f + Mathf.Sin(t * workSwayFrequency * 2f) * 0.03f);
                    visualCardTransform.localPosition = new Vector3(_baseLocalPosition.x, _baseLocalPosition.y + bob, _baseLocalPosition.z);
                    visualCardTransform.localScale = new Vector3(Mathf.Abs(_baseLocalScale.x) * signX, scaleY, _baseLocalScale.z);
                    break;
                }
                default: // Idle 柔和呼吸感
                {
                    float breathe = 1f + Mathf.Sin(t * idleBreatheFrequency) * idleBreatheScale;
                    visualCardTransform.localPosition = _baseLocalPosition;
                    visualCardTransform.localScale = new Vector3(Mathf.Abs(_baseLocalScale.x) * signX, _baseLocalScale.y * breathe, _baseLocalScale.z);
                    break;
                }
            }
        }

        private void ApplyScaleSign()
        {
            if (visualCardTransform == null) return;
            CaptureBaseTransform();
            float signX = _facingLeft ? -1f : 1f;
            visualCardTransform.localScale = new Vector3(Mathf.Abs(_baseLocalScale.x) * signX, _baseLocalScale.y, _baseLocalScale.z);
        }
    }

    /// <summary>
    /// HD-2D 垂柳/稻秧微风摆动轻组件。
    /// </summary>
    public sealed class HD2DFoliageSway : MonoBehaviour
    {
        [SerializeField] private float swayAmplitudeX = 0.06f;
        [SerializeField] private float swayFrequency = 1.35f;

        private Vector3 _baseLocalPos;
        private float _phase;

        private void Awake()
        {
            _baseLocalPos = transform.localPosition;
            _phase = (GetInstanceID() & 2047) * 0.017f;
        }

        private void Update()
        {
            float offset = Mathf.Sin((UnityEngine.Time.time + _phase) * swayFrequency) * swayAmplitudeX;
            transform.localPosition = new Vector3(_baseLocalPos.x + offset, _baseLocalPos.y, _baseLocalPos.z);
        }
    }
}
