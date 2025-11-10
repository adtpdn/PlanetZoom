using UnityEngine;

/// <summary>
/// A simple event that just waits for its duration. A "pause" or "hold" node.
/// </summary>
[CreateAssetMenu(fileName = "NewWaitEvent", menuName = "Timeline/Events/Wait for Duration")]
public class WaitForDurationEvent : TimelineEvent
{
    // This event does nothing but consume time.
    // The base `Duration` property is all it needs.
    
    public override void Execute(float t)
    {
        // We don't need to do anything here.
        // The controller will just wait for `Duration` seconds.
    }
}