using UnityEngine;

/// <summary>
/// An event node that plays a ParticleSystem.
/// </summary>
[CreateAssetMenu(fileName = "NewParticleEvent", menuName = "Timeline/Events/Play Particle")]
public class PlayParticleEvent : TimelineEvent
{
    [Tooltip("The ParticleSystem prefab to play. It will be instantiated.")]
    public ParticleSystem ParticlePrefab;
    
    [Tooltip("Where to spawn the particle system.")]
    public Vector3 SpawnPosition;
    
    [Tooltip("Rotation of the particle system when spawned.")]
    public Vector3 SpawnRotation;

    [Tooltip("If true, the particle system will be parented to the controller's planetTransform.")]
    public bool ParentToPlanet = false;

    private ParticleSystem _particleInstance;
    private bool _hasFired = false;
    
    public override void Execute(float t)
    {
        // This event is a "one-shot" trigger. It fires at t=0.
        if (t > 0 && !_hasFired)
        {
            _hasFired = true;
            
            Transform parent = ParentToPlanet ? _controller.planetTransform : null;
            
            if (ParticlePrefab != null)
            {
                _particleInstance = Instantiate(ParticlePrefab, SpawnPosition, Quaternion.Euler(SpawnRotation), parent);
                _particleInstance.Play();

                // Set duration to match particle system if our duration is zero
                if (Duration <= 0)
                {
                    Duration = _particleInstance.main.duration + _particleInstance.main.startLifetime.constantMax;
                }
            }
        }
    }

    public override void StopEvent()
    {
        // When timeline is stopped, stop the particles
        if (_particleInstance != null)
        {
            _particleInstance.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        _hasFired = false;
    }
}