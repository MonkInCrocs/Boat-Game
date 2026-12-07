using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using BoatGame.Boat;
using BoatGame.Environment;

namespace BoatGame.UI
{
    /// <summary>
    /// Builds and updates the right-side Sailing HUD:
    /// - Rotating Compass Rose with N/E/S/W & Heading readout
    /// - True Wind & Apparent Wind direction arrows + Wind Speed (knots)
    /// - Boat Speed, Current Speed, Mainsheet Trim bar, Rudder Angle bar, and Boundary warning
    /// </summary>
    public class SailingHUD : MonoBehaviour
    {
        public SailboatPhysics sailboat;

        private RectTransform _compassRose;
        private RectTransform _trueWindArrow;
        private RectTransform _appWindArrow;

        private Text _headingText;
        private Text _windSpeedText;
        private Text _boatSpeedText;
        private Text _currentText;
        private Text _sheetText;
        private Text _rudderText;
        private Text _statusBanner;

        private RectTransform _sheetFill;
        private RectTransform _rudderMarker;

        // Left-side Minimap
        private RectTransform _mapArea;
        private RectTransform _mapBoatIcon;
        private readonly List<Image> _mapMarkDots = new List<Image>();
        private readonly List<RectTransform> _mapLegLines = new List<RectTransform>();
        private Text _courseTitleText;
        private Text _courseTargetText;
        private Text _courseTimerText;
        private bool _minimapMarksBuilt;
        private const float MapSizePx = 196f;
        private const float MapWorldRadius = 1000f;

        // Top-center Health & Score
        private BoatHealthAndScore _healthScore;
        private RectTransform _healthFill;
        private Image _healthFillImg;
        private Text _healthText;
        private Text _scoreText;
        private Text _eventToastText;

        private Font _uiFont;

        private void Start()
        {
            if (sailboat == null)
                sailboat = FindFirstObjectByType<SailboatPhysics>();
            if (sailboat != null)
                _healthScore = sailboat.GetComponent<BoatHealthAndScore>();

            _uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_uiFont == null)
                _uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

            BuildHUD();
        }

        private void Update()
        {
            if (sailboat == null) return;

            float heading = sailboat.HeadingDeg;

            // Rotate compass rose opposite to heading so North points to world North relative to boat bow
            if (_compassRose != null)
                _compassRose.localRotation = Quaternion.Euler(0f, 0f, heading);

            // True Wind arrow (shows where wind is coming FROM relative to boat bow)
            float trueWindFrom = WindSystem.VectorToWindFromDegrees(sailboat.TrueWind);
            if (_trueWindArrow != null)
                _trueWindArrow.localRotation = Quaternion.Euler(0f, 0f, heading - trueWindFrom);

            float appWindFrom = WindSystem.VectorToWindFromDegrees(sailboat.ApparentWind);
            if (_appWindArrow != null)
                _appWindArrow.localRotation = Quaternion.Euler(0f, 0f, heading - appWindFrom);

            float trueKnots = sailboat.TrueWind.magnitude * WindSystem.MsToKnots;
            float currentKnots = sailboat.CurrentVelocity.magnitude * WindSystem.MsToKnots;
            float currentDir = WindSystem.VectorToWindFromDegrees(-sailboat.CurrentVelocity);

            if (_headingText != null) _headingText.text = $"HDG {heading:000}°";
            if (_windSpeedText != null) _windSpeedText.text = $"WIND  {trueKnots:F1} kn  ({trueWindFrom:000}°)";
            if (_boatSpeedText != null) _boatSpeedText.text = $"SPEED {sailboat.BoatSpeedKnots:F1} kn  (STW {sailboat.WaterSpeedKnots:F1})";
            if (_currentText != null) _currentText.text = $"TIDE  {currentKnots:F1} kn  → {currentDir:000}°";

            if (_sheetText != null)
            {
                int pct = Mathf.RoundToInt(sailboat.Throttle * 100f);
                _sheetText.text = pct >= 0 ? $"THROTTLE  {pct}%" : $"REVERSE  {Mathf.Abs(pct)}%";
            }
            if (_sheetFill != null) _sheetFill.anchorMax = new Vector2(Mathf.Clamp01(sailboat.Throttle), 1f);

            float rud = sailboat.RudderAngle;
            string rudSide = rud < -1f ? "L" : (rud > 1f ? "R" : "C");
            if (_rudderText != null) _rudderText.text = $"RUDDER  {rudSide} {Mathf.Abs(rud):F0}°";
            if (_rudderMarker != null)
            {
                float norm = Mathf.InverseLerp(-sailboat.maxRudderAngle, sailboat.maxRudderAngle, rud);
                _rudderMarker.anchorMin = new Vector2(norm, 0f);
                _rudderMarker.anchorMax = new Vector2(norm, 1f);
            }

            if (_statusBanner != null)
            {
                if (sailboat.IsNearBoundary)
                {
                    _statusBanner.text = "APPROACHING SEA BOUNDARY";
                    _statusBanner.color = new Color(1f, 0.38f, 0.28f, 1f);
                }
                else if (sailboat.IsLuffing)
                {
                    _statusBanner.text = "SAILS LUFFING (NO-GO ZONE)";
                    _statusBanner.color = new Color(1f, 0.82f, 0.35f, 1f);
                }
                else
                {
                    var cam = Camera.main != null ? Camera.main.GetComponent<SailboatCamera>() : null;
                    string camLabel = cam != null ? cam.ModeLabel : "Chase";
                    _statusBanner.text = $"HEEL {Mathf.Abs(sailboat.HeelAngleDeg):F0}°  |  CAM: {camLabel} (C)";
                    _statusBanner.color = new Color(0.75f, 0.88f, 0.96f, 0.9f);
                }
            }

            UpdateMinimap();
            UpdateHealthAndScore();
        }

        private void UpdateHealthAndScore()
        {
            if (_healthScore == null) return;

            float normHp = Mathf.Clamp01(_healthScore.CurrentHealth / Mathf.Max(1f, _healthScore.maxHealth));
            if (_healthFill != null) _healthFill.anchorMax = new Vector2(normHp, 1f);
            if (_healthFillImg != null)
            {
                _healthFillImg.color = normHp > 0.5f
                    ? new Color(0.25f, 0.9f, 0.45f, 0.95f)
                    : (normHp > 0.25f ? new Color(1f, 0.78f, 0.2f, 0.95f) : new Color(1f, 0.28f, 0.22f, 0.95f));
            }
            if (_healthText != null) _healthText.text = $"HULL  {Mathf.CeilToInt(_healthScore.CurrentHealth)} / {Mathf.RoundToInt(_healthScore.maxHealth)}";
            if (_scoreText != null) _scoreText.text = $"SCORE  {_healthScore.Score:N0}";

            if (_eventToastText != null)
            {
                float age = Time.time - _healthScore.LastEventTime;
                if (age < 2.6f && !string.IsNullOrEmpty(_healthScore.LastEventMessage))
                {
                    float alpha = _healthScore.IsWrecked ? 1f : Mathf.Clamp01(1f - (age - 1.6f));
                    Color c = _healthScore.LastEventColor;
                    c.a = alpha;
                    _eventToastText.text = _healthScore.LastEventMessage;
                    _eventToastText.color = c;
                }
                else
                {
                    _eventToastText.text = string.Empty;
                }
            }
        }

        private void UpdateMinimap()
        {
            if (_mapArea == null) return;

            var course = SailingCourseManager.Instance;
            if (course != null && !_minimapMarksBuilt && course.marks.Count > 0)
            {
                BuildMinimapMarks(course);
                _minimapMarksBuilt = true;
            }

            // Update boat dot & heading on minimap
            if (_mapBoatIcon != null)
            {
                _mapBoatIcon.anchoredPosition = WorldToMapPos(sailboat.transform.position);
                _mapBoatIcon.localRotation = Quaternion.Euler(0f, 0f, -sailboat.HeadingDeg);
            }

            if (course != null && course.marks.Count > 0)
            {
                for (int i = 0; i < _mapMarkDots.Count && i < course.marks.Count; i++)
                {
                    var img = _mapMarkDots[i];
                    if (course.CourseCompleted || i < course.CurrentMarkIndex)
                    {
                        img.color = new Color(0.25f, 0.9f, 0.45f, 0.95f);
                        img.rectTransform.sizeDelta = new Vector2(8, 8);
                    }
                    else if (i == course.CurrentMarkIndex)
                    {
                        float pulse = 10f + Mathf.Sin(Time.time * 5f) * 2f;
                        img.color = new Color(1f, 0.85f, 0.15f, 1f);
                        img.rectTransform.sizeDelta = new Vector2(pulse, pulse);
                    }
                    else
                    {
                        img.color = new Color(0.9f, 0.94f, 1f, 0.7f);
                        img.rectTransform.sizeDelta = new Vector2(7, 7);
                    }
                }

                int mins = Mathf.FloorToInt(course.ElapsedTime / 60f);
                float secs = course.ElapsedTime % 60f;
                if (_courseTimerText != null)
                    _courseTimerText.text = $"TIME  {mins:00}:{secs:00.0}";

                if (course.CourseCompleted)
                {
                    if (_courseTitleText != null) _courseTitleText.text = "COURSE COMPLETE!";
                    if (_courseTargetText != null) _courseTargetText.text = "Press R to Restart";
                }
                else
                {
                    var active = course.marks[course.CurrentMarkIndex];
                    float dist = course.GetDistanceToActiveMark();
                    float brg = course.GetBearingToActiveMark();
                    if (_courseTitleText != null)
                        _courseTitleText.text = $"MARK {course.CurrentMarkIndex + 1} / {course.marks.Count}  ({active.label})";
                    if (_courseTargetText != null)
                        _courseTargetText.text = $"DIST {dist:F0} m  •  BRG {brg:000}°";
                }
            }
        }

        private void BuildMinimapMarks(SailingCourseManager course)
        {
            var dotSprite = CreateDiscSprite(32);

            // Route legs
            for (int i = 0; i < course.marks.Count - 1; i++)
            {
                Vector2 a = WorldToMapPos(course.marks[i].position);
                Vector2 b = WorldToMapPos(course.marks[i + 1].position);
                var leg = CreateRect($"Leg_{i}", _mapArea, new Vector2(Vector2.Distance(a, b), 2f));
                leg.anchoredPosition = (a + b) * 0.5f;
                float angle = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
                leg.localRotation = Quaternion.Euler(0f, 0f, angle);
                leg.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.25f);
                _mapLegLines.Add(leg);
            }

            // Mark dots
            for (int i = 0; i < course.marks.Count; i++)
            {
                var dot = CreateRect($"MarkDot_{i}", _mapArea, new Vector2(8, 8));
                dot.anchoredPosition = WorldToMapPos(course.marks[i].position);
                var img = dot.gameObject.AddComponent<Image>();
                img.sprite = dotSprite;
                _mapMarkDots.Add(img);
            }

            // Keep boat icon on top
            if (_mapBoatIcon != null) _mapBoatIcon.SetAsLastSibling();
        }

        private static Vector2 WorldToMapPos(Vector3 worldPos)
        {
            float scale = (MapSizePx * 0.46f) / MapWorldRadius;
            return new Vector2(
                Mathf.Clamp(worldPos.x * scale, -MapSizePx * 0.47f, MapSizePx * 0.47f),
                Mathf.Clamp(worldPos.z * scale, -MapSizePx * 0.47f, MapSizePx * 0.47f)
            );
        }

        private void BuildHUD()
        {
            var canvasObj = new GameObject("SailingHUD_Canvas");
            canvasObj.transform.SetParent(transform, false);
            var canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            var scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObj.AddComponent<GraphicRaycaster>();

            // Right-side panel
            var panel = CreateRect("RightCompassPanel", canvasObj.transform, new Vector2(260, 440));
            panel.anchorMin = new Vector2(1f, 0.5f);
            panel.anchorMax = new Vector2(1f, 0.5f);
            panel.pivot = new Vector2(1f, 0.5f);
            panel.anchoredPosition = new Vector2(-24f, 0f);

            var bg = panel.gameObject.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.09f, 0.14f, 0.78f);

            // Compass container
            var compassBox = CreateRect("CompassBox", panel, new Vector2(190, 190));
            compassBox.anchorMin = new Vector2(0.5f, 1f);
            compassBox.anchorMax = new Vector2(0.5f, 1f);
            compassBox.pivot = new Vector2(0.5f, 1f);
            compassBox.anchoredPosition = new Vector2(0f, -18f);

            // Outer ring
            var ringImg = compassBox.gameObject.AddComponent<Image>();
            ringImg.sprite = CreateRingSprite(128, 5);
            ringImg.color = new Color(0.55f, 0.75f, 0.92f, 0.9f);

            // Rotating rose with N/E/S/W labels
            _compassRose = CreateRect("CompassRose", compassBox, new Vector2(180, 180));
            AddCardinal(_compassRose, "N", new Vector2(0, 72), new Color(1f, 0.4f, 0.35f));
            AddCardinal(_compassRose, "E", new Vector2(72, 0), Color.white);
            AddCardinal(_compassRose, "S", new Vector2(0, -72), Color.white);
            AddCardinal(_compassRose, "W", new Vector2(-72, 0), Color.white);

            // Apparent wind pointer (amber, smaller)
            _appWindArrow = CreateRect("ApparentWindArrow", compassBox, new Vector2(18, 170));
            var appTip = CreateRect("Tip", _appWindArrow, new Vector2(10, 22));
            appTip.anchoredPosition = new Vector2(0, 74);
            appTip.gameObject.AddComponent<Image>().color = new Color(1f, 0.75f, 0.25f, 0.9f);

            // True wind pointer (cyan, prominent)
            _trueWindArrow = CreateRect("TrueWindArrow", compassBox, new Vector2(22, 184));
            var trueTip = CreateRect("Tip", _trueWindArrow, new Vector2(12, 32));
            trueTip.anchoredPosition = new Vector2(0, 76);
            trueTip.gameObject.AddComponent<Image>().color = new Color(0.2f, 0.9f, 1f, 1f);

            // Fixed bow lubber tick at top
            var lubber = CreateRect("LubberLine", compassBox, new Vector2(4, 16));
            lubber.anchoredPosition = new Vector2(0, 92);
            lubber.gameObject.AddComponent<Image>().color = Color.white;

            _headingText = CreateLabel("HeadingText", compassBox, new Vector2(0, 0), 18, TextAnchor.MiddleCenter, Color.white);

            // Telemetry & Bars below compass
            _windSpeedText = CreateLabel("WindSpeedText", panel, new Vector2(0, -225), 16, TextAnchor.MiddleCenter, new Color(0.35f, 0.92f, 1f));
            _boatSpeedText = CreateLabel("BoatSpeedText", panel, new Vector2(0, -252), 15, TextAnchor.MiddleCenter, Color.white);
            _currentText = CreateLabel("CurrentText", panel, new Vector2(0, -278), 14, TextAnchor.MiddleCenter, new Color(0.65f, 0.85f, 0.95f));

            // Mainsheet bar
            _sheetText = CreateLabel("SheetText", panel, new Vector2(0, -314), 13, TextAnchor.MiddleCenter, Color.white);
            var sheetBg = CreateRect("SheetBarBg", panel, new Vector2(200, 12));
            sheetBg.anchorMin = new Vector2(0.5f, 1f);
            sheetBg.anchorMax = new Vector2(0.5f, 1f);
            sheetBg.anchoredPosition = new Vector2(0, -334);
            sheetBg.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, 0.16f);

            _sheetFill = CreateRect("SheetFill", sheetBg, Vector2.zero);
            _sheetFill.anchorMin = Vector2.zero;
            _sheetFill.anchorMax = new Vector2(0.25f, 1f);
            _sheetFill.offsetMin = Vector2.zero;
            _sheetFill.offsetMax = Vector2.zero;
            _sheetFill.gameObject.AddComponent<Image>().color = new Color(0.28f, 0.82f, 0.96f, 0.95f);

            // Rudder bar
            _rudderText = CreateLabel("RudderText", panel, new Vector2(0, -362), 13, TextAnchor.MiddleCenter, Color.white);
            var rudBg = CreateRect("RudderBarBg", panel, new Vector2(200, 12));
            rudBg.anchorMin = new Vector2(0.5f, 1f);
            rudBg.anchorMax = new Vector2(0.5f, 1f);
            rudBg.anchoredPosition = new Vector2(0, -382);
            rudBg.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, 0.16f);

            _rudderMarker = CreateRect("RudderMarker", rudBg, new Vector2(10, 16));
            _rudderMarker.anchorMin = new Vector2(0.5f, 0f);
            _rudderMarker.anchorMax = new Vector2(0.5f, 1f);
            _rudderMarker.sizeDelta = new Vector2(10, 4);
            _rudderMarker.gameObject.AddComponent<Image>().color = new Color(1f, 0.78f, 0.25f, 1f);

            _statusBanner = CreateLabel("StatusBanner", panel, new Vector2(0, -415), 12, TextAnchor.MiddleCenter, Color.white);

            BuildLeftMinimap(canvasObj.transform);
            BuildTopHealthScore(canvasObj.transform);
        }

        private void BuildTopHealthScore(Transform canvasTransform)
        {
            var topPanel = CreateRect("TopHealthScorePanel", canvasTransform, new Vector2(400, 68));
            topPanel.anchorMin = new Vector2(0.5f, 1f);
            topPanel.anchorMax = new Vector2(0.5f, 1f);
            topPanel.pivot = new Vector2(0.5f, 1f);
            topPanel.anchoredPosition = new Vector2(0f, -16f);
            topPanel.gameObject.AddComponent<Image>().color = new Color(0.05f, 0.09f, 0.14f, 0.78f);

            _healthText = CreateLabel("HealthText", topPanel, new Vector2(-88, -18), 14, TextAnchor.MiddleLeft, Color.white);
            _healthText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            _healthText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _healthText.rectTransform.sizeDelta = new Vector2(180, 24);

            _scoreText = CreateLabel("ScoreText", topPanel, new Vector2(92, -18), 16, TextAnchor.MiddleRight, new Color(1f, 0.88f, 0.25f));
            _scoreText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            _scoreText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _scoreText.rectTransform.sizeDelta = new Vector2(180, 24);
            _scoreText.fontStyle = FontStyle.Bold;

            var hpBg = CreateRect("HealthBarBg", topPanel, new Vector2(360, 14));
            hpBg.anchorMin = new Vector2(0.5f, 1f);
            hpBg.anchorMax = new Vector2(0.5f, 1f);
            hpBg.anchoredPosition = new Vector2(0f, -44f);
            hpBg.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, 0.16f);

            _healthFill = CreateRect("HealthFill", hpBg, Vector2.zero);
            _healthFill.anchorMin = Vector2.zero;
            _healthFill.anchorMax = Vector2.one;
            _healthFill.offsetMin = Vector2.zero;
            _healthFill.offsetMax = Vector2.zero;
            _healthFillImg = _healthFill.gameObject.AddComponent<Image>();
            _healthFillImg.color = new Color(0.25f, 0.9f, 0.45f, 0.95f);

            _eventToastText = CreateLabel("EventToast", canvasTransform, new Vector2(0f, -104f), 20, TextAnchor.MiddleCenter, Color.white);
            _eventToastText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            _eventToastText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _eventToastText.rectTransform.sizeDelta = new Vector2(620, 34);
            _eventToastText.fontStyle = FontStyle.Bold;
        }

        private void BuildLeftMinimap(Transform canvasTransform)
        {
            var mapPanel = CreateRect("LeftMapPanel", canvasTransform, new Vector2(232, 310));
            mapPanel.anchorMin = new Vector2(0f, 0.5f);
            mapPanel.anchorMax = new Vector2(0f, 0.5f);
            mapPanel.pivot = new Vector2(0f, 0.5f);
            mapPanel.anchoredPosition = new Vector2(24f, 0f);
            mapPanel.gameObject.AddComponent<Image>().color = new Color(0.05f, 0.09f, 0.14f, 0.78f);

            var title = CreateLabel("MapHeader", mapPanel, new Vector2(0, -18), 14, TextAnchor.MiddleCenter, new Color(0.75f, 0.9f, 1f));
            title.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            title.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            title.fontStyle = FontStyle.Bold;
            title.text = "COURSE MAP";

            _mapArea = CreateRect("MapArea", mapPanel, new Vector2(MapSizePx, MapSizePx));
            _mapArea.anchorMin = new Vector2(0.5f, 1f);
            _mapArea.anchorMax = new Vector2(0.5f, 1f);
            _mapArea.pivot = new Vector2(0.5f, 1f);
            _mapArea.anchoredPosition = new Vector2(0f, -34f);
            _mapArea.gameObject.AddComponent<Image>().color = new Color(0.03f, 0.14f, 0.22f, 0.9f);

            // Arena boundary circle inside map
            var boundaryRing = CreateRect("BoundaryRing", _mapArea, new Vector2(MapSizePx * 0.90f, MapSizePx * 0.90f));
            var ringImg = boundaryRing.gameObject.AddComponent<Image>();
            ringImg.sprite = CreateRingSprite(128, 3);
            ringImg.color = new Color(0.95f, 0.35f, 0.22f, 0.6f);

            // Boat arrow icon
            _mapBoatIcon = CreateRect("MapBoatIcon", _mapArea, new Vector2(12, 16));
            var boatImg = _mapBoatIcon.gameObject.AddComponent<Image>();
            boatImg.sprite = CreateTriangleSprite(32);
            boatImg.color = new Color(0.25f, 0.95f, 1f, 1f);

            _courseTitleText = CreateLabel("CourseTitle", mapPanel, new Vector2(0, -245), 14, TextAnchor.MiddleCenter, new Color(1f, 0.86f, 0.25f));
            _courseTargetText = CreateLabel("CourseTarget", mapPanel, new Vector2(0, -268), 13, TextAnchor.MiddleCenter, Color.white);
            _courseTimerText = CreateLabel("CourseTimer", mapPanel, new Vector2(0, -290), 13, TextAnchor.MiddleCenter, new Color(0.65f, 0.88f, 0.98f));
        }

        private static RectTransform CreateRect(string name, Transform parent, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = size;
            return rt;
        }

        private void AddCardinal(RectTransform parent, string label, Vector2 pos, Color col)
        {
            var txt = CreateLabel("Card_" + label, parent, pos, 16, TextAnchor.MiddleCenter, col);
            var rt = txt.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            txt.fontStyle = FontStyle.Bold;
            txt.text = label;
        }

        private Text CreateLabel(string name, Transform parent, Vector2 anchoredPos, int fontSize, TextAnchor align, Color color)
        {
            var rt = CreateRect(name, parent, new Vector2(240, 26));
            if (parent.name == "RightCompassPanel" || parent.name == "LeftMapPanel")
            {
                rt.anchorMin = new Vector2(0.5f, 1f);
                rt.anchorMax = new Vector2(0.5f, 1f);
            }
            rt.anchoredPosition = anchoredPos;

            var txt = rt.gameObject.AddComponent<Text>();
            txt.font = _uiFont;
            txt.fontSize = fontSize;
            txt.alignment = align;
            txt.color = color;
            return txt;
        }

        private static Sprite CreateRingSprite(int size, int thickness)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float center = size * 0.5f;
            float outerR = center - 2f;
            float innerR = outerR - thickness;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                    bool inRing = d <= outerR && d >= innerR;
                    tex.SetPixel(x, y, inRing ? Color.white : Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateDiscSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = size * 0.5f;
            float r = c - 1f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    tex.SetPixel(x, y, Vector2.Distance(new Vector2(x, y), new Vector2(c, c)) <= r ? Color.white : Color.clear);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateTriangleSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                float ny = y / (float)(size - 1); // 0 bottom, 1 top
                float halfW = (1f - ny) * (size * 0.42f);
                float cx = size * 0.5f;
                for (int x = 0; x < size; x++)
                {
                    bool inside = Mathf.Abs(x - cx) <= halfW && y >= 2;
                    tex.SetPixel(x, y, inside ? Color.white : Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }
    }
}
