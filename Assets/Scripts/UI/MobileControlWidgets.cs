using UnityEngine;
using UnityEngine.EventSystems;

namespace BoatGame.UI
{
    /// <summary>
    /// Touch/pointer spin wheel widget for mobile steering.
    /// Tracks angular drag around the widget center and maps accumulated spin to [-1, +1].
    /// </summary>
    public class MobileSpinWheelWidget : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [Tooltip("Degrees of wheel rotation from center to full port/starboard rudder lock.")]
        public float maxLockDegrees = 220f;
        public float returnSpeedDegPerSec = 320f;

        public bool IsDragging { get; private set; }
        public float WheelAngleDeg { get; private set; }
        public float NormalizedSteer => Mathf.Clamp(WheelAngleDeg / Mathf.Max(1f, maxLockDegrees), -1f, 1f);

        private RectTransform _rectTransform;
        private float _lastPointerAngle;
        private int _activePointerId = int.MinValue;

        private void Awake()
        {
            _rectTransform = GetComponent<RectTransform>();
        }

        private void Update()
        {
            if (!IsDragging && Mathf.Abs(WheelAngleDeg) > 0.05f)
            {
                WheelAngleDeg = Mathf.MoveTowards(WheelAngleDeg, 0f, returnSpeedDegPerSec * Time.deltaTime);
            }
        }

        public void ResetWheel()
        {
            IsDragging = false;
            _activePointerId = int.MinValue;
            WheelAngleDeg = 0f;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (IsDragging && _activePointerId != eventData.pointerId) return;
            IsDragging = true;
            _activePointerId = eventData.pointerId;
            _lastPointerAngle = GetLocalPointerAngle(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!IsDragging || eventData.pointerId != _activePointerId) return;
            float angle = GetLocalPointerAngle(eventData);
            float delta = Mathf.DeltaAngle(_lastPointerAngle, angle);
            // Clockwise drag (negative math angle delta) steers right (+1); counter-clockwise steers left (-1)
            WheelAngleDeg = Mathf.Clamp(WheelAngleDeg - delta, -maxLockDegrees, maxLockDegrees);
            _lastPointerAngle = angle;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != _activePointerId) return;
            IsDragging = false;
            _activePointerId = int.MinValue;
        }

        private float GetLocalPointerAngle(PointerEventData eventData)
        {
            if (_rectTransform == null) return 0f;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _rectTransform,
                eventData.position,
                eventData.pressEventCamera,
                out Vector2 localPt
            );
            if (localPt.sqrMagnitude < 4f) return _lastPointerAngle;
            return Mathf.Atan2(localPt.y, localPt.x) * Mathf.Rad2Deg;
        }
    }

    /// <summary>
    /// Touch/pointer vertical speed gauge widget for mobile speed control.
    /// Tapping or dragging vertically along the gauge sets throttle directly from reverse (-0.35) to 100% (1.0).
    /// </summary>
    public class MobileThrottleWidget : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public float minThrottle = -0.35f;
        public float maxThrottle = 1.0f;
        public RectTransform trackRect;

        public bool IsDragging { get; private set; }
        public bool HasUserSetThrottle { get; private set; }
        public float ThrottleValue { get; private set; } = 0.5f;
        private int _activePointerId = int.MinValue;

        private void Awake()
        {
            if (trackRect == null)
                trackRect = GetComponent<RectTransform>();
        }

        public void SyncExternalThrottle(float val)
        {
            if (!IsDragging)
                ThrottleValue = Mathf.Clamp(val, minThrottle, maxThrottle);
        }

        public void ResetThrottle()
        {
            IsDragging = false;
            _activePointerId = int.MinValue;
            HasUserSetThrottle = false;
            ThrottleValue = 0.5f;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (IsDragging && _activePointerId != eventData.pointerId) return;
            IsDragging = true;
            _activePointerId = eventData.pointerId;
            HasUserSetThrottle = true;
            UpdateFromPointer(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!IsDragging || eventData.pointerId != _activePointerId) return;
            UpdateFromPointer(eventData);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != _activePointerId) return;
            IsDragging = false;
            _activePointerId = int.MinValue;
        }

        private void UpdateFromPointer(PointerEventData eventData)
        {
            RectTransform rt = trackRect != null ? trackRect : GetComponent<RectTransform>();
            if (rt == null) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, eventData.position, eventData.pressEventCamera, out Vector2 localPt);
            Rect r = rt.rect;
            float t = Mathf.InverseLerp(r.yMin, r.yMax, localPt.y);
            ThrottleValue = Mathf.Lerp(minThrottle, maxThrottle, Mathf.Clamp01(t));
        }
    }

    /// <summary>
    /// Offscreen 3D rendering rig that renders the imported Boat_Wheel
    /// Blender model onto a transparent RenderTexture for crisp overlay inside the mobile HUD.
    /// </summary>
    public class MobileControlsRig : MonoBehaviour
    {
        public RenderTexture WheelTexture { get; private set; }

        private GameObject _wheelInstance;
        private Transform _wheelSpinTarget;
        private Quaternion _wheelBaseRot = Quaternion.identity;
        private Vector3 _wheelSpinAxis = Vector3.forward;

        private Camera _wheelCam;
        private Light _rigLight;

        public void Initialize(GameObject wheelPrefab)
        {
            transform.position = new Vector3(0f, -600f, 0f);

            var lightGo = new GameObject("MobileControlsRig_Light");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.rotation = Quaternion.Euler(35f, -30f, 0f);
            _rigLight = lightGo.AddComponent<Light>();
            _rigLight.type = LightType.Directional;
            _rigLight.intensity = 1.45f;
            _rigLight.color = new Color(1f, 0.98f, 0.95f);

            if (wheelPrefab != null)
            {
                WheelTexture = CreateRT(384);
                _wheelInstance = Instantiate(wheelPrefab, transform);
                _wheelInstance.name = "Rig_BoatWheel";
                _wheelInstance.transform.localPosition = Vector3.zero;

                _wheelSpinTarget = FindChildRecursive(_wheelInstance.transform, "ShipWheel_Root") ?? _wheelInstance.transform;
                _wheelBaseRot = _wheelSpinTarget.localRotation;

                // Determine wheel axle (thinnest bounding box axis) and point camera directly along it
                Bounds wb = CalculateBounds(_wheelInstance);
                Vector3 ext = wb.extents;
                Vector3 camDir;
                if (ext.x <= ext.y && ext.x <= ext.z)
                {
                    camDir = Vector3.right;
                    _wheelSpinAxis = Vector3.right;
                }
                else if (ext.y <= ext.x && ext.y <= ext.z)
                {
                    camDir = Vector3.up;
                    _wheelSpinAxis = Vector3.up;
                }
                else
                {
                    camDir = Vector3.forward;
                    _wheelSpinAxis = Vector3.forward;
                }

                float maxDim = Mathf.Max(ext.x, Mathf.Max(ext.y, ext.z), 0.1f);
                _wheelCam = CreateRigCamera("WheelRigCam", WheelTexture, wb.center + camDir * (maxDim * 3.1f), wb.center);
            }
        }

        public void SetRigActive(bool active)
        {
            if (_wheelCam != null && _wheelCam.enabled != active) _wheelCam.enabled = active;
            if (_rigLight != null && _rigLight.enabled != active) _rigLight.enabled = active;
        }

        public void SetWheelVisualAngle(float wheelAngleDeg)
        {
            if (_wheelSpinTarget != null)
                _wheelSpinTarget.localRotation = _wheelBaseRot * Quaternion.AngleAxis(-wheelAngleDeg, _wheelSpinAxis);
        }

        private void OnDestroy()
        {
            if (WheelTexture != null) WheelTexture.Release();
        }

        private static RenderTexture CreateRT(int size)
        {
            var rt = new RenderTexture(size, size, 16, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 2;
            rt.Create();
            return rt;
        }

        private Camera CreateRigCamera(string camName, RenderTexture target, Vector3 worldPos, Vector3 lookAt)
        {
            var go = new GameObject(camName);
            go.transform.SetParent(transform, false);
            go.transform.position = worldPos;
            go.transform.LookAt(lookAt, Vector3.up);
            var cam = go.AddComponent<Camera>();
            cam.targetTexture = target;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.fieldOfView = 32f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 25f;
            cam.depth = -10;
            return cam;
        }

        private static Bounds CalculateBounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(root.transform.position, Vector3.one);
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                b.Encapsulate(renderers[i].bounds);
            return b;
        }

        private static Transform FindChildRecursive(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                var found = FindChildRecursive(parent.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
