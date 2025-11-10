using UnityEngine;

/// <summary>
/// An event node that plays an animation trigger on an Animator.
/// </summary>
[CreateAssetMenu(fileName = "NewAnimationEvent", menuName = "Timeline/Events/Play Animation")]
public class PlayAnimationEvent : TimelineEvent
{
    [Tooltip("The Animator component to control.")]
    public Animator TargetAnimator;
    
    [Tooltip("The name of the animation trigger to fire (e.g., 'Wave', 'OpenDoor').")]
    public string AnimationTriggerName;

    private bool _hasFired = false;

    public override void Execute(float t)
    {
        // This is a "one-shot" event that fires at the beginning
        if (t > 0 && !_hasFired)
        {
            _hasFired = true;

            if (TargetAnimator != null && !string.IsNullOrEmpty(AnimationTriggerName))
            {
                TargetAnimator.SetTrigger(AnimationTriggerName);
            }
            else
            {
                Debug.LogWarning("PlayAnimationEvent: Animator or TriggerName is not set.");
            }
        }
    }

    public override void StopEvent()
    {
        _hasFired = false;
    }
}