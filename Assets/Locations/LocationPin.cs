using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// A generic data structure for any point of interest on the globe.
/// </summary>
[System.Serializable]
public class LocationData
{
    public string name;
    public string country;
    public string locationType; // e.g., "Capital", "City", "Landmark"
    public float latitude;
    public float longitude;
    public string sceneName; // For the "flat plane" scene
}

/// <summary>
/// Helper class to deserialize the list from JSON.
/// </summary>
[System.Serializable]
public class LocationList
{
    // The JSON root key MUST match this variable name: "locations"
    public List<LocationData> locations;
}

/// <summary>
/// This component is attached to the "LocationPinPrefab".
/// It holds the data for that specific location.
/// The PlanetZoomController looks for this component on raycast hits.
/// </summary>
public class LocationPin : MonoBehaviour
{
    public LocationData data;
}