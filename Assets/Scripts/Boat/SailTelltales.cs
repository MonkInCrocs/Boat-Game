using UnityEngine;

namespace BoatGame.Boat
{
    /// <summary>
    /// Renders animated yarn/ribbon telltales on the port shroud, starboard shroud,
    /// and masthead that stream and flutter in the local apparent wind.
    /// </summary>
    public class SailTelltales : MonoBehaviour
    {
        [SerializeField] private SailboatPhysics physics;

        [Header("Telltale Settings")]
        public float ribbonLength = 0.75f;
        public int segments = 6;
        public float flutterSpeed = 16f;
        public float flutterAmplitude = 0.06f;

        private LineRenderer _portRibbon;
        private LineRenderer _stbdRibbon;
        private LineRenderer _mastheadRibbon;

        private Vector3 _portAnchorLocal = new Vector3(-0.78f, 3.2f, -0.05f);
        private Vector3 _stbdAnchorLocal = new Vector3(0.78f, 3.2f, -0.05f);
        private Vector3 _mastAnchorLocal = new Vector3(0f, 10.15f, 0.08f);

        private void Awake()
        {
            if (physics == null) physics = GetComponent<SailboatPhysics>();

            // Adapt telltale anchors per boat class
            if (transform.Find("Sailboat_470") != null)
            {
                _portAnchorLocal = new Vector3(-0.55f, 2.4f, 0.1f);
                _stbdAnchorLocal = new Vector3(0.55f, 2.4f, 0.1f);
                _mastAnchorLocal = new Vector3(0f, 7.15f, 0.45f);
            }
            else if (transform.Find("Sailboat_Class40") != null)
            {
                _portAnchorLocal = new Vector3(-1.45f, 5.5f, 0.35f);
                _stbdAnchorLocal = new Vector3(1.45f, 5.5f, 0.35f);
                _mastAnchorLocal = new Vector3(0f, 18.6f, 0.8f);
            }

            _portRibbon = CreateRibbon("Telltale_Port", new Color(1f, 0.28f, 0.22f, 1f), 0.035f);
            _stbdRibbon = CreateRibbon("Telltale_Starboard", new Color(0.22f, 0.95f, 0.45f, 1f), 0.035f);
            _mastheadRibbon = CreateRibbon("Telltale_Masthead", new Color(1f, 0.85f, 0.15f, 1f), 0.045f);
        }

        private LineRenderer CreateRibbon(string ribbonName, Color color, float width)
        {
            var go = new GameObject(ribbonName);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = segments;
            lr.startWidth = width;
            lr.endWidth = width * 0.3f;
            lr.numCapVertices = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;

            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            mat.color = color;
            lr.sharedMaterial = mat;
            return lr;
        }

        private void LateUpdate()
        {
            if (physics == null) return;

            Vector3 appWind = physics.ApparentWind;
            float speed = appWind.magnitude;
            Vector3 windDir = speed > 0.2f ? appWind / speed : -transform.forward;

            // Flutter increases with wind speed and when sails are luffing
            float amp = flutterAmplitude * Mathf.Clamp(speed / 6f, 0.3f, 2.0f) * (physics.IsLuffing ? 1.8f : 1.0f);

            UpdateRibbon(_portRibbon, _portAnchorLocal, windDir, speed, amp, 0f);
            UpdateRibbon(_stbdRibbon, _stbdAnchorLocal, windDir, speed, amp, 1.7f);
            UpdateRibbon(_mastheadRibbon, _mastAnchorLocal, windDir, speed, amp * 1.2f, 3.1f);
        }

        private void UpdateRibbon(LineRenderer lr, Vector3 localAnchor, Vector3 windDir, float windSpeed, float amp, float phaseOffset)
        {
            if (lr == null) return;
            Vector3 start = transform.TransformPoint(localAnchor);
            Vector3 side = Vector3.Cross(Vector3.up, windDir).normalized;

            // Slight droop when wind is very light
            float droop = Mathf.Clamp01(1f - windSpeed / 4f) * 0.28f;

            for (int i = 0; i < segments; i++)
            {
                float t = i / (float)(segments - 1);
                float wave = Mathf.Sin(Time.time * flutterSpeed - t * 4.5f + phaseOffset) * amp * t;
                Vector3 pos = start
                    + windDir * (ribbonLength * t)
                    + side * wave
                    + Vector3.down * (droop * t * t);
                lr.SetPosition(i, pos);
            }
        }
    }
}
