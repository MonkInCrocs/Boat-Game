using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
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

        [Header("Modern UI Assets")]
        public Font uiFontRegular;
        public Font uiFontBold;
        public Material frostedGlassMaterial;
        public Sprite[] boatCardSprites;

        private Sprite _roundedRectSprite;
        private Sprite _roundedPillSprite;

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

        // Start Selection Dialogues & Pause
        private GameObject _boatDialog;
        private GameObject _courseDialog;
        private GameObject _pauseDialog;
        private GameObject _pauseHudButton;
        private bool _isPaused;

        // Capsize Red Flash & Dialogue
        private Image _capsizeFlashImg;
        private GameObject _capsizeDialog;
        private Text _capsizeDialogTitle;
        private Text _capsizeDialogBody;

        private Font _uiFont;

        private void Start()
        {
            if (sailboat == null)
                sailboat = FindFirstObjectByType<SailboatPhysics>();
            if (sailboat != null)
                _healthScore = sailboat.GetComponent<BoatHealthAndScore>();

            if (_uiFont == null)
                _uiFont = uiFontRegular != null ? uiFontRegular : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_uiFont == null)
                _uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            if (uiFontBold == null)
                uiFontBold = _uiFont;

            _roundedRectSprite = CreateRoundedRectSprite(64, 16, 2f);
            _roundedPillSprite = CreateRoundedRectSprite(32, 10, 1.5f);

            BuildHUD();
        }

        private void Update()
        {
            var course = SailingCourseManager.Instance;
            bool inGameplay = course != null && course.BoatSelected && course.CourseSelected;

            if (_pauseHudButton != null && _pauseHudButton.activeSelf != inGameplay)
                _pauseHudButton.SetActive(inGameplay);

            if (inGameplay && Keyboard.current != null &&
                (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.pKey.wasPressedThisFrame))
            {
                SetPaused(!_isPaused);
            }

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

            // Capsize Red Flash & Dialogue
            bool capsized = _healthScore.IsCapsized;
            bool wrecked = _healthScore.IsWrecked;

            if (_capsizeFlashImg != null)
            {
                if (wrecked)
                {
                    _capsizeFlashImg.color = new Color(0.85f, 0.06f, 0.06f, 0.42f);
                }
                else if (capsized)
                {
                    float pulse = 0.16f + 0.24f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7f));
                    _capsizeFlashImg.color = new Color(0.90f, 0.08f, 0.08f, pulse);
                }
                else
                {
                    _capsizeFlashImg.color = new Color(0.90f, 0.08f, 0.08f, 0f);
                }
            }

            if (_capsizeDialog != null)
            {
                bool showDialog = capsized || wrecked;
                if (_capsizeDialog.activeSelf != showDialog)
                    _capsizeDialog.SetActive(showDialog);

                if (showDialog)
                {
                    if (_capsizeDialogTitle != null)
                        _capsizeDialogTitle.text = wrecked ? "BOAT WRECKED!" : "BOAT HAS CAPSIZED!";
                    if (_capsizeDialogBody != null)
                        _capsizeDialogBody.text = wrecked
                            ? "Hull health reached 0 after capsizing.\nClick Restart or press R to try again."
                            : $"Hull Health: {Mathf.CeilToInt(_healthScore.CurrentHealth)} / {Mathf.RoundToInt(_healthScore.maxHealth)}\nLosing health and points while capsized!";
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
            foreach (var d in _mapMarkDots) if (d != null) Destroy(d.gameObject);
            foreach (var l in _mapLegLines) if (l != null) Destroy(l.gameObject);
            _mapMarkDots.Clear();
            _mapLegLines.Clear();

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
            var panel = CreateRect("RightCompassPanel", canvasObj.transform, new Vector2(268, 444));
            panel.anchorMin = new Vector2(1f, 0.5f);
            panel.anchorMax = new Vector2(1f, 0.5f);
            panel.pivot = new Vector2(1f, 0.5f);
            panel.anchoredPosition = new Vector2(-24f, 0f);

            var bg = panel.gameObject.AddComponent<Image>();
            ApplyFrostedGlass(bg, new Color(0.08f, 0.14f, 0.22f, 0.72f));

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
            BuildCapsizeOverlay(canvasObj.transform);
            BuildPauseMenu(canvasObj.transform);
            BuildCourseSelectDialog(canvasObj.transform);
            BuildBoatSelectDialog(canvasObj.transform);
        }

        private void BuildPauseMenu(Transform canvasTransform)
        {
            // Top-right Pause button during gameplay
            var hudBtnRt = CreateRect("PauseHudButton", canvasTransform, new Vector2(118, 36));
            hudBtnRt.anchorMin = new Vector2(1f, 1f);
            hudBtnRt.anchorMax = new Vector2(1f, 1f);
            hudBtnRt.pivot = new Vector2(1f, 1f);
            hudBtnRt.anchoredPosition = new Vector2(-24f, -16f);
            ApplyFrostedGlass(hudBtnRt.gameObject.AddComponent<Image>(), new Color(0.10f, 0.18f, 0.28f, 0.78f));
            var hudBtn = hudBtnRt.gameObject.AddComponent<Button>();
            hudBtn.onClick.AddListener(() => SetPaused(!_isPaused));
            var hudBtnTxt = CreateLabel("Label", hudBtnRt, Vector2.zero, 13, TextAnchor.MiddleCenter, Color.white);
            hudBtnTxt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            hudBtnTxt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            hudBtnTxt.rectTransform.sizeDelta = new Vector2(100, 26);
            hudBtnTxt.fontStyle = FontStyle.Bold;
            hudBtnTxt.text = "PAUSE (Esc)";
            _pauseHudButton = hudBtnRt.gameObject;
            _pauseHudButton.SetActive(false);

            // Pause modal dialog
            _pauseDialog = new GameObject("PauseDialog", typeof(RectTransform));
            _pauseDialog.transform.SetParent(canvasTransform, false);
            var backdropRt = _pauseDialog.GetComponent<RectTransform>();
            backdropRt.anchorMin = Vector2.zero;
            backdropRt.anchorMax = Vector2.one;
            backdropRt.offsetMin = Vector2.zero;
            backdropRt.offsetMax = Vector2.zero;
            _pauseDialog.AddComponent<Image>().color = new Color(0.02f, 0.05f, 0.09f, 0.72f);

            var card = CreateRect("PauseCard", _pauseDialog.transform, new Vector2(390, 290));
            ApplyFrostedGlass(card.gameObject.AddComponent<Image>(), new Color(0.08f, 0.14f, 0.22f, 0.80f));

            var title = CreateLabel("PauseTitle", card, new Vector2(0, -30), 22, TextAnchor.MiddleCenter, new Color(1f, 0.88f, 0.25f));
            title.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            title.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            title.rectTransform.sizeDelta = new Vector2(340, 32);
            title.fontStyle = FontStyle.Bold;
            title.text = "GAME PAUSED";

            CreatePauseButton(card, "ResumeBtn", "Resume (Esc)", -92f, new Color(0.18f, 0.52f, 0.34f, 1f), () => SetPaused(false));
            CreatePauseButton(card, "RestartBtn", "Restart Course", -152f, new Color(0.16f, 0.32f, 0.52f, 1f), () =>
            {
                SetPaused(false);
                if (_healthScore != null) _healthScore.ResetBoatAndStats();
            });
            CreatePauseButton(card, "MainMenuBtn", "Exit to Boat Menu", -212f, new Color(0.65f, 0.20f, 0.20f, 1f), ExitToMainMenu);

            _pauseDialog.SetActive(false);
        }

        private void CreatePauseButton(RectTransform parent, string name, string label, float yPos, Color bgColor, UnityEngine.Events.UnityAction onClick)
        {
            var btnRt = CreateRect(name, parent, new Vector2(290, 44));
            btnRt.anchorMin = new Vector2(0.5f, 1f);
            btnRt.anchorMax = new Vector2(0.5f, 1f);
            btnRt.anchoredPosition = new Vector2(0f, yPos);
            ApplyRoundedButton(btnRt.gameObject.AddComponent<Image>(), bgColor);
            var btn = btnRt.gameObject.AddComponent<Button>();
            btn.onClick.AddListener(onClick);

            var txt = CreateLabel("Label", btnRt, Vector2.zero, 15, TextAnchor.MiddleCenter, Color.white);
            txt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            txt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            txt.rectTransform.sizeDelta = new Vector2(260, 30);
            txt.fontStyle = FontStyle.Bold;
            txt.text = label;
        }

        public void SetPaused(bool paused)
        {
            _isPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
            if (_pauseDialog != null)
                _pauseDialog.SetActive(paused);
        }

        public void ExitToMainMenu()
        {
            _isPaused = false;
            if (_pauseDialog != null) _pauseDialog.SetActive(false);
            if (_capsizeDialog != null) _capsizeDialog.SetActive(false);
            if (_capsizeFlashImg != null) _capsizeFlashImg.color = new Color(0.9f, 0.08f, 0.08f, 0f);
            if (_courseDialog != null) _courseDialog.SetActive(false);
            if (_boatDialog != null) _boatDialog.SetActive(true);

            if (_healthScore != null)
                _healthScore.ResetBoatAndStats();

            if (SailingCourseManager.Instance != null)
                SailingCourseManager.Instance.ReturnToMainMenu();

            _minimapMarksBuilt = false;
        }

        private void BuildBoatSelectDialog(Transform canvasTransform)
        {
            _boatDialog = new GameObject("BoatSelectDialog", typeof(RectTransform));
            _boatDialog.transform.SetParent(canvasTransform, false);
            var backdropRt = _boatDialog.GetComponent<RectTransform>();
            backdropRt.anchorMin = Vector2.zero;
            backdropRt.anchorMax = Vector2.one;
            backdropRt.offsetMin = Vector2.zero;
            backdropRt.offsetMax = Vector2.zero;
            _boatDialog.AddComponent<Image>().color = new Color(0.03f, 0.06f, 0.11f, 0.80f);

            var title = CreateLabel("BoatTitle", _boatDialog.transform, new Vector2(0, 272), 30, TextAnchor.MiddleCenter, new Color(1f, 0.88f, 0.25f));
            title.font = uiFontBold != null ? uiFontBold : _uiFont;
            title.rectTransform.sizeDelta = new Vector2(720, 44);
            title.fontStyle = FontStyle.Bold;
            title.text = "CHOOSE YOUR VESSEL";

            var sub = CreateLabel("BoatSub", _boatDialog.transform, new Vector2(0, 238), 14, TextAnchor.MiddleCenter, new Color(0.80f, 0.90f, 0.98f));
            sub.rectTransform.sizeDelta = new Vector2(720, 24);
            sub.text = "Step 1 of 2 — Select a boat class to race";

            string[] boatNames = { "J/24", "470", "CLASS40" };
            string[] boatSubs = { "KEELBOAT • 7.4m • 1400kg", "OLYMPIC DINGHY • 4.7m • 380kg", "OFFSHORE RACER • 12.2m • 4500kg" };
            Color[] accentColors =
            {
                new Color(1.00f, 0.76f, 0.12f, 1f), // Hi-Fi Gold/Amber
                new Color(0.18f, 0.78f, 0.98f, 1f), // Electric Cyan
                new Color(0.96f, 0.32f, 0.26f, 1f)  // Racing Coral
            };

            Sprite slantedMask = CreateSlantedCardSprite(512, 840, 128);

            for (int i = 0; i < boatNames.Length; i++)
            {
                int idx = i;
                float xPos = (i - 1) * 305f;

                // Outer shadow/outline frame
                var cardRoot = CreateRect($"BoatBtn_{i}", _boatDialog.transform, new Vector2(280, 452));
                cardRoot.anchoredPosition = new Vector2(xPos, -24f);

                var shadowImg = cardRoot.gameObject.AddComponent<Image>();
                shadowImg.sprite = slantedMask;
                shadowImg.color = new Color(0.04f, 0.06f, 0.09f, 0.98f);

                // Inner clipped card
                var innerRt = CreateRect("CardInner", cardRoot, new Vector2(266, 438));
                var innerImg = innerRt.gameObject.AddComponent<Image>();
                innerImg.sprite = slantedMask;
                innerImg.color = accentColors[i];
                var mask = innerRt.gameObject.AddComponent<Mask>();
                mask.showMaskGraphic = true;

                // Cover render image (bow-POV tacking)
                if (boatCardSprites != null && i < boatCardSprites.Length && boatCardSprites[i] != null)
                {
                    var coverRt = CreateRect("CoverRender", innerRt, new Vector2(300, 450));
                    var coverImg = coverRt.gameObject.AddComponent<Image>();
                    coverImg.sprite = boatCardSprites[i];
                    coverImg.preserveAspect = true;
                    coverImg.raycastTarget = false;
                }

                // Bottom dark angled label strip
                var footerRt = CreateRect("Footer", innerRt, new Vector2(270, 74));
                footerRt.anchorMin = new Vector2(0.5f, 0f);
                footerRt.anchorMax = new Vector2(0.5f, 0f);
                footerRt.pivot = new Vector2(0.5f, 0f);
                footerRt.anchoredPosition = new Vector2(0f, 0f);
                var footerImg = footerRt.gameObject.AddComponent<Image>();
                footerImg.color = new Color(0.05f, 0.08f, 0.13f, 0.88f);
                footerImg.raycastTarget = false;

                // Accent bar on footer top
                var barRt = CreateRect("AccentBar", footerRt, new Vector2(270, 5));
                barRt.anchorMin = new Vector2(0.5f, 1f);
                barRt.anchorMax = new Vector2(0.5f, 1f);
                barRt.pivot = new Vector2(0.5f, 1f);
                barRt.anchoredPosition = Vector2.zero;
                var barImg = barRt.gameObject.AddComponent<Image>();
                barImg.color = accentColors[i];
                barImg.raycastTarget = false;

                var nameTxt = CreateLabel("Title", footerRt, new Vector2(-12f, 14f), 22, TextAnchor.MiddleCenter, Color.white);
                nameTxt.font = uiFontBold != null ? uiFontBold : _uiFont;
                nameTxt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                nameTxt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                nameTxt.rectTransform.sizeDelta = new Vector2(230, 30);
                nameTxt.fontStyle = FontStyle.Bold;
                nameTxt.raycastTarget = false;
                nameTxt.text = boatNames[i];

                var descTxt = CreateLabel("Desc", footerRt, new Vector2(-16f, -13f), 11, TextAnchor.MiddleCenter, new Color(0.78f, 0.88f, 0.96f));
                descTxt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                descTxt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                descTxt.rectTransform.sizeDelta = new Vector2(230, 20);
                descTxt.raycastTarget = false;
                descTxt.text = boatSubs[i];

                var btn = cardRoot.gameObject.AddComponent<Button>();
                btn.targetGraphic = shadowImg;
                var colors = btn.colors;
                colors.normalColor = new Color(0.04f, 0.06f, 0.09f, 0.98f);
                colors.highlightedColor = accentColors[i];
                colors.pressedColor = Color.white;
                btn.colors = colors;
                btn.onClick.AddListener(() => OnBoatChosen(idx));
            }
        }

        private static Sprite CreateSlantedCardSprite(int width, int height, int skewPx)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            for (int y = 0; y < height; y++)
            {
                float ny = y / (float)(height - 1);
                float leftX = ny * skewPx;
                float rightX = (width - skewPx) + ny * skewPx;

                for (int x = 0; x < width; x++)
                {
                    float dLeft = x - leftX;
                    float dRight = rightX - x;
                    float dBottom = y;
                    float dTop = (height - 1) - y;
                    float edgeDist = Mathf.Min(Mathf.Min(dLeft, dRight), Mathf.Min(dBottom, dTop));
                    float alpha = Mathf.Clamp01(edgeDist + 0.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f));
        }

        private void OnBoatChosen(int boatIndex)
        {
            if (SailingCourseManager.Instance != null)
            {
                SailingCourseManager.Instance.SelectBoat(boatIndex);
                sailboat = SailingCourseManager.Instance.sailboat;
                if (sailboat != null)
                    _healthScore = sailboat.GetComponent<BoatHealthAndScore>();
            }
            if (_boatDialog != null)
                _boatDialog.SetActive(false);
            if (_courseDialog != null)
                _courseDialog.SetActive(true);
        }

        private void BuildCapsizeOverlay(Transform canvasTransform)
        {
            // Full-screen red flash overlay (non-blocking)
            var flashGo = new GameObject("CapsizeRedFlash", typeof(RectTransform));
            flashGo.transform.SetParent(canvasTransform, false);
            var flashRt = flashGo.GetComponent<RectTransform>();
            flashRt.anchorMin = Vector2.zero;
            flashRt.anchorMax = Vector2.one;
            flashRt.offsetMin = Vector2.zero;
            flashRt.offsetMax = Vector2.zero;
            _capsizeFlashImg = flashGo.AddComponent<Image>();
            _capsizeFlashImg.color = new Color(0.90f, 0.08f, 0.08f, 0f);
            _capsizeFlashImg.raycastTarget = false;

            // Capsize dialogue card
            _capsizeDialog = new GameObject("CapsizeDialog", typeof(RectTransform));
            _capsizeDialog.transform.SetParent(canvasTransform, false);
            var cardRt = _capsizeDialog.GetComponent<RectTransform>();
            cardRt.sizeDelta = new Vector2(450, 218);
            ApplyFrostedGlass(_capsizeDialog.AddComponent<Image>(), new Color(0.22f, 0.06f, 0.08f, 0.84f));

            _capsizeDialogTitle = CreateLabel("CapsizeTitle", cardRt, new Vector2(0, -32), 22, TextAnchor.MiddleCenter, new Color(1f, 0.35f, 0.30f));
            _capsizeDialogTitle.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            _capsizeDialogTitle.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _capsizeDialogTitle.rectTransform.sizeDelta = new Vector2(400, 32);
            _capsizeDialogTitle.fontStyle = FontStyle.Bold;
            _capsizeDialogTitle.text = "BOAT HAS CAPSIZED!";

            _capsizeDialogBody = CreateLabel("CapsizeBody", cardRt, new Vector2(0, -88), 14, TextAnchor.MiddleCenter, Color.white);
            _capsizeDialogBody.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            _capsizeDialogBody.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _capsizeDialogBody.rectTransform.sizeDelta = new Vector2(400, 56);

            var btnRt = CreateRect("RestartBtn", cardRt, new Vector2(228, 44));
            btnRt.anchorMin = new Vector2(0.5f, 1f);
            btnRt.anchorMax = new Vector2(0.5f, 1f);
            btnRt.anchoredPosition = new Vector2(0, -166);
            ApplyRoundedButton(btnRt.gameObject.AddComponent<Image>(), new Color(0.78f, 0.20f, 0.22f, 0.92f));
            var btn = btnRt.gameObject.AddComponent<Button>();
            btn.onClick.AddListener(() =>
            {
                if (_healthScore != null) _healthScore.ResetBoatAndStats();
            });

            var btnTxt = CreateLabel("BtnText", btnRt, Vector2.zero, 15, TextAnchor.MiddleCenter, Color.white);
            btnTxt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            btnTxt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            btnTxt.rectTransform.sizeDelta = new Vector2(200, 30);
            btnTxt.fontStyle = FontStyle.Bold;
            btnTxt.text = "Restart Course (R)";

            _capsizeDialog.SetActive(false);
        }

        private void BuildCourseSelectDialog(Transform canvasTransform)
        {
            // Ensure EventSystem exists for uGUI button clicks
            if (FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
            {
                var esObj = new GameObject("EventSystem");
                esObj.AddComponent<UnityEngine.EventSystems.EventSystem>();
                esObj.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            }

            _courseDialog = new GameObject("CourseSelectDialog", typeof(RectTransform));
            _courseDialog.transform.SetParent(canvasTransform, false);
            var backdropRt = _courseDialog.GetComponent<RectTransform>();
            backdropRt.anchorMin = Vector2.zero;
            backdropRt.anchorMax = Vector2.one;
            backdropRt.offsetMin = Vector2.zero;
            backdropRt.offsetMax = Vector2.zero;
            _courseDialog.AddComponent<Image>().color = new Color(0.02f, 0.05f, 0.09f, 0.78f);

            var card = CreateRect("DialogCard", _courseDialog.transform, new Vector2(960, 620));
            ApplyFrostedGlass(card.gameObject.AddComponent<Image>(), new Color(0.08f, 0.14f, 0.22f, 0.82f));

            var title = CreateLabel("DialogTitle", card, new Vector2(0, -30), 26, TextAnchor.MiddleCenter, new Color(1f, 0.88f, 0.25f));
            title.font = uiFontBold != null ? uiFontBold : _uiFont;
            title.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            title.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            title.rectTransform.sizeDelta = new Vector2(720, 36);
            title.fontStyle = FontStyle.Bold;
            title.text = "SELECT SAILING COURSE";

            var sub = CreateLabel("DialogSub", card, new Vector2(0, -58), 13, TextAnchor.MiddleCenter, new Color(0.75f, 0.88f, 0.96f));
            sub.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            sub.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            sub.rectTransform.sizeDelta = new Vector2(720, 22);
            sub.text = "Step 2 of 2 — Pick a route by its course map";

            Color[] courseAccents =
            {
                new Color(0.25f, 0.85f, 0.98f, 1f), // Harbor Triangle - Cyan
                new Color(1.00f, 0.78f, 0.20f, 1f), // Windward Sprint - Gold
                new Color(0.35f, 0.94f, 0.58f, 1f), // Archipelago Slalom - Emerald
                new Color(0.72f, 0.52f, 1.00f, 1f), // Outer Sea Marathon - Violet
                new Color(0.98f, 0.40f, 0.32f, 1f)  // Crosswind Gauntlet - Coral
            };

            Sprite discSprite = CreateDiscSprite(32);
            Sprite slantedTile = CreateSlantedCardSprite(420, 320, 64);
            var courses = SailingCourseManager.Courses;

            // 2-row slanted tile layout: Row 1 has 3 cards, Row 2 has 2 cards centered
            for (int i = 0; i < courses.Length; i++)
            {
                int idx = i;
                bool isRow1 = i < 3;
                float xPos = isRow1 ? (i - 1) * 300f : (i == 3 ? -150f : 150f);
                float yPos = isRow1 ? -198f : -440f;

                // Outer slanted outline/shadow frame
                var btnRt = CreateRect($"CourseBtn_{i}", card, new Vector2(284, 224));
                btnRt.anchorMin = new Vector2(0.5f, 1f);
                btnRt.anchorMax = new Vector2(0.5f, 1f);
                btnRt.anchoredPosition = new Vector2(xPos, yPos);

                var btnImg = btnRt.gameObject.AddComponent<Image>();
                btnImg.sprite = slantedTile;
                btnImg.color = new Color(0.04f, 0.06f, 0.09f, 0.98f);

                // Inner slanted clipped card
                var innerRt = CreateRect("CardInner", btnRt, new Vector2(272, 212));
                var innerImg = innerRt.gameObject.AddComponent<Image>();
                innerImg.sprite = slantedTile;
                innerImg.color = new Color(0.04f, 0.12f, 0.21f, 0.96f);
                var mask = innerRt.gameObject.AddComponent<Mask>();
                mask.showMaskGraphic = true;

                // Mini-map preview inset (tilted/masked inside slanted tile)
                var mapPreview = CreateRect("MiniMapPreview", innerRt, new Vector2(250, 152));
                mapPreview.anchorMin = new Vector2(0.5f, 1f);
                mapPreview.anchorMax = new Vector2(0.5f, 1f);
                mapPreview.pivot = new Vector2(0.5f, 1f);
                mapPreview.anchoredPosition = new Vector2(8f, -6f);
                var mapBg = mapPreview.gameObject.AddComponent<Image>();
                mapBg.color = new Color(0.03f, 0.11f, 0.19f, 0.95f);
                mapBg.raycastTarget = false;

                // Subtle boundary ring inside preview
                var ringRt = CreateRect("PreviewRing", mapPreview, new Vector2(122, 122));
                var ringImg = ringRt.gameObject.AddComponent<Image>();
                ringImg.sprite = CreateRingSprite(128, 2);
                ringImg.color = new Color(0.45f, 0.72f, 0.90f, 0.22f);
                ringImg.raycastTarget = false;

                DrawCoursePreviewRoute(mapPreview, courses[i].waypoints, courseAccents[i], discSprite);

                // Bottom dark angled footer with accent strip & title only (no subheading)
                var footerRt = CreateRect("Footer", innerRt, new Vector2(280, 56));
                footerRt.anchorMin = new Vector2(0.5f, 0f);
                footerRt.anchorMax = new Vector2(0.5f, 0f);
                footerRt.pivot = new Vector2(0.5f, 0f);
                footerRt.anchoredPosition = Vector2.zero;
                var footerImg = footerRt.gameObject.AddComponent<Image>();
                footerImg.color = new Color(0.05f, 0.08f, 0.13f, 0.90f);
                footerImg.raycastTarget = false;

                var barRt = CreateRect("AccentBar", footerRt, new Vector2(280, 4));
                barRt.anchorMin = new Vector2(0.5f, 1f);
                barRt.anchorMax = new Vector2(0.5f, 1f);
                barRt.pivot = new Vector2(0.5f, 1f);
                barRt.anchoredPosition = Vector2.zero;
                var barImg = barRt.gameObject.AddComponent<Image>();
                barImg.color = courseAccents[i];
                barImg.raycastTarget = false;

                var nameTxt = CreateLabel("Title", footerRt, new Vector2(-10f, 0f), 16, TextAnchor.MiddleCenter, Color.white);
                nameTxt.font = uiFontBold != null ? uiFontBold : _uiFont;
                nameTxt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                nameTxt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                nameTxt.rectTransform.sizeDelta = new Vector2(230, 30);
                nameTxt.fontStyle = FontStyle.Bold;
                nameTxt.raycastTarget = false;
                nameTxt.text = $"{i + 1}. {courses[i].name}";

                var btn = btnRt.gameObject.AddComponent<Button>();
                btn.targetGraphic = btnImg;
                var colors = btn.colors;
                colors.normalColor = new Color(0.04f, 0.06f, 0.09f, 0.98f);
                colors.highlightedColor = courseAccents[i];
                colors.pressedColor = Color.white;
                btn.colors = colors;
                btn.onClick.AddListener(() => OnCourseChosen(idx));
            }

            // Back to Boat Selection button
            var backRt = CreateRect("BackToBoatBtn", card, new Vector2(210, 36));
            backRt.anchorMin = new Vector2(0.5f, 0f);
            backRt.anchorMax = new Vector2(0.5f, 0f);
            backRt.anchoredPosition = new Vector2(0f, 28f);
            ApplyRoundedButton(backRt.gameObject.AddComponent<Image>(), new Color(0.16f, 0.24f, 0.36f, 0.92f));
            var backBtn = backRt.gameObject.AddComponent<Button>();
            backBtn.onClick.AddListener(() =>
            {
                _courseDialog.SetActive(false);
                if (_boatDialog != null) _boatDialog.SetActive(true);
            });
            var backTxt = CreateLabel("BackTxt", backRt, Vector2.zero, 13, TextAnchor.MiddleCenter, Color.white);
            backTxt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            backTxt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            backTxt.rectTransform.sizeDelta = new Vector2(190, 26);
            backTxt.fontStyle = FontStyle.Bold;
            backTxt.text = "← Change Boat";

            // Hidden until the player chooses a boat
            _courseDialog.SetActive(false);
        }

        private static void DrawCoursePreviewRoute(RectTransform mapPreview, Vector3[] waypoints, Color accent, Sprite discSprite)
        {
            if (waypoints == null || waypoints.Length == 0) return;

            // Fit route cleanly inside 220x114 inner area
            float maxExtent = 220f;
            for (int i = 0; i < waypoints.Length; i++)
            {
                maxExtent = Mathf.Max(maxExtent, Mathf.Abs(waypoints[i].x), Mathf.Abs(waypoints[i].z));
            }
            float scale = 52f / maxExtent;

            Vector2 prev = Vector2.zero;
            for (int i = 0; i < waypoints.Length; i++)
            {
                Vector2 pt = new Vector2(waypoints[i].x * scale, waypoints[i].z * scale);

                var leg = CreateRect($"PreviewLeg_{i}", mapPreview, new Vector2(Vector2.Distance(prev, pt), 2.5f));
                leg.anchoredPosition = (prev + pt) * 0.5f;
                float angle = Mathf.Atan2(pt.y - prev.y, pt.x - prev.x) * Mathf.Rad2Deg;
                leg.localRotation = Quaternion.Euler(0f, 0f, angle);
                var legImg = leg.gameObject.AddComponent<Image>();
                legImg.color = new Color(accent.r, accent.g, accent.b, 0.65f);
                legImg.raycastTarget = false;

                prev = pt;
            }

            // Start dot (cyan)
            var startDot = CreateRect("StartDot", mapPreview, new Vector2(8, 8));
            startDot.anchoredPosition = Vector2.zero;
            var sImg = startDot.gameObject.AddComponent<Image>();
            sImg.sprite = discSprite;
            sImg.color = new Color(0.35f, 0.95f, 1f, 1f);
            sImg.raycastTarget = false;

            // Waypoint dots
            for (int i = 0; i < waypoints.Length; i++)
            {
                Vector2 pt = new Vector2(waypoints[i].x * scale, waypoints[i].z * scale);
                bool isFinish = i == waypoints.Length - 1;
                var dot = CreateRect($"WpDot_{i}", mapPreview, isFinish ? new Vector2(9, 9) : new Vector2(7, 7));
                dot.anchoredPosition = pt;
                var dImg = dot.gameObject.AddComponent<Image>();
                dImg.sprite = discSprite;
                dImg.color = isFinish ? new Color(0.30f, 0.95f, 0.45f, 1f) : Color.white;
                dImg.raycastTarget = false;
            }
        }

        private void OnCourseChosen(int courseIndex)
        {
            if (SailingCourseManager.Instance != null)
            {
                SailingCourseManager.Instance.SelectCourse(courseIndex);
                _minimapMarksBuilt = false;
            }
            if (_healthScore != null)
            {
                _healthScore.ResetBoatAndStats();
            }
            if (_courseDialog != null)
            {
                _courseDialog.SetActive(false);
            }
        }

        private void BuildTopHealthScore(Transform canvasTransform)
        {
            var topPanel = CreateRect("TopHealthScorePanel", canvasTransform, new Vector2(410, 72));
            topPanel.anchorMin = new Vector2(0.5f, 1f);
            topPanel.anchorMax = new Vector2(0.5f, 1f);
            topPanel.pivot = new Vector2(0.5f, 1f);
            topPanel.anchoredPosition = new Vector2(0f, -16f);
            ApplyFrostedGlass(topPanel.gameObject.AddComponent<Image>(), new Color(0.08f, 0.14f, 0.22f, 0.72f));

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
            var mapPanel = CreateRect("LeftMapPanel", canvasTransform, new Vector2(236, 314));
            mapPanel.anchorMin = new Vector2(0f, 0.5f);
            mapPanel.anchorMax = new Vector2(0f, 0.5f);
            mapPanel.pivot = new Vector2(0f, 0.5f);
            mapPanel.anchoredPosition = new Vector2(24f, 0f);
            ApplyFrostedGlass(mapPanel.gameObject.AddComponent<Image>(), new Color(0.08f, 0.14f, 0.22f, 0.72f));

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

        private void ApplyFrostedGlass(Image img, Color tint)
        {
            if (img == null) return;
            img.sprite = _roundedRectSprite;
            img.type = Image.Type.Sliced;
            img.color = tint;
            if (frostedGlassMaterial != null)
                img.material = frostedGlassMaterial;
        }

        private void ApplyRoundedButton(Image img, Color tint)
        {
            if (img == null) return;
            img.sprite = _roundedPillSprite;
            img.type = Image.Type.Sliced;
            img.color = tint;
            if (frostedGlassMaterial != null)
                img.material = frostedGlassMaterial;
        }

        private static Sprite CreateRoundedRectSprite(int size, int radius, float borderWidth)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            float half = size * 0.5f;
            float innerHalf = half - radius;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(Mathf.Abs(x + 0.5f - half) - innerHalf, 0f);
                    float dy = Mathf.Max(Mathf.Abs(y + 0.5f - half) - innerHalf, 0f);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) - radius;

                    float alpha = Mathf.Clamp01(0.5f - dist);
                    // Red channel encodes interior (1) vs outer border rim (0) for frosted glass rim highlight
                    float rimMask = Mathf.Clamp01((-dist - borderWidth) * 0.5f + 0.5f);
                    tex.SetPixel(x, y, new Color(rimMask, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            Vector4 border = new Vector4(radius, radius, radius, radius);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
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
