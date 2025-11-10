using UnityEngine;

/// <summary>
/// The base abstract class for all timeline events ("nodes").
/// All other events (Move, Particle, Animate) MUST inherit from this.
/// </summary>
public abstract class TimelineEvent : ScriptableObject
{
    [Tooltip("How long this event should last, in seconds.")]
    public float Duration = 1.0f;

    // A reference to the controller playing this event
    protected ModularTimelineController _controller;

    /// <summary>
    /// Called once by the controller before playback starts.
    /// </summary>
    public virtual void Initialize(ModularTimelineController controller)
    {
        _controller = controller;
    }

    /// <summary>
    /// Called every frame this event is active.
    /// </summary>
    /// <param name="t">Normalized time (0-1) representing this event's progress.</param>
    public abstract void Execute(float t);

    /// <summary>
    /// Called when the timeline is forcibly stopped.
    /// Use this to clean up (e.g., stop particles).
    /// </summary>
    public virtual void StopEvent()
    {
        // Base implementation does nothing
    }
}