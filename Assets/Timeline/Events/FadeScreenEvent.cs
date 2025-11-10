using UnityEngine;

/// <summary>
/// Fades the screen in or out using a CanvasGroup.
/// </summary>
[CreateAssetMenu(fileName = "NewFadeEvent", menuName = "Timeline/Events/Fade Screen")]
public class FadeScreenEvent : TimelineEvent
{
    public enum FadeDirection { FadeIn, FadeOut }

    [Tooltip("Fade In (Black to Clear) or Fade Out (Clear to Black)")]
    public FadeDirection Direction = FadeDirection.FadeOut;

    private CanvasGroup _fadeGroup;

    public override void Initialize(ModularTimelineController controller)
    {
        base.Initialize(controller);
        _fadeGroup = controller.fadeScreenGroup; // Get from controller
    }

    public override void Execute(float t)
    {
        if (_fadeGroup == null)
        {
            if (t > 0) Debug.LogWarning("FadeScreenEvent: No 'fadeScreenGroup' assigned on ModularTimelineController.");
            return;
        }

        float alpha = (Direction == FadeDirection.FadeOut) ? t : 1.0f - t;
        _fadeGroup.alpha = Mathf.Clamp01(alpha);
    }
}