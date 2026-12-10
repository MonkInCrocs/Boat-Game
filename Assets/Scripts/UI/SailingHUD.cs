using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using BoatGame.Boat;
using BoatGame.Environment;
using BoatGame.Networking;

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
        public Sprite instructionsGuideSprite;

        [Header("Mobile Browser UI")]
        [Tooltip("Preview mobile touch wheel & throttle UI in Editor/Desktop.")]
        public bool forceMobileUI;
        public GameObject boatWheelPrefab;
        public GameObject boatThrottlePrefab;

        private GameObject _mobileControlsRoot;
        private GameObject _mobileCamButton;
        private MobileControlsRig _mobileRig;
        private MobileSpinWheelWidget _mobileWheelWidget;
        private MobileThrottleWidget _mobileThrottleWidget;
        private Text _mobileWheelReadout;
        private Text _mobileThrottleReadout;
        private RectTransform _mobileGaugeFill;
        private Image _mobileGaugeFillImg;
        private RectTransform _mobileGaugeThumb;
        private bool _isMobileLayout;
        private float _safeTop;
        private float _safeBottom;
        private float _safeLeft;
        private float _safeRight;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern int BoatGame_IsMobileBrowser();
#endif

        private static bool IsWebGLMobileBrowser()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try { return BoatGame_IsMobileBrowser() == 1; } catch { return false; }
#else
            return false;
#endif
        }

        private Sprite _roundedRectSprite;
        private Sprite _roundedPillSprite;

        private RectTransform _compassRose;
        private RectTransform _trueWindArrow;
        private RectTransform _appWindArrow;
        private RectTransform _noGoWedge;
        private RectTransform _windArc;

        private Text _headingText;
        private Text _windSpeedText;
        private Text _boatSpeedText;
        private Text _currentText;
        private Text _sheetText;
        private Text _rudderText;
        private Text _statusBanner;
        private Image _statusPillBg;
        private Outline _statusPillOutline;
        private Image _statusWarnIcon;

        private RectTransform _sheetFill;
        private RectTransform _rudderMarker;

        // Left-side Minimap
        private RectTransform _mapArea;
        private RectTransform _mapBoatIcon;
        private RectTransform _activeMarkRing;
        private Text _activeMarkInlineLabel;
        private readonly List<Image> _mapMarkDots = new List<Image>();
        private readonly List<RectTransform> _mapLegLines = new List<RectTransform>();
        private Text _courseTitleText;
        private Text _courseTargetText;
        private Text _courseTimerText;
        private Text _lapText;
        private bool _minimapMarksBuilt;
        private const float MapSizePx = 216f;
        private const float DefaultMapWorldRadius = 350f;
        private Vector2 _mapCenter = Vector2.zero;
        private float _mapRadius = DefaultMapWorldRadius;

        // Top-center Health & Score
        private BoatHealthAndScore _healthScore;
        private readonly Image[] _healthSegments = new Image[5];
        private Text _healthText;
        private Text _raceStateText;
        private Text _scoreText;
        private Text _eventToastText;

        // Start Selection Dialogues & Pause
        private GameObject _playerNameDialog;
        private InputField _nameInputField;
        private Text _nameStatusText;
        private Text _playerUidBadge;
        private bool _isSubmittingName;
        private GameObject _leaderboardDialog;
        private Text _lbTitle;
        private Text _lbSubtitle;
        private Text _lbStatusText;
        private RectTransform _lbRowsContainer;
        private GameObject _lbCloseBtn;
        private GameObject _lbRetryBtn;
        private GameObject _lbExitBtn;
        private string _activeRaceResultCourse;
        private bool _wasCourseCompleted;
        private readonly List<GameObject> _lbRowObjects = new List<GameObject>();
        private GameObject _boatDialog;
        private GameObject _courseDialog;
        private GameObject _instructionsDialog;
        private GameObject _pauseDialog;
        private GameObject _pauseHudButton;
        private bool _isPaused;
        private int _selectedCourseIndex;
        private readonly List<Outline> _courseCardBorders = new List<Outline>();
        private readonly List<Shadow> _courseCardGlows = new List<Shadow>();
        private readonly List<Image> _courseCardBgs = new List<Image>();

        // Capsize Red Flash & Dialogue
        private Image _capsizeFlashImg;
        private GameObject _capsizeDialog;
        private Text _capsizeDialogTitle;
        private Text _capsizeDialogBody;

        private Font _uiFont;

        private void Start()
        {
            SupabaseScoreboardClient.EnsureExists();
            if (sailboat == null)
                sailboat = FindFirstObjectByType<SailboatPhysics>();
            if (sailboat != null)
            {
                _healthScore = sailboat.GetComponent<BoatHealthAndScore>();
                if (_healthScore != null)
                    _healthScore.OnRunSubmitted += OnRunSubmittedRefresh;
            }

            if (_uiFont == null)
                _uiFont = uiFontRegular != null ? uiFontRegular : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_uiFont == null)
                _uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            if (uiFontBold == null)
                uiFontBold = _uiFont;

            _roundedRectSprite = CreateRoundedRectSprite(64, 16, 2f);
            _roundedPillSprite = CreateRoundedRectSprite(32, 10, 1.5f);

            _isMobileLayout = forceMobileUI || Application.isMobilePlatform || IsWebGLMobileBrowser();

            BuildHUD();
        }

        private void Update()
        {
            var course = SailingCourseManager.Instance;
            bool inGameplay = course != null && course.BoatSelected && course.CourseSelected;

            bool instrOpen = _instructionsDialog != null && _instructionsDialog.activeSelf;

            if (_pauseHudButton != null && _pauseHudButton.activeSelf != (inGameplay && !instrOpen))
                _pauseHudButton.SetActive(inGameplay && !instrOpen);
            if (_mobileCamButton != null && _mobileCamButton.activeSelf != (inGameplay && _isMobileLayout && !instrOpen))
                _mobileCamButton.SetActive(inGameplay && _isMobileLayout && !instrOpen);

            bool showMobileControls = _isMobileLayout && inGameplay && !_isPaused && !instrOpen &&
                (_leaderboardDialog == null || !_leaderboardDialog.activeSelf) &&
                (_healthScore == null || !_healthScore.IsWrecked);

            if (_mobileControlsRoot != null && _mobileControlsRoot.activeSelf != showMobileControls)
                _mobileControlsRoot.SetActive(showMobileControls);
            if (_mobileRig != null)
                _mobileRig.SetRigActive(showMobileControls);

            if (_playerNameDialog != null && _playerNameDialog.activeSelf && Keyboard.current != null &&
                (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame))
            {
                OnConfirmNameClicked();
            }

            if (_courseDialog != null && _courseDialog.activeSelf && Keyboard.current != null)
            {
                if (Keyboard.current.escapeKey.wasPressedThisFrame)
                {
                    _courseDialog.SetActive(false);
                    if (_boatDialog != null) _boatDialog.SetActive(true);
                }
                else if (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame)
                {
                    OnCourseChosen(_selectedCourseIndex);
                }
            }

            if (instrOpen && Keyboard.current != null)
            {
                if (Keyboard.current.escapeKey.wasPressedThisFrame)
                {
                    BackFromInstructionsToCourses();
                }
                else if (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame)
                {
                    StartRaceFromInstructions();
                }
            }
            else if (inGameplay && Keyboard.current != null &&
                (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.pKey.wasPressedThisFrame))
            {
                SetPaused(!_isPaused);
            }

            if (course != null)
            {
                if (inGameplay && course.CourseCompleted && !_wasCourseCompleted)
                {
                    _wasCourseCompleted = true;
                    OpenRaceResultDialog(course);
                }
                else if (!course.CourseCompleted)
                {
                    _wasCourseCompleted = false;
                }
            }

            if (sailboat == null) return;

            if (_isMobileLayout)
            {
                bool activeMobile = inGameplay && !_isPaused;
                if (_mobileWheelWidget != null)
                {
                    sailboat.hasExternalWheelInput = activeMobile && (_mobileWheelWidget.IsDragging || Mathf.Abs(_mobileWheelWidget.WheelAngleDeg) > 0.1f);
                    sailboat.externalWheelTargetNormalized = _mobileWheelWidget.NormalizedSteer;
                    float visualWheelDeg = _mobileWheelWidget.IsDragging
                        ? _mobileWheelWidget.WheelAngleDeg
                        : (sailboat.RudderAngle / Mathf.Max(1f, sailboat.maxRudderAngle)) * _mobileWheelWidget.maxLockDegrees;
                    if (_mobileRig != null) _mobileRig.SetWheelVisualAngle(visualWheelDeg);
                    if (_mobileWheelReadout != null)
                    {
                        float mobRud = sailboat.RudderAngle;
                        string side = mobRud < -1f ? "L" : (mobRud > 1f ? "R" : "C");
                        _mobileWheelReadout.text = $"HELM  {side} {Mathf.Abs(mobRud):F0}°";
                    }
                }
                if (_mobileThrottleWidget != null)
                {
                    if (!activeMobile)
                        _mobileThrottleWidget.SyncExternalThrottle(sailboat.Throttle);
                    sailboat.hasExternalThrottleInput = activeMobile && _mobileThrottleWidget.HasUserSetThrottle;
                    sailboat.externalThrottleTarget = _mobileThrottleWidget.ThrottleValue;

                    float norm = Mathf.InverseLerp(_mobileThrottleWidget.minThrottle, _mobileThrottleWidget.maxThrottle, sailboat.Throttle);
                    if (_mobileGaugeFill != null)
                        _mobileGaugeFill.anchorMax = new Vector2(1f, norm);
                    if (_mobileGaugeFillImg != null)
                        _mobileGaugeFillImg.color = sailboat.Throttle >= 0f
                            ? new Color(0.22f, 0.88f, 0.98f, 0.92f)
                            : new Color(0.96f, 0.42f, 0.30f, 0.92f);
                    if (_mobileGaugeThumb != null)
                    {
                        _mobileGaugeThumb.anchorMin = new Vector2(0.5f, norm);
                        _mobileGaugeThumb.anchorMax = new Vector2(0.5f, norm);
                    }
                    if (_mobileThrottleReadout != null)
                    {
                        int pct = Mathf.RoundToInt(sailboat.Throttle * 100f);
                        _mobileThrottleReadout.text = pct >= 0 ? $"{pct}%" : $"REV {Mathf.Abs(pct)}%";
                        _mobileThrottleReadout.color = sailboat.Throttle >= 0f
                            ? new Color(0.35f, 0.92f, 1f)
                            : new Color(1f, 0.48f, 0.36f);
                    }
                }
            }

            float heading = sailboat.HeadingDeg;

            // Rotate compass rose opposite to heading so North points to world North relative to boat bow
            if (_compassRose != null)
                _compassRose.localRotation = Quaternion.Euler(0f, 0f, heading);

            // True Wind arrow (shows where wind is coming FROM relative to boat bow)
            float trueWindFrom = WindSystem.VectorToWindFromDegrees(sailboat.TrueWind);
            if (_trueWindArrow != null)
                _trueWindArrow.localRotation = Quaternion.Euler(0f, 0f, heading - trueWindFrom);
            if (_noGoWedge != null)
                _noGoWedge.localRotation = Quaternion.Euler(0f, 0f, heading - trueWindFrom);
            if (_windArc != null)
                _windArc.localRotation = Quaternion.Euler(0f, 0f, heading - trueWindFrom);

            float appWindFrom = WindSystem.VectorToWindFromDegrees(sailboat.ApparentWind);
            if (_appWindArrow != null)
                _appWindArrow.localRotation = Quaternion.Euler(0f, 0f, heading - appWindFrom);

            float trueKnots = sailboat.TrueWind.magnitude * WindSystem.MsToKnots;
            float currentKnots = sailboat.CurrentVelocity.magnitude * WindSystem.MsToKnots;
            float currentDir = WindSystem.VectorToWindFromDegrees(-sailboat.CurrentVelocity);

            if (_headingText != null) _headingText.text = $"{heading:000}°";
            if (_windSpeedText != null) _windSpeedText.text = $"WIND\n<b>{trueKnots:F1} kn</b>\n({trueWindFrom:000}°)";
            if (_boatSpeedText != null) _boatSpeedText.text = $"<color=#7E96AC><size=11>SPEED:</size></color>\n<color=#54DCFF><b>{sailboat.BoatSpeedKnots:F1} kn</b></color> <size=11>(STW {sailboat.WaterSpeedKnots:F1})</size>";
            if (_currentText != null) _currentText.text = $"<color=#7E96AC><size=11>TIDE:</size></color>\n<b>{currentKnots:F1} kn → {currentDir:000}°</b>";

            if (_sheetText != null)
            {
                int pct = Mathf.RoundToInt(sailboat.Throttle * 100f);
                _sheetText.text = pct >= 0 ? $"THROTTLE:  <b>{pct}%</b>" : $"REVERSE:  <b>{Mathf.Abs(pct)}%</b>";
            }
            if (_sheetFill != null) _sheetFill.anchorMax = new Vector2(Mathf.Clamp01(sailboat.Throttle), 1f);

            float rud = sailboat.RudderAngle;
            string rudSide = rud < -1f ? "L" : (rud > 1f ? "R" : "C");
            if (_rudderText != null) _rudderText.text = $"RUDDER:  <b>{rudSide} {Mathf.Abs(rud):F0}°</b>";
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
                    _statusBanner.color = new Color(1f, 0.48f, 0.38f, 1f);
                    if (_statusPillBg != null) _statusPillBg.color = new Color(0.28f, 0.08f, 0.08f, 0.88f);
                    if (_statusPillOutline != null) _statusPillOutline.effectColor = new Color(1f, 0.42f, 0.32f, 0.85f);
                    if (_statusWarnIcon != null) { _statusWarnIcon.gameObject.SetActive(true); _statusWarnIcon.color = new Color(1f, 0.48f, 0.38f, 1f); }
                }
                else if (sailboat.IsLuffing)
                {
                    _statusBanner.text = "SAILS LUFFING (NO-GO ZONE)";
                    _statusBanner.color = new Color(1f, 0.78f, 0.30f, 1f);
                    if (_statusPillBg != null) _statusPillBg.color = new Color(0.20f, 0.14f, 0.05f, 0.88f);
                    if (_statusPillOutline != null) _statusPillOutline.effectColor = new Color(1f, 0.74f, 0.24f, 0.85f);
                    if (_statusWarnIcon != null) { _statusWarnIcon.gameObject.SetActive(true); _statusWarnIcon.color = new Color(1f, 0.78f, 0.30f, 1f); }
                }
                else
                {
                    var cam = Camera.main != null ? Camera.main.GetComponent<SailboatCamera>() : null;
                    string camLabel = cam != null ? cam.ModeLabel : "Chase";
                    _statusBanner.text = $"HEEL {Mathf.Abs(sailboat.HeelAngleDeg):F0}°  •  CAM: {camLabel} (C)";
                    _statusBanner.color = new Color(0.75f, 0.90f, 0.98f, 0.95f);
                    if (_statusPillBg != null) _statusPillBg.color = new Color(0.05f, 0.10f, 0.17f, 0.84f);
                    if (_statusPillOutline != null) _statusPillOutline.effectColor = new Color(0.32f, 0.72f, 0.95f, 0.35f);
                    if (_statusWarnIcon != null) _statusWarnIcon.gameObject.SetActive(false);
                }
            }

            UpdateMinimap();
            UpdateHealthAndScore();
        }

        private void UpdateHealthAndScore()
        {
            if (_healthScore == null) return;

            float normHp = Mathf.Clamp01(_healthScore.CurrentHealth / Mathf.Max(1f, _healthScore.maxHealth));
            Color segColor = normHp > 0.5f
                ? new Color(0.28f, 0.92f, 0.58f, 0.95f)
                : (normHp > 0.25f ? new Color(1f, 0.78f, 0.2f, 0.95f) : new Color(1f, 0.28f, 0.22f, 0.95f));

            float filledSegs = normHp * _healthSegments.Length;
            for (int i = 0; i < _healthSegments.Length; i++)
            {
                if (_healthSegments[i] == null) continue;
                bool active = i < Mathf.CeilToInt(filledSegs) && normHp > 0f;
                _healthSegments[i].color = active ? segColor : new Color(1f, 1f, 1f, 0.12f);
            }

            if (_healthText != null) _healthText.text = $"{Mathf.CeilToInt(_healthScore.CurrentHealth)} / {Mathf.RoundToInt(_healthScore.maxHealth)}";
            if (_scoreText != null) _scoreText.text = $"{_healthScore.Score:N0}";

            if (_raceStateText != null)
            {
                var course = SailingCourseManager.Instance;
                if (_healthScore.IsWrecked)
                    _raceStateText.text = "BOAT WRECKED";
                else if (_healthScore.IsCapsized)
                    _raceStateText.text = "CAPSIZING!";
                else if (course != null && course.CourseCompleted)
                    _raceStateText.text = "COURSE COMPLETE";
                else
                    _raceStateText.text = "RACE IN PROGRESS";
            }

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
                    var capRt = _capsizeDialog.GetComponent<RectTransform>();
                    if (capRt != null)
                        capRt.anchoredPosition = (_isMobileLayout && !wrecked) ? new Vector2(0f, 180f) : Vector2.zero;

                    if (_capsizeDialogTitle != null)
                        _capsizeDialogTitle.text = wrecked ? "BOAT WRECKED!" : "BOAT HAS CAPSIZED!";
                    if (_capsizeDialogBody != null)
                        _capsizeDialogBody.text = wrecked
                            ? "Hull health reached 0 after capsizing.\nClick Restart or press R to try again."
                            : $"Hull Health: {Mathf.CeilToInt(_healthScore.CurrentHealth)} / {Mathf.RoundToInt(_healthScore.maxHealth)}\nSteer into the wind to stabilize!";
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
                        float pulse = 10f + Mathf.Sin(Time.time * 5f) * 1.5f;
                        img.color = new Color(1f, 0.80f, 0.20f, 1f);
                        img.rectTransform.sizeDelta = new Vector2(pulse, pulse);
                        if (_activeMarkRing != null)
                        {
                            _activeMarkRing.gameObject.SetActive(true);
                            _activeMarkRing.anchoredPosition = img.rectTransform.anchoredPosition;
                        }
                        if (_activeMarkInlineLabel != null)
                        {
                            _activeMarkInlineLabel.gameObject.SetActive(true);
                            Vector2 mp = img.rectTransform.anchoredPosition;
                            float xOff = mp.x > 25f ? -56f : 56f;
                            _activeMarkInlineLabel.rectTransform.anchoredPosition = mp + new Vector2(xOff, 0f);
                            _activeMarkInlineLabel.text = $"MARK {course.CurrentMarkIndex + 1} / {course.marks.Count} ({course.marks[i].label})";
                        }
                    }
                    else
                    {
                        img.color = new Color(0.94f, 0.96f, 1f, 0.88f);
                        img.rectTransform.sizeDelta = new Vector2(7, 7);
                    }
                }

                if (course.CourseCompleted)
                {
                    if (_activeMarkRing != null) _activeMarkRing.gameObject.SetActive(false);
                    if (_activeMarkInlineLabel != null) _activeMarkInlineLabel.gameObject.SetActive(false);
                }

                int mins = Mathf.FloorToInt(course.ElapsedTime / 60f);
                float secs = course.ElapsedTime % 60f;
                if (_courseTimerText != null)
                    _courseTimerText.text = $"<color=#7E96AC>TIME</color>  <b>{mins:00}:{secs:00.0}</b>";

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
                        _courseTitleText.text = $"MARK {course.CurrentMarkIndex + 1} / {course.marks.Count} ({active.label})";
                    if (_courseTargetText != null)
                        _courseTargetText.text = $"<color=#7E96AC>DIST</color> <b>{dist:F0}</b> <color=#7E96AC>m</color>  •  <color=#7E96AC>BRG</color> <b>{brg:000}°</b>";
                }
            }
        }

        private void BuildMinimapMarks(SailingCourseManager course)
        {
            foreach (var d in _mapMarkDots) if (d != null) Destroy(d.gameObject);
            foreach (var l in _mapLegLines) if (l != null) Destroy(l.gameObject);
            _mapMarkDots.Clear();
            _mapLegLines.Clear();

            // Fit minimap zoom tightly to the active course bounds
            if (course.marks.Count > 0)
            {
                float minX = float.MaxValue, maxX = float.MinValue;
                float minZ = float.MaxValue, maxZ = float.MinValue;
                for (int i = 0; i < course.marks.Count; i++)
                {
                    Vector3 p = course.marks[i].position;
                    if (p.x < minX) minX = p.x;
                    if (p.x > maxX) maxX = p.x;
                    if (p.z < minZ) minZ = p.z;
                    if (p.z > maxZ) maxZ = p.z;
                }
                _mapCenter = new Vector2((minX + maxX) * 0.5f, (minZ + maxZ) * 0.5f);

                float maxDist = 0f;
                for (int i = 0; i < course.marks.Count; i++)
                {
                    Vector2 p2 = new Vector2(course.marks[i].position.x, course.marks[i].position.z);
                    float d = Vector2.Distance(p2, _mapCenter);
                    if (d > maxDist) maxDist = d;
                }
                _mapRadius = Mathf.Max(maxDist * 1.45f, 160f);
            }
            else
            {
                _mapCenter = Vector2.zero;
                _mapRadius = DefaultMapWorldRadius;
            }

            var dotSprite = CreateDiscSprite(32);

            // Dashed white route legs
            for (int i = 0; i < course.marks.Count - 1; i++)
            {
                Vector2 a = WorldToMapPos(course.marks[i].position);
                Vector2 b = WorldToMapPos(course.marks[i + 1].position);
                float totalDist = Vector2.Distance(a, b);
                if (totalDist < 1f) continue;

                Vector2 dir = (b - a) / totalDist;
                float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                const float dashLen = 5f;
                const float step = 9f;
                for (float d = 4f; d < totalDist - 4f; d += step)
                {
                    float len = Mathf.Min(dashLen, totalDist - 4f - d);
                    if (len <= 1f) break;
                    var seg = CreateRect($"Leg_{i}_{d:F0}", _mapArea, new Vector2(len, 1.8f));
                    seg.anchoredPosition = a + dir * (d + len * 0.5f);
                    seg.localRotation = Quaternion.Euler(0f, 0f, angle);
                    seg.gameObject.AddComponent<Image>().color = new Color(0.92f, 0.96f, 1f, 0.58f);
                    _mapLegLines.Add(seg);
                }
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

        private Vector2 WorldToMapPos(Vector3 worldPos)
        {
            float maxMapR = MapSizePx * 0.44f;
            float scale = maxMapR / Mathf.Max(_mapRadius, 1f);
            Vector2 pos = new Vector2(
                (worldPos.x - _mapCenter.x) * scale,
                (worldPos.z - _mapCenter.y) * scale
            );
            if (pos.magnitude > maxMapR)
                pos = pos.normalized * maxMapR;
            return pos;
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
            bool isPortrait = Screen.width < Screen.height;
            if (_isMobileLayout && isPortrait)
            {
                scaler.referenceResolution = new Vector2(820, 1460);
                scaler.matchWidthOrHeight = 0f;
            }
            else
            {
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = 0.5f;
            }
            canvasObj.AddComponent<GraphicRaycaster>();

            // Compute Safe Area insets in Canvas units
            float refScaleY = scaler.referenceResolution.y / Mathf.Max(1f, Screen.height);
            float refScaleX = scaler.referenceResolution.x / Mathf.Max(1f, Screen.width);
            Rect sa = Screen.safeArea;
            _safeTop = Mathf.Max(0f, (Screen.height - (sa.y + sa.height)) * refScaleY);
            _safeBottom = Mathf.Max(0f, sa.y * refScaleY);
            _safeLeft = Mathf.Max(0f, sa.x * refScaleX);
            _safeRight = Mathf.Max(0f, (Screen.width - (sa.x + sa.width)) * refScaleX);
            if (_isMobileLayout)
            {
                _safeTop = Mathf.Max(_safeTop, 38f);
                _safeBottom = Mathf.Max(_safeBottom, 18f);
            }

            // Right Compass HUD panel (Top-Right on mobile, Bottom-Right on desktop)
            var panel = CreateRect("RightCompassPanel", canvasObj.transform, new Vector2(296, 504));
            if (_isMobileLayout)
            {
                panel.anchorMin = new Vector2(1f, 1f);
                panel.anchorMax = new Vector2(1f, 1f);
                panel.pivot = new Vector2(1f, 1f);
                panel.anchoredPosition = new Vector2(-(_safeRight + 16f), -(_safeTop + 78f));
                panel.localScale = Vector3.one * 0.74f;
            }
            else
            {
                panel.anchorMin = new Vector2(1f, 0f);
                panel.anchorMax = new Vector2(1f, 0f);
                panel.pivot = new Vector2(1f, 0f);
                panel.anchoredPosition = new Vector2(-24f, 24f);
            }

            var bg = panel.gameObject.AddComponent<Image>();
            ApplyHudPanelStyle(bg, new Color(0.039f, 0.067f, 0.110f, 0.84f));

            // Graduated Compass container
            var compassBox = CreateRect("CompassBox", panel, new Vector2(204, 204));
            compassBox.anchorMin = new Vector2(0.5f, 1f);
            compassBox.anchorMax = new Vector2(0.5f, 1f);
            compassBox.pivot = new Vector2(0.5f, 1f);
            compassBox.anchoredPosition = new Vector2(-12f, -22f);

            // Translucent coral-red No-Go Zone wedge arcs inside compass ring
            _noGoWedge = CreateRect("NoGoZoneWedge", compassBox, new Vector2(174, 174));
            var noGoImg = _noGoWedge.gameObject.AddComponent<Image>();
            noGoImg.sprite = CreateNoGoWedgeSprite(256);
            noGoImg.color = new Color(0.96f, 0.34f, 0.28f, 0.34f);

            // Graduated outer dial with tick marks
            var dialImg = compassBox.gameObject.AddComponent<Image>();
            dialImg.sprite = CreateCompassDialSprite(256, 5f, 30f);
            dialImg.color = new Color(0.68f, 0.84f, 0.96f, 0.92f);

            // Curved cyan airflow arc along upper-right rim for True Wind
            _windArc = CreateRect("WindAirflowArc", compassBox, new Vector2(216, 216));
            var windArcImg = _windArc.gameObject.AddComponent<Image>();
            windArcImg.sprite = CreateWindArcSprite(256);
            windArcImg.color = new Color(0.32f, 0.90f, 1f, 0.95f);

            // Rotating rose with N/E/S/W labels
            _compassRose = CreateRect("CompassRose", compassBox, new Vector2(196, 196));
            AddCardinal(_compassRose, "N", new Vector2(0, 86), new Color(1f, 0.36f, 0.30f));
            AddCardinal(_compassRose, "E", new Vector2(86, 0), Color.white);
            AddCardinal(_compassRose, "S", new Vector2(0, -86), Color.white);
            AddCardinal(_compassRose, "W", new Vector2(-86, 0), Color.white);

            // Apparent wind pointer (amber)
            _appWindArrow = CreateRect("ApparentWindArrow", compassBox, new Vector2(20, 184));
            var appTip = CreateRect("Tip", _appWindArrow, new Vector2(6, 36));
            appTip.anchoredPosition = new Vector2(0, 72);
            appTip.gameObject.AddComponent<Image>().color = new Color(1f, 0.72f, 0.22f, 0.95f);

            // True wind pointer (cyan)
            _trueWindArrow = CreateRect("TrueWindArrow", compassBox, new Vector2(24, 196));
            var trueTip = CreateRect("Tip", _trueWindArrow, new Vector2(12, 26));
            trueTip.anchoredPosition = new Vector2(0, 84);
            var tTipImg = trueTip.gameObject.AddComponent<Image>();
            tTipImg.sprite = CreateTriangleSprite(32);
            tTipImg.color = new Color(0.25f, 0.92f, 1f, 1f);

            // Fixed bow lubber tick at top
            var lubber = CreateRect("LubberLine", compassBox, new Vector2(4, 14));
            lubber.anchoredPosition = new Vector2(0, 96);
            lubber.gameObject.AddComponent<Image>().color = new Color(1f, 0.32f, 0.28f, 1f);

            // Center dark HDG disc with subtle cyan rim
            var hdgDisc = CreateRect("HdgDisc", compassBox, new Vector2(86, 86));
            var hdgDiscImg = hdgDisc.gameObject.AddComponent<Image>();
            hdgDiscImg.sprite = CreateDiscSprite(64);
            hdgDiscImg.color = new Color(0.04f, 0.08f, 0.14f, 0.96f);

            var hdgRim = CreateRect("HdgRim", hdgDisc, new Vector2(86, 86));
            var hdgRimImg = hdgRim.gameObject.AddComponent<Image>();
            hdgRimImg.sprite = CreateRingSprite(128, 2);
            hdgRimImg.color = new Color(0.55f, 0.82f, 0.98f, 0.48f);

            var hdgLbl = CreateLabel("HdgLbl", hdgDisc, new Vector2(0, 16), 11, TextAnchor.MiddleCenter, new Color(0.68f, 0.80f, 0.90f));
            hdgLbl.rectTransform.sizeDelta = new Vector2(70, 18);
            hdgLbl.text = "HDG";

            _headingText = CreateLabel("HeadingText", hdgDisc, new Vector2(0, -8), 21, TextAnchor.MiddleCenter, Color.white);
            _headingText.font = uiFontBold != null ? uiFontBold : _uiFont;
            _headingText.rectTransform.sizeDelta = new Vector2(84, 36);
            _headingText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _headingText.verticalOverflow = VerticalWrapMode.Overflow;

            // Top-right Wind speed badge inside compass card
            _windSpeedText = CreateLabel("WindSpeedText", panel, new Vector2(96, -42), 12, TextAnchor.UpperRight, new Color(0.45f, 0.90f, 1f));
            _windSpeedText.rectTransform.sizeDelta = new Vector2(84, 56);

            // Sub-card 1: Speed & Tide side-by-side
            var speedCard = CreateRect("SpeedTideCard", panel, new Vector2(260, 68));
            speedCard.anchorMin = new Vector2(0.5f, 1f);
            speedCard.anchorMax = new Vector2(0.5f, 1f);
            speedCard.anchoredPosition = new Vector2(0, -278);
            ApplyRoundedButton(speedCard.gameObject.AddComponent<Image>(), new Color(0.05f, 0.10f, 0.17f, 0.72f));

            _boatSpeedText = CreateLabel("BoatSpeedText", speedCard, new Vector2(-62, 0), 14, TextAnchor.MiddleLeft, Color.white);
            _boatSpeedText.rectTransform.sizeDelta = new Vector2(120, 52);

            var div = CreateRect("Divider", speedCard, new Vector2(1.5f, 44));
            div.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, 0.16f);

            _currentText = CreateLabel("CurrentText", speedCard, new Vector2(64, 0), 13, TextAnchor.MiddleLeft, Color.white);
            _currentText.rectTransform.sizeDelta = new Vector2(120, 52);

            // Sub-card 2: Throttle & Rudder bars
            var ctrlCard = CreateRect("ControlsCard", panel, new Vector2(260, 82));
            ctrlCard.anchorMin = new Vector2(0.5f, 1f);
            ctrlCard.anchorMax = new Vector2(0.5f, 1f);
            ctrlCard.anchoredPosition = new Vector2(0, -364);
            ApplyRoundedButton(ctrlCard.gameObject.AddComponent<Image>(), new Color(0.05f, 0.10f, 0.17f, 0.72f));

            _sheetText = CreateLabel("SheetText", ctrlCard, new Vector2(-58, 18), 12, TextAnchor.MiddleLeft, Color.white);
            _sheetText.rectTransform.sizeDelta = new Vector2(125, 22);
            var sheetBg = CreateRect("SheetBarBg", ctrlCard, new Vector2(114, 12));
            sheetBg.anchoredPosition = new Vector2(62, 18);
            var sheetBgImg = sheetBg.gameObject.AddComponent<Image>();
            sheetBgImg.sprite = _roundedPillSprite;
            sheetBgImg.type = Image.Type.Sliced;
            sheetBgImg.color = new Color(1, 1, 1, 0.14f);

            _sheetFill = CreateRect("SheetFill", sheetBg, Vector2.zero);
            _sheetFill.anchorMin = Vector2.zero;
            _sheetFill.anchorMax = new Vector2(0.5f, 1f);
            _sheetFill.offsetMin = Vector2.zero;
            _sheetFill.offsetMax = Vector2.zero;
            var sFillImg = _sheetFill.gameObject.AddComponent<Image>();
            sFillImg.sprite = _roundedPillSprite;
            sFillImg.type = Image.Type.Sliced;
            sFillImg.color = new Color(0.28f, 0.86f, 0.98f, 0.95f);

            _rudderText = CreateLabel("RudderText", ctrlCard, new Vector2(-58, -18), 12, TextAnchor.MiddleLeft, Color.white);
            _rudderText.rectTransform.sizeDelta = new Vector2(125, 22);
            var rudBg = CreateRect("RudderBarBg", ctrlCard, new Vector2(114, 16));
            rudBg.anchoredPosition = new Vector2(62, -18);
            var rudBgImg = rudBg.gameObject.AddComponent<Image>();
            rudBgImg.sprite = _roundedPillSprite;
            rudBgImg.type = Image.Type.Sliced;
            rudBgImg.color = new Color(1, 1, 1, 0.12f);

            var rudL = CreateLabel("RudderL", rudBg, new Vector2(-46, 0), 9, TextAnchor.MiddleCenter, new Color(0.65f, 0.78f, 0.90f));
            rudL.rectTransform.sizeDelta = new Vector2(14, 14);
            rudL.text = "L";
            var rudR = CreateLabel("RudderR", rudBg, new Vector2(46, 0), 9, TextAnchor.MiddleCenter, new Color(0.65f, 0.78f, 0.90f));
            rudR.rectTransform.sizeDelta = new Vector2(14, 14);
            rudR.text = "R";

            for (int t = -2; t <= 2; t++)
            {
                if (t == 0) continue;
                var tick = CreateRect($"RudTick_{t}", rudBg, new Vector2(1.5f, 7));
                tick.anchoredPosition = new Vector2(t * 16f, 0);
                tick.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.30f);
            }

            _rudderMarker = CreateRect("RudderMarker", rudBg, new Vector2(6, 18));
            _rudderMarker.anchorMin = new Vector2(0.5f, 0f);
            _rudderMarker.anchorMax = new Vector2(0.5f, 1f);
            _rudderMarker.sizeDelta = new Vector2(6, 4);
            _rudderMarker.gameObject.AddComponent<Image>().color = new Color(1f, 0.78f, 0.25f, 1f);

            // Bottom rounded status pill with warning triangle & amber outline
            var pillRt = CreateRect("StatusPill", panel, new Vector2(264, 34));
            pillRt.anchorMin = new Vector2(0.5f, 1f);
            pillRt.anchorMax = new Vector2(0.5f, 1f);
            pillRt.anchoredPosition = new Vector2(0, -462);
            _statusPillBg = pillRt.gameObject.AddComponent<Image>();
            ApplyRoundedButton(_statusPillBg, new Color(0.05f, 0.10f, 0.17f, 0.84f));
            _statusPillOutline = pillRt.gameObject.AddComponent<Outline>();
            _statusPillOutline.effectColor = new Color(0.32f, 0.72f, 0.95f, 0.35f);
            _statusPillOutline.effectDistance = new Vector2(1f, -1f);

            var warnRt = CreateRect("StatusWarnIcon", pillRt, new Vector2(16, 16));
            warnRt.anchoredPosition = new Vector2(-110f, 0f);
            _statusWarnIcon = warnRt.gameObject.AddComponent<Image>();
            _statusWarnIcon.sprite = CreateWarningTriangleSprite(32);
            _statusWarnIcon.color = new Color(1f, 0.78f, 0.30f, 1f);
            _statusWarnIcon.gameObject.SetActive(false);

            _statusBanner = CreateLabel("StatusBanner", pillRt, new Vector2(8f, 0f), 11, TextAnchor.MiddleCenter, Color.white);
            _statusBanner.font = uiFontBold != null ? uiFontBold : _uiFont;
            _statusBanner.rectTransform.sizeDelta = new Vector2(226, 26);

            BuildLeftMinimap(canvasObj.transform);
            BuildTopHealthScore(canvasObj.transform);
            if (_isMobileLayout)
                BuildMobileControls(canvasObj.transform);
            BuildCapsizeOverlay(canvasObj.transform);
            BuildPauseMenu(canvasObj.transform);
            BuildCourseSelectDialog(canvasObj.transform);
            BuildInstructionsDialog(canvasObj.transform);
            BuildBoatSelectDialog(canvasObj.transform);
            BuildLeaderboardDialog(canvasObj.transform);
            BuildPlayerNameDialog(canvasObj.transform);
            if (_boatDialog != null) _boatDialog.SetActive(false);
        }

        private void BuildPauseMenu(Transform canvasTransform)
        {
            // Top-right Pause button during gameplay
            var hudBtnRt = CreateRect("PauseHudButton", canvasTransform, new Vector2(118, 36));
            hudBtnRt.anchorMin = new Vector2(1f, 1f);
            hudBtnRt.anchorMax = new Vector2(1f, 1f);
            hudBtnRt.pivot = new Vector2(1f, 1f);
            hudBtnRt.anchoredPosition = _isMobileLayout
                ? new Vector2(-(_safeRight + 16f), -(_safeTop + 14f))
                : new Vector2(-24f, -16f);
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

            var card = CreateRect("PauseCard", _pauseDialog.transform, new Vector2(390, 344));
            ApplyFrostedGlass(card.gameObject.AddComponent<Image>(), new Color(0.08f, 0.14f, 0.22f, 0.80f));

            var title = CreateLabel("PauseTitle", card, new Vector2(0, -30), 22, TextAnchor.MiddleCenter, new Color(1f, 0.88f, 0.25f));
            title.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            title.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            title.rectTransform.sizeDelta = new Vector2(340, 32);
            title.fontStyle = FontStyle.Bold;
            title.text = "GAME PAUSED";

            CreatePauseButton(card, "ResumeBtn", "Resume (Esc)", -88f, new Color(0.18f, 0.52f, 0.34f, 1f), () => SetPaused(false));
            CreatePauseButton(card, "LeaderboardBtn", "Scoreboard", -144f, new Color(0.14f, 0.38f, 0.48f, 1f), OpenLeaderboard);
            CreatePauseButton(card, "RestartBtn", "Restart Course", -200f, new Color(0.16f, 0.32f, 0.52f, 1f), () =>
            {
                SetPaused(false);
                if (_healthScore != null) _healthScore.ResetBoatAndStats();
            });
            CreatePauseButton(card, "MainMenuBtn", "Exit to Boat Menu", -256f, new Color(0.65f, 0.20f, 0.20f, 1f), ExitToMainMenu);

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
            Time.timeScale = 1f;
            if (_pauseDialog != null) _pauseDialog.SetActive(false);
            if (_capsizeDialog != null) _capsizeDialog.SetActive(false);
            if (_capsizeFlashImg != null) _capsizeFlashImg.color = new Color(0.9f, 0.08f, 0.08f, 0f);
            if (_leaderboardDialog != null) _leaderboardDialog.SetActive(false);
            if (_instructionsDialog != null) _instructionsDialog.SetActive(false);
            if (_courseDialog != null) _courseDialog.SetActive(false);
            if (_boatDialog != null) _boatDialog.SetActive(true);

            if (_healthScore != null)
            {
                if (_healthScore.Score > 0 || _healthScore.CrashCount > 0)
                    _healthScore.SubmitCurrentRun(false);
                _healthScore.ResetBoatAndStats();
            }
            if (_mobileWheelWidget != null) _mobileWheelWidget.ResetWheel();
            if (_mobileThrottleWidget != null) _mobileThrottleWidget.ResetThrottle();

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

            var title = CreateLabel("BoatTitle", _boatDialog.transform, new Vector2(0, _isMobileLayout ? 345f : 296f), 30, TextAnchor.MiddleCenter, new Color(1f, 0.88f, 0.25f));
            title.font = uiFontBold != null ? uiFontBold : _uiFont;
            title.rectTransform.sizeDelta = new Vector2(720, 44);
            title.fontStyle = FontStyle.Bold;
            title.text = "CHOOSE YOUR VESSEL";

            var sub = CreateLabel("BoatSub", _boatDialog.transform, new Vector2(0, _isMobileLayout ? 310f : 262f), 14, TextAnchor.MiddleCenter, new Color(0.80f, 0.90f, 0.98f));
            sub.rectTransform.sizeDelta = new Vector2(720, 24);
            sub.text = "Step 1 of 2 — Select a boat class to race";

            // Top-left active Player UID pill + Top-right Scoreboard button
            _playerUidBadge = CreateLabel("PlayerUidBadge", _boatDialog.transform, new Vector2(_safeLeft + 24f, -(_safeTop + 18f)), 13, TextAnchor.MiddleLeft, new Color(0.35f, 0.92f, 1f));
            _playerUidBadge.font = uiFontBold != null ? uiFontBold : _uiFont;
            _playerUidBadge.rectTransform.anchorMin = new Vector2(0f, 1f);
            _playerUidBadge.rectTransform.anchorMax = new Vector2(0f, 1f);
            _playerUidBadge.rectTransform.pivot = new Vector2(0f, 1f);
            _playerUidBadge.rectTransform.sizeDelta = new Vector2(260, 28);
            _playerUidBadge.text = "UID: ---";

            var lbBtnRt = CreateRect("BoatScoreboardBtn", _boatDialog.transform, new Vector2(164, 38));
            lbBtnRt.anchorMin = new Vector2(1f, 1f);
            lbBtnRt.anchorMax = new Vector2(1f, 1f);
            lbBtnRt.pivot = new Vector2(1f, 1f);
            lbBtnRt.anchoredPosition = new Vector2(-(_safeRight + 24f), -(_safeTop + 14f));
            ApplyRoundedButton(lbBtnRt.gameObject.AddComponent<Image>(), new Color(0.06f, 0.22f, 0.32f, 0.90f));
            var lbOut = lbBtnRt.gameObject.AddComponent<Outline>();
            lbOut.effectColor = new Color(0.133f, 0.827f, 0.933f, 0.80f);
            lbOut.effectDistance = new Vector2(1.2f, -1.2f);
            lbBtnRt.gameObject.AddComponent<Button>().onClick.AddListener(OpenLeaderboard);
            var lbTxt = CreateLabel("LbTxt", lbBtnRt, Vector2.zero, 13, TextAnchor.MiddleCenter, new Color(0.88f, 0.98f, 1f));
            lbTxt.font = uiFontBold != null ? uiFontBold : _uiFont;
            lbTxt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            lbTxt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            lbTxt.rectTransform.sizeDelta = new Vector2(148, 24);
            lbTxt.text = "SCOREBOARD";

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

                if (_isMobileLayout)
                {
                    // Single vertical column with boat renders alternating left/right
                    bool boatOnLeft = (i % 2 == 0);
                    float yPos = 145f - i * 250f;

                    var rowCard = CreateRect($"BoatBtn_{i}", _boatDialog.transform, new Vector2(680, 212));
                    rowCard.anchoredPosition = new Vector2(0f, yPos);

                    var rowBg = rowCard.gameObject.AddComponent<Image>();
                    ApplyFrostedGlass(rowBg, new Color(accentColors[i].r * 0.25f + 0.03f, accentColors[i].g * 0.25f + 0.05f, accentColors[i].b * 0.25f + 0.08f, 0.90f));
                    var rowOut = rowCard.gameObject.AddComponent<Outline>();
                    rowOut.effectColor = new Color(accentColors[i].r, accentColors[i].g, accentColors[i].b, 0.78f);
                    rowOut.effectDistance = new Vector2(2f, -2f);

                    float accentX = boatOnLeft ? 335f : -335f;
                    var sideBar = CreateRect("AccentBar", rowCard, new Vector2(6, 196));
                    sideBar.anchoredPosition = new Vector2(accentX, 0f);
                    var sbImg = sideBar.gameObject.AddComponent<Image>();
                    sbImg.color = accentColors[i];
                    sbImg.raycastTarget = false;

                    float textX = boatOnLeft ? 130f : -130f;
                    TextAnchor align = boatOnLeft ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
                    var mobNameTxt = CreateLabel("Title", rowCard, new Vector2(textX, 24f), 28, align, Color.white);
                    mobNameTxt.font = uiFontBold != null ? uiFontBold : _uiFont;
                    mobNameTxt.rectTransform.sizeDelta = new Vector2(320, 48);
                    mobNameTxt.verticalOverflow = VerticalWrapMode.Overflow;
                    mobNameTxt.horizontalOverflow = HorizontalWrapMode.Overflow;
                    mobNameTxt.raycastTarget = false;
                    mobNameTxt.text = boatNames[i];

                    var mobDescTxt = CreateLabel("Desc", rowCard, new Vector2(textX, -14f), 14, align, new Color(0.78f, 0.88f, 0.96f));
                    mobDescTxt.rectTransform.sizeDelta = new Vector2(320, 26);
                    mobDescTxt.raycastTarget = false;
                    mobDescTxt.text = boatSubs[i];

                    var tapHint = CreateLabel("TapHint", rowCard, new Vector2(textX, -48f), 12, align, accentColors[i]);
                    tapHint.font = uiFontBold != null ? uiFontBold : _uiFont;
                    tapHint.rectTransform.sizeDelta = new Vector2(320, 22);
                    tapHint.raycastTarget = false;
                    tapHint.text = "TAP TO SELECT >";

                    if (boatCardSprites != null && i < boatCardSprites.Length && boatCardSprites[i] != null)
                    {
                        float imgX = boatOnLeft ? -175f : 175f;
                        var coverRt = CreateRect("CoverRender", rowCard, new Vector2(780, 780));
                        coverRt.anchoredPosition = new Vector2(imgX, 246f);
                        var coverImg = coverRt.gameObject.AddComponent<Image>();
                        coverImg.sprite = boatCardSprites[i];
                        coverImg.preserveAspect = true;
                        coverImg.raycastTarget = false;
                    }

                    var mobBtn = rowCard.gameObject.AddComponent<Button>();
                    mobBtn.targetGraphic = rowBg;
                    mobBtn.onClick.AddListener(() => OnBoatChosen(idx));
                    continue;
                }

                float xPos = (i - 1) * 315f;

                // Outer shadow/outline frame (extended downward so names sit clearly below keels)
                var cardRoot = CreateRect($"BoatBtn_{i}", _boatDialog.transform, new Vector2(280, 520));
                cardRoot.anchoredPosition = new Vector2(xPos, -62f);

                var shadowImg = cardRoot.gameObject.AddComponent<Image>();
                shadowImg.sprite = slantedMask;
                shadowImg.color = new Color(0.04f, 0.06f, 0.09f, 0.72f);

                // Inner slanted frosted-glass card background
                var innerRt = CreateRect("CardInner", cardRoot, new Vector2(268, 508));
                var innerImg = innerRt.gameObject.AddComponent<Image>();
                innerImg.sprite = slantedMask;
                innerImg.color = new Color(accentColors[i].r, accentColors[i].g, accentColors[i].b, 0.38f);
                if (frostedGlassMaterial != null)
                    innerImg.material = frostedGlassMaterial;

                // Bottom dark angled label strip (masked inside slanted card, rendered BEHIND the boat image)
                var footerMaskRt = CreateRect("FooterMask", cardRoot, new Vector2(268, 508));
                var footerMaskImg = footerMaskRt.gameObject.AddComponent<Image>();
                footerMaskImg.sprite = slantedMask;
                footerMaskImg.color = Color.white;
                var footerMask = footerMaskRt.gameObject.AddComponent<Mask>();
                footerMask.showMaskGraphic = false;

                var footerRt = CreateRect("Footer", footerMaskRt, new Vector2(280, 74));
                footerRt.anchorMin = new Vector2(0.5f, 0f);
                footerRt.anchorMax = new Vector2(0.5f, 0f);
                footerRt.pivot = new Vector2(0.5f, 0f);
                footerRt.anchoredPosition = new Vector2(0f, 0f);
                var footerImg = footerRt.gameObject.AddComponent<Image>();
                footerImg.color = new Color(0.05f, 0.08f, 0.13f, 0.92f);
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

                // Cover render image (1.5x larger, drawn IN FRONT of both card and footer banner)
                if (boatCardSprites != null && i < boatCardSprites.Length && boatCardSprites[i] != null)
                {
                    var coverRt = CreateRect("CoverRender", cardRoot, new Vector2(660, 660));
                    coverRt.anchoredPosition = new Vector2(28f, 150f);
                    var coverImg = coverRt.gameObject.AddComponent<Image>();
                    coverImg.sprite = boatCardSprites[i];
                    coverImg.preserveAspect = true;
                    coverImg.raycastTarget = false;
                }

                var btn = cardRoot.gameObject.AddComponent<Button>();
                btn.targetGraphic = shadowImg;
                var colors = btn.colors;
                colors.normalColor = new Color(0.04f, 0.06f, 0.09f, 0.98f);
                colors.highlightedColor = accentColors[i];
                colors.pressedColor = Color.white;
                btn.colors = colors;
                btn.onClick.AddListener(() => OnBoatChosen(idx));
            }
            _boatDialog.SetActive(false);
        }

        private void BuildPlayerNameDialog(Transform canvasTransform)
        {
            _playerNameDialog = new GameObject("PlayerNameDialog", typeof(RectTransform));
            _playerNameDialog.transform.SetParent(canvasTransform, false);
            var backdropRt = _playerNameDialog.GetComponent<RectTransform>();
            backdropRt.anchorMin = Vector2.zero;
            backdropRt.anchorMax = Vector2.one;
            backdropRt.offsetMin = Vector2.zero;
            backdropRt.offsetMax = Vector2.zero;
            _playerNameDialog.AddComponent<Image>().color = new Color(0.02f, 0.045f, 0.085f, 0.86f);

            var card = CreateRect("PlayerNameCard", _playerNameDialog.transform, new Vector2(520, 310));
            ApplyHudPanelStyle(card.gameObject.AddComponent<Image>(), new Color(0.039f, 0.067f, 0.110f, 0.92f));

            var title = CreateLabel("NameTitle", card, new Vector2(0, -34), 24, TextAnchor.MiddleCenter, new Color(0.984f, 0.749f, 0.141f));
            title.font = uiFontBold != null ? uiFontBold : _uiFont;
            title.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            title.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            title.rectTransform.sizeDelta = new Vector2(460, 36);
            title.text = "ENTER SKIPPER CALLSIGN";

            var sub = CreateLabel("NameSub", card, new Vector2(0, -68), 13, TextAnchor.MiddleCenter, new Color(0.68f, 0.78f, 0.88f));
            sub.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            sub.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            sub.rectTransform.sizeDelta = new Vector2(450, 34);
            sub.text = "Enter a unique name (UID) for the global scoreboard, or Skip for a random ID.";

            // Input Field container
            var inputBg = CreateRect("NameInputBg", card, new Vector2(410, 48));
            inputBg.anchorMin = new Vector2(0.5f, 1f);
            inputBg.anchorMax = new Vector2(0.5f, 1f);
            inputBg.anchoredPosition = new Vector2(0, -134);
            var inBgImg = inputBg.gameObject.AddComponent<Image>();
            inBgImg.sprite = _roundedPillSprite;
            inBgImg.type = Image.Type.Sliced;
            inBgImg.color = new Color(0.03f, 0.07f, 0.13f, 0.95f);
            var inOut = inputBg.gameObject.AddComponent<Outline>();
            inOut.effectColor = new Color(0.133f, 0.827f, 0.933f, 0.65f);
            inOut.effectDistance = new Vector2(1.2f, -1.2f);

            var textComp = CreateLabel("InputText", inputBg, Vector2.zero, 16, TextAnchor.MiddleLeft, Color.white);
            textComp.rectTransform.anchorMin = Vector2.zero;
            textComp.rectTransform.anchorMax = Vector2.one;
            textComp.rectTransform.offsetMin = new Vector2(16, 6);
            textComp.rectTransform.offsetMax = new Vector2(-16, -6);
            textComp.supportRichText = false;

            var phComp = CreateLabel("Placeholder", inputBg, Vector2.zero, 15, TextAnchor.MiddleLeft, new Color(0.45f, 0.56f, 0.68f));
            phComp.rectTransform.anchorMin = Vector2.zero;
            phComp.rectTransform.anchorMax = Vector2.one;
            phComp.rectTransform.offsetMin = new Vector2(16, 6);
            phComp.rectTransform.offsetMax = new Vector2(-16, -6);
            phComp.fontStyle = FontStyle.Italic;
            phComp.text = "e.g. CaptainAhab";

            _nameInputField = inputBg.gameObject.AddComponent<InputField>();
            _nameInputField.textComponent = textComp;
            _nameInputField.placeholder = phComp;
            _nameInputField.characterLimit = 20;

            _nameStatusText = CreateLabel("NameStatus", card, new Vector2(0, -182), 12, TextAnchor.MiddleCenter, new Color(0.95f, 0.42f, 0.36f));
            _nameStatusText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            _nameStatusText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _nameStatusText.rectTransform.sizeDelta = new Vector2(440, 26);

            // Skip Button (Bottom-Left)
            var skipRt = CreateRect("SkipNameBtn", card, new Vector2(178, 44));
            skipRt.anchorMin = new Vector2(0.5f, 0f);
            skipRt.anchorMax = new Vector2(0.5f, 0f);
            skipRt.anchoredPosition = new Vector2(-112, 46);
            ApplyRoundedButton(skipRt.gameObject.AddComponent<Image>(), new Color(0.08f, 0.12f, 0.18f, 0.92f));
            var skipOut = skipRt.gameObject.AddComponent<Outline>();
            skipOut.effectColor = new Color(0.50f, 0.58f, 0.68f, 0.55f);
            skipOut.effectDistance = new Vector2(1.2f, -1.2f);
            skipRt.gameObject.AddComponent<Button>().onClick.AddListener(OnSkipNameClicked);
            var skipTxt = CreateLabel("SkipTxt", skipRt, Vector2.zero, 14, TextAnchor.MiddleCenter, new Color(0.84f, 0.90f, 0.96f));
            skipTxt.font = uiFontBold != null ? uiFontBold : _uiFont;
            skipTxt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            skipTxt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            skipTxt.rectTransform.sizeDelta = new Vector2(160, 26);
            skipTxt.text = "SKIP (RANDOM ID)";

            // Continue Button (Bottom-Right)
            var okRt = CreateRect("ConfirmNameBtn", card, new Vector2(210, 44));
            okRt.anchorMin = new Vector2(0.5f, 0f);
            okRt.anchorMax = new Vector2(0.5f, 0f);
            okRt.anchoredPosition = new Vector2(102, 46);
            ApplyRoundedButton(okRt.gameObject.AddComponent<Image>(), new Color(0.04f, 0.24f, 0.32f, 0.92f));
            var okOut = okRt.gameObject.AddComponent<Outline>();
            okOut.effectColor = new Color(0.133f, 0.827f, 0.933f, 0.95f);
            okOut.effectDistance = new Vector2(1.5f, -1.5f);
            okRt.gameObject.AddComponent<Button>().onClick.AddListener(OnConfirmNameClicked);
            var okTxt = CreateLabel("OkTxt", okRt, Vector2.zero, 14, TextAnchor.MiddleCenter, new Color(0.88f, 0.98f, 1f));
            okTxt.font = uiFontBold != null ? uiFontBold : _uiFont;
            okTxt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            okTxt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            okTxt.rectTransform.sizeDelta = new Vector2(190, 26);
            okTxt.text = "CONTINUE >";
        }

        private void OnConfirmNameClicked()
        {
            if (_isSubmittingName) return;
            string desired = _nameInputField != null ? _nameInputField.text : string.Empty;
            _isSubmittingName = true;
            if (_nameStatusText != null)
            {
                _nameStatusText.color = new Color(0.35f, 0.88f, 1f);
                _nameStatusText.text = "Checking availability...";
            }

            SupabaseScoreboardClient.EnsureExists().RegisterUniquePlayer(desired, (ok, msgOrUid) =>
            {
                _isSubmittingName = false;
                if (ok)
                    CompleteNameRegistration(msgOrUid);
                else if (_nameStatusText != null)
                {
                    _nameStatusText.color = new Color(0.95f, 0.42f, 0.36f);
                    _nameStatusText.text = msgOrUid;
                }
            });
        }

        private void OnSkipNameClicked()
        {
            if (_isSubmittingName) return;
            _isSubmittingName = true;
            if (_nameStatusText != null)
            {
                _nameStatusText.color = new Color(0.35f, 0.88f, 1f);
                _nameStatusText.text = "Assigning random alphanumeric ID...";
            }

            SupabaseScoreboardClient.EnsureExists().RegisterGuestPlayer((ok, uid) =>
            {
                _isSubmittingName = false;
                CompleteNameRegistration(uid);
            });
        }

        private void CompleteNameRegistration(string uid)
        {
            if (_playerUidBadge != null)
                _playerUidBadge.text = $"UID: {uid}";
            if (_playerNameDialog != null)
                _playerNameDialog.SetActive(false);
            if (_boatDialog != null)
                _boatDialog.SetActive(true);
        }

        private void BuildLeaderboardDialog(Transform canvasTransform)
        {
            _leaderboardDialog = new GameObject("LeaderboardDialog", typeof(RectTransform));
            _leaderboardDialog.transform.SetParent(canvasTransform, false);
            var backdropRt = _leaderboardDialog.GetComponent<RectTransform>();
            backdropRt.anchorMin = Vector2.zero;
            backdropRt.anchorMax = Vector2.one;
            backdropRt.offsetMin = Vector2.zero;
            backdropRt.offsetMax = Vector2.zero;
            _leaderboardDialog.AddComponent<Image>().color = new Color(0.015f, 0.035f, 0.070f, 0.86f);

            var card = CreateRect("LeaderboardCard", _leaderboardDialog.transform, new Vector2(980, 560));
            ApplyHudPanelStyle(card.gameObject.AddComponent<Image>(), new Color(0.039f, 0.067f, 0.110f, 0.94f));
            if (_isMobileLayout && Screen.width < Screen.height)
                card.localScale = Vector3.one * 0.78f;

            _lbTitle = CreateLabel("LbTitle", card, new Vector2(0, -28), 24, TextAnchor.MiddleCenter, new Color(0.984f, 0.749f, 0.141f));
            _lbTitle.font = uiFontBold != null ? uiFontBold : _uiFont;
            _lbTitle.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            _lbTitle.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _lbTitle.rectTransform.sizeDelta = new Vector2(880, 34);
            _lbTitle.text = "GLOBAL SCOREBOARD";

            _lbSubtitle = CreateLabel("LbSubtitle", card, new Vector2(0, -56), 13, TextAnchor.MiddleCenter, new Color(0.68f, 0.82f, 0.94f));
            _lbSubtitle.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            _lbSubtitle.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _lbSubtitle.rectTransform.sizeDelta = new Vector2(880, 22);

            // Table Column Headers
            var hdrRow = CreateRect("LbColHeaders", card, new Vector2(900, 26));
            hdrRow.anchorMin = new Vector2(0.5f, 1f);
            hdrRow.anchorMax = new Vector2(0.5f, 1f);
            hdrRow.anchoredPosition = new Vector2(0, -92);
            AddTableCell(hdrRow, "POS", -410f, 50f, TextAnchor.MiddleCenter, 11, new Color(0.54f, 0.66f, 0.78f), true);
            AddTableCell(hdrRow, "SKIPPER", -255f, 230f, TextAnchor.MiddleLeft, 11, new Color(0.54f, 0.66f, 0.78f), true);
            AddTableCell(hdrRow, "BOAT CLASS", -55f, 130f, TextAnchor.MiddleLeft, 11, new Color(0.54f, 0.66f, 0.78f), true);
            AddTableCell(hdrRow, "TOTAL TIME", 85f, 110f, TextAnchor.MiddleCenter, 11, new Color(0.54f, 0.66f, 0.78f), true);
            AddTableCell(hdrRow, "GAP", 190f, 80f, TextAnchor.MiddleCenter, 11, new Color(0.54f, 0.66f, 0.78f), true);
            AddTableCell(hdrRow, "CRASHES", 278f, 76f, TextAnchor.MiddleCenter, 11, new Color(0.54f, 0.66f, 0.78f), true);
            AddTableCell(hdrRow, "SCORE / PTS", 376f, 108f, TextAnchor.MiddleRight, 11, new Color(0.54f, 0.66f, 0.78f), true);

            _lbRowsContainer = CreateRect("LbRowsContainer", card, new Vector2(900, 360));
            _lbRowsContainer.anchorMin = new Vector2(0.5f, 1f);
            _lbRowsContainer.anchorMax = new Vector2(0.5f, 1f);
            _lbRowsContainer.pivot = new Vector2(0.5f, 1f);
            _lbRowsContainer.anchoredPosition = new Vector2(0, -112);

            _lbStatusText = CreateLabel("LbStatus", card, new Vector2(0, -280), 14, TextAnchor.MiddleCenter, new Color(0.70f, 0.82f, 0.92f));
            _lbStatusText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            _lbStatusText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _lbStatusText.rectTransform.sizeDelta = new Vector2(760, 30);

            // Close button (when opened from Boat Menu / Pause Menu)
            var closeRt = CreateRect("CloseLbBtn", card, new Vector2(190, 42));
            closeRt.anchorMin = new Vector2(0.5f, 0f);
            closeRt.anchorMax = new Vector2(0.5f, 0f);
            closeRt.anchoredPosition = new Vector2(0, 34);
            ApplyRoundedButton(closeRt.gameObject.AddComponent<Image>(), new Color(0.10f, 0.22f, 0.34f, 0.92f));
            var closeOut = closeRt.gameObject.AddComponent<Outline>();
            closeOut.effectColor = new Color(0.35f, 0.78f, 0.96f, 0.55f);
            closeOut.effectDistance = new Vector2(1.2f, -1.2f);
            closeRt.gameObject.AddComponent<Button>().onClick.AddListener(() => _leaderboardDialog.SetActive(false));
            var closeTxt = CreateLabel("CloseTxt", closeRt, Vector2.zero, 13, TextAnchor.MiddleCenter, Color.white);
            closeTxt.font = uiFontBold != null ? uiFontBold : _uiFont;
            closeTxt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            closeTxt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            closeTxt.rectTransform.sizeDelta = new Vector2(170, 26);
            closeTxt.text = "CLOSE";
            _lbCloseBtn = closeRt.gameObject;

            // Retry Course button (Post-Race Result)
            var retryRt = CreateRect("RetryCourseBtn", card, new Vector2(220, 44));
            retryRt.anchorMin = new Vector2(0.5f, 0f);
            retryRt.anchorMax = new Vector2(0.5f, 0f);
            retryRt.anchoredPosition = new Vector2(-128, 34);
            ApplyRoundedButton(retryRt.gameObject.AddComponent<Image>(), new Color(0.04f, 0.24f, 0.32f, 0.94f));
            var retryOut = retryRt.gameObject.AddComponent<Outline>();
            retryOut.effectColor = new Color(0.133f, 0.827f, 0.933f, 0.95f);
            retryOut.effectDistance = new Vector2(1.5f, -1.5f);
            retryRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                _leaderboardDialog.SetActive(false);
                _activeRaceResultCourse = null;
                if (_healthScore != null) _healthScore.ResetBoatAndStats();
            });
            var retryTxt = CreateLabel("RetryTxt", retryRt, Vector2.zero, 14, TextAnchor.MiddleCenter, new Color(0.88f, 0.98f, 1f));
            retryTxt.font = uiFontBold != null ? uiFontBold : _uiFont;
            retryTxt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            retryTxt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            retryTxt.rectTransform.sizeDelta = new Vector2(200, 26);
            retryTxt.text = "RETRY COURSE";
            _lbRetryBtn = retryRt.gameObject;

            // Exit to Main Menu button (Post-Race Result)
            var exitRt = CreateRect("ExitMenuBtn", card, new Vector2(220, 44));
            exitRt.anchorMin = new Vector2(0.5f, 0f);
            exitRt.anchorMax = new Vector2(0.5f, 0f);
            exitRt.anchoredPosition = new Vector2(128, 34);
            ApplyRoundedButton(exitRt.gameObject.AddComponent<Image>(), new Color(0.16f, 0.14f, 0.18f, 0.92f));
            var exitOut = exitRt.gameObject.AddComponent<Outline>();
            exitOut.effectColor = new Color(0.65f, 0.72f, 0.80f, 0.55f);
            exitOut.effectDistance = new Vector2(1.2f, -1.2f);
            exitRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                _activeRaceResultCourse = null;
                ExitToMainMenu();
            });
            var exitTxt = CreateLabel("ExitTxt", exitRt, Vector2.zero, 14, TextAnchor.MiddleCenter, Color.white);
            exitTxt.font = uiFontBold != null ? uiFontBold : _uiFont;
            exitTxt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            exitTxt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            exitTxt.rectTransform.sizeDelta = new Vector2(200, 26);
            exitTxt.text = "EXIT TO MAIN MENU";
            _lbExitBtn = exitRt.gameObject;

            _leaderboardDialog.SetActive(false);
        }

        private void OpenLeaderboard()
        {
            if (_leaderboardDialog == null) return;
            _activeRaceResultCourse = null;
            _leaderboardDialog.SetActive(true);
            if (_lbTitle != null) _lbTitle.text = "GLOBAL SCOREBOARD";
            if (_lbSubtitle != null) _lbSubtitle.text = "Top Sailing Runs • Ranked by Score & Time";
            if (_lbCloseBtn != null) _lbCloseBtn.SetActive(true);
            if (_lbRetryBtn != null) _lbRetryBtn.SetActive(false);
            if (_lbExitBtn != null) _lbExitBtn.SetActive(false);

            FetchAndDisplayScoreboard(null);
        }

        private void OpenRaceResultDialog(SailingCourseManager course)
        {
            if (_leaderboardDialog == null) return;
            string courseName = SailingCourseManager.Courses[Mathf.Clamp(course.SelectedCourseIndex, 0, SailingCourseManager.Courses.Length - 1)].name;
            string[] boatNames = { "J/24", "470", "Class40" };
            string boatClass = boatNames[Mathf.Clamp(course.SelectedBoatIndex, 0, boatNames.Length - 1)];
            int score = _healthScore != null ? _healthScore.Score : 0;
            int crashes = _healthScore != null ? _healthScore.CrashCount : 0;
            int mins = Mathf.FloorToInt(course.ElapsedTime / 60f);
            float secs = course.ElapsedTime % 60f;

            _activeRaceResultCourse = courseName;
            _leaderboardDialog.SetActive(true);
            if (_lbTitle != null) _lbTitle.text = "COURSE COMPLETE — RACE RESULTS";
            if (_lbSubtitle != null)
                _lbSubtitle.text = $"{courseName}  •  {boatClass}  •  Time {mins:00}:{secs:00.00}  •  Crashes: {crashes}  •  <color=#FBBF24><b>{score:N0} PTS</b></color>";
            if (_lbCloseBtn != null) _lbCloseBtn.SetActive(false);
            if (_lbRetryBtn != null) _lbRetryBtn.SetActive(true);
            if (_lbExitBtn != null) _lbExitBtn.SetActive(true);

            FetchAndDisplayScoreboard(courseName);
        }

        private void OnRunSubmittedRefresh()
        {
            if (_leaderboardDialog != null && _leaderboardDialog.activeSelf && !string.IsNullOrEmpty(_activeRaceResultCourse))
            {
                FetchAndDisplayScoreboard(_activeRaceResultCourse);
            }
        }

        private void FetchAndDisplayScoreboard(string courseFilter)
        {
            ClearScoreboardRows();
            if (_lbStatusText != null) _lbStatusText.text = "Loading scoreboard from Supabase...";

            SupabaseScoreboardClient.EnsureExists().FetchScoreboardRuns(courseFilter, (runs, err) =>
            {
                if (_lbRowsContainer == null) return;
                if (!string.IsNullOrEmpty(err))
                {
                    if (_lbStatusText != null) _lbStatusText.text = $"Could not load scoreboard: {err}";
                    return;
                }
                if (runs == null || runs.Count == 0)
                {
                    if (_lbStatusText != null) _lbStatusText.text = "No race results recorded yet. Complete a race to claim 1st place!";
                    return;
                }

                if (_lbStatusText != null) _lbStatusText.text = string.Empty;
                PopulateScoreboardRows(runs);
            });
        }

        private void ClearScoreboardRows()
        {
            for (int i = 0; i < _lbRowObjects.Count; i++)
            {
                if (_lbRowObjects[i] != null) Destroy(_lbRowObjects[i]);
            }
            _lbRowObjects.Clear();
        }

        private void PopulateScoreboardRows(List<SupabaseScoreboardClient.RunScoreEntry> runs)
        {
            ClearScoreboardRows();
            string myUid = SupabaseScoreboardClient.Instance != null ? SupabaseScoreboardClient.Instance.PlayerUid : "";
            Sprite medalSprite = CreateMedalSprite(48);
            int maxRows = Mathf.Min(6, runs.Count);
            float leaderTime = runs[0].elapsed_time_sec;
            int leaderScore = runs[0].score;

            for (int i = 0; i < maxRows; i++)
            {
                var r = runs[i];
                bool isYou = !string.IsNullOrEmpty(myUid) && string.Equals(r.player_uid, myUid, System.StringComparison.OrdinalIgnoreCase);

                Color rowBg;
                Color borderCol;
                Color scoreCol;
                Color medalCol;

                if (i == 0)
                {
                    rowBg = new Color(0.28f, 0.22f, 0.09f, 0.90f);
                    borderCol = new Color(0.98f, 0.76f, 0.22f, 0.90f);
                    scoreCol = new Color(0.98f, 0.78f, 0.24f, 1f);
                    medalCol = new Color(0.98f, 0.78f, 0.22f, 1f);
                }
                else if (i == 1)
                {
                    rowBg = new Color(0.18f, 0.22f, 0.28f, 0.88f);
                    borderCol = new Color(0.75f, 0.82f, 0.90f, 0.65f);
                    scoreCol = new Color(0.84f, 0.89f, 0.95f, 1f);
                    medalCol = new Color(0.80f, 0.86f, 0.92f, 1f);
                }
                else if (i == 2)
                {
                    rowBg = new Color(0.24f, 0.14f, 0.09f, 0.88f);
                    borderCol = new Color(0.84f, 0.50f, 0.26f, 0.65f);
                    scoreCol = new Color(0.92f, 0.58f, 0.30f, 1f);
                    medalCol = new Color(0.86f, 0.52f, 0.26f, 1f);
                }
                else
                {
                    rowBg = isYou ? new Color(0.06f, 0.16f, 0.24f, 0.92f) : new Color(0.055f, 0.095f, 0.160f, 0.86f);
                    borderCol = isYou ? new Color(0.133f, 0.827f, 0.933f, 0.75f) : new Color(0.32f, 0.55f, 0.78f, 0.28f);
                    scoreCol = Color.white;
                    medalCol = Color.clear;
                }

                var rowRt = CreateRect($"LbRow_{i}", _lbRowsContainer, new Vector2(900, 50));
                rowRt.anchorMin = new Vector2(0.5f, 1f);
                rowRt.anchorMax = new Vector2(0.5f, 1f);
                rowRt.pivot = new Vector2(0.5f, 1f);
                rowRt.anchoredPosition = new Vector2(0, -i * 58f);
                _lbRowObjects.Add(rowRt.gameObject);

                var rowImg = rowRt.gameObject.AddComponent<Image>();
                rowImg.sprite = _roundedPillSprite;
                rowImg.type = Image.Type.Sliced;
                rowImg.color = rowBg;

                var rowOut = rowRt.gameObject.AddComponent<Outline>();
                rowOut.effectColor = borderCol;
                rowOut.effectDistance = (i == 0 || isYou) ? new Vector2(1.5f, -1.5f) : new Vector2(1f, -1f);

                // Position Medal (1-3) or 4th/5th/6th text
                if (i < 3)
                {
                    var medalRt = CreateRect("Medal", rowRt, new Vector2(28, 32));
                    medalRt.anchoredPosition = new Vector2(-410f, 0f);
                    var mImg = medalRt.gameObject.AddComponent<Image>();
                    mImg.sprite = medalSprite;
                    mImg.color = medalCol;
                    var mTxt = CreateLabel("Num", medalRt, new Vector2(0, 2f), 12, TextAnchor.MiddleCenter, new Color(0.12f, 0.08f, 0.03f));
                    mTxt.font = uiFontBold != null ? uiFontBold : _uiFont;
                    mTxt.rectTransform.sizeDelta = new Vector2(24, 24);
                    mTxt.text = i == 0 ? "★" : (i + 1).ToString();
                }
                else
                {
                    AddTableCell(rowRt, $"{i + 1}th", -410f, 50f, TextAnchor.MiddleCenter, 13, new Color(0.72f, 0.80f, 0.90f), true);
                }

                string skipperText = isYou ? $"{r.player_uid} <color=#FBBF24>(YOU)</color>" : r.player_uid;
                AddTableCell(rowRt, skipperText, -255f, 230f, TextAnchor.MiddleLeft, 15, Color.white, true);
                AddTableCell(rowRt, string.IsNullOrEmpty(r.boat_class) ? "J/24" : r.boat_class, -55f, 130f, TextAnchor.MiddleLeft, 14, new Color(0.86f, 0.92f, 0.98f), false);

                int mins = Mathf.FloorToInt(r.elapsed_time_sec / 60f);
                float secs = r.elapsed_time_sec % 60f;
                string timeStr = r.elapsed_time_sec > 0.1f ? $"{mins:00}:{secs:00.00}" : "--:--.--";
                AddTableCell(rowRt, timeStr, 85f, 110f, TextAnchor.MiddleCenter, 14, Color.white, true);

                string gapStr;
                if (i == 0) gapStr = "—";
                else if (r.elapsed_time_sec >= leaderTime) gapStr = $"+{r.elapsed_time_sec - leaderTime:F2}s";
                else gapStr = $"-{leaderScore - r.score} pts";
                AddTableCell(rowRt, gapStr, 190f, 80f, TextAnchor.MiddleCenter, 13, new Color(0.76f, 0.84f, 0.92f), false);

                AddTableCell(rowRt, r.crashes.ToString(), 278f, 76f, TextAnchor.MiddleCenter, 14, r.crashes > 0 ? new Color(1f, 0.52f, 0.44f) : new Color(0.45f, 0.92f, 0.65f), true);
                AddTableCell(rowRt, $"{r.score:N0} PTS", 376f, 108f, TextAnchor.MiddleRight, 15, scoreCol, true);
            }
        }

        private void AddTableCell(RectTransform parent, string text, float xPos, float width, TextAnchor align, int fontSize, Color color, bool bold)
        {
            var lbl = CreateLabel("Cell", parent, new Vector2(xPos, 0f), fontSize, align, color);
            if (bold) lbl.font = uiFontBold != null ? uiFontBold : _uiFont;
            lbl.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            lbl.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            lbl.rectTransform.sizeDelta = new Vector2(width, 28);
            lbl.verticalOverflow = VerticalWrapMode.Overflow;
            lbl.text = text;
        }

        private static Sprite CreateMedalSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float cx = size * 0.5f;
            float cy = size * 0.56f;
            float r = size * 0.34f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    bool disc = (dx * dx + dy * dy) <= r * r;
                    bool ribbon = y < cy && y >= size * 0.08f && Mathf.Abs(dx) <= size * 0.22f && Mathf.Abs(dx) >= size * 0.04f;
                    tex.SetPixel(x, y, (disc || ribbon) ? Color.white : Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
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
            if (_healthScore != null)
                _healthScore.OnRunSubmitted -= OnRunSubmittedRefresh;

            if (SailingCourseManager.Instance != null)
            {
                SailingCourseManager.Instance.SelectBoat(boatIndex);
                sailboat = SailingCourseManager.Instance.sailboat;
                if (sailboat != null)
                {
                    _healthScore = sailboat.GetComponent<BoatHealthAndScore>();
                    if (_healthScore != null)
                        _healthScore.OnRunSubmitted += OnRunSubmittedRefresh;
                }
            }
            if (_boatDialog != null)
                _boatDialog.SetActive(false);
            if (_courseDialog != null)
                _courseDialog.SetActive(true);
        }

        private void OnDestroy()
        {
            if (_healthScore != null)
                _healthScore.OnRunSubmitted -= OnRunSubmittedRefresh;
            Time.timeScale = 1f;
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
            cardRt.sizeDelta = new Vector2(480, 224);
            ApplyFrostedGlass(_capsizeDialog.AddComponent<Image>(), new Color(0.22f, 0.06f, 0.08f, 0.84f));

            _capsizeDialogTitle = CreateLabel("CapsizeTitle", cardRt, new Vector2(0, -32), 22, TextAnchor.MiddleCenter, new Color(1f, 0.35f, 0.30f));
            _capsizeDialogTitle.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            _capsizeDialogTitle.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _capsizeDialogTitle.rectTransform.sizeDelta = new Vector2(420, 32);
            _capsizeDialogTitle.fontStyle = FontStyle.Bold;
            _capsizeDialogTitle.text = "BOAT HAS CAPSIZED!";

            _capsizeDialogBody = CreateLabel("CapsizeBody", cardRt, new Vector2(0, -88), 14, TextAnchor.MiddleCenter, Color.white);
            _capsizeDialogBody.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            _capsizeDialogBody.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _capsizeDialogBody.rectTransform.sizeDelta = new Vector2(420, 56);

            var btnRt = CreateRect("RestartBtn", cardRt, new Vector2(204, 44));
            btnRt.anchorMin = new Vector2(0.5f, 1f);
            btnRt.anchorMax = new Vector2(0.5f, 1f);
            btnRt.anchoredPosition = new Vector2(-112, -168);
            ApplyRoundedButton(btnRt.gameObject.AddComponent<Image>(), new Color(0.78f, 0.20f, 0.22f, 0.92f));
            var btn = btnRt.gameObject.AddComponent<Button>();
            btn.onClick.AddListener(() =>
            {
                if (_healthScore != null) _healthScore.ResetBoatAndStats();
            });

            var btnTxt = CreateLabel("BtnText", btnRt, Vector2.zero, 14, TextAnchor.MiddleCenter, Color.white);
            btnTxt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            btnTxt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            btnTxt.rectTransform.sizeDelta = new Vector2(188, 30);
            btnTxt.fontStyle = FontStyle.Bold;
            btnTxt.text = "Restart Course (R)";

            var menuBtnRt = CreateRect("CapsizeMainMenuBtn", cardRt, new Vector2(204, 44));
            menuBtnRt.anchorMin = new Vector2(0.5f, 1f);
            menuBtnRt.anchorMax = new Vector2(0.5f, 1f);
            menuBtnRt.anchoredPosition = new Vector2(112, -168);
            ApplyRoundedButton(menuBtnRt.gameObject.AddComponent<Image>(), new Color(0.14f, 0.18f, 0.26f, 0.92f));
            var menuOut = menuBtnRt.gameObject.AddComponent<Outline>();
            menuOut.effectColor = new Color(0.65f, 0.72f, 0.80f, 0.55f);
            menuOut.effectDistance = new Vector2(1.2f, -1.2f);
            menuBtnRt.gameObject.AddComponent<Button>().onClick.AddListener(ExitToMainMenu);

            var menuBtnTxt = CreateLabel("MenuBtnText", menuBtnRt, Vector2.zero, 14, TextAnchor.MiddleCenter, Color.white);
            menuBtnTxt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            menuBtnTxt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            menuBtnTxt.rectTransform.sizeDelta = new Vector2(188, 30);
            menuBtnTxt.fontStyle = FontStyle.Bold;
            menuBtnTxt.text = "Main Menu";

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
            _courseDialog.AddComponent<Image>().color = new Color(0.02f, 0.045f, 0.085f, 0.82f);

            var card = CreateRect("DialogCard", _courseDialog.transform, _isMobileLayout ? new Vector2(720, 960) : new Vector2(1040, 720));
            ApplyHudPanelStyle(card.gameObject.AddComponent<Image>(), new Color(0.039f, 0.067f, 0.110f, 0.88f));

            // Top Header
            var title = CreateLabel("DialogTitle", card, new Vector2(0, -32), 28, TextAnchor.MiddleCenter, new Color(0.984f, 0.749f, 0.141f));
            title.font = uiFontBold != null ? uiFontBold : _uiFont;
            title.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            title.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            title.rectTransform.sizeDelta = new Vector2(760, 40);
            title.verticalOverflow = VerticalWrapMode.Overflow;
            title.text = "SELECT SAILING COURSE";
            var titleGlow = title.gameObject.AddComponent<Shadow>();
            titleGlow.effectColor = new Color(0.984f, 0.749f, 0.141f, 0.35f);
            titleGlow.effectDistance = new Vector2(0f, 0f);

            var sub = CreateLabel("DialogSub", card, new Vector2(0, -64), 13, TextAnchor.MiddleCenter, new Color(0.58f, 0.65f, 0.74f));
            sub.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            sub.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            sub.rectTransform.sizeDelta = new Vector2(760, 24);
            sub.text = "Step 2 of 3 • Pick a course to view on the tactical radar map";

            Color[] courseAccents =
            {
                new Color(0.133f, 0.827f, 0.933f, 1f), // 1. Harbor Triangle - #22D3EE
                new Color(0.984f, 0.749f, 0.141f, 1f), // 2. Windward Sprint - #FBBF24
                new Color(0.063f, 0.725f, 0.506f, 1f), // 3. Archipelago Slalom - #10B981
                new Color(0.659f, 0.333f, 0.969f, 1f), // 4. Outer Sea Marathon - #A855F7
                new Color(0.937f, 0.267f, 0.267f, 1f)  // 5. Crosswind Gauntlet - #EF4444
            };

            string[] badges = { "EASY", "INTERMEDIATE", "TECHNICAL", "ENDURANCE", "ADVANCED" };
            string[] metadata =
            {
                "3.2 nm • 3 Marks • Easy",
                "2.1 nm • 4 Marks • Intermediate",
                "4.8 nm • 6 Marks • Technical",
                "8.5 nm • 8 Marks • Endurance",
                "5.4 nm • 5 Marks • Advanced"
            };

            Sprite discSprite = CreateDiscSprite(32);
            Sprite ringSprite = CreateRingSprite(128, 1);
            Sprite dialSprite = CreateCompassDialSprite(256, 15f, 45f);
            Sprite triSprite = CreateTriangleSprite(32);
            Sprite arrowSprite = CreateNavArrowSprite(32);

            _courseCardBorders.Clear();
            _courseCardGlows.Clear();
            _courseCardBgs.Clear();
            var courses = SailingCourseManager.Courses;

            // Upright rounded-rectangle cards: Row 1 has 3 cards, Row 2 has 2 cards centered
            for (int i = 0; i < courses.Length; i++)
            {
                int idx = i;
                Color accent = courseAccents[i % courseAccents.Length];
                string badgeLabel = i < badges.Length ? badges[i] : "COURSE";
                string metaLabel = i < metadata.Length ? metadata[i] : $"{courses[i].waypoints.Length} Marks";

                float xPos;
                float yPos;
                if (_isMobileLayout)
                {
                    // 2-column grid on mobile: (0,1), (2,3), (4 centered)
                    int row = i / 2;
                    int col = i % 2;
                    xPos = (i == 4) ? 0f : (col == 0 ? -168f : 168f);
                    yPos = -224f - row * 252f;
                }
                else
                {
                    bool isRow1 = i < 3;
                    xPos = isRow1 ? (i - 1) * 324f : (i == 3 ? -166f : 166f);
                    yPos = isRow1 ? -220f : -492f;
                }

                var cardRt = CreateRect($"CourseBtn_{i}", card, new Vector2(302, 248));
                cardRt.anchorMin = new Vector2(0.5f, 1f);
                cardRt.anchorMax = new Vector2(0.5f, 1f);
                cardRt.anchoredPosition = new Vector2(xPos, yPos);
                if (_isMobileLayout)
                    cardRt.localScale = Vector3.one * 0.95f;

                var cardImg = cardRt.gameObject.AddComponent<Image>();
                ApplyFrostedGlass(cardImg, new Color(0.035f, 0.060f, 0.105f, 0.94f));
                _courseCardBgs.Add(cardImg);

                // 2px color-coded border + soft outer glow
                var border = cardRt.gameObject.AddComponent<Outline>();
                border.effectColor = new Color(accent.r, accent.g, accent.b, 0.72f);
                border.effectDistance = new Vector2(2f, -2f);
                _courseCardBorders.Add(border);

                var glow = cardRt.gameObject.AddComponent<Shadow>();
                glow.effectColor = new Color(accent.r, accent.g, accent.b, 0.25f);
                glow.effectDistance = new Vector2(0f, -4f);
                _courseCardGlows.Add(glow);

                // Tactical Radar Viewport (#070D17)
                var radarBox = CreateRect("TacticalRadar", cardRt, new Vector2(282, 168));
                radarBox.anchorMin = new Vector2(0.5f, 1f);
                radarBox.anchorMax = new Vector2(0.5f, 1f);
                radarBox.pivot = new Vector2(0.5f, 1f);
                radarBox.anchoredPosition = new Vector2(0f, -8f);
                var radarBg = radarBox.gameObject.AddComponent<Image>();
                radarBg.sprite = _roundedRectSprite;
                radarBg.type = Image.Type.Sliced;
                radarBg.color = new Color(0.027f, 0.051f, 0.090f, 0.98f);
                radarBg.raycastTarget = false;

                // Concentric range rings, degree ticks, cardinals & crosshairs
                var outerDial = CreateRect("RadarDial", radarBox, new Vector2(146, 146));
                var odImg = outerDial.gameObject.AddComponent<Image>();
                odImg.sprite = dialSprite;
                odImg.color = new Color(accent.r, accent.g, accent.b, 0.36f);
                odImg.raycastTarget = false;

                var midRing = CreateRect("RadarMidRing", radarBox, new Vector2(96, 96));
                var mrImg = midRing.gameObject.AddComponent<Image>();
                mrImg.sprite = ringSprite;
                mrImg.color = new Color(0.45f, 0.72f, 0.92f, 0.16f);
                mrImg.raycastTarget = false;

                var innerRing = CreateRect("RadarInnerRing", radarBox, new Vector2(48, 48));
                var irImg = innerRing.gameObject.AddComponent<Image>();
                irImg.sprite = ringSprite;
                irImg.color = new Color(0.45f, 0.72f, 0.92f, 0.14f);
                irImg.raycastTarget = false;

                var hAxis = CreateRect("RadarH", radarBox, new Vector2(142, 1));
                var hImg = hAxis.gameObject.AddComponent<Image>();
                hImg.color = new Color(0.45f, 0.72f, 0.92f, 0.14f);
                hImg.raycastTarget = false;

                var vAxis = CreateRect("RadarV", radarBox, new Vector2(1, 142));
                var vImg = vAxis.gameObject.AddComponent<Image>();
                vImg.color = new Color(0.45f, 0.72f, 0.92f, 0.14f);
                vImg.raycastTarget = false;

                AddRadarCardinal(radarBox, "N", new Vector2(0, 74));
                AddRadarCardinal(radarBox, "E", new Vector2(74, 0));
                AddRadarCardinal(radarBox, "S", new Vector2(0, -74));
                AddRadarCardinal(radarBox, "W", new Vector2(-74, 0));

                // Colored Wind arrow (upper-right) & muted grey Current/Tide arrow (lower-left)
                var windInd = CreateRect("WindArrow", radarBox, new Vector2(14, 14));
                windInd.anchoredPosition = new Vector2(54, 48);
                windInd.localRotation = Quaternion.Euler(0f, 0f, -35f);
                var windIndImg = windInd.gameObject.AddComponent<Image>();
                windIndImg.sprite = arrowSprite;
                windIndImg.color = new Color(accent.r, accent.g, accent.b, 0.85f);
                windIndImg.raycastTarget = false;

                var tideInd = CreateRect("TideArrow", radarBox, new Vector2(12, 12));
                tideInd.anchoredPosition = new Vector2(-54, -48);
                tideInd.localRotation = Quaternion.Euler(0f, 0f, 125f);
                var tideIndImg = tideInd.gameObject.AddComponent<Image>();
                tideIndImg.sprite = arrowSprite;
                tideIndImg.color = new Color(0.55f, 0.62f, 0.70f, 0.65f);
                tideIndImg.raycastTarget = false;

                // Subtle outlined island landmasses for Archipelago Slalom
                if (i == 2)
                {
                    AddRadarIsland(radarBox, new Vector2(-24, 14), new Vector2(22, 16), discSprite, accent);
                    AddRadarIsland(radarBox, new Vector2(26, -12), new Vector2(24, 18), discSprite, accent);
                    AddRadarIsland(radarBox, new Vector2(-6, -30), new Vector2(16, 12), discSprite, accent);
                }

                // Route legs, glowing green start/finish, white waypoints, and boat triangle
                DrawCoursePreviewRoute(radarBox, courses[i].waypoints, accent, discSprite, triSprite);

                // Difficulty Pill Badge in top-right of radar viewport
                var badgeRt = CreateRect("DifficultyBadge", radarBox, new Vector2(92, 18));
                badgeRt.anchorMin = new Vector2(1f, 1f);
                badgeRt.anchorMax = new Vector2(1f, 1f);
                badgeRt.pivot = new Vector2(1f, 1f);
                badgeRt.anchoredPosition = new Vector2(-6f, -6f);
                var badgeImg = badgeRt.gameObject.AddComponent<Image>();
                badgeImg.sprite = _roundedPillSprite;
                badgeImg.type = Image.Type.Sliced;
                badgeImg.color = new Color(accent.r * 0.14f, accent.g * 0.14f, accent.b * 0.14f, 0.90f);
                badgeImg.raycastTarget = false;
                var badgeOut = badgeRt.gameObject.AddComponent<Outline>();
                badgeOut.effectColor = new Color(accent.r, accent.g, accent.b, 0.80f);
                badgeOut.effectDistance = new Vector2(1f, -1f);

                var badgeTxt = CreateLabel("BadgeTxt", badgeRt, Vector2.zero, 9, TextAnchor.MiddleCenter, accent);
                badgeTxt.font = uiFontBold != null ? uiFontBold : _uiFont;
                badgeTxt.rectTransform.sizeDelta = new Vector2(88, 16);
                badgeTxt.raycastTarget = false;
                badgeTxt.text = badgeLabel;

                // Card Footer Strip with crisp accent bar, uppercase title & metadata line
                var footerRt = CreateRect("Footer", cardRt, new Vector2(298, 66));
                footerRt.anchorMin = new Vector2(0.5f, 0f);
                footerRt.anchorMax = new Vector2(0.5f, 0f);
                footerRt.pivot = new Vector2(0.5f, 0f);
                footerRt.anchoredPosition = new Vector2(0f, 2f);
                var footerImg = footerRt.gameObject.AddComponent<Image>();
                footerImg.color = new Color(accent.r * 0.08f + 0.03f, accent.g * 0.08f + 0.05f, accent.b * 0.08f + 0.08f, 0.88f);
                footerImg.raycastTarget = false;

                var barRt = CreateRect("AccentBar", footerRt, new Vector2(298, 3));
                barRt.anchorMin = new Vector2(0.5f, 1f);
                barRt.anchorMax = new Vector2(0.5f, 1f);
                barRt.pivot = new Vector2(0.5f, 1f);
                barRt.anchoredPosition = Vector2.zero;
                var barImg = barRt.gameObject.AddComponent<Image>();
                barImg.color = accent;
                barImg.raycastTarget = false;

                var nameTxt = CreateLabel("Title", footerRt, new Vector2(0f, 10f), 15, TextAnchor.MiddleCenter, Color.white);
                nameTxt.font = uiFontBold != null ? uiFontBold : _uiFont;
                nameTxt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                nameTxt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                nameTxt.rectTransform.sizeDelta = new Vector2(276, 24);
                nameTxt.raycastTarget = false;
                nameTxt.text = courses[i].name.ToUpperInvariant();

                var metaTxt = CreateLabel("Metadata", footerRt, new Vector2(0f, -13f), 11, TextAnchor.MiddleCenter, new Color(0.68f, 0.78f, 0.88f));
                metaTxt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                metaTxt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                metaTxt.rectTransform.sizeDelta = new Vector2(276, 20);
                metaTxt.raycastTarget = false;
                metaTxt.text = metaLabel;

                var btn = cardRt.gameObject.AddComponent<Button>();
                btn.targetGraphic = cardImg;
                var colors = btn.colors;
                colors.normalColor = new Color(0.035f, 0.060f, 0.105f, 0.94f);
                colors.highlightedColor = new Color(0.06f, 0.12f, 0.20f, 0.98f);
                colors.pressedColor = new Color(0.10f, 0.18f, 0.28f, 1f);
                btn.colors = colors;
                btn.onClick.AddListener(() =>
                {
                    if (_selectedCourseIndex == idx)
                        OnCourseChosen(idx);
                    else
                        SelectCourseCard(idx, courseAccents);
                });
            }

            SelectCourseCard(0, courseAccents);

            // Bottom Navigation Bar
            // Secondary Action (Bottom-Left): ESC - Back
            var backRt = CreateRect("BackToBoatBtn", card, new Vector2(170, 42));
            backRt.anchorMin = new Vector2(0f, 0f);
            backRt.anchorMax = new Vector2(0f, 0f);
            backRt.pivot = new Vector2(0f, 0f);
            backRt.anchoredPosition = new Vector2(28f, 22f);
            ApplyRoundedButton(backRt.gameObject.AddComponent<Image>(), new Color(0.06f, 0.09f, 0.14f, 0.88f));
            var backOut = backRt.gameObject.AddComponent<Outline>();
            backOut.effectColor = new Color(0.45f, 0.52f, 0.62f, 0.55f);
            backOut.effectDistance = new Vector2(1.2f, -1.2f);
            var backBtn = backRt.gameObject.AddComponent<Button>();
            backBtn.onClick.AddListener(() =>
            {
                _courseDialog.SetActive(false);
                if (_boatDialog != null) _boatDialog.SetActive(true);
            });
            var backTxt = CreateLabel("BackTxt", backRt, Vector2.zero, 13, TextAnchor.MiddleCenter, new Color(0.84f, 0.88f, 0.94f));
            backTxt.font = uiFontBold != null ? uiFontBold : _uiFont;
            backTxt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            backTxt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            backTxt.rectTransform.sizeDelta = new Vector2(154, 26);
            backTxt.text = "ESC - Back";

            // Primary Action (Bottom-Center): NEXT - CONFIRM COURSE >
            var confirmRt = CreateRect("ConfirmCourseBtn", card, new Vector2(310, 44));
            confirmRt.anchorMin = new Vector2(0.5f, 0f);
            confirmRt.anchorMax = new Vector2(0.5f, 0f);
            confirmRt.pivot = new Vector2(0.5f, 0f);
            confirmRt.anchoredPosition = new Vector2(0f, 21f);
            ApplyRoundedButton(confirmRt.gameObject.AddComponent<Image>(), new Color(0.04f, 0.24f, 0.32f, 0.90f));
            var confirmOut = confirmRt.gameObject.AddComponent<Outline>();
            confirmOut.effectColor = new Color(0.133f, 0.827f, 0.933f, 0.95f);
            confirmOut.effectDistance = new Vector2(1.5f, -1.5f);
            var confirmGlow = confirmRt.gameObject.AddComponent<Shadow>();
            confirmGlow.effectColor = new Color(0.133f, 0.827f, 0.933f, 0.38f);
            confirmGlow.effectDistance = new Vector2(0f, -2f);
            var confirmBtn = confirmRt.gameObject.AddComponent<Button>();
            confirmBtn.onClick.AddListener(() => OnCourseChosen(_selectedCourseIndex));
            var confirmTxt = CreateLabel("ConfirmTxt", confirmRt, Vector2.zero, 14, TextAnchor.MiddleCenter, new Color(0.88f, 0.98f, 1f));
            confirmTxt.font = uiFontBold != null ? uiFontBold : _uiFont;
            confirmTxt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            confirmTxt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            confirmTxt.rectTransform.sizeDelta = new Vector2(290, 28);
            confirmTxt.text = "NEXT - CONFIRM COURSE >";

            // Hidden until the player chooses a boat
            _courseDialog.SetActive(false);
        }

        private void SelectCourseCard(int idx, Color[] accents)
        {
            _selectedCourseIndex = idx;
            for (int i = 0; i < _courseCardBorders.Count; i++)
            {
                bool sel = i == idx;
                Color a = accents[i % accents.Length];
                if (_courseCardBorders[i] != null)
                {
                    _courseCardBorders[i].effectColor = new Color(a.r, a.g, a.b, sel ? 1f : 0.45f);
                    _courseCardBorders[i].effectDistance = sel ? new Vector2(2.5f, -2.5f) : new Vector2(1.5f, -1.5f);
                }
                if (_courseCardGlows[i] != null)
                {
                    _courseCardGlows[i].effectColor = new Color(a.r, a.g, a.b, sel ? 0.48f : 0.14f);
                }
                if (_courseCardBgs[i] != null)
                {
                    _courseCardBgs[i].color = sel
                        ? new Color(0.055f, 0.105f, 0.180f, 0.98f)
                        : new Color(0.035f, 0.060f, 0.105f, 0.92f);
                }
            }
        }

        private void AddRadarCardinal(RectTransform parent, string text, Vector2 pos)
        {
            var lbl = CreateLabel($"RadCard_{text}", parent, pos, 9, TextAnchor.MiddleCenter, new Color(0.58f, 0.70f, 0.82f, 0.85f));
            lbl.font = uiFontBold != null ? uiFontBold : _uiFont;
            lbl.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            lbl.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            lbl.rectTransform.sizeDelta = new Vector2(16, 14);
            lbl.raycastTarget = false;
            lbl.text = text;
        }

        private static void AddRadarIsland(RectTransform parent, Vector2 pos, Vector2 size, Sprite discSprite, Color accent)
        {
            var isl = CreateRect("RadarIsland", parent, size);
            isl.anchoredPosition = pos;
            var img = isl.gameObject.AddComponent<Image>();
            img.sprite = discSprite;
            img.color = new Color(0.08f, 0.16f, 0.14f, 0.85f);
            img.raycastTarget = false;
            var outline = isl.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(accent.r, accent.g, accent.b, 0.50f);
            outline.effectDistance = new Vector2(1f, -1f);
        }

        private static void DrawCoursePreviewRoute(RectTransform mapPreview, Vector3[] waypoints, Color accent, Sprite discSprite, Sprite triSprite)
        {
            if (waypoints == null || waypoints.Length == 0) return;

            float minX = 0f, maxX = 0f, minZ = 0f, maxZ = 0f;
            for (int i = 0; i < waypoints.Length; i++)
            {
                if (waypoints[i].x < minX) minX = waypoints[i].x;
                if (waypoints[i].x > maxX) maxX = waypoints[i].x;
                if (waypoints[i].z < minZ) minZ = waypoints[i].z;
                if (waypoints[i].z > maxZ) maxZ = waypoints[i].z;
            }
            Vector2 center = new Vector2((minX + maxX) * 0.5f, (minZ + maxZ) * 0.5f);
            float maxR = Mathf.Max(Vector2.Distance(Vector2.zero, center), 60f);
            for (int i = 0; i < waypoints.Length; i++)
            {
                float d = Vector2.Distance(new Vector2(waypoints[i].x, waypoints[i].z), center);
                if (d > maxR) maxR = d;
            }
            float scale = 56f / maxR;

            Vector2 prev = -center * scale;
            for (int i = 0; i < waypoints.Length; i++)
            {
                Vector2 pt = (new Vector2(waypoints[i].x, waypoints[i].z) - center) * scale;
                float dist = Vector2.Distance(prev, pt);
                if (dist > 1f)
                {
                    if (i % 2 == 0)
                    {
                        var leg = CreateRect($"PreviewLeg_{i}", mapPreview, new Vector2(dist, 2f));
                        leg.anchoredPosition = (prev + pt) * 0.5f;
                        float angle = Mathf.Atan2(pt.y - prev.y, pt.x - prev.x) * Mathf.Rad2Deg;
                        leg.localRotation = Quaternion.Euler(0f, 0f, angle);
                        var legImg = leg.gameObject.AddComponent<Image>();
                        legImg.color = new Color(accent.r, accent.g, accent.b, 0.78f);
                        legImg.raycastTarget = false;
                    }
                    else
                    {
                        Vector2 dir = (pt - prev) / dist;
                        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                        for (float d = 2f; d < dist - 2f; d += 7f)
                        {
                            float len = Mathf.Min(4f, dist - 2f - d);
                            if (len <= 1f) break;
                            var seg = CreateRect($"PreviewDash_{i}_{d:F0}", mapPreview, new Vector2(len, 1.8f));
                            seg.anchoredPosition = prev + dir * (d + len * 0.5f);
                            seg.localRotation = Quaternion.Euler(0f, 0f, angle);
                            var sImg = seg.gameObject.AddComponent<Image>();
                            sImg.color = new Color(0.92f, 0.96f, 1f, 0.72f);
                            sImg.raycastTarget = false;
                        }
                    }
                }
                prev = pt;
            }

            // Glowing green circular start/finish marker + directional boat triangle
            Vector2 startPt = -center * scale;
            var startDot = CreateRect("StartDot", mapPreview, new Vector2(10, 10));
            startDot.anchoredPosition = startPt;
            var stImg = startDot.gameObject.AddComponent<Image>();
            stImg.sprite = discSprite;
            stImg.color = new Color(0.22f, 0.95f, 0.52f, 1f);
            stImg.raycastTarget = false;

            var boatTri = CreateRect("PreviewBoat", mapPreview, new Vector2(9, 12));
            boatTri.anchoredPosition = startPt + new Vector2(0f, 8f);
            if (waypoints.Length > 0)
            {
                Vector2 firstPt = (new Vector2(waypoints[0].x, waypoints[0].z) - center) * scale;
                Vector2 toFirst = firstPt - startPt;
                if (toFirst.sqrMagnitude > 0.1f)
                    boatTri.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(toFirst.y, toFirst.x) * Mathf.Rad2Deg - 90f);
            }
            var btImg = boatTri.gameObject.AddComponent<Image>();
            btImg.sprite = triSprite;
            btImg.color = new Color(0.28f, 0.95f, 1f, 1f);
            btImg.raycastTarget = false;

            // Luminous white waypoint nodes
            for (int i = 0; i < waypoints.Length; i++)
            {
                Vector2 pt = (new Vector2(waypoints[i].x, waypoints[i].z) - center) * scale;
                var dot = CreateRect($"WpDot_{i}", mapPreview, new Vector2(7, 7));
                dot.anchoredPosition = pt;
                var dImg = dot.gameObject.AddComponent<Image>();
                dImg.sprite = discSprite;
                dImg.color = Color.white;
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
            if (_instructionsDialog != null)
            {
                Time.timeScale = 0f;
                _instructionsDialog.SetActive(true);
            }
        }

        private void StartRaceFromInstructions()
        {
            if (_instructionsDialog != null) _instructionsDialog.SetActive(false);
            Time.timeScale = 1f;
        }

        private void BackFromInstructionsToCourses()
        {
            if (_instructionsDialog != null) _instructionsDialog.SetActive(false);
            Time.timeScale = 1f;
            if (_courseDialog != null) _courseDialog.SetActive(true);
        }

        private void BuildInstructionsDialog(Transform canvasTransform)
        {
            _instructionsDialog = new GameObject("InstructionsDialog", typeof(RectTransform));
            _instructionsDialog.transform.SetParent(canvasTransform, false);
            var backdropRt = _instructionsDialog.GetComponent<RectTransform>();
            backdropRt.anchorMin = Vector2.zero;
            backdropRt.anchorMax = Vector2.one;
            backdropRt.offsetMin = Vector2.zero;
            backdropRt.offsetMax = Vector2.zero;
            _instructionsDialog.AddComponent<Image>().color = new Color(0.015f, 0.035f, 0.070f, 0.86f);

            bool portraitMobile = _isMobileLayout && Screen.width < Screen.height;
            var card = CreateRect("InstructionsCard", _instructionsDialog.transform, portraitMobile ? new Vector2(720, 860) : new Vector2(880, 560));
            ApplyHudPanelStyle(card.gameObject.AddComponent<Image>(), new Color(0.039f, 0.067f, 0.110f, 0.94f));

            var title = CreateLabel("InstrTitle", card, new Vector2(0, -32), 26, TextAnchor.MiddleCenter, new Color(0.984f, 0.749f, 0.141f));
            title.font = uiFontBold != null ? uiFontBold : _uiFont;
            title.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            title.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            title.rectTransform.sizeDelta = new Vector2(680, 38);
            title.verticalOverflow = VerticalWrapMode.Overflow;
            title.text = "SAILING BRIEFING & CONTROLS";

            var sub = CreateLabel("InstrSub", card, new Vector2(0, -64), 13, TextAnchor.MiddleCenter, new Color(0.62f, 0.76f, 0.88f));
            sub.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            sub.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            sub.rectTransform.sizeDelta = new Vector2(680, 22);
            sub.text = "Step 3 of 3 • Review controls and race rules before setting sail";

            // Visual Guide Image (top on portrait mobile, left on desktop)
            var imgBox = CreateRect("InstrImageBox", card, portraitMobile ? new Vector2(640, 300) : new Vector2(360, 340));
            imgBox.anchorMin = new Vector2(0.5f, 1f);
            imgBox.anchorMax = new Vector2(0.5f, 1f);
            imgBox.anchoredPosition = portraitMobile ? new Vector2(0f, -242f) : new Vector2(-224f, -272f);
            var boxBg = imgBox.gameObject.AddComponent<Image>();
            boxBg.sprite = _roundedRectSprite;
            boxBg.type = Image.Type.Sliced;
            boxBg.color = new Color(0.025f, 0.05f, 0.09f, 0.95f);
            var boxOut = imgBox.gameObject.AddComponent<Outline>();
            boxOut.effectColor = new Color(0.133f, 0.827f, 0.933f, 0.45f);
            boxOut.effectDistance = new Vector2(1.2f, -1.2f);

            if (instructionsGuideSprite != null)
            {
                var guideRt = CreateRect("GuideSprite", imgBox, Vector2.zero);
                guideRt.anchorMin = Vector2.zero;
                guideRt.anchorMax = Vector2.one;
                guideRt.offsetMin = new Vector2(8, 8);
                guideRt.offsetMax = new Vector2(-8, -8);
                var gImg = guideRt.gameObject.AddComponent<Image>();
                gImg.sprite = instructionsGuideSprite;
                gImg.preserveAspect = true;
                gImg.raycastTarget = false;
            }
            else
            {
                // Procedural tactical sailing visual guide
                var diaRing = CreateRect("GuideRing", imgBox, new Vector2(220, 220));
                var drImg = diaRing.gameObject.AddComponent<Image>();
                drImg.sprite = CreateCompassDialSprite(256, 15f, 45f);
                drImg.color = new Color(0.35f, 0.78f, 0.96f, 0.45f);
                drImg.raycastTarget = false;

                var noGo = CreateRect("GuideNoGo", imgBox, new Vector2(190, 190));
                var ngImg = noGo.gameObject.AddComponent<Image>();
                ngImg.sprite = CreateNoGoWedgeSprite(256);
                ngImg.color = new Color(0.96f, 0.34f, 0.28f, 0.48f);
                ngImg.raycastTarget = false;

                var noGoLbl = CreateLabel("NoGoLbl", imgBox, new Vector2(0, 62), 10, TextAnchor.MiddleCenter, new Color(1f, 0.52f, 0.44f));
                noGoLbl.font = uiFontBold != null ? uiFontBold : _uiFont;
                noGoLbl.rectTransform.sizeDelta = new Vector2(120, 18);
                noGoLbl.raycastTarget = false;
                noGoLbl.text = "NO-GO ZONE";

                var windLbl = CreateLabel("WindLbl", imgBox, new Vector2(0, 118), 11, TextAnchor.MiddleCenter, new Color(0.35f, 0.92f, 1f));
                windLbl.font = uiFontBold != null ? uiFontBold : _uiFont;
                windLbl.rectTransform.sizeDelta = new Vector2(140, 18);
                windLbl.raycastTarget = false;
                windLbl.text = "▼  WIND";

                var markDot = CreateRect("GuideMark", imgBox, new Vector2(18, 18));
                markDot.anchoredPosition = new Vector2(68, 36);
                var mdImg = markDot.gameObject.AddComponent<Image>();
                mdImg.sprite = CreateDiscSprite(32);
                mdImg.color = new Color(1f, 0.82f, 0.22f, 1f);
                mdImg.raycastTarget = false;

                var markRing = CreateRect("GuideMarkRing", imgBox, new Vector2(30, 30));
                markRing.anchoredPosition = new Vector2(68, 36);
                var mrImg = markRing.gameObject.AddComponent<Image>();
                mrImg.sprite = CreateRingSprite(64, 2);
                mrImg.color = new Color(1f, 0.82f, 0.22f, 0.85f);
                mrImg.raycastTarget = false;

                var markLbl = CreateLabel("MarkLbl", imgBox, new Vector2(96, 12), 10, TextAnchor.MiddleCenter, new Color(1f, 0.84f, 0.28f));
                markLbl.font = uiFontBold != null ? uiFontBold : _uiFont;
                markLbl.rectTransform.sizeDelta = new Vector2(100, 16);
                markLbl.raycastTarget = false;
                markLbl.text = "TARGET BUOY";

                var boatTri = CreateRect("GuideBoat", imgBox, new Vector2(20, 26));
                boatTri.anchoredPosition = new Vector2(-18, -32);
                boatTri.localRotation = Quaternion.Euler(0f, 0f, -52f);
                var btImg = boatTri.gameObject.AddComponent<Image>();
                btImg.sprite = CreateTriangleSprite(32);
                btImg.color = new Color(0.28f, 0.95f, 1f, 1f);
                btImg.raycastTarget = false;

                var legLine = CreateRect("GuideLeg", imgBox, new Vector2(92, 2.5f));
                legLine.anchoredPosition = new Vector2(26, 4);
                legLine.localRotation = Quaternion.Euler(0f, 0f, 38f);
                var llImg = legLine.gameObject.AddComponent<Image>();
                llImg.color = new Color(0.35f, 0.92f, 1f, 0.65f);
                llImg.raycastTarget = false;
            }

            // Bullet Instructions Panel (bottom on portrait mobile, right on desktop)
            string controlsText = _isMobileLayout
                ? "<color=#22D3EE><b>TOUCH CONTROLS</b></color>\n" +
                  "• <b>Helm Wheel (Center):</b> Spin left/right to steer.\n" +
                  "• <b>Speed Gauge (Left):</b> Slide up/down for throttle or reverse.\n" +
                  "• <b>CAM Button:</b> Tap below Course Map to cycle camera.\n\n" +
                  "<color=#FBBF24><b>RACE & SURVIVAL RULES</b></color>\n" +
                  "• Round the <b>Gold Target Buoy</b> in order on the radar.\n" +
                  "• Avoid the red <b>No-Go Zone</b> (sails luff & lose speed).\n" +
                  "• Keep heel below <b>50°</b> & dodge obstacles to protect Hull HP."
                : "<color=#22D3EE><b>KEYBOARD & MOUSE CONTROLS</b></color>\n" +
                  "• <b>W / S</b> or <b>↑ / ↓:</b> Adjust Throttle / Reverse.\n" +
                  "• <b>A / D</b> or <b>← / →:</b> Steer Rudder Port / Starboard.\n" +
                  "• <b>C</b> or <b>1–4:</b> Cycle Camera  |  <b>Mouse Drag:</b> Orbit.\n" +
                  "• <b>Esc / P:</b> Pause  |  <b>R:</b> Quick Restart.\n\n" +
                  "<color=#FBBF24><b>RACE & SURVIVAL RULES</b></color>\n" +
                  "• Round the <b>Gold Target Buoy</b> in order on the Course Map.\n" +
                  "• Stay out of the red <b>No-Go Zone</b> (sails luff & lose speed).\n" +
                  "• Keep heel below <b>50°</b> & avoid buoys/debris to protect Hull HP.";

            var rulesLbl = CreateLabel("InstrRules", card,
                portraitMobile ? new Vector2(0f, -568f) : new Vector2(194f, -272f),
                portraitMobile ? 16 : 14, TextAnchor.UpperLeft, Color.white);
            rulesLbl.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            rulesLbl.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            rulesLbl.rectTransform.sizeDelta = portraitMobile ? new Vector2(630, 300) : new Vector2(420, 340);
            rulesLbl.verticalOverflow = VerticalWrapMode.Overflow;
            rulesLbl.text = controlsText;

            // Bottom Navigation: Back to Courses + START RACE >
            var backRt = CreateRect("InstrBackBtn", card, new Vector2(184, 44));
            backRt.anchorMin = new Vector2(0.5f, 0f);
            backRt.anchorMax = new Vector2(0.5f, 0f);
            backRt.anchoredPosition = new Vector2(-148f, 44f);
            ApplyRoundedButton(backRt.gameObject.AddComponent<Image>(), new Color(0.08f, 0.12f, 0.18f, 0.92f));
            var backOut = backRt.gameObject.AddComponent<Outline>();
            backOut.effectColor = new Color(0.50f, 0.58f, 0.68f, 0.55f);
            backOut.effectDistance = new Vector2(1.2f, -1.2f);
            backRt.gameObject.AddComponent<Button>().onClick.AddListener(BackFromInstructionsToCourses);
            var backTxt = CreateLabel("BackTxt", backRt, Vector2.zero, 13, TextAnchor.MiddleCenter, new Color(0.84f, 0.90f, 0.96f));
            backTxt.font = uiFontBold != null ? uiFontBold : _uiFont;
            backTxt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            backTxt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            backTxt.rectTransform.sizeDelta = new Vector2(168, 26);
            backTxt.text = "← COURSES";

            var startRt = CreateRect("StartRaceBtn", card, new Vector2(260, 46));
            startRt.anchorMin = new Vector2(0.5f, 0f);
            startRt.anchorMax = new Vector2(0.5f, 0f);
            startRt.anchoredPosition = new Vector2(104f, 44f);
            ApplyRoundedButton(startRt.gameObject.AddComponent<Image>(), new Color(0.04f, 0.28f, 0.34f, 0.95f));
            var startOut = startRt.gameObject.AddComponent<Outline>();
            startOut.effectColor = new Color(0.133f, 0.827f, 0.933f, 0.95f);
            startOut.effectDistance = new Vector2(1.5f, -1.5f);
            startRt.gameObject.AddComponent<Button>().onClick.AddListener(StartRaceFromInstructions);
            var startTxt = CreateLabel("StartTxt", startRt, Vector2.zero, 15, TextAnchor.MiddleCenter, new Color(0.90f, 1f, 1f));
            startTxt.font = uiFontBold != null ? uiFontBold : _uiFont;
            startTxt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            startTxt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            startTxt.rectTransform.sizeDelta = new Vector2(240, 28);
            startTxt.text = "START RACE >";

            _instructionsDialog.SetActive(false);
        }

        private void BuildTopHealthScore(Transform canvasTransform)
        {
            var topPanel = CreateRect("TopHealthScorePanel", canvasTransform, new Vector2(720, 76));
            topPanel.anchorMin = new Vector2(0.5f, 1f);
            topPanel.anchorMax = new Vector2(0.5f, 1f);
            topPanel.pivot = new Vector2(0.5f, 1f);
            if (_isMobileLayout)
            {
                topPanel.anchoredPosition = new Vector2(-54f, -(_safeTop + 8f));
                topPanel.localScale = Vector3.one * 0.72f;
            }
            else
            {
                topPanel.anchoredPosition = new Vector2(0f, -14f);
            }
            ApplyHudPanelStyle(topPanel.gameObject.AddComponent<Image>(), new Color(0.039f, 0.067f, 0.110f, 0.84f));

            // Left: Shield icon + HULL label + 100/100 + glowing green pill outline + 5-segment health bar
            var shieldRt = CreateRect("HullShieldIcon", topPanel, new Vector2(18, 18));
            shieldRt.anchorMin = new Vector2(0.5f, 1f);
            shieldRt.anchorMax = new Vector2(0.5f, 1f);
            shieldRt.anchoredPosition = new Vector2(-326, -19);
            var shieldImg = shieldRt.gameObject.AddComponent<Image>();
            shieldImg.sprite = CreateShieldIconSprite(32);
            shieldImg.color = new Color(0.36f, 0.90f, 0.72f, 1f);

            var hullLbl = CreateLabel("HullLbl", topPanel, new Vector2(-282, -19), 13, TextAnchor.MiddleLeft, new Color(0.36f, 0.90f, 0.72f));
            hullLbl.font = uiFontBold != null ? uiFontBold : _uiFont;
            hullLbl.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            hullLbl.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            hullLbl.rectTransform.sizeDelta = new Vector2(60, 22);
            hullLbl.text = "HULL";

            _healthText = CreateLabel("HealthText", topPanel, new Vector2(-180, -19), 14, TextAnchor.MiddleRight, Color.white);
            _healthText.font = uiFontBold != null ? uiFontBold : _uiFont;
            _healthText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            _healthText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _healthText.rectTransform.sizeDelta = new Vector2(100, 22);

            // Glowing green pill outline around the 5 segments
            var hpOutlineRt = CreateRect("HpPillOutline", topPanel, new Vector2(214, 22));
            hpOutlineRt.anchorMin = new Vector2(0.5f, 1f);
            hpOutlineRt.anchorMax = new Vector2(0.5f, 1f);
            hpOutlineRt.anchoredPosition = new Vector2(-232f, -48f);
            var hpOutlineImg = hpOutlineRt.gameObject.AddComponent<Image>();
            hpOutlineImg.sprite = _roundedPillSprite;
            hpOutlineImg.type = Image.Type.Sliced;
            hpOutlineImg.color = new Color(0.04f, 0.12f, 0.10f, 0.85f);
            var hpGlow = hpOutlineRt.gameObject.AddComponent<Outline>();
            hpGlow.effectColor = new Color(0.28f, 0.92f, 0.58f, 0.75f);
            hpGlow.effectDistance = new Vector2(1.2f, -1.2f);

            for (int i = 0; i < 5; i++)
            {
                var segRt = CreateRect($"HpSeg_{i}", hpOutlineRt, new Vector2(37, 14));
                segRt.anchoredPosition = new Vector2(-82f + i * 41f, 0f);
                var segImg = segRt.gameObject.AddComponent<Image>();
                segImg.sprite = _roundedPillSprite;
                segImg.type = Image.Type.Sliced;
                segImg.color = new Color(0.28f, 0.92f, 0.58f, 0.95f);
                _healthSegments[i] = segImg;
            }

            // Center: Recessed Session Banner tab (RACE IN PROGRESS)
            var centerTab = CreateRect("RaceStateTab", topPanel, new Vector2(226, 32));
            centerTab.anchorMin = new Vector2(0.5f, 1f);
            centerTab.anchorMax = new Vector2(0.5f, 1f);
            centerTab.anchoredPosition = new Vector2(-10f, -20f);
            var tabImg = centerTab.gameObject.AddComponent<Image>();
            tabImg.sprite = _roundedPillSprite;
            tabImg.type = Image.Type.Sliced;
            tabImg.color = new Color(0.06f, 0.11f, 0.18f, 0.90f);
            var tabOutline = centerTab.gameObject.AddComponent<Outline>();
            tabOutline.effectColor = new Color(0.45f, 0.75f, 0.95f, 0.32f);
            tabOutline.effectDistance = new Vector2(1f, -1f);

            _raceStateText = CreateLabel("RaceStateText", centerTab, Vector2.zero, 13, TextAnchor.MiddleCenter, new Color(0.84f, 0.92f, 0.98f));
            _raceStateText.font = uiFontBold != null ? uiFontBold : _uiFont;
            _raceStateText.rectTransform.sizeDelta = new Vector2(210, 26);
            _raceStateText.text = "RACE IN PROGRESS";

            // Right: Gold Trophy + SCORE + vertical divider + LAP 1 / 1
            var trophyRt = CreateRect("TrophyIcon", topPanel, new Vector2(18, 18));
            trophyRt.anchorMin = new Vector2(0.5f, 1f);
            trophyRt.anchorMax = new Vector2(0.5f, 1f);
            trophyRt.anchoredPosition = new Vector2(138, -20);
            var trophyImg = trophyRt.gameObject.AddComponent<Image>();
            trophyImg.sprite = CreateTrophyIconSprite(32);
            trophyImg.color = new Color(1f, 0.82f, 0.28f, 1f);

            var scoreLbl = CreateLabel("ScoreLbl", topPanel, new Vector2(186, -20), 12, TextAnchor.MiddleLeft, new Color(1f, 0.80f, 0.25f));
            scoreLbl.font = uiFontBold != null ? uiFontBold : _uiFont;
            scoreLbl.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            scoreLbl.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            scoreLbl.rectTransform.sizeDelta = new Vector2(74, 20);
            scoreLbl.text = "SCORE";

            _scoreText = CreateLabel("ScoreText", topPanel, new Vector2(174, -48), 22, TextAnchor.MiddleCenter, new Color(1f, 0.82f, 0.28f));
            _scoreText.font = uiFontBold != null ? uiFontBold : _uiFont;
            _scoreText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            _scoreText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _scoreText.rectTransform.sizeDelta = new Vector2(100, 32);
            _scoreText.verticalOverflow = VerticalWrapMode.Overflow;

            var rightDiv = CreateRect("RightDivider", topPanel, new Vector2(1.5f, 44));
            rightDiv.anchorMin = new Vector2(0.5f, 1f);
            rightDiv.anchorMax = new Vector2(0.5f, 1f);
            rightDiv.anchoredPosition = new Vector2(236, -38);
            rightDiv.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.16f);

            var lapLbl = CreateLabel("LapLbl", topPanel, new Vector2(288, -20), 12, TextAnchor.MiddleCenter, new Color(0.62f, 0.76f, 0.88f));
            lapLbl.font = uiFontBold != null ? uiFontBold : _uiFont;
            lapLbl.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            lapLbl.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            lapLbl.rectTransform.sizeDelta = new Vector2(80, 20);
            lapLbl.text = "LAP";

            _lapText = CreateLabel("LapText", topPanel, new Vector2(288, -48), 18, TextAnchor.MiddleCenter, Color.white);
            _lapText.font = uiFontBold != null ? uiFontBold : _uiFont;
            _lapText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            _lapText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _lapText.rectTransform.sizeDelta = new Vector2(80, 28);
            _lapText.text = "1 / 1";

            _eventToastText = CreateLabel("EventToast", canvasTransform, new Vector2(0f, -104f), 20, TextAnchor.MiddleCenter, Color.white);
            _eventToastText.font = uiFontBold != null ? uiFontBold : _uiFont;
            _eventToastText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            _eventToastText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _eventToastText.rectTransform.sizeDelta = new Vector2(620, 34);
            _eventToastText.fontStyle = FontStyle.Bold;
        }

        private void BuildMobileControls(Transform canvasTransform)
        {
            var rigGo = new GameObject("MobileControlsRig");
            _mobileRig = rigGo.AddComponent<MobileControlsRig>();
            _mobileRig.Initialize(boatWheelPrefab);

            _mobileControlsRoot = new GameObject("MobileControlsOverlay", typeof(RectTransform));
            _mobileControlsRoot.transform.SetParent(canvasTransform, false);
            var rootRt = _mobileControlsRoot.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            // 1. Bottom-Center: Larger 3D Spin Wheel for steering
            var wheelPanel = CreateRect("MobileWheelPanel", _mobileControlsRoot.transform, new Vector2(286, 286));
            wheelPanel.anchorMin = new Vector2(0.5f, 0f);
            wheelPanel.anchorMax = new Vector2(0.5f, 0f);
            wheelPanel.pivot = new Vector2(0.5f, 0f);
            wheelPanel.anchoredPosition = new Vector2(0f, _safeBottom + 16f);

            var wheelBacking = wheelPanel.gameObject.AddComponent<Image>();
            wheelBacking.sprite = CreateDiscSprite(128);
            wheelBacking.color = new Color(0.039f, 0.067f, 0.110f, 0.74f);
            var wheelRing = CreateRect("WheelRim", wheelPanel, new Vector2(286, 286));
            var wheelRingImg = wheelRing.gameObject.AddComponent<Image>();
            wheelRingImg.sprite = CreateRingSprite(128, 2);
            wheelRingImg.color = new Color(0.133f, 0.827f, 0.933f, 0.60f);
            wheelRingImg.raycastTarget = false;

            var wheelRawRt = CreateRect("WheelRender", wheelPanel, new Vector2(262, 262));
            var wheelRaw = wheelRawRt.gameObject.AddComponent<RawImage>();
            wheelRaw.texture = _mobileRig.WheelTexture;
            wheelRaw.raycastTarget = false;

            _mobileWheelWidget = wheelPanel.gameObject.AddComponent<MobileSpinWheelWidget>();

            var wheelPill = CreateRect("WheelReadoutPill", wheelPanel, new Vector2(134, 26));
            wheelPill.anchorMin = new Vector2(0.5f, 0f);
            wheelPill.anchorMax = new Vector2(0.5f, 0f);
            wheelPill.anchoredPosition = new Vector2(0f, 10f);
            var wpImg = wheelPill.gameObject.AddComponent<Image>();
            wpImg.sprite = _roundedPillSprite;
            wpImg.type = Image.Type.Sliced;
            wpImg.color = new Color(0.04f, 0.08f, 0.14f, 0.90f);
            wpImg.raycastTarget = false;

            _mobileWheelReadout = CreateLabel("WheelReadout", wheelPill, Vector2.zero, 12, TextAnchor.MiddleCenter, new Color(0.35f, 0.90f, 1f));
            _mobileWheelReadout.font = uiFontBold != null ? uiFontBold : _uiFont;
            _mobileWheelReadout.rectTransform.sizeDelta = new Vector2(126, 22);
            _mobileWheelReadout.raycastTarget = false;
            _mobileWheelReadout.text = "HELM  C 0°";

            // 2. Bottom-Left Corner: Larger Vertical Speed Gauge to set boat speed
            var gaugePanel = CreateRect("MobileSpeedGaugePanel", _mobileControlsRoot.transform, new Vector2(128, 286));
            gaugePanel.anchorMin = new Vector2(0f, 0f);
            gaugePanel.anchorMax = new Vector2(0f, 0f);
            gaugePanel.pivot = new Vector2(0f, 0f);
            gaugePanel.anchoredPosition = new Vector2(_safeLeft + 18f, _safeBottom + 16f);
            ApplyHudPanelStyle(gaugePanel.gameObject.AddComponent<Image>(), new Color(0.039f, 0.067f, 0.110f, 0.84f));

            var gaugeHdr = CreateLabel("GaugeHdr", gaugePanel, new Vector2(0f, -16f), 12, TextAnchor.MiddleCenter, new Color(0.62f, 0.78f, 0.92f));
            gaugeHdr.font = uiFontBold != null ? uiFontBold : _uiFont;
            gaugeHdr.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            gaugeHdr.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            gaugeHdr.rectTransform.sizeDelta = new Vector2(110, 20);
            gaugeHdr.raycastTarget = false;
            gaugeHdr.text = "SPEED";

            // Vertical gauge track
            var trackRt = CreateRect("SpeedGaugeTrack", gaugePanel, new Vector2(30, 188));
            trackRt.anchoredPosition = new Vector2(14f, 0f);
            var trackImg = trackRt.gameObject.AddComponent<Image>();
            trackImg.sprite = _roundedPillSprite;
            trackImg.type = Image.Type.Sliced;
            trackImg.color = new Color(0.02f, 0.05f, 0.10f, 0.95f);
            var trackOut = trackRt.gameObject.AddComponent<Outline>();
            trackOut.effectColor = new Color(0.32f, 0.75f, 0.96f, 0.45f);
            trackOut.effectDistance = new Vector2(1f, -1f);

            // Fill bar from bottom up
            _mobileGaugeFill = CreateRect("SpeedGaugeFill", trackRt, Vector2.zero);
            _mobileGaugeFill.anchorMin = Vector2.zero;
            _mobileGaugeFill.anchorMax = new Vector2(1f, 0.63f);
            _mobileGaugeFill.offsetMin = new Vector2(3f, 3f);
            _mobileGaugeFill.offsetMax = new Vector2(-3f, -3f);
            _mobileGaugeFillImg = _mobileGaugeFill.gameObject.AddComponent<Image>();
            _mobileGaugeFillImg.sprite = _roundedPillSprite;
            _mobileGaugeFillImg.type = Image.Type.Sliced;
            _mobileGaugeFillImg.color = new Color(0.22f, 0.88f, 0.98f, 0.92f);
            _mobileGaugeFillImg.raycastTarget = false;

            // Horizontal thumb marker
            _mobileGaugeThumb = CreateRect("SpeedGaugeThumb", trackRt, new Vector2(38, 10));
            _mobileGaugeThumb.anchorMin = new Vector2(0.5f, 0.63f);
            _mobileGaugeThumb.anchorMax = new Vector2(0.5f, 0.63f);
            _mobileGaugeThumb.anchoredPosition = Vector2.zero;
            var thumbImg = _mobileGaugeThumb.gameObject.AddComponent<Image>();
            thumbImg.sprite = _roundedPillSprite;
            thumbImg.type = Image.Type.Sliced;
            thumbImg.color = new Color(1f, 0.82f, 0.28f, 1f);
            thumbImg.raycastTarget = false;

            // Tick labels along left side of gauge (100, 50, 0, R)
            string[] tickLabels = { "100", "50", "0", "R" };
            float[] tickNorms = { 1.0f, 0.63f, 0.26f, 0.0f };
            for (int t = 0; t < tickLabels.Length; t++)
            {
                float yOff = Mathf.Lerp(-86f, 86f, tickNorms[t]);
                var tickLbl = CreateLabel($"GaugeTick_{t}", gaugePanel, new Vector2(-28f, yOff), 10, TextAnchor.MiddleRight, new Color(0.58f, 0.72f, 0.85f));
                tickLbl.rectTransform.sizeDelta = new Vector2(34, 14);
                tickLbl.raycastTarget = false;
                tickLbl.text = tickLabels[t];

                var tickLine = CreateRect($"GaugeLine_{t}", gaugePanel, new Vector2(8, 1.5f));
                tickLine.anchoredPosition = new Vector2(-5f, yOff);
                var tlImg = tickLine.gameObject.AddComponent<Image>();
                tlImg.color = new Color(0.58f, 0.72f, 0.85f, 0.65f);
                tlImg.raycastTarget = false;
            }

            _mobileThrottleWidget = gaugePanel.gameObject.AddComponent<MobileThrottleWidget>();
            _mobileThrottleWidget.trackRect = trackRt;

            _mobileThrottleReadout = CreateLabel("ThrottleReadout", gaugePanel, new Vector2(0f, 18f), 14, TextAnchor.MiddleCenter, new Color(0.35f, 0.92f, 1f));
            _mobileThrottleReadout.font = uiFontBold != null ? uiFontBold : _uiFont;
            _mobileThrottleReadout.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            _mobileThrottleReadout.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            _mobileThrottleReadout.rectTransform.sizeDelta = new Vector2(110, 24);
            _mobileThrottleReadout.raycastTarget = false;
            _mobileThrottleReadout.text = "50%";

            // 3. Camera Button with Camera Icon directly below the Map HUD
            var camBtnRt = CreateRect("MobileCamButton", canvasTransform, new Vector2(116, 40));
            camBtnRt.anchorMin = new Vector2(0f, 1f);
            camBtnRt.anchorMax = new Vector2(0f, 1f);
            camBtnRt.pivot = new Vector2(0f, 1f);
            camBtnRt.anchoredPosition = new Vector2(_safeLeft + 16f, -(_safeTop + 362f));
            ApplyHudPanelStyle(camBtnRt.gameObject.AddComponent<Image>(), new Color(0.039f, 0.067f, 0.110f, 0.86f));
            camBtnRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                var cam = Camera.main != null ? Camera.main.GetComponent<SailboatCamera>() : null;
                if (cam != null)
                    cam.mode = (SailboatCamera.CameraMode)(((int)cam.mode + 1) % 4);
            });

            var camIconRt = CreateRect("CamIcon", camBtnRt, new Vector2(20, 20));
            camIconRt.anchoredPosition = new Vector2(-26f, 0f);
            var camIconImg = camIconRt.gameObject.AddComponent<Image>();
            camIconImg.sprite = CreateCameraIconSprite(32);
            camIconImg.color = new Color(0.35f, 0.90f, 1f, 1f);
            camIconImg.raycastTarget = false;

            var camTxt = CreateLabel("CamBtnTxt", camBtnRt, new Vector2(14f, 0f), 13, TextAnchor.MiddleCenter, Color.white);
            camTxt.font = uiFontBold != null ? uiFontBold : _uiFont;
            camTxt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            camTxt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            camTxt.rectTransform.sizeDelta = new Vector2(64, 24);
            camTxt.raycastTarget = false;
            camTxt.text = "CAM";
            _mobileCamButton = camBtnRt.gameObject;
            _mobileCamButton.SetActive(false);

            _mobileControlsRoot.SetActive(false);
        }

        private void BuildLeftMinimap(Transform canvasTransform)
        {
            var mapPanel = CreateRect("LeftMapPanel", canvasTransform, new Vector2(268, 382));
            if (_isMobileLayout)
            {
                // Dock top-left below health bar & safe area so bottom-left stays clear for Speed Gauge
                mapPanel.anchorMin = new Vector2(0f, 1f);
                mapPanel.anchorMax = new Vector2(0f, 1f);
                mapPanel.pivot = new Vector2(0f, 1f);
                mapPanel.anchoredPosition = new Vector2(_safeLeft + 16f, -(_safeTop + 78f));
                mapPanel.localScale = Vector3.one * 0.72f;
            }
            else
            {
                mapPanel.anchorMin = new Vector2(0f, 0f);
                mapPanel.anchorMax = new Vector2(0f, 0f);
                mapPanel.pivot = new Vector2(0f, 0f);
                mapPanel.anchoredPosition = new Vector2(24f, 24f);
            }
            ApplyHudPanelStyle(mapPanel.gameObject.AddComponent<Image>(), new Color(0.039f, 0.067f, 0.110f, 0.84f));

            // Top-left header pill with folded-map icon
            var hdrPill = CreateRect("MapHeaderPill", mapPanel, new Vector2(142, 28));
            hdrPill.anchorMin = new Vector2(0f, 1f);
            hdrPill.anchorMax = new Vector2(0f, 1f);
            hdrPill.pivot = new Vector2(0f, 1f);
            hdrPill.anchoredPosition = new Vector2(12f, -10f);
            ApplyRoundedButton(hdrPill.gameObject.AddComponent<Image>(), new Color(0.06f, 0.20f, 0.30f, 0.88f));
            var hdrOutline = hdrPill.gameObject.AddComponent<Outline>();
            hdrOutline.effectColor = new Color(0.35f, 0.82f, 1f, 0.45f);
            hdrOutline.effectDistance = new Vector2(1f, -1f);

            var mapIconRt = CreateRect("MapIcon", hdrPill, new Vector2(16, 16));
            mapIconRt.anchoredPosition = new Vector2(-48f, 0f);
            var mapIconImg = mapIconRt.gameObject.AddComponent<Image>();
            mapIconImg.sprite = CreateMapIconSprite(32);
            mapIconImg.color = new Color(0.45f, 0.88f, 1f, 1f);

            var title = CreateLabel("MapHeader", hdrPill, new Vector2(10f, 0f), 12, TextAnchor.MiddleCenter, new Color(0.45f, 0.88f, 1f));
            title.font = uiFontBold != null ? uiFontBold : _uiFont;
            title.rectTransform.sizeDelta = new Vector2(108, 22);
            title.text = "COURSE MAP";

            // Circular Radar Area
            _mapArea = CreateRect("MapArea", mapPanel, new Vector2(MapSizePx, MapSizePx));
            _mapArea.anchorMin = new Vector2(0.5f, 1f);
            _mapArea.anchorMax = new Vector2(0.5f, 1f);
            _mapArea.pivot = new Vector2(0.5f, 1f);
            _mapArea.anchoredPosition = new Vector2(0f, -46f);
            var mapDisc = _mapArea.gameObject.AddComponent<Image>();
            mapDisc.sprite = CreateDiscSprite(256);
            mapDisc.color = new Color(0.025f, 0.085f, 0.16f, 0.94f);

            // Two faint concentric radar rings & crosshairs
            var outerRangeRing = CreateRect("RadarOuterRangeRing", _mapArea, new Vector2(MapSizePx * 0.72f, MapSizePx * 0.72f));
            var orImg = outerRangeRing.gameObject.AddComponent<Image>();
            orImg.sprite = CreateRingSprite(128, 1);
            orImg.color = new Color(0.45f, 0.75f, 0.95f, 0.18f);

            var innerRing = CreateRect("RadarInnerRing", _mapArea, new Vector2(MapSizePx * 0.42f, MapSizePx * 0.42f));
            var irImg = innerRing.gameObject.AddComponent<Image>();
            irImg.sprite = CreateRingSprite(128, 1);
            irImg.color = new Color(0.45f, 0.75f, 0.95f, 0.22f);

            var hAxis = CreateRect("RadarHAxis", _mapArea, new Vector2(MapSizePx * 0.88f, 1f));
            hAxis.gameObject.AddComponent<Image>().color = new Color(0.45f, 0.75f, 0.95f, 0.16f);
            var vAxis = CreateRect("RadarVAxis", _mapArea, new Vector2(1f, MapSizePx * 0.88f));
            vAxis.gameObject.AddComponent<Image>().color = new Color(0.45f, 0.75f, 0.95f, 0.16f);

            // Coral-red outer ring with inward 15° ticks
            var boundaryRing = CreateRect("BoundaryRing", _mapArea, new Vector2(MapSizePx * 0.94f, MapSizePx * 0.94f));
            var ringImg = boundaryRing.gameObject.AddComponent<Image>();
            ringImg.sprite = CreateCompassDialSprite(256, 15f, 45f);
            ringImg.color = new Color(0.95f, 0.36f, 0.28f, 0.84f);

            // Active mark highlight ring + inline label
            _activeMarkRing = CreateRect("ActiveMarkRing", _mapArea, new Vector2(20, 20));
            var amImg = _activeMarkRing.gameObject.AddComponent<Image>();
            amImg.sprite = CreateRingSprite(64, 2);
            amImg.color = new Color(1f, 0.80f, 0.20f, 0.92f);
            _activeMarkRing.gameObject.SetActive(false);

            _activeMarkInlineLabel = CreateLabel("ActiveMarkInlineLabel", _mapArea, Vector2.zero, 9, TextAnchor.MiddleCenter, new Color(1f, 0.84f, 0.30f));
            _activeMarkInlineLabel.font = uiFontBold != null ? uiFontBold : _uiFont;
            _activeMarkInlineLabel.rectTransform.sizeDelta = new Vector2(110, 16);
            _activeMarkInlineLabel.gameObject.SetActive(false);

            // Boat arrow icon + translucent forward heading cone
            _mapBoatIcon = CreateRect("MapBoatIcon", _mapArea, new Vector2(14, 18));
            var coneRt = CreateRect("HeadingCone", _mapBoatIcon, new Vector2(54, 72));
            coneRt.anchoredPosition = new Vector2(0f, 34f);
            var coneImg = coneRt.gameObject.AddComponent<Image>();
            coneImg.sprite = CreateConeSprite(64);
            coneImg.color = new Color(0.28f, 0.90f, 1f, 0.28f);

            var boatImg = _mapBoatIcon.gameObject.AddComponent<Image>();
            boatImg.sprite = CreateTriangleSprite(32);
            boatImg.color = new Color(0.28f, 0.95f, 1f, 1f);

            // Bottom telemetry block with icons
            var flagRt = CreateRect("FlagIcon", mapPanel, new Vector2(14, 14));
            flagRt.anchorMin = new Vector2(0.5f, 1f);
            flagRt.anchorMax = new Vector2(0.5f, 1f);
            flagRt.anchoredPosition = new Vector2(-106, -286);
            var flagImg = flagRt.gameObject.AddComponent<Image>();
            flagImg.sprite = CreateFlagIconSprite(32);
            flagImg.color = new Color(1f, 0.82f, 0.24f, 1f);

            _courseTitleText = CreateLabel("CourseTitle", mapPanel, new Vector2(10, -286), 14, TextAnchor.MiddleLeft, new Color(1f, 0.84f, 0.24f));
            _courseTitleText.font = uiFontBold != null ? uiFontBold : _uiFont;
            _courseTitleText.rectTransform.sizeDelta = new Vector2(210, 24);

            var navRt = CreateRect("NavIcon", mapPanel, new Vector2(14, 14));
            navRt.anchorMin = new Vector2(0.5f, 1f);
            navRt.anchorMax = new Vector2(0.5f, 1f);
            navRt.anchoredPosition = new Vector2(-106, -314);
            var navImg = navRt.gameObject.AddComponent<Image>();
            navImg.sprite = CreateNavArrowSprite(32);
            navImg.color = new Color(0.62f, 0.78f, 0.92f, 1f);

            _courseTargetText = CreateLabel("CourseTarget", mapPanel, new Vector2(10, -314), 13, TextAnchor.MiddleLeft, Color.white);
            _courseTargetText.rectTransform.sizeDelta = new Vector2(210, 22);

            var watchRt = CreateRect("StopwatchIcon", mapPanel, new Vector2(14, 14));
            watchRt.anchorMin = new Vector2(0.5f, 1f);
            watchRt.anchorMax = new Vector2(0.5f, 1f);
            watchRt.anchoredPosition = new Vector2(-106, -342);
            var watchImg = watchRt.gameObject.AddComponent<Image>();
            watchImg.sprite = CreateStopwatchIconSprite(32);
            watchImg.color = new Color(0.62f, 0.78f, 0.92f, 1f);

            _courseTimerText = CreateLabel("CourseTimer", mapPanel, new Vector2(10, -342), 13, TextAnchor.MiddleLeft, Color.white);
            _courseTimerText.rectTransform.sizeDelta = new Vector2(210, 22);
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

        private void ApplyHudPanelStyle(Image img, Color tint)
        {
            ApplyFrostedGlass(img, tint);
            if (img == null) return;
            var outline = img.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.32f, 0.78f, 0.98f, 0.28f);
            outline.effectDistance = new Vector2(1f, -1f);
            var shadow = img.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.45f);
            shadow.effectDistance = new Vector2(0f, -4f);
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

        private static Sprite CreateCompassDialSprite(int size, float minorStepDeg, float majorStepDeg)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = size * 0.5f;
            float outerR = c - 2f;
            float innerR = outerR - 4f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - c;
                    float dy = y - c;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    bool onRing = d <= outerR && d >= innerR;

                    bool onTick = false;
                    if (d <= innerR && d >= outerR - 14f)
                    {
                        float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                        float modMinor = Mathf.Abs(Mathf.DeltaAngle(ang, Mathf.Round(ang / minorStepDeg) * minorStepDeg));
                        float modMajor = Mathf.Abs(Mathf.DeltaAngle(ang, Mathf.Round(ang / majorStepDeg) * majorStepDeg));
                        if (modMajor < 1.3f && d >= outerR - 14f) onTick = true;
                        else if (modMinor < 0.8f && d >= outerR - 9f) onTick = true;
                    }

                    tex.SetPixel(x, y, (onRing || onTick) ? Color.white : Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateConeSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float cx = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                float ny = y / (float)(size - 1); // 0 at boat tip, 1 at far end
                float halfW = ny * (size * 0.42f);
                float fade = (1f - ny * 0.78f) * Mathf.Clamp01(ny * 4f);
                for (int x = 0; x < size; x++)
                {
                    float dist = Mathf.Abs(x - cx);
                    float edge = Mathf.Clamp01(1f - (dist - halfW + 1f));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, edge * fade));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateNoGoWedgeSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = size * 0.5f;
            float outerR = c - 3f;
            float innerR = outerR * 0.54f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - c;
                    float dy = y - c;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < innerR || d > outerR)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }
                    // Angle from top (0 = up)
                    float ang = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg;
                    float absA = Mathf.Abs(ang);
                    bool inNoGo = absA <= 42f;
                    float fade = Mathf.Clamp01((d - innerR) / (outerR - innerR));
                    tex.SetPixel(x, y, inNoGo ? new Color(1f, 1f, 1f, 0.35f + 0.65f * fade) : Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateWindArcSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = size * 0.5f;
            float outerR = c - 2f;
            float innerR = outerR - 4f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - c;
                    float dy = y - c;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg;
                    bool onArc = d >= innerR && d <= outerR && Mathf.Abs(ang) <= 32f;
                    tex.SetPixel(x, y, onArc ? Color.white : Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateShieldIconSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                float ny = y / (float)(size - 1);
                float halfW = ny > 0.45f ? size * 0.34f : Mathf.Lerp(0.05f, 0.34f, ny / 0.45f) * size;
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x - c);
                    bool inside = ny >= 0.10f && ny <= 0.88f && dx <= halfW;
                    bool border = inside && (dx >= halfW - 2.2f || ny <= 0.18f || ny >= 0.80f);
                    tex.SetPixel(x, y, border ? Color.white : (inside ? new Color(1, 1, 1, 0.25f) : Color.clear));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateTrophyIconSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                float ny = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x - c) / size;
                    bool cup = ny >= 0.42f && ny <= 0.88f && dx <= Mathf.Lerp(0.14f, 0.30f, (ny - 0.42f) / 0.46f);
                    bool stem = ny >= 0.22f && ny < 0.42f && dx <= 0.06f;
                    bool baseBar = ny >= 0.12f && ny < 0.22f && dx <= 0.22f;
                    tex.SetPixel(x, y, (cup || stem || baseBar) ? Color.white : Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateMapIconSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                float ny = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float nx = x / (float)(size - 1);
                    bool box = nx >= 0.14f && nx <= 0.86f && ny >= 0.18f && ny <= 0.82f;
                    bool fold = Mathf.Abs(nx - 0.38f) < 0.04f || Mathf.Abs(nx - 0.62f) < 0.04f;
                    bool edge = nx <= 0.20f || nx >= 0.80f || ny <= 0.24f || ny >= 0.76f;
                    tex.SetPixel(x, y, (box && (fold || edge)) ? Color.white : Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateFlagIconSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                float ny = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float nx = x / (float)(size - 1);
                    bool pole = nx >= 0.22f && nx <= 0.30f && ny >= 0.12f && ny <= 0.88f;
                    bool flag = nx >= 0.30f && nx <= 0.82f && ny >= 0.48f && ny <= 0.86f;
                    tex.SetPixel(x, y, (pole || flag) ? Color.white : Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateNavArrowSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                float ny = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float nx = x / (float)(size - 1);
                    bool inTri = nx >= 0.15f && ny >= 0.15f && (nx + ny) <= 1.25f && (nx >= 0.45f || ny >= 0.45f);
                    tex.SetPixel(x, y, inTri ? Color.white : Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateStopwatchIconSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = size * 0.5f;
            float r = size * 0.34f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - c;
                    float dy = y - (c - 1f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    bool ring = d <= r && d >= r - 2.2f;
                    bool hand = (Mathf.Abs(dx) < 1.2f && dy >= 0f && dy <= r * 0.6f) ||
                                (Mathf.Abs(dy) < 1.2f && dx >= 0f && dx <= r * 0.45f);
                    bool knob = Mathf.Abs(x - c) <= 2.2f && y >= c + r - 1f && y <= c + r + 3f;
                    tex.SetPixel(x, y, (ring || hand || knob) ? Color.white : Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateWarningTriangleSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float cx = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                float ny = y / (float)(size - 1);
                float halfW = (1f - ny) * (size * 0.44f);
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x - cx);
                    bool inside = ny >= 0.12f && ny <= 0.88f && dx <= halfW;
                    bool cutout = inside && dx < 1.6f && ((ny >= 0.34f && ny <= 0.62f) || (ny >= 0.20f && ny <= 0.27f));
                    tex.SetPixel(x, y, (inside && !cutout) ? Color.white : Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateCameraIconSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float cx = size * 0.5f;
            float cy = size * 0.44f;
            float lensR = size * 0.16f;
            for (int y = 0; y < size; y++)
            {
                float ny = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float nx = x / (float)(size - 1);
                    bool body = nx >= 0.12f && nx <= 0.88f && ny >= 0.20f && ny <= 0.68f;
                    bool bump = nx >= 0.34f && nx <= 0.66f && ny > 0.68f && ny <= 0.82f;
                    float dx = x - cx;
                    float dy = y - cy;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    bool lensHole = d <= lensR && d >= lensR * 0.48f;
                    tex.SetPixel(x, y, ((body || bump) && !lensHole) ? Color.white : Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }
    }
}
