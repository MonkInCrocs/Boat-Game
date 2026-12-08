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

        public struct CourseDefinition
        {
            public string name;
            public string description;
            public Vector3[] waypoints;
        }

        public SailboatPhysics sailboat;
        public GameObject j24Prefab;
        public GameObject boat470Prefab;
        public GameObject class40Prefab;
        public GameObject[] obstaclePrefabs;
        public float captureRadius = 24f;
        public List<CourseMark> marks = new List<CourseMark>();

        public int SelectedBoatIndex { get; private set; }
        public bool BoatSelected { get; private set; }
        public int SelectedCourseIndex { get; private set; }
        public bool CourseSelected { get; private set; }
        public int CurrentMarkIndex { get; private set; }
        public bool CourseCompleted { get; private set; }
        public float ElapsedTime { get; private set; }

        public static readonly CourseDefinition[] Courses =
        {
            new CourseDefinition
            {
                name = "Harbor Triangle",
                description = "6 Marks • Balanced loop for all points of sail",
                waypoints = new[]
                {
                    new Vector3(-40f, 0f, 220f),
                    new Vector3(180f, 0f, 320f),
                    new Vector3(280f, 0f, 60f),
                    new Vector3(120f, 0f, -200f),
                    new Vector3(-160f, 0f, -140f),
                    new Vector3(0f, 0f, -65f),
                }
            },
            new CourseDefinition
            {
                name = "Windward Sprint",
                description = "5 Marks • Fast upwind & downwind out-and-back",
                waypoints = new[]
                {
                    new Vector3(-60f, 0f, 240f),
                    new Vector3(140f, 0f, 480f),
                    new Vector3(260f, 0f, 260f),
                    new Vector3(80f, 0f, 80f),
                    new Vector3(0f, 0f, -65f),
                }
            },
            new CourseDefinition
            {
                name = "Archipelago Slalom",
                description = "7 Marks • Winding S-curve through the obstacle field",
                waypoints = new[]
                {
                    new Vector3(-120f, 0f, 140f),
                    new Vector3(90f, 0f, 220f),
                    new Vector3(-90f, 0f, 340f),
                    new Vector3(160f, 0f, 420f),
                    new Vector3(240f, 0f, 140f),
                    new Vector3(40f, 0f, -160f),
                    new Vector3(-40f, 0f, -70f),
                }
            },
            new CourseDefinition
            {
                name = "Outer Sea Marathon",
                description = "6 Marks • Long-distance open-ocean circuit",
                waypoints = new[]
                {
                    new Vector3(-280f, 0f, 260f),
                    new Vector3(80f, 0f, 560f),
                    new Vector3(460f, 0f, 320f),
                    new Vector3(420f, 0f, -220f),
                    new Vector3(-220f, 0f, -340f),
                    new Vector3(0f, 0f, -80f),
                }
            },
            new CourseDefinition
            {
                name = "Crosswind Gauntlet",
                description = "6 Marks • Sharp tacks, gybes & crosswind reaches",
                waypoints = new[]
                {
                    new Vector3(120f, 0f, 180f),
                    new Vector3(-120f, 0f, 280f),
                    new Vector3(-260f, 0f, 40f),
                    new Vector3(-80f, 0f, -220f),
                    new Vector3(200f, 0f, -140f),
                    new Vector3(0f, 0f, -65f),
                }
            }
        };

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
            BuildCourse(0);
            BoatSelected = false;
            CourseSelected = false;
            Time.timeScale = 0f;
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
        }

        public void SelectBoat(int boatIndex)
        {
            SelectedBoatIndex = Mathf.Clamp(boatIndex, 0, 2);
            GameObject prefab = SelectedBoatIndex == 2
                ? class40Prefab
                : (SelectedBoatIndex == 1 ? boat470Prefab : j24Prefab);

            if (prefab != null)
            {
                if (sailboat != null)
                    Destroy(sailboat.gameObject);

                var go = Instantiate(prefab, new Vector3(0f, 0.08f, 0f), Quaternion.identity);
                go.name = "BoatRoot";
                sailboat = go.GetComponent<SailboatPhysics>();

                var mainCam = Camera.main;
                if (mainCam != null)
                {
                    var camCtrl = mainCam.GetComponent<SailboatCamera>();
                    if (camCtrl != null) camCtrl.target = go.transform;
                }
            }

            BoatSelected = true;
        }

        public void SelectCourse(int courseIndex)
        {
            SelectedCourseIndex = Mathf.Clamp(courseIndex, 0, Courses.Length - 1);
            BuildCourse(SelectedCourseIndex);
            CourseSelected = true;
            Time.timeScale = 1f;
        }

        public void ReturnToMainMenu()
        {
            BoatSelected = false;
            CourseSelected = false;
            CurrentMarkIndex = 0;
            CourseCompleted = false;
            ElapsedTime = 0f;
            Time.timeScale = 0f;
            RefreshMarkVisuals();
        }

        /// <summary>
        /// Builds the specified course from Courses[].
        /// </summary>
        public void BuildCourse(int courseIndex)
        {
            marks.Clear();
            Vector3[] coords = Courses[Mathf.Clamp(courseIndex, 0, Courses.Length - 1)].waypoints;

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
            SpawnCourseObstacles(coords);
        }

        private void SpawnCourseObstacles(Vector3[] waypoints)
        {
            var oldObs = GameObject.Find("CourseObstacles");
            if (oldObs != null) Destroy(oldObs);

            if (obstaclePrefabs == null || obstaclePrefabs.Length == 0 || waypoints == null || waypoints.Length == 0)
                return;

            var obsRoot = new GameObject("CourseObstacles");
            var rng = new System.Random(SelectedCourseIndex * 101 + 7);
            int idx = 0;

            // Place 4-5 obstacles along each leg (from spawn -> Mark 1, and Mark i -> Mark i+1)
            Vector3 prev = Vector3.zero;
            for (int leg = 0; leg < waypoints.Length; leg++)
            {
                Vector3 next = waypoints[leg];
                Vector3 legVec = next - prev;
                legVec.y = 0f;
                float legLen = legVec.magnitude;
                if (legLen > 60f)
                {
                    Vector3 dir = legVec / legLen;
                    Vector3 perp = Vector3.Cross(Vector3.up, dir);
                    int count = Mathf.Clamp(Mathf.RoundToInt(legLen / 55f), 3, 6);

                    for (int k = 1; k <= count; k++)
                    {
                        float t = k / (float)(count + 1);
                        // Keep clear of spawn (0,0,0) and mark capture zones
                        if (leg == 0 && t * legLen < 35f) continue;
                        if (t * legLen < 24f || (1f - t) * legLen < 24f) continue;

                        float sideSign = (k % 2 == 0) ? 1f : -1f;
                        float lateral = sideSign * Mathf.Lerp(4f, 18f, (float)rng.NextDouble());
                        Vector3 pos = Vector3.Lerp(prev, next, t) + perp * lateral;
                        pos.y = 0f;

                        var prefab = obstaclePrefabs[idx % obstaclePrefabs.Length];
                        if (prefab != null)
                        {
                            var inst = Instantiate(prefab, pos, Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), obsRoot.transform);
                            inst.name = $"{prefab.name}_L{leg + 1}_{k}";
                        }
                        idx++;
                    }
                }
                prev = next;
            }
        }

        private void CreateMaterials()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            _activeMat = new Material(lit) { color = new Color(1f, 0.82f, 0.12f, 1f) };
            _upcomingMat = new Material(lit) { color = new Color(0.92f, 0.94f, 0.98f, 1f) };
            _doneMat = new Material(lit) { color = new Color(0.22f, 0.88f, 0.45f, 1f) };
        }

        private void Update()
        {
            if (!CourseSelected) return;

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
