using UnityEngine;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// This MonoBehaviour plays a TimelineAsset. It handles the logic for
/// playing, pausing, stopping, and scrubbing through the list of TimelineEvents.
/// </summary>
public class ModularTimelineController : MonoBehaviour
{
    [Tooltip("The TimelineAsset to play. This can be assigned in the Inspector or at runtime.")]
    public TimelineAsset timelineAsset;

    [Tooltip("A 'binding' for the main camera, which many events might want to control.")]
    public Camera mainCamera;

    [Tooltip("A 'binding' for the main subject, like the planet, which many events might want to reference.")]
    public Transform planetTransform;

    [Header("Event Bindings")]
    [Tooltip("A full-screen CanvasGroup (with a black Image) used for fading.")]
    public CanvasGroup fadeScreenGroup;

    public bool IsPlaying { get; private set; }
    public bool IsPaused { get; private set; }
    
    public float CurrentTime { get; private set; }
    public float TotalDuration => timelineAsset != null ? timelineAsset.TotalDuration : 0;

    private Coroutine _activeTimelineCoroutine;
    
    // Public event for UI or other scripts to listen to time changes
    public event System.Action<float> OnTimeUpdated; // Provides normalized time (0-1)

    /// <summary>
    /// Plays the assigned TimelineAsset from the beginning or resumes if paused.
    /// </summary>
    public void Play()
    {
        if (timelineAsset == null)
        {
            Debug.LogError("No TimelineAsset assigned to ModularTimelineController.", this);
            return;
        }

        if (IsPlaying && IsPaused)
        {
            // Resume
            Resume();
            return;
        }

        if (IsPlaying)
        {
            // Already playing, do nothing or restart? Let's restart.
            Stop();
        }

        // Start new
        IsPlaying = true;
        IsPaused = false;
        _activeTimelineCoroutine = StartCoroutine(RunTimeline());
    }

    /// <summary>
    /// Pauses the currently playing timeline.
    /// </summary>
    public void Pause()
    {
        if (IsPlaying && !IsPaused)
        {
            IsPaused = true;
        }
    }

    /// <summary>
    /// Resumes the currently paused timeline.
    /// </summary>
    public void Resume()
    {
        if (IsPlaying && IsPaused)
        {
            IsPaused = false;
        }
    }

    /// <summary>
    /// Stops timeline playback and resets time to zero.
    /// </summary>
    public void Stop()
    {
        if (_activeTimelineCoroutine != null)
        {
            StopCoroutine(_activeTimelineCoroutine);
            _activeTimelineCoroutine = null;
        }
        
        IsPlaying = false;
        IsPaused = false;
        CurrentTime = 0;
        OnTimeUpdated?.Invoke(0);
        
        // Optionally, tell events to clean up (e.g., stop particles)
        // This requires adding a `StopEvent()` method to TimelineEvent
        foreach (var evt in timelineAsset.Events)
        {
            evt.StopEvent();
        }
    }

    /// <summary>
    /// Jumps the timeline to a specific normalized time (0-1).
    /// Note: This is a "hard" scrub. It finds the event at that time
    /// and applies its "end" state.
    /// </summary>
    public void Scrub(float normalizedTime)
    {
        if (timelineAsset == null) return;

        Stop(); // Stop any playback
        IsPaused = true; // Enter a paused state

        float targetTime = Mathf.Clamp01(normalizedTime) * TotalDuration;
        CurrentTime = targetTime;
        
        ApplyTimelineState(CurrentTime);
        OnTimeUpdated?.Invoke(normalizedTime);
    }
    
    /// <summary>
    /// The main coroutine that iterates through and executes timeline events.
    /// </summary>
    private IEnumerator RunTimeline()
    {
        // Initialize all events before starting
        foreach (var evt in timelineAsset.Events)
        {
            evt.Initialize(this);
        }

        float timelineStartTime = Time.time - CurrentTime;

        while (CurrentTime < TotalDuration)
        {
            // Handle Pausing
            if (IsPaused)
            {
                // While paused, update the timeline start time to resume correctly
                timelineStartTime = Time.time - CurrentTime;
                yield return null;
                continue;
            }

            CurrentTime = Time.time - timelineStartTime;
            
            // This is the "playback" loop
            ApplyTimelineState(CurrentTime);

            // Update listeners (e.g., UI Slider)
            OnTimeUpdated?.Invoke(CurrentTime / TotalDuration);

            if (CurrentTime >= TotalDuration)
            {
                break;
            }

            yield return null;
        }

        // Timeline finished
        CurrentTime = TotalDuration;
        ApplyTimelineState(CurrentTime); // Ensure final state is applied
        OnTimeUpdated?.Invoke(1.0f);
        
        Stop();
    }

    /// <summary>
    /// Calculates the state of all events at a specific time.
    /// This is the core of the timeline "player".
    /// </summary>
    private void ApplyTimelineState(float time)
    {
        float eventStartTime = 0;
        foreach (var evt in timelineAsset.Events)
        {
            float eventEndTime = eventStartTime + evt.Duration;
            
            // Determine the "local" time for the event
            float localTime = time - eventStartTime;
            
            // Calculate normalized progress (0-1) within this event's duration
            float t = (evt.Duration > 0) ? Mathf.Clamp01(localTime / evt.Duration) : (localTime >= 0 ? 1 : 0);
            
            evt.Execute(t);
            
            eventStartTime = eventEndTime;
        }
    }
}