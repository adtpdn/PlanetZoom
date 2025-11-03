using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Networking; // Required for UnityWebRequest
using System.Collections;
using System.Collections.Generic;
using System.IO; 
using TMPro; // Required for TextMeshPro UI elements

// --- Helper classes for JSON Deserialization ---
[System.Serializable]
public class Landmark
{
    public string name;
    public float latitude;
    public float longitude;
    public int modelIndex; 
}

[System.Serializable]
public class LandmarkList
{
    public List<Landmark> landmarks;
}
// -------------------------------------------------

/// <summary>
/// Main controller for the planet tour. Manages data loading, UI,
/// animation, and camera state.
/// </summary>
public class PlanetZoomController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Camera mainCamera;
    [SerializeField] private Transform planet;
    [SerializeField] private SphereCollider planetCollider;
    [SerializeField] private Slider zoomScrubber;
    [SerializeField] private FreecamController freecamController; 

    [Header("Data Loading")]
    [SerializeField] private string landmarkFileName = "LandmarkData.json";
    [SerializeField] private List<GameObject> landmarkPrefabs; 

    [Header("UI References")]
    [SerializeField] private Transform landmarkButtonContainer; 
    [SerializeField] private GameObject landmarkButtonPrefab;
    [Header("Landmark Info Panel")]
    [SerializeField] private GameObject landmarkInfoPanel; // Parent object of the info text
    [SerializeField] private TMP_Text landmarkNameText;
    [SerializeField] private TMP_Text landmarkLatText;
    [SerializeField] private TMP_Text landmarkLonText;

    [Header("Animation Parameters")]
    [Tooltip("How long the first zoom from orbit to landmark 1 takes.")]
    [SerializeField] private float initialZoomDuration = 3.0f; 
    [Tooltip("How long each segment of travel (e.g., L1 to L2) takes.")]
    [SerializeField] private float tourSegmentDuration = 5.0f; 
    [Tooltip("How long to wait at each landmark before moving on.")]
    [SerializeField] private float tourWaitDuration = 2.0f; 
    [Tooltip("How far from the surface to stop the camera.")]
    [SerializeField] private float surfaceOffset = 10.0f; 
    [Tooltip("The starting camera position in orbit.")]
    [SerializeField] private Vector3 orbitalPosition = new Vector3(0, 50, -100);
    [Tooltip("The point the camera looks at from orbit.")]
    [SerializeField] private Vector3 orbitalLookAt = Vector3.zero;

    [Tooltip("Applies a local rotation offset to the camera (e.g., (0, 15, 0) to look 15 degrees to the right).")]
    [SerializeField] private Vector3 cameraRotationOffset = Vector3.zero;

    // --- Private State ---
    private List<Landmark> loadedLandmarks = new List<Landmark>();
    private float totalTourDuration; 
    private float currentTourTime = 0.0f; 
    private float planetRadius; 

    // Defines one "hop" of the camera
    private struct AnimationSegment
    {
        public Vector3 posA, posB;
        public Quaternion rotA, rotB;
    }
    private List<AnimationSegment> animationSegments = new List<AnimationSegment>();

    private Coroutine activeTourCoroutine;
    private bool isPaused = false;
    private bool isFreecam = false;
    

    void Awake()
    {
        if (mainCamera == null) mainCamera = Camera.main;
        if (freecamController == null) freecamController = mainCamera.GetComponent<FreecamController>();
        
        // Use the collider to robustly calculate radius
        if (planetCollider != null)
        {
            // Get base radius from collider and multiply by scale
            planetRadius = planetCollider.radius * planet.transform.lossyScale.y;
        }
        else
        {
            Debug.LogError("Planet Collider is not assigned! Cannot calculate radius. Assuming 50.", this);
            planetRadius = 50f; 
        }

        // Set initial camera state
        mainCamera.transform.position = orbitalPosition;
        mainCamera.transform.rotation = Quaternion.LookRotation((orbitalLookAt - orbitalPosition).normalized);

        if (freecamController != null)
        {
            freecamController.enabled = false;
        }
    }

    void Start()
    {
        // Wire up the slider
        if (zoomScrubber != null)
        {
            zoomScrubber.minValue = 0;
            zoomScrubber.maxValue = 1;
            zoomScrubber.onValueChanged.AddListener(ScrubZoom);
        }

        // Hide info panel at start
        HideLandmarkInfo();
        
        // Start the data loading process
        StartCoroutine(LoadLandmarkDataCoroutine());
    }

    /// <summary>
    /// Loads landmark data from StreamingAssets, handling WebGL and Desktop paths.
    /// </summary>
    IEnumerator LoadLandmarkDataCoroutine()
    {
        string path = Path.Combine(Application.streamingAssetsPath, landmarkFileName);
        string jsonText = "";

#if UNITY_WEBGL && !UNITY_EDITOR
        // --- WebGL Path: Use UnityWebRequest to download the file ---
        Debug.Log($"Loading data from WebGL path: {path}");
        UnityWebRequest www = UnityWebRequest.Get(path);
        yield return www.SendWebRequest();

        if (www.result != UnityWebRequest.Result.Success)
        {
            Debug.LogError($"Failed to load landmark file from WebGL: {www.error} at path {path}");
            yield break;
        }
        else
        {
            jsonText = www.downloadHandler.text;
        }
#else
        // --- Editor/Desktop Path: Use standard File I/O ---
        Debug.Log($"Loading data from Desktop path: {path}");
        if (File.Exists(path))
        {
            jsonText = File.ReadAllText(path);
        }
        else
        {
            Debug.LogError($"Could not find landmark file at: {path}");
            yield break;
        }
        yield return null; // Wait one frame so the flow is consistent
#endif

        // If we got here, we have the jsonText. Now, process it.
        ProcessLoadedData(jsonText);
    }

    /// <summary>
    /// Called after the JSON text has been successfully loaded.
    /// This now contains all the logic that used to be in LoadLandmarkData
    /// and the parts of Awake() that depended on it.
    /// </summary>
    void ProcessLoadedData(string jsonText)
    {
        try
        {
            LandmarkList list = JsonUtility.FromJson<LandmarkList>(jsonText);
            loadedLandmarks = list.landmarks;
            Debug.Log($"Successfully loaded and processed {loadedLandmarks.Count} landmarks.");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"Failed to parse Landmark JSON: {e.Message}");
            return;
        }

        // Calculate total tour duration based on loaded data
        if (loadedLandmarks.Count > 0)
        {
            float otherSegmentsTotal = Mathf.Max(0, loadedLandmarks.Count - 1) * (tourSegmentDuration + tourWaitDuration);
            totalTourDuration = (initialZoomDuration + tourWaitDuration) + otherSegmentsTotal;
        }
        
        // Now that data is loaded, we can do the rest of the setup
        CalculateAnimationSegments();
        SpawnLandmarks();
        PopulateLandmarkUI();
    }
    
    /// <summary>
    /// Converts latitude and longitude to a 3D world position and normal on the planet.
    /// </summary>
    private (Vector3, Vector3) GetWorldPositionFromLatLong(float lat, float lon)
    {
        // Convert lat/long from degrees to radians
        float latRad = lat * Mathf.Deg2Rad;
        float lonRad = -lon * Mathf.Deg2Rad; // Negate for standard coordinate systems

        // Spherical to Cartesian conversion
        float x = planetRadius * Mathf.Cos(latRad) * Mathf.Sin(lonRad);
        float y = planetRadius * Mathf.Sin(latRad);
        float z = planetRadius * Mathf.Cos(latRad) * Mathf.Cos(lonRad);

        Vector3 localPos = new Vector3(x, y, z);
        
        // Convert local position to world position and get the surface normal
        Vector3 worldPos = planet.TransformPoint(localPos);
        Vector3 worldNormal = (worldPos - planet.position).normalized;

        return (worldPos, worldNormal);
    }

    /// <summary>
    /// Pre-calculates all camera start/end positions and rotations for the tour.
    /// </summary>
    void CalculateAnimationSegments()
    {
        if (loadedLandmarks.Count == 0) return; 

        animationSegments.Clear();
        
        // Start from orbit
        Vector3 lastPos = orbitalPosition;
        Quaternion lastRot = Quaternion.LookRotation((orbitalLookAt - orbitalPosition).normalized);

        for (int i = 0; i < loadedLandmarks.Count; i++) 
        {
            var (surfacePoint, surfaceNormal) = GetWorldPositionFromLatLong(loadedLandmarks[i].latitude, loadedLandmarks[i].longitude);
            
            // Ensure camera doesn't clip with near plane
            float finalOffset = Mathf.Max(surfaceOffset, mainCamera.nearClipPlane + 0.1f);
            
            Vector3 endPos = surfacePoint + surfaceNormal * finalOffset;
            Quaternion endRot = Quaternion.LookRotation((surfacePoint - endPos).normalized, surfaceNormal);

            animationSegments.Add(new AnimationSegment
            {
                posA = lastPos,
                rotA = lastRot,
                posB = endPos,
                rotB = endRot
            });

            // The end of this segment is the start of the next
            lastPos = endPos;
            lastRot = endRot;
        }
    }

    /// <summary>
    /// Instantiates the landmark prefabs at their calculated positions.
    /// </summary>
    void SpawnLandmarks()
    {
        if (landmarkPrefabs == null || landmarkPrefabs.Count == 0)
        {
            Debug.LogWarning("Landmark Prefabs list is empty. No landmarks will be spawned.");
            return;
        }

        foreach (var landmark in loadedLandmarks)
        {
            var (worldPos, worldNormal) = GetWorldPositionFromLatLong(landmark.latitude, landmark.longitude);
            // Orient the prefab to be "upright" on the planet's surface
            Quaternion landmarkRotation = Quaternion.FromToRotation(Vector3.up, worldNormal);
            
            int index = Mathf.Clamp(landmark.modelIndex, 0, landmarkPrefabs.Count - 1);
            GameObject prefabToSpawn = landmarkPrefabs[index];
            
            if (prefabToSpawn != null)
            {
                Instantiate(prefabToSpawn, worldPos, landmarkRotation, planet);
            }
        }
    }
    
    /// <summary>
    /// Creates a UI button for each loaded landmark.
    /// </summary>
    void PopulateLandmarkUI()
    {
        if (landmarkButtonContainer == null || landmarkButtonPrefab == null)
        {
            Debug.LogWarning("Landmark UI references not set. No UI buttons will be created.");
            return;
        }

        // Clear any old buttons
        foreach (Transform child in landmarkButtonContainer)
        {
            Destroy(child.gameObject);
        }

        for (int i = 0; i < loadedLandmarks.Count; i++)
        {
            GameObject buttonGO = Instantiate(landmarkButtonPrefab, landmarkButtonContainer);
            Landmark landmark = loadedLandmarks[i]; 
            int landmarkIndex = i; // Store index for closure

            TMP_Text buttonText = buttonGO.GetComponentInChildren<TMP_Text>();
            if (buttonText != null)
            {
                buttonText.text = landmark.name;
            }

            Button button = buttonGO.GetComponent<Button>();
            if (button != null)
            {
                // Add listener to jump to the landmark AND show its info
                button.onClick.AddListener(() => 
                {
                    JumpToLandmark(landmarkIndex);
                    ShowLandmarkInfo(landmark);
                });
            }
        }
    }

    /// <summary>
    /// The main coroutine that drives the tour animation.
    /// </summary>
    private IEnumerator TourCoroutine()
    {
        isPaused = false;
        int numSegments = loadedLandmarks.Count;
        if (numSegments == 0) yield break;

        while (currentTourTime < totalTourDuration)
        {
            if (isFreecam)
            {
                activeTourCoroutine = null;
                yield break; // Exit if freecam is activated
            }

            while (isPaused)
            {
                yield return null; // Wait here if paused
            }

            currentTourTime += Time.deltaTime;
            float normalizedTime = Mathf.Clamp01(currentTourTime / totalTourDuration);
            ApplyCameraTransform(normalizedTime);

            if (zoomScrubber != null)
            {
                zoomScrubber.SetValueWithoutNotify(normalizedTime);
            }
            yield return null;
        }
        
        // Ensure we end at exactly 1.0
        ApplyCameraTransform(1.0f);
        if (zoomScrubber != null)
        {
            zoomScrubber.SetValueWithoutNotify(1.0f);
        }
        activeTourCoroutine = null;
    }


    /// <summary>
    /// Calculates and applies the camera's position and rotation based on a normalized (0-1) time.
    /// </summary>
    private void ApplyCameraTransform(float normalizedTime)
    {
        // This method now uses the logic you provided, and also
        // includes the cameraRotationOffset feature.

        // NOTE: This implementation assumes the presence of variables
        // like 'totalTourDuration', 'initialZoomDuration', 'tourWaitDuration',
        // 'tourSegmentDuration', 'loadedLandmarks', and an 'animationSegments'
        // list with 'posA/posB/rotA/rotB' fields.

        if (animationSegments.Count == 0) return;

        // --- 1. Find which segment and T-value we are in ---
        float totalTime = normalizedTime * totalTourDuration;
        float firstSegmentTotalTime = initialZoomDuration + tourWaitDuration;
        float subsequentSegmentTotalTime = tourSegmentDuration + tourWaitDuration;

        int segmentIndex = 0;
        float timeIntoSegment = 0;
        float currentSegmentTravelDuration = 0;

        if (totalTime <= firstSegmentTotalTime || loadedLandmarks.Count == 1)
        {
            // We are in the first segment (Orbit -> L1)
            segmentIndex = 0;
            timeIntoSegment = totalTime;
            currentSegmentTravelDuration = initialZoomDuration;
        }
        else
        {
            // We are in a subsequent segment (L1 -> L2, etc.)
            float timeAfterFirst = totalTime - firstSegmentTotalTime;
            int subsequentSegmentIndex = Mathf.FloorToInt(timeAfterFirst / subsequentSegmentTotalTime);
            segmentIndex = Mathf.Min(1 + subsequentSegmentIndex, animationSegments.Count - 1);

            float segmentStartTime = firstSegmentTotalTime + (subsequentSegmentIndex * subsequentSegmentTotalTime);
            timeIntoSegment = totalTime - segmentStartTime;
            currentSegmentTravelDuration = tourSegmentDuration;
        }

        var segment = animationSegments[segmentIndex];

        // --- 2. Apply Transform ---
        if (timeIntoSegment <= currentSegmentTravelDuration && currentSegmentTravelDuration > 0)
        {
            // --- We are TRAVELING ---
            HideLandmarkInfo(); // Hide info while moving

            float localT = timeIntoSegment / currentSegmentTravelDuration;
            float smoothT = Mathf.SmoothStep(0.0f, 1.0f, localT);

            // *** ANTI-CLIPPING FIX ***
            // Use Slerp (Spherical Lerp) for position to move in an arc
            // around the planet's center, preventing clipping.
            Vector3 center = planet.position;
            Vector3 dirA = (segment.posA - center).normalized;
            Vector3 dirB = (segment.posB - center).normalized;
            float distA = (segment.posA - center).magnitude;
            float distB = (segment.posB - center).magnitude;

            Vector3 currentDir = Vector3.Slerp(dirA, dirB, smoothT);
            float currentDist = Mathf.Lerp(distA, distB, smoothT);

            mainCamera.transform.position = center + currentDir * currentDist;

            // --- Apply Rotation with Offset ---
            Quaternion orbitalLookAt = Quaternion.Slerp(segment.rotA, segment.rotB, smoothT);
            Quaternion offsetRotation = Quaternion.Euler(cameraRotationOffset);
            mainCamera.transform.rotation = orbitalLookAt * offsetRotation;
        }
        else
        {
            // --- We are WAITING ---
            // Show info for the landmark we just arrived at
            ShowLandmarkInfo(loadedLandmarks[segmentIndex]);

            mainCamera.transform.position = segment.posB;

            // --- Apply Rotation with Offset ---
            Quaternion orbitalLookAt = segment.rotB;
            Quaternion offsetRotation = Quaternion.Euler(cameraRotationOffset);
            mainCamera.transform.rotation = orbitalLookAt * offsetRotation;
        }
    }
    
    // --- PUBLIC METHODS FOR UI & VOICE ---

    public void StartTour()
    {
        if (isFreecam)
        {
            ToggleFreecam(); // Exit freecam if active
        }
        
        // Reset if tour was finished
        if (currentTourTime >= totalTourDuration)
        {
            currentTourTime = 0.0f;
        }

        // Stop the old coroutine if it's running
        if (activeTourCoroutine != null)
        {
            CoroutineUtils.Cancel(this, activeTourCoroutine);
        }
        
        // Start a new one
        activeTourCoroutine = CoroutineUtils.Run(this, TourCoroutine());
    }
    
    public void PauseZoom()
    {
        isPaused = true;
    }

    public void ResumeZoom()
    {
        if (activeTourCoroutine == null)
        {
            StartTour(); // Start fresh if no tour is active
        }
        else
        {
            isPaused = false;
        }
    }
    
    public void StopZoom()
    {
        if (isFreecam)
        {
            ToggleFreecam(); // Exit freecam
        }

        if (activeTourCoroutine != null)
        {
            CoroutineUtils.Cancel(this, activeTourCoroutine);
            activeTourCoroutine = null;
        }
        
        currentTourTime = 0.0f;
        ApplyCameraTransform(0.0f); // Snap to start (orbit)
        HideLandmarkInfo(); // Hide info panel
        
        if (zoomScrubber != null)
        {
            zoomScrubber.SetValueWithoutNotify(0.0f);
        }
    }
    
    public void ToggleFreecam()
    {
        isFreecam = !isFreecam;
        
        if (freecamController != null)
        {
            freecamController.enabled = isFreecam;
        }

        if (isFreecam)
        {
            // We are ENTERING freecam
            isPaused = true; 
            HideLandmarkInfo();
        }
        else
        {
            // We are LEAVING freecam
            // Snap camera back to the timeline
            ScrubZoom(zoomScrubber.value);
            isPaused = false; 
        }
    }

    /// <summary>
    /// Jumps the timeline to the arrival time of a specific landmark.
    /// </summary>
    public void JumpToLandmark(int landmarkIndex)
    {
        if (landmarkIndex < 0 || landmarkIndex >= loadedLandmarks.Count) return;

        if (isFreecam)
        {
            ToggleFreecam(); // Exit freecam
        }
        
        if (activeTourCoroutine != null)
        {
            CoroutineUtils.Cancel(this, activeTourCoroutine);
            activeTourCoroutine = null;
        }
        isPaused = true; 

        // Calculate the exact time of ARRIVAL at this landmark
        float firstSegmentTotalTime = initialZoomDuration + tourWaitDuration;
        float subsequentSegmentTotalTime = tourSegmentDuration + tourWaitDuration;
        float travelEndTime;

        if (landmarkIndex == 0)
        {
            travelEndTime = initialZoomDuration; // Arrive at L1
        }
        else
        {
            // Arrive at L(N)
            travelEndTime = firstSegmentTotalTime + ((landmarkIndex - 1) * subsequentSegmentTotalTime) + tourSegmentDuration;
        }

        if (totalTourDuration <= 0)
        {
            Debug.LogWarning("Total tour duration is zero, cannot jump to landmark.");
            return;
        }
        
        float normalizedTime = travelEndTime / totalTourDuration;
        currentTourTime = travelEndTime;
        
        ApplyCameraTransform(normalizedTime);
        if (zoomScrubber != null)
        {
            zoomScrubber.SetValueWithoutNotify(normalizedTime);
        }
        
        // Also show info, since JumpToLandmark (called by button) implies we
        // want to see the info for where we just jumped.
        ShowLandmarkInfo(loadedLandmarks[landmarkIndex]);
    }
    
    /// <summary>
    /// Called by the Slider to update the tour time.
    /// </summary>
    public void ScrubZoom(float normalizedTime)
    {
        if (isFreecam) return; // Don't scrub if in freecam
        
        if (activeTourCoroutine != null)
        {
            CoroutineUtils.Cancel(this, activeTourCoroutine);
            activeTourCoroutine = null;
        }
        
        isPaused = true; // Scrubbing pauses the tour

        float t = Mathf.Clamp01(normalizedTime);
        currentTourTime = t * totalTourDuration;

        ApplyCameraTransform(t);
    }


    // --- PUBLIC METHODS for Info Panel ---

    /// <summary>
    /// Shows the info panel with data from the given landmark.
    /// </summary>
    public void ShowLandmarkInfo(Landmark landmark)
    {
        if (landmarkInfoPanel == null) return;

        if (landmark == null)
        {
            landmarkInfoPanel.SetActive(false);
            return;
        }
        
        landmarkInfoPanel.SetActive(true);
        if (landmarkNameText != null) landmarkNameText.text = landmark.name;
        if (landmarkLatText != null) landmarkLatText.text = $"Lat: {landmark.latitude:F4}";
        if (landmarkLonText != null) landmarkLonText.text = $"Lon: {landmark.longitude:F4}";
    }

    /// <summary>
    /// Hides the landmark info panel.
    /// </summary>
    public void HideLandmarkInfo()
    {
        if (landmarkInfoPanel != null)
        {
            landmarkInfoPanel.SetActive(false);
        }
    }
}

