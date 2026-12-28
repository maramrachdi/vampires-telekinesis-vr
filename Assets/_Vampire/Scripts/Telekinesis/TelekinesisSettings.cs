using UnityEngine;

namespace VampireTelekinesis
{
    /// <summary>All telekinesis tuning in one asset, shared by both hands and the stone collision system.</summary>
    [CreateAssetMenu(menuName = "Vampire/Telekinesis Settings", fileName = "TelekinesisSettings")]
    public class TelekinesisSettings : ScriptableObject
    {
        [Header("Targeting")]
        [Tooltip("Maximum distance at which an object can be attracted (metres).")] public float maxAttractionRange = 14f;
        [Tooltip("Aim assist: half angle of the targeting cone (degrees).")] [Range(1, 20)] public float aimAssistAngle = 6f;
        [Tooltip("Layers that block the line of sight.")] public LayerMask obstructionMask = 1;

        [Header("Attraction and holding")]
        [Tooltip("Top speed while flying toward the hand (m/s).")] public float attractionSpeed = 7f;
        [Tooltip("How quickly speed can change (m/s2). Lower = heavier.")] public float attractionAcceleration = 38f;
        [Tooltip("Distance in front of the controller where the object floats (metres).")] public float holdingDistance = 0.55f;
        [Tooltip("Speed per metre of error close to the hand. Higher = follows the hand more tightly.")] public float followGain = 9f;
        [Tooltip("Speed limit applied when the trigger is released (m/s).")] public float maxReleaseSpeed = 5f;
        [Tooltip("Trigger value that starts / stops the grab (hysteresis avoids flicker).")] [Range(0, 1)] public float pressPoint = 0.55f;
        [Range(0, 1)] public float releasePoint = 0.35f;

        [Header("Stone collision")]
        [Tooltip("BREAKING THRESHOLD: closing speed needed to break two stones (m/s).")] public float breakingSpeed = 0.9f;
        [Tooltip("COLLISION FORCE: minimum impulse (N.s). 0 = only the speed matters.")] public float minimumImpulse = 0.15f;
        [Tooltip("Require one stone in each hand.")] public bool requireBothHeld = true;
        [Tooltip("Outward speed of the debris (m/s).")] public float debrisSpeed = 2.6f;
        [Tooltip("Seconds before debris shrinks away.")] public float debrisLifetime = 3.5f;

        [Header("Effects")]
        [Tooltip("Particles emitted when a stone breaks.")] [Range(0, 200)] public int breakParticleCount = 60;
        [Range(0, 1)] public float hapticStrength = 0.6f;
    }
}
