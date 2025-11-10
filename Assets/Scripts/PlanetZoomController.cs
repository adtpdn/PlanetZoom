using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Networking; // For UnityWebRequest
using System.Collections;
using System.Collections.Generic;
using System.IO; // For Path
using TMPro; // For TextMeshPro

/// <summary>
/// Main controller for the planet tour.
/// Loads all location data, spawns clickable pins,
/// and dynamically generates a timeline when a pin is clicked.
/// </summary>
[RequireComponent(typeof(ModularTimelineController))]
public class PlanetZoomController : MonoBehaviour
{
    [Header("Core References")]
    [SerializeField] private Camera mainCamera;
    [SerializeField] public Transform planet; // Made public for ToggleEvent
    [SerializeField] private SphereCollider planetCollider;
    [SerializeField] private Slider zoomScrubber;
    [SerializeField] private FreecamController freecamController;
    private ModularTimelineController _timelineController;

    [Header("Location Data & Spawning")]
    [Tooltip("The JSON file in StreamingAssets to load locations from.")]
    [SerializeField] private string locationsFileName = "WorldLocations.json";
    [Tooltip("The prefab to spawn for each location. Must have a LocationPin component.")]
    [SerializeField] private GameObject locationPinPrefab; // A prefab with LocationPin.cs on it

    [Header("Transition Objects")]
    [Tooltip("A reference to the 'flat plane' terrain object to show after zooming in.")]
    [SerializeField] public GameObject flatTerrainObject; // Made public for ToggleEvent

    [Header("UI (Info Panel)")]
    [SerializeField] private GameObject landmarkInfoPanel;
    [SerializeField] private TMP_Text landmarkNameText;
    [SerializeField] private TMP_Text landmarkLatText;
    [SerializeField] private TMP_Text landmarkLonText;
    [SerializeField] private TMP_Text landmarkTypeText; // For showing "Capital", "City", etc.

    [Header("Animation Parameters")]
    [Tooltip("How long the zoom from orbit/freecam to the location takes.")]
    [SerializeField] private float zoomToLocationDuration = 2.0f;
    [Tooltip("How long to wait at the location before the fade/transition.")]
    [SerializeField] private float waitAtLocationDuration = 1.0f;
    [Tooltip("How long the fade to/from black takes.")]
    [SerializeField] private float fadeDuration = 0.5f;
    [Tooltip("How long to hold on the 'flat plane' terrain view.")]
    [SerializeField] private float waitOnTerrainDuration = 5.0f;
    
    [Space]
    [Tooltip("How far from the surface to stop the camera when zooming in.")]
    [SerializeField] public float surfaceOffset = 10.0f;
    [Tooltip("The starting camera position in orbit.")]
    [SerializeField] public Vector3 orbitalPosition = new Vector3(0, 50, -100);
    [Tooltip("The point the camera looks at from orbit.")]
    [SerializeField] public Vector3 orbitalLookAt = Vector3.zero;
    [Tooltip("Applies a local rotation offset to the camera (e.g., (0, 15, 0)).")]
    [SerializeField] public Vector3 cameraRotationOffset = Vector3.zero;

    // --- Private State ---
    private List<LocationData> loadedLocations = new List<LocationData>();
    private float planetRadius;
    private bool isFreecam = false;

    void Awake()
    {
        if (mainCamera == null) mainCamera = Camera.main;
        if (freecamController == null) freecamController = mainCamera.GetComponent<FreecamController>();
        _timelineController = GetComponent<ModularTimelineController>();

        // Pass essential references to the timeline controller
        _timelineController.mainCamera = this.mainCamera;
        _timelineController.planetTransform = this.planet;

        // Calculate planet radius from its collider
        if (planetCollider != null)
        {
            // Assumes uniform scale. Using Y-axis as a reliable scalar.
            planetRadius = planetCollider.radius * planet.transform.lossyScale.y;
        }
        else
        {
            Debug.LogError("Planet Collider is not assigned! Cannot calculate radius. Assuming 50.", this);
            planetRadius = 50f; // Default
        }

        // Set initial camera state
        mainCamera.transform.position = orbitalPosition;
        mainCamera.transform.rotation = Quaternion.LookRotation((orbitalLookAt - orbitalPosition).normalized);
        mainCamera.transform.rotation *= Quaternion.Euler(cameraRotationOffset); // Apply offset

        // Ensure correct initial states
        if (freecamController != null) freecamController.enabled = false;
        if (flatTerrainObject != null) flatTerrainObject.SetActive(false);
    }

    void Start()
    {
        // Wire up the slider to the timeline controller
        if (zoomScrubber != null)
        {
            zoomScrubber.minValue = 0;
            zoomScrubber.maxValue = 1;
            zoomScrubber.onValueChanged.AddListener(ScrubZoom);
            
            // Have the controller update the scrubber when it plays
            _timelineController.OnTimeUpdated += (normalizedTime) =>
            {
                zoomScrubber.SetValueWithoutNotify(normalizedTime);
            };
        }

        HideLocationInfo();
        StartCoroutine(LoadLocationDataCoroutine());
    }

    /// <summary>
    /// Update loop to listen for clicks on location pins.
    /// </summary>
    void Update()
    {
        // Don't detect clicks if a timeline is playing or in freecam
        if (_timelineController.IsPlaying || isFreecam)
        {
            return;
        }
        
        // Use New Input System for click check
        if (UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame)
        {
            Ray ray = mainCamera.ScreenPointToRay(UnityEngine.InputSystem.Mouse.current.position.ReadValue());
            if (Physics.Raycast(ray, out RaycastHit hit))
            {
                // Check if we hit a LocationPin
                LocationPin pin = hit.collider.GetComponent<LocationPin>();
                if (pin != null)
                {
                    Debug.Log($"Clicked on location: {pin.data.name}");
                    PlayTourToLocation(pin);
                }
            }
        }
    }

    /// <summary>
    /// Loads the location JSON file from StreamingAssets, handling different platforms.
    /// </summary>
    IEnumerator LoadLocationDataCoroutine()
    {
        string path = Path.Combine(Application.streamingAssetsPath, locationsFileName);
        string jsonText = "";

#if UNITY_WEBGL && !UNITY_EDITOR
        // --- WebGL Path ---
        UnityWebRequest www = UnityWebRequest.Get(path);
        yield return www.SendWebRequest();
        if (www.result != UnityWebRequest.Result.Success) {
            Debug.LogError($"Failed to load location file: {www.error} at path {path}");
            yield break;
        }
        jsonText = www.downloadHandler.text;
#else
        // --- Editor/Desktop Path ---
        if (File.Exists(path)) {
            jsonText = File.ReadAllText(path);
        } else {
            Debug.LogError($"Could not find location file at: {path}");
            yield break;
        }
        yield return null; // Wait one frame for consistent flow
#endif

        // Once text is loaded, process it
        ProcessLoadedData(jsonText);
    }

    /// <summary>
    /// Deserializes the JSON and spawns the location pins.
    /// </summary>
    void ProcessLoadedData(string jsonText)
    {
        try
        {
            LocationList list = JsonUtility.FromJson<LocationList>(jsonText);
            loadedLocations = list.locations;
            Debug.Log($"Successfully loaded {loadedLocations.Count} locations.");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"Failed to parse Locations JSON: {e.Message}");
            return;
        }

        SpawnLocations();
    }

    /// <summary>
    /// Instantiates the clickable location pin prefabs onto the globe.
    /// </summary>
    void SpawnLocations()
    {
        if (locationPinPrefab == null)
        {
            Debug.LogError("LocationPinPrefab is not assigned!", this);
            return;
        }

        foreach (var location in loadedLocations)
        {
            // Convert Lat/Long to a 3D position and surface normal
            var (worldPos, worldNormal) = GetWorldPositionFromLatLong(location.latitude, location.longitude);
            
            // Orient the prefab to be "upright" on the planet's surface
            Quaternion landmarkRotation = Quaternion.FromToRotation(Vector3.up, worldNormal);

            GameObject pinGO = Instantiate(locationPinPrefab, worldPos, landmarkRotation, planet);
            pinGO.name = $"Pin - {location.name}";
            
            // Get the component and assign its data
            LocationPin pinComponent = pinGO.GetComponent<LocationPin>();
            if (pinComponent == null)
            {
                Debug.LogError($"LocationPinPrefab '{locationPinPrefab.name}' is missing the LocationPin.cs component!");
                return;
            }
            pinComponent.data = location;
        }
    }

    /// <summary>
    /// This is the core logic. It dynamically builds and plays a timeline
    /// to zoom into a specific location.
    /// </summary>
    private void PlayTourToLocation(LocationPin pin)
    {
        if (isFreecam) ToggleFreecam(); // Exit freecam if active
        
        // Stop any currently running timeline
        _timelineController.Stop();

        // --- 1. Get Start and End states for the camera ---
        Vector3 startPos = mainCamera.transform.position;
        // "De-apply" the offset to get the base rotation for a clean Slerp
        Quaternion startRot = mainCamera.transform.rotation * Quaternion.Inverse(Quaternion.Euler(cameraRotationOffset)); 

        var (surfacePoint, surfaceNormal) = GetWorldPositionFromLatLong(pin.data.latitude, pin.data.longitude);
        float finalOffset = Mathf.Max(surfaceOffset, mainCamera.nearClipPlane + 0.1f);
        Vector3 endPos = surfacePoint + surfaceNormal * finalOffset;
        Quaternion endRot = Quaternion.LookRotation((surfacePoint - endPos).normalized, surfaceNormal);

        // --- 2. Create a new, temporary TimelineAsset ---
        // This is a ScriptableObject, but we create an "instance" of it in memory.
        TimelineAsset tourAsset = ScriptableObject.CreateInstance<TimelineAsset>();
        tourAsset.name = $"DynamicTour_{pin.data.name}";
        
        // --- 3. Build the Event Sequence ---

        // Event 1: Zoom from current position to the location
        MoveTransformEvent zoomInEvent = ScriptableObject.CreateInstance<MoveTransformEvent>();
        zoomInEvent.name = "Zoom to Location";
        zoomInEvent.Duration = zoomToLocationDuration;
        zoomInEvent.TargetToMove = MoveTransformEvent.TargetBinding.MainCamera;
        zoomInEvent.StartPosition = startPos;
        zoomInEvent.StartRotation = startRot.eulerAngles;
        zoomInEvent.EndPosition = endPos;
        zoomInEvent.EndRotation = endRot.eulerAngles;
        zoomInEvent.UseEasing = true;
        zoomInEvent.UseSlerpPosition = true; // Use curved path
        tourAsset.Events.Add(zoomInEvent);

        // Event 2: Hold camera at location (and show info)
        WaitForDurationEvent waitEvent = ScriptableObject.CreateInstance<WaitForDurationEvent>();
        waitEvent.name = "Wait at Location";
        waitEvent.Duration = waitAtLocationDuration;
        tourAsset.Events.Add(waitEvent);
        ShowLocationInfo(pin.data); // Show info during the wait

        // Event 3: Fade to Black
        FadeScreenEvent fadeOutEvent = ScriptableObject.CreateInstance<FadeScreenEvent>();
        fadeOutEvent.name = "Fade Out";
        fadeOutEvent.Duration = fadeDuration;
        fadeOutEvent.Direction = FadeScreenEvent.FadeDirection.FadeOut;
        tourAsset.Events.Add(fadeOutEvent);

        // Event 4: Toggle GameObjects (Hide Globe, Show Terrain)
        ToggleGameObjectEvent hideGlobeEvent = ScriptableObject.CreateInstance<ToggleGameObjectEvent>();
        hideGlobeEvent.name = "Hide Globe";
        hideGlobeEvent.Duration = 0; // Instant
        hideGlobeEvent.Target = ToggleGameObjectEvent.TargetObject.Planet;
        hideGlobeEvent.State = ToggleGameObjectEvent.TargetState.Disable;
        tourAsset.Events.Add(hideGlobeEvent);
        
        ToggleGameObjectEvent showTerrainEvent = ScriptableObject.CreateInstance<ToggleGameObjectEvent>();
        showTerrainEvent.name = "Show Terrain";
        showTerrainEvent.Duration = 0; // Instant
        showTerrainEvent.Target = ToggleGameObjectEvent.TargetObject.FlatTerrain;
        showTerrainEvent.State = ToggleGameObjectEvent.TargetState.Enable;
        tourAsset.Events.Add(showTerrainEvent);
        
        // Event 5: Teleport Camera to Terrain Start (as an instant 'Move' event)
        MoveTransformEvent teleportEvent = ScriptableObject.CreateInstance<MoveTransformEvent>();
        teleportEvent.name = "Teleport to Terrain";
        teleportEvent.Duration = 0; // Instant
        teleportEvent.TargetToMove = MoveTransformEvent.TargetBinding.MainCamera;
        // TODO: You would replace this with the actual start pos/rot for your flat terrain
        Vector3 terrainStartPos = flatTerrainObject.transform.position + Vector3.up * 10; // Example start
        Quaternion terrainStartRot = flatTerrainObject.transform.rotation * Quaternion.Euler(30, 0, 0); // Example rot
        teleportEvent.StartPosition = terrainStartPos;
        teleportEvent.EndPosition = terrainStartPos;
        // De-apply offset for storing the base rotation
        teleportEvent.StartRotation = (terrainStartRot * Quaternion.Inverse(Quaternion.Euler(cameraRotationOffset))).eulerAngles;
        teleportEvent.EndRotation = (terrainStartRot * Quaternion.Inverse(Quaternion.Euler(cameraRotationOffset))).eulerAngles;
        tourAsset.Events.Add(teleportEvent);

        // Event 6: Fade In
        FadeScreenEvent fadeInEvent = ScriptableObject.CreateInstance<FadeScreenEvent>();
        fadeInEvent.name = "Fade In";
        fadeInEvent.Duration = fadeDuration;
        fadeInEvent.Direction = FadeScreenEvent.FadeDirection.FadeIn;
        tourAsset.Events.Add(fadeInEvent);
        
        // Event 7: Wait on terrain
        WaitForDurationEvent waitTerrainEvent = ScriptableObject.CreateInstance<WaitForDurationEvent>();
        waitTerrainEvent.name = "Wait on Terrain";
        waitTerrainEvent.Duration = waitOnTerrainDuration;
        tourAsset.Events.Add(waitTerrainEvent);

        // --- 4. Assign and Play the new timeline ---
        _timelineController.timelineAsset = tourAsset;
        _timelineController.Play();
    }

    /// <summary>
    /// Converts latitude and longitude to a 3D world position and normal on the planet.
    /// </summary>
    public (Vector3, Vector3) GetWorldPositionFromLatLong(float lat, float lon)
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
    
    // --- Public controls for UI Buttons (Play, Pause, etc.) ---

    /// <summary>
    /// "Start Tour" button now just resets to orbit.
    /// </summary>
    public void StartTour()
    {
        StopZoom();
    }
    
    public void PauseZoom()
    {
        _timelineController.Pause();
    }

    public void ResumeZoom()
    {
        _timelineController.Play(); // Play() handles resume logic
    }

    /// <summary>
    /// Stops any timeline and resets the view to the orbital position.
    /// </summary>
    public void StopZoom()
    {
        if (isFreecam) ToggleFreecam(); // Exit freecam if active
        
        _timelineController.Stop(); // This also cleans up the dynamic asset
        HideLocationInfo();
        
        // Reset scene to default (Globe visible, terrain hidden)
        if (planet != null) planet.gameObject.SetActive(true);
        if (flatTerrainObject != null) flatTerrainObject.SetActive(false);
        
        // Go back to orbit
        Vector3 orbitRot = (Quaternion.LookRotation((orbitalLookAt - orbitalPosition).normalized) * Quaternion.Euler(cameraRotationOffset)).eulerAngles;
        mainCamera.transform.position = orbitalPosition;
        mainCamera.transform.rotation = Quaternion.Euler(orbitRot);
    }

    /// <summary>
    /// Toggles the FreecamController on/off.
    /// </summary>
    public void ToggleFreecam()
    {
        isFreecam = !isFreecam;
        if (freecamController != null) freecamController.enabled = isFreecam;
        
        if (isFreecam)
        {
            // We are ENTERING freecam
            _timelineController.Pause(); // Pause the timeline
            HideLocationInfo();
        }
        else
        {
            // We are LEAVING freecam
            // Snap camera back to the timeline's current position
            ScrubZoom(zoomScrubber.value); 
        }
    }

    /// <summary>
    /// Called by the Slider to update the tour time.
    /// </summary>
    public void ScrubZoom(float normalizedTime)
    {
        if (isFreecam) return; // Don't scrub if in freecam
        
        // Scrubbing pauses the timeline
        _timelineController.Scrub(normalizedTime);
    }


    // --- Info Panel Methods ---

    /// <summary>
    /// Shows the info panel with data from the given location.
    /// </summary>
    public void ShowLocationInfo(LocationData location)
    {
        if (landmarkInfoPanel == null || location == null) return;
        
        landmarkInfoPanel.SetActive(true);
        
        if (landmarkNameText != null) 
            landmarkNameText.text = $"{location.name}, {location.country}";
        
        if (landmarkTypeText != null) 
        {
            // Only show the type if it's not null or empty
            bool hasType = !string.IsNullOrEmpty(location.locationType);
            landmarkTypeText.gameObject.SetActive(hasType);
            if(hasType) landmarkTypeText.text = location.locationType;
        }
        
        if (landmarkLatText != null) 
            landmarkLatText.text = $"Lat: {location.latitude:F4}";
        
        if (landmarkLonText != null) 
            landmarkLonText.text = $"Lon: {location.longitude:F4}";
    }

    /// <summary>
    /// Hides the landmark info panel.
    /// </summary>
    public void HideLocationInfo()
    {
        if (landmarkInfoPanel != null)
        {
            landmarkInfoPanel.SetActive(false);
        }
    }
}