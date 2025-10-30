using System.Collections; 
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;
using TMPro; 
using System.Runtime.InteropServices; // Needed for DllImport

// --- PLATFORM-DEPENDENT CODE ---
// This block imports the Windows Speech API ONLY when not building for WebGL
#if !UNITY_WEBGL
using UnityEngine.Windows.Speech;
#endif

/// <summary>
/// A helper class to store keyword/event pairs in the inspector.
/// </summary>
[System.Serializable]
public class VoiceCommand
{
    public string keyword;
    public UnityEvent onRecognized;
}

/// <summary>
/// Manages multiple voice commands and triggers corresponding UnityEvents.
/// Uses Windows.Speech on Standalone and Web Speech API (via .jslib) on WebGL.
/// </summary>
public class VoiceInputManager : MonoBehaviour
{
    [Header("Voice Commands")]
    [Tooltip("A list of keywords and the events they should trigger.")]
    [SerializeField]
    private List<VoiceCommand> voiceCommands = new List<VoiceCommand>();

    [Header("Feedback")]
    [Tooltip("Text to display the recognized voice command.")]
    [SerializeField]
    private TMP_Text voiceFeedbackText;
    [SerializeField]
    private Color successColor = Color.green;
    [SerializeField]
    private Color defaultColor = Color.white;
    [SerializeField]
    private float feedbackDisplayTime = 3.0f;
    [SerializeField]
    private string defaultFeedbackText = "Awaiting voice command...";

    private Coroutine resetFeedbackCoroutine;
    private Dictionary<string, UnityEvent> commandActions = new Dictionary<string, UnityEvent>();

    // --- PLATFORM-DEPENDENT CODE: C# <-> JavaScript Bridge ---
    // These functions are implemented in WebGLSpeech.jslib
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void StartListening_JS(string gameObjectName, string callbackMethodName);

    [DllImport("__Internal")]
    private static extern void StopListening_JS();
#endif

    // --- PLATFORM-DEPENDENT CODE: Windows Speech ---
#if !UNITY_WEBGL
    private KeywordRecognizer keywordRecognizer;
#endif

    void Start()
    {
        // --- 1. Common Setup (for all platforms) ---
        if (voiceFeedbackText != null)
        {
            voiceFeedbackText.text = defaultFeedbackText;
            voiceFeedbackText.color = defaultColor;
        }

        if (voiceCommands == null || voiceCommands.Count == 0)
        {
            Debug.LogWarning("VoiceInputManager: No voice commands have been set up.");
            return;
        }

        // 1a. Prepare keywords and actions dictionary
        foreach (var command in voiceCommands)
        {
            if (string.IsNullOrEmpty(command.keyword))
            {
                Debug.LogWarning("VoiceInputManager: A command is missing a keyword.");
                continue;
            }
            if (command.onRecognized == null)
            {
                Debug.LogWarning($"VoiceInputManager: The command '{command.keyword}' has no action assigned.");
                continue;
            }

            string keyword = command.keyword.ToLower(); // Always use lowercase for matching
            if (!commandActions.ContainsKey(keyword))
            {
                commandActions.Add(keyword, command.onRecognized);
            }
            else
            {
                Debug.LogWarning($"VoiceInputManager: Duplicate keyword '{keyword}'. Only the first one will be used.");
            }
        }

        // --- 2. Platform-Specific Setup ---
#if UNITY_WEBGL && !UNITY_EDITOR
        // --- 2a. WEBGL ---
        // We are in a WebGL build. Call the JavaScript function to start listening.
        // It will send results back to the "OnWebGLSpeechResult" method.
        StartListening_JS(gameObject.name, "OnWebGLSpeechResult");
        Debug.Log("VoiceInputManager: WebGL Speech Recognition started.");

#elif !UNITY_WEBGL
        // --- 2b. NOT WEBGL (e.g., Windows Standalone) ---
        // We use the Windows.Speech API as before.
        List<string> keywords = commandActions.Keys.ToList();
        if (keywords.Count > 0)
        {
            keywordRecognizer = new KeywordRecognizer(keywords.ToArray());
            keywordRecognizer.OnPhraseRecognized += OnPhraseRecognized;
            keywordRecognizer.Start();
            Debug.Log($"VoiceInputManager: Windows Speech started. Listening for {keywords.Count} keywords...");
        }
        else
        {
            Debug.LogWarning("VoiceInputManager: No valid keywords found to listen for.");
        }
#else
        // --- 2c. OTHER (e.g., In-Editor, or unsupported platform) ---
        Debug.LogWarning("VoiceInputManager: Voice commands are not supported in this build target (e.g., Unity Editor). Disabling component.");
        if (voiceFeedbackText != null)
        {
            voiceFeedbackText.text = "Voice not supported in Editor";
            voiceFeedbackText.color = defaultColor;
        }
        this.enabled = false; // Disable this script
#endif
    }

    /// <summary>
    /// Clean up the recognizer when the object is destroyed.
    /// </summary>
    void OnDestroy()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        // --- WEBGL ---
        StopListening_JS();

#elif !UNITY_WEBGL
        // --- NOT WEBGL (e.g., Windows Standalone) ---
        if (keywordRecognizer != null)
        {
            keywordRecognizer.OnPhraseRecognized -= OnPhraseRecognized;
            keywordRecognizer.Stop();
            keywordRecognizer.Dispose();
        }
#endif
    }


    // --- PLATFORM-DEPENDENT CODE: Receivers ---

#if !UNITY_WEBGL
    /// <summary>
    /// (Windows Only) Called by the KeywordRecognizer when a phrase is matched.
    /// </summary>
    private void OnPhraseRecognized(PhraseRecognizedEventArgs args)
    {
        string recognizedKeyword = args.text.ToLower();
        Debug.Log($"VoiceInputManager (Windows): Recognized '{recognizedKeyword}'");
        if (commandActions.TryGetValue(recognizedKeyword, out UnityEvent action))
        {
            ShowFeedback($"Command: {args.text}", successColor);
            action?.Invoke();
        }
    }
#endif

#if UNITY_WEBGL
    /// <summary>
    /// (WebGL Only) Called by the WebGLSpeech.jslib plugin via SendMessage.
    /// </summary>
    public void OnWebGLSpeechResult(string transcript)
    {
        string recognizedText = transcript.ToLower().Trim();
        Debug.Log($"VoiceInputManager (WebGL): Heard '{recognizedText}'");
        
        // Find the *first* matching keyword in the transcript
        foreach (var command in commandActions)
        {
            if (recognizedText.Contains(command.Key))
            {
                Debug.Log($"VoiceInputManager (WebGL): Matched keyword '{command.Key}'");
                ShowFeedback($"Command: {command.Key}", successColor);
                command.Value.Invoke(); // Invoke the UnityEvent
                return; // Only fire the first match
            }
        }

        // Optional: Show non-matching speech
        // ShowFeedback(recognizedText, defaultColor); 
    }
#endif


    // --- COMMON HELPER METHODS ---

    /// <summary>
    /// Displays feedback text and starts the timer to reset it.
    /// </summary>
    private void ShowFeedback(string text, Color color)
    {
        if (voiceFeedbackText == null) return;

        voiceFeedbackText.text = text;
        voiceFeedbackText.color = color;

        if (resetFeedbackCoroutine != null)
        {
            StopCoroutine(resetFeedbackCoroutine);
        }
        resetFeedbackCoroutine = StartCoroutine(ResetFeedbackText());
    }

    /// <summary>
    /// Coroutine to reset the feedback text after a delay.
    /// </summary>
    private IEnumerator ResetFeedbackText()
    {
        yield return new WaitForSeconds(feedbackDisplayTime);
        if (voiceFeedbackText != null)
        {
            voiceFeedbackText.text = defaultFeedbackText;
            voiceFeedbackText.color = defaultColor;
        }
    }
}

