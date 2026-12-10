using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using BoatGame.Environment;
using BoatGame.Networking;

namespace BoatGame.Boat
{
    /// <summary>
    /// Tracks boat hull health, capsize damage/score drain, buoy collision penalties,
    /// and skill-based sailing point awards.
    /// </summary>
    public class BoatHealthAndScore : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private SailboatPhysics physics;

        [Header("Health & Capsize")]
        public float maxHealth = 100f;
        [Tooltip("Heel angle (degrees) beyond which the boat is considered capsized.")]
        public float capsizeAngleDeg = 50f;
        public float capsizeHealthDrainPerSec = 18f;
        public float capsizePointsDrainPerSec = 30f;

        [Header("Buoy Collision Penalty")]
        public int buoyHitScorePenalty = 150;
        public float buoyHitHealthDamage = 10f;
        public float buoyHitCooldown = 1.5f;

        [Header("Point Awards")]
        public int markRoundedPoints = 500;
        public int courseFinishBonus = 1000;
        public float fastSailingPointsPerSec = 12f;
        public float cleanReachBonusPerSec = 15f;

        public float CurrentHealth { get; private set; }
        public int Score { get; private set; }
        public int CrashCount { get; private set; }
        public bool IsCapsized { get; private set; }
        public bool IsWrecked { get; private set; }
        public string LastEventMessage { get; private set; }
        public Color LastEventColor { get; private set; } = Color.white;
        public float LastEventTime { get; private set; } = -10f;
        public event System.Action OnRunSubmitted;

        private float _lastBuoyHitTime = -10f;
        private float _resetGraceUntil = -10f;
        private float _fractionalPoints;
        private bool _wasCapsized;
        private bool _runSubmitted;
        private Rigidbody _rb;

        private void Awake()
        {
            if (physics == null) physics = GetComponent<SailboatPhysics>();
            _rb = GetComponent<Rigidbody>();
            CurrentHealth = maxHealth;
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame && !IsTypingInUiInput())
            {
                ResetBoatAndStats();
                return;
            }

            if (IsWrecked || physics == null) return;

            float dt = Time.deltaTime;
            float absHeel = Mathf.Abs(physics.HeelAngleDeg);
            IsCapsized = Time.time >= _resetGraceUntil && absHeel >= capsizeAngleDeg;
            if (IsCapsized && !_wasCapsized)
            {
                CrashCount++;
            }
            _wasCapsized = IsCapsized;

            if (IsCapsized)
            {
                CurrentHealth = Mathf.Max(0f, CurrentHealth - capsizeHealthDrainPerSec * dt);
                _fractionalPoints -= capsizePointsDrainPerSec * dt;
                CommitFractionalPoints();

                if (Time.time - LastEventTime > 0.6f)
                    TriggerEvent("CAPSIZING! Losing Health & Points", new Color(1f, 0.35f, 0.25f));

                if (CurrentHealth <= 0f)
                {
                    TriggerWreckAndFlip();
                }
                return;
            }

            // Award points for skilled sailing
            float speedKn = physics.BoatSpeedKnots;
            if (speedKn >= 5f && !physics.IsLuffing)
            {
                _fractionalPoints += fastSailingPointsPerSec * dt;
                if (speedKn >= 8f && absHeel >= 5f && absHeel <= 35f)
                {
                    _fractionalPoints += cleanReachBonusPerSec * dt;
                }
                CommitFractionalPoints();
            }
        }

        private static bool IsTypingInUiInput()
        {
            var es = EventSystem.current;
            if (es == null || es.currentSelectedGameObject == null) return false;
            var input = es.currentSelectedGameObject.GetComponent<InputField>();
            return input != null && input.isFocused;
        }

        private void CommitFractionalPoints()
        {
            if (Mathf.Abs(_fractionalPoints) >= 1f)
            {
                int delta = Mathf.FloorToInt(_fractionalPoints);
                if (_fractionalPoints < 0f) delta = Mathf.CeilToInt(_fractionalPoints);
                _fractionalPoints -= delta;
                Score = Mathf.Max(0, Score + delta);
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (IsWrecked) return;

            var obstacle = collision.gameObject.GetComponentInParent<FloatingObstacle>();
            if (obstacle != null)
            {
                if (Time.time - _lastBuoyHitTime < buoyHitCooldown) return;
                _lastBuoyHitTime = Time.time;

                Score = Mathf.Max(0, Score - obstacle.scorePenalty);
                CurrentHealth = Mathf.Max(0f, CurrentHealth - obstacle.healthDamage);
                CrashCount++;
                TriggerEvent($"OBSTACLE HIT! -{obstacle.scorePenalty} pts (-{obstacle.healthDamage:F0} HP)", new Color(1f, 0.45f, 0.2f));

                if (CurrentHealth <= 0f)
                {
                    TriggerWreckAndFlip();
                }
                return;
            }

            string objName = collision.gameObject.name;
            if (objName.StartsWith("Buoy") || objName.StartsWith("CourseMark") || objName == "BuoyBody")
            {
                if (Time.time - _lastBuoyHitTime < buoyHitCooldown) return;
                _lastBuoyHitTime = Time.time;

                Score = Mathf.Max(0, Score - buoyHitScorePenalty);
                CurrentHealth = Mathf.Max(0f, CurrentHealth - buoyHitHealthDamage);
                CrashCount++;
                TriggerEvent($"BUOY HIT! -{buoyHitScorePenalty} pts (-{buoyHitHealthDamage:F0} HP)", new Color(1f, 0.45f, 0.2f));

                if (CurrentHealth <= 0f)
                {
                    TriggerWreckAndFlip();
                }
            }
        }

        private void TriggerWreckAndFlip()
        {
            IsWrecked = true;
            IsCapsized = true;
            if (physics != null)
                physics.isInvertedCapsize = true;

            TriggerEvent("BOAT CAPSIZED! Hull Health 0 — Press R to Restart", new Color(1f, 0.2f, 0.2f));
            SubmitCurrentRun(false);
        }

        public void AwardMarkRounded(bool isFinalFinish, float elapsedTime)
        {
            if (IsWrecked) return;

            if (isFinalFinish)
            {
                int healthBonus = Mathf.RoundToInt(CurrentHealth * 10f);
                int timeBonus = Mathf.Max(0, Mathf.RoundToInt(1500f - elapsedTime * 5f));
                int total = courseFinishBonus + healthBonus + timeBonus;
                Score += total;
                TriggerEvent($"COURSE COMPLETE! +{total} pts (Time & Hull Bonus)", new Color(0.3f, 1f, 0.55f));
                SubmitCurrentRun(true, elapsedTime);
            }
            else
            {
                Score += markRoundedPoints;
                TriggerEvent($"MARK ROUNDED! +{markRoundedPoints} pts", new Color(1f, 0.88f, 0.25f));
            }
        }

        public void SubmitCurrentRun(bool completed, float overrideElapsedTime = -1f)
        {
            if (_runSubmitted) return;
            var client = SupabaseScoreboardClient.Instance;
            if (client == null || string.IsNullOrEmpty(client.PlayerUid)) return;

            var courseMgr = SailingCourseManager.Instance;
            if (courseMgr == null || !courseMgr.CourseSelected) return;

            _runSubmitted = true;
            string courseName = SailingCourseManager.Courses[Mathf.Clamp(courseMgr.SelectedCourseIndex, 0, SailingCourseManager.Courses.Length - 1)].name;
            string[] boatNames = { "J/24", "470", "Class40" };
            string boatClass = boatNames[Mathf.Clamp(courseMgr.SelectedBoatIndex, 0, boatNames.Length - 1)];
            float elapsed = overrideElapsedTime >= 0f ? overrideElapsedTime : courseMgr.ElapsedTime;

            client.SubmitRun(courseName, boatClass, Score, elapsed, CrashCount, completed, () => OnRunSubmitted?.Invoke());
        }

        public void ResetBoatAndStats()
        {
            CurrentHealth = maxHealth;
            Score = 0;
            CrashCount = 0;
            _fractionalPoints = 0f;
            _wasCapsized = false;
            _runSubmitted = false;
            IsCapsized = false;
            IsWrecked = false;
            _resetGraceUntil = Time.time + 1.0f;

            if (physics != null)
            {
                physics.ResetPhysicsState();
            }
            else
            {
                transform.position = new Vector3(0f, 0.08f, 0f);
                transform.rotation = Quaternion.identity;
                if (_rb != null)
                {
                    _rb.linearVelocity = Vector3.zero;
                    _rb.angularVelocity = Vector3.zero;
                }
            }

            if (SailingCourseManager.Instance != null)
                SailingCourseManager.Instance.RestartCourse();

            TriggerEvent("BOAT RESET", new Color(0.55f, 0.9f, 1f));
        }

        private void TriggerEvent(string msg, Color col)
        {
            LastEventMessage = msg;
            LastEventColor = col;
            LastEventTime = Time.time;
        }
    }
}
