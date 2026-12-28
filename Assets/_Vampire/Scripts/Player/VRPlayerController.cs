using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

namespace VampireTelekinesis
{
    /// <summary>Comfort options for the XR rig and a safety net if the player ever leaves the world.</summary>
    [RequireComponent(typeof(XROrigin))]
    public class VRPlayerController : MonoBehaviour
    {
        [Header("Comfort")]
        [SerializeField, Range(0.5f, 4f)] private float moveSpeed = 1.9f;
        [SerializeField] private float snapTurnDegrees = 45f;
        [SerializeField] private bool smoothMovement = true;
        [SerializeField] private bool teleportation = true;
        [SerializeField] private bool comfortVignette = true;
        [Header("Rig")]
        [SerializeField] private ContinuousMoveProvider move;
        [SerializeField] private SnapTurnProvider turn;
        [SerializeField] private TeleportArc teleport;
        [SerializeField] private ComfortVignette vignette;
        [SerializeField] private float killHeight = -8f;

        private Vector3 spawn;
        public XROrigin Origin { get; private set; }
        public Transform Head => Origin.Camera.transform;

        public void Configure(ContinuousMoveProvider mover, SnapTurnProvider turner, TeleportArc arc, ComfortVignette tunnel)
        {
            move = mover; turn = turner; teleport = arc; vignette = tunnel;
        }

        private void Awake()
        {
            Origin = GetComponent<XROrigin>();
            spawn = transform.position;
            ApplyComfort();
        }

        private void OnValidate() { if (Application.isPlaying) ApplyComfort(); }

        public void ApplyComfort()
        {
            if (move != null) { move.moveSpeed = moveSpeed; move.enabled = smoothMovement; }
            if (turn != null) turn.turnAmount = snapTurnDegrees;
            if (teleport != null) teleport.enabled = teleportation;
            if (vignette != null) vignette.enabled = comfortVignette;
        }

        private void LateUpdate()
        {
            if (transform.position.y > killHeight) return;
            Debug.LogWarning("[Player] Fell out of the world; returning to the start.");
            var cc = GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            transform.position = spawn;
            if (cc != null) cc.enabled = true;
        }
    }
}
