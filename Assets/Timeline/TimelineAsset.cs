using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// A ScriptableObject that represents a timeline.
/// It holds a list of TimelineEvent "nodes".
/// You can create this in the project: Right-Click -> Create -> Timeline -> New Timeline Asset
/// </summary>
[CreateAssetMenu(fileName = "NewTimelineAsset", menuName = "Timeline/New Timeline Asset")]
public class TimelineAsset : ScriptableObject
{
    [Tooltip("The list of events that will play in sequence.")]
    public List<TimelineEvent> Events = new List<TimelineEvent>();

    /// <summary>
    /// Calculates the total duration of all events in this timeline.
    /// </summary>
    public float TotalDuration
    {
        get
        {
            float total = 0;
            foreach (var evt in Events)
            {
                if (evt != null)
                {
                    total += evt.Duration;
                }
            }
            return total;
        }
    }
}