using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using BoatGame.Boat;

namespace BoatGame.Environment
{
    /// <summary>
    /// Manages a multi-mark sailing navigation course with active waypoint highlighting,
    /// mark rounding detection, elapsed timer, and restart support (R key).
    /// </summary>
    public class SailingCourseManager : MonoBehaviour
    {
        public static SailingCourseManager Instance { get; private set; }

        [System.Serializable]
        public class CourseMark
        {
            public string label;
            public Vector3 position;
            public Transform visualTransform;
            public Renderer beaconRenderer;
        }

        public SailboatPhysics sailboat;
        public float captureRadius = 24f;
        public List<CourseMark> marks = new List<CourseMark>();

        public int CurrentMarkIndex { get; private set; }
        public bool CourseCompleted { get; private set; }
        public float ElapsedTime { get; private set; }

        private Material _activeMat;
        private Material _upcomingMat;
        private Material _doneMat;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            if (sailboat == null)
                sailboat = FindFirstObjectByType<SailboatPhysics>();

            CreateMaterials();
            if (marks.Count == 0)
                BuildDefaultCourse();
            else
                RefreshMarkVisuals();
        }

        private void CreateMaterials()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            _activeMat = new Material(lit) { color = new Color(1f, 0.82f, 0.12f, 1f) };
            _upcomingMat = new Material(lit) { color = new Color(0.92f, 0.94f, 0.98f, 1f) };
            _doneMat = new Material(lit) { color = new Color(0.22f, 0.88f, 0.45f, 1f) };
        }

        /// <summary>
        /// Builds a classic 6-mark sailing triangle/loop within the arena.
        /// </summary>
        public void BuildDefaultCourse()
        {
            marks.Clear();
            Vector3[] coords =
            {
                new Vector3(-40f, 0f, 220f),   // Mark 1: Close reach from start (55° off NE wind)
                new Vector3(180f, 0f, 320f),   // Mark 2: Tack onto port tack
                new Vector3(280f, 0f, 60f),    // Mark 3: Beam reach
                new Vector3(120f, 0f, -200f),  // Mark 4: Broad reach / gybe
                new Vector3(-160f, 0f, -140f), // Mark 5: Reach back across
                new Vector3(0f, 0f, -65f),     // Mark 6: Finish line (clear of spawn at 0,0,0)
            };

            var root = GameObject.Find("CourseMarks");
            if (root != null) Destroy(root);
            root = new GameObject("CourseMarks");

            for (int i = 0; i < coords.Length; i++)
            {
                var markObj = new GameObject($"CourseMark_{i + 1}");
                markObj.transform.SetParent(root.transform, false);
                markObj.transform.position = coords[i];

                // Tall floating buoy cylinder (keep collider for buoy hit penalty) + top beacon sphere
                var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                body.name = "BuoyBody";
                body.transform.SetParent(markObj.transform, false);
                body.transform.localPosition = new Vector3(0f, 1.5f, 0f);
                body.transform.localScale = new Vector3(3.2f, 2.5f, 3.2f);

                var beacon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                beacon.name = "Beacon";
                beacon.transform.SetParent(markObj.transform, false);
                beacon.transform.localPosition = new Vector3(0f, 5.2f, 0f);
                beacon.transform.localScale = new Vector3(2.4f, 2.4f, 2.4f);
                Destroy(beacon.GetComponent<Collider>());

                marks.Add(new CourseMark
                {
                    label = i == coords.Length - 1 ? "FINISH" : $"M{i + 1}",
                    position = coords[i],
                    visualTransform = markObj.transform,
                    beaconRenderer = beacon.GetComponent<Renderer>()
                });

                body.GetComponent<Renderer>().sharedMaterial = _upcomingMat;
            }

            CurrentMarkIndex = 0;
            CourseCompleted = false;
            ElapsedTime = 0f;
            RefreshMarkVisuals();
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
            {
                RestartCourse();
            }

            if (CourseCompleted || sailboat == null || marks.Count == 0) return;

            ElapsedTime += Time.deltaTime;

            // Gently bob course marks on waves
            for (int i = 0; i < marks.Count; i++)
            {
                var m = marks[i];
                if (m.visualTransform != null && WaterSimulation.Instance != null)
                {
                    float wy = WaterSimulation.Instance.GetWaterHeight(m.position.x, m.position.z);
                    m.visualTransform.position = new Vector3(m.position.x, wy, m.position.z);
                }
            }

            // Check distance to active mark
            var target = marks[CurrentMarkIndex];
            Vector2 boatXZ = new Vector2(sailboat.transform.position.x, sailboat.transform.position.z);
            Vector2 markXZ = new Vector2(target.position.x, target.position.z);

            if (Vector2.Distance(boatXZ, markXZ) <= captureRadius)
            {
                CurrentMarkIndex++;
                if (CurrentMarkIndex >= marks.Count)
                {
                    CourseCompleted = true;
                }

                var healthScore = sailboat.GetComponent<BoatHealthAndScore>();
                if (healthScore != null)
                {
                    healthScore.AwardMarkRounded(CourseCompleted, ElapsedTime);
                }

                RefreshMarkVisuals();
            }
        }

        public void RestartCourse()
        {
            CurrentMarkIndex = 0;
            CourseCompleted = false;
            ElapsedTime = 0f;
            RefreshMarkVisuals();
        }

        private void RefreshMarkVisuals()
        {
            for (int i = 0; i < marks.Count; i++)
            {
                var r = marks[i].beaconRenderer;
                if (r == null) continue;

                if (CourseCompleted || i < CurrentMarkIndex)
                    r.sharedMaterial = _doneMat;
                else if (i == CurrentMarkIndex)
                    r.sharedMaterial = _activeMat;
                else
                    r.sharedMaterial = _upcomingMat;
            }
        }

        public float GetDistanceToActiveMark()
        {
            if (CourseCompleted || sailboat == null || CurrentMarkIndex >= marks.Count) return 0f;
            Vector2 boatXZ = new Vector2(sailboat.transform.position.x, sailboat.transform.position.z);
            Vector2 markXZ = new Vector2(marks[CurrentMarkIndex].position.x, marks[CurrentMarkIndex].position.z);
            return Vector2.Distance(boatXZ, markXZ);
        }

        public float GetBearingToActiveMark()
        {
            if (CourseCompleted || sailboat == null || CurrentMarkIndex >= marks.Count) return 0f;
            Vector3 dir = marks[CurrentMarkIndex].position - sailboat.transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) return 0f;
            return Mathf.Repeat(Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 360f);
        }
    }
}
