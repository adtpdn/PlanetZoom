using UnityEngine;

/// <summary>
/// An event that enables/disables a GameObject.
/// </summary>
[CreateAssetMenu(fileName = "NewToggleObjectEvent", menuName = "Timeline/Events/Toggle GameObject")]
public class ToggleGameObjectEvent : TimelineEvent
{
    public enum TargetObject { Planet, FlatTerrain }
    public enum TargetState { Enable, Disable }

    [Tooltip("Which object to toggle? This binds to references on the PlanetZoomController.")]
    public TargetObject Target = TargetObject.Planet;
    
    [Tooltip("Should this event Enable or Disable the object?")]
    public TargetState State = TargetState.Disable;

    private GameObject _targetObject;
    private bool _hasFired = false;
    
    public override void Initialize(ModularTimelineController controller)
    {
        base.Initialize(controller);
        
        // This is a bit of a hack, but it finds the controller's owner
        PlanetZoomController pzc = controller.GetComponent<PlanetZoomController>();
        if (pzc != null)
        {
            if (Target == TargetObject.Planet)
            {
                _targetObject = pzc.planet.gameObject;
            }
            else if (Target == TargetObject.FlatTerrain)
            {
                _targetObject = pzc.flatTerrainObject;
            }
        }
    }

    public override void Execute(float t)
    {
        // This is a one-shot event that fires instantly.
        if (t > 0 && !_hasFired)
        {
            _hasFired = true;
            if (_targetObject != null)
            {
                _targetObject.SetActive(State == TargetState.Enable);
                Debug.Log($"Toggled {_targetObject.name} to {State}");
            }
            else
            {
                Debug.LogWarning($"ToggleGameObjectEvent: TargetObject '{Target}' not found.");
            }
        }
    }

    public override void StopEvent()
    {
        _hasFired = false;
    }
}