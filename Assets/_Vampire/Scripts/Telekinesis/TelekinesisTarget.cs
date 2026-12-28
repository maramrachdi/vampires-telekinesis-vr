using System;
using System.Collections.Generic;
using UnityEngine;

namespace VampireTelekinesis
{
    /// <summary>
    /// Makes a rigidbody attractable. Holds exclusive ownership: once a hand has claimed the object the other
    /// hand cannot target or grab it until it is released.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class TelekinesisTarget : MonoBehaviour
    {
        private static readonly List<TelekinesisTarget> ActiveTargets = new List<TelekinesisTarget>();
        public static IReadOnlyList<TelekinesisTarget> Active => ActiveTargets;

        [SerializeField] private Renderer outline;
        [Tooltip("Turn the object so its forward axis follows the pointing direction while held (used by the key).")]
        [SerializeField] private bool alignToHand;

        private readonly HashSet<TelekinesisController> aimers = new HashSet<TelekinesisController>();
        private bool grabbable = true;

        public Rigidbody Body { get; private set; }
        public TelekinesisController Holder { get; private set; }
        public bool IsHeld => Holder != null;
        public bool AlignToHand => alignToHand;

        public event Action<TelekinesisController> Grabbed;
        public event Action<TelekinesisController> Released;

        public bool Grabbable
        {
            get => grabbable;
            set
            {
                grabbable = value;
                if (!value && Holder != null) Holder.ForceRelease();
                RefreshOutline();
            }
        }

        private void Awake()
        {
            Body = GetComponent<Rigidbody>();
            RefreshOutline();
        }

        private void OnEnable() => ActiveTargets.Add(this);

        private void OnDisable()
        {
            ActiveTargets.Remove(this);
            if (Holder != null) Holder.ForceRelease();
            aimers.Clear();
        }

        public void Configure(Renderer outlineRenderer, bool align)
        {
            outline = outlineRenderer;
            alignToHand = align;
        }

        public bool CanBeTargetedBy(TelekinesisController hand) => grabbable && (Holder == null || Holder == hand);

        public bool TryClaim(TelekinesisController hand)
        {
            if (!grabbable || Holder != null) return false;
            Holder = hand;
            RefreshOutline();
            Grabbed?.Invoke(hand);
            return true;
        }

        public void Unclaim(TelekinesisController hand)
        {
            if (Holder != hand) return;
            Holder = null;
            RefreshOutline();
            Released?.Invoke(hand);
        }

        public void SetAimed(TelekinesisController hand, bool aimed)
        {
            if (aimed) aimers.Add(hand); else aimers.Remove(hand);
            RefreshOutline();
        }

        private void RefreshOutline()
        {
            if (outline != null) outline.enabled = grabbable && (aimers.Count > 0 || Holder != null);
        }
    }
}
