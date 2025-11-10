using UnityEngine;

/// <summary>
/// An event node that moves and rotates a Transform over time.
/// This can be used for cameras or any other GameObject.
/// </summary>
[CreateAssetMenu(fileName = "NewMoveEvent", menuName = "Timeline/Events/Move Transform")]
public class MoveTransformEvent : TimelineEvent
{
    public enum TargetBinding { MainCamera, Planet, Custom }

    [Tooltip("Which transform to move? \n" +
             "MainCamera: Uses the controller's mainCamera reference. \n" +
             "Planet: Uses the controller's planetTransform reference. \n" +
             "Custom: Uses the 'CustomTarget' field below.")]
    public TargetBinding TargetToMove = TargetBinding.MainCamera;
    
    [Tooltip("Assign a custom Transform here if TargetToMove is set to Custom.")]
    public Transform CustomTarget;

    [Header("Start State")]
    public Vector3 StartPosition;
    public Vector3 StartRotation; // Euler Angles

    [Header("End State")]
    public Vector3 EndPosition;
    public Vector3 EndRotation; // Euler Angles
    
    [Header("Options")]
    [Tooltip("Applies a SmoothStep to the movement, easing in and out.")]
    public bool UseEasing = true;
    
    [Tooltip("Use Spherical Lerp (Slerp) for position, creating a curved path around a center point. Good for planet cameras.")]
    public bool UseSlerpPosition = false;
    [Tooltip("The center point for Slerp. If not set, uses the controller's planetTransform position.")]
    public Transform SlerpCenter;

    private Transform _target;
    private Quaternion _startRot;
    private Quaternion _endRot;

    public override void Initialize(ModularTimelineController controller)
    {
        base.Initialize(controller);

        // Find the target transform based on the binding
        switch (TargetToMove)
        {
            case TargetBinding.MainCamera:
                _target = _controller.mainCamera.transform;
                break;
            case TargetBinding.Planet:
                _target = _controller.planetTransform;
                break;
            case TargetBinding.Custom:
                _target = CustomTarget;
                break;
        }

        // Convert Euler angles to Quaternions
        _startRot = Quaternion.Euler(StartRotation);
        _endRot = Quaternion.Euler(EndRotation);
    }

    public override void Execute(float t)
    {
        if (_target == null)
        {
            if (t > 0) Debug.LogWarning($"MoveTransformEvent: Target is null! (Binding: {TargetToMove})");
            return;
        }
        
        // Apply easing if enabled
        float time = UseEasing ? Mathf.SmoothStep(0f, 1f, t) : t;

        // Apply Position
        if (UseSlerpPosition)
        {
            Transform centerPoint = (SlerpCenter != null) ? SlerpCenter : _controller.planetTransform;
            Vector3 center = (centerPoint != null) ? centerPoint.position : Vector3.zero;
            
            _target.position = Vector3.Slerp(StartPosition - center, EndPosition - center, time) + center;
        }
        else
        {
            _target.position = Vector3.Lerp(StartPosition, EndPosition, time);
        }

        // Apply Rotation
        _target.rotation = Quaternion.Slerp(_startRot, _endRot, time);
    }
}