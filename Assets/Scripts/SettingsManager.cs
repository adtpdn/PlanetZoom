using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI; // For Button, Slider etc.
using TMPro; // For TextMeshPro Dropdown

/// <summary>
/// Manages the settings panel, graphics quality, and quitting the application.
/// </summary>
public class SettingsManager : MonoBehaviour
{
    [Header("UI References")]
    [Tooltip("The parent GameObject for the entire settings menu.")]
    [SerializeField]
    private GameObject settingsPanel;
    
    [Tooltip("The TextMeshPro Dropdown for quality settings.")]
    [SerializeField]
    private TMP_Dropdown qualityDropdown;

    private const string QUALITY_PREF_KEY = "GraphicsQuality";
    private List<string> qualityLevels;

    void Start()
    {
        // Ensure panel is hidden at start
        if (settingsPanel != null)
        {
            settingsPanel.SetActive(false);
        }

        // Set up the quality dropdown
        InitializeQualityDropdown();
    }

    /// <summary>
    /// Populates the quality dropdown with Unity's quality levels
    /// and loads the saved setting.
    /// </summary>
    void InitializeQualityDropdown()
    {
        if (qualityDropdown == null)
        {
            Debug.LogWarning("Quality Dropdown is not assigned in SettingsManager.");
            return;
        }

        // Get the names of all quality levels (e.g., "Low", "Medium", "High")
        qualityLevels = QualitySettings.names.ToList();
        
        qualityDropdown.ClearOptions();
        qualityDropdown.AddOptions(qualityLevels);

        // Load the saved quality level, defaulting to the current one
        int currentQuality = PlayerPrefs.GetInt(QUALITY_PREF_KEY, QualitySettings.GetQualityLevel());

        // Clamp value just in case quality settings changed
        currentQuality = Mathf.Clamp(currentQuality, 0, qualityLevels.Count - 1);

        // Set the dropdown value without triggering the listener
        qualityDropdown.value = currentQuality;
        qualityDropdown.RefreshShownValue();
        
        // Apply the loaded setting
        SetQualityLevel(currentQuality, false); // Don't re-save

        // Now, add the listener for future changes
        qualityDropdown.onValueChanged.AddListener((index) => SetQualityLevel(index, true));
    }

    /// <summary>
    /// Called by the dropdown to change the graphics quality.
    /// </summary>
    /// <param name="index">The index of the quality level.</param>
    /// <param name="saveSetting">Should this change be saved to PlayerPrefs?</param>
    public void SetQualityLevel(int index, bool saveSetting = true)
    {
        if (index < 0 || index >= qualityLevels.Count) return;

        QualitySettings.SetQualityLevel(index, true);
        
        if (saveSetting)
        {
            PlayerPrefs.SetInt(QUALITY_PREF_KEY, index);
            PlayerPrefs.Save(); // Force save
        }
        
        Debug.Log($"Graphics Quality set to: {qualityLevels[index]}");
    }

    /// <summary>
    // Toggles the visibility of the settings panel.
    /// </summary>
    public void ToggleSettingsPanel()
    {
        if (settingsPanel != null)
        {
            settingsPanel.SetActive(!settingsPanel.activeSelf);
        }
    }

    /// <summary>
    /// Quits the application.
    /// This is platform-dependent.
    /// </summary>
    public void QuitGame()
    {
        Debug.Log("Quit game requested.");

#if UNITY_EDITOR
        // If in the Unity Editor, stop playing
        UnityEditor.EditorApplication.isPlaying = false;
#elif UNITY_WEBGL
        // In WebGL, we can't close the tab.
        // It's best to hide the "Quit" button in WebGL builds.
        Debug.LogWarning("Application.Quit() is not supported in WebGL.");
#else
        // For standalone builds (Windows, Mac, Linux)
        Application.Quit();
#endif
    }
}

