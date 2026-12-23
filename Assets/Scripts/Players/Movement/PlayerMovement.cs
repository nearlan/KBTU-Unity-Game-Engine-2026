using System.Collections.Generic;
using RUSH.Core.Utilities;
using RUSH.Enemies.Threats;
using RUSH.Players.Interaction;
using UnityEngine;

namespace RUSH.Players.Movement
{
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMovement : MonoBehaviour, IThreatSlowable
    {
        private readonly struct SlowSource
        {
            public readonly Object Source;
            public readonly float Multiplier;

            public SlowSource(Object source, float multiplier)
            {
                Source = source;
                Multiplier = multiplier;
            }
        }

        private const float GroundedVerticalSpeed = -2f;
        private const float StandUpClearance = 0.05f;

        [SerializeField] private PlayerInputReader input;
        [SerializeField] private PlayerStamina stamina;
        [SerializeField] private Transform viewPivot;

        [Header("Speed")]
        [SerializeField, Min(0f)] private float walkSpeed = 4f;
        [SerializeField, Min(0f)] private float sprintSpeed = 6.5f;
        [SerializeField, Min(0f)] private float aimSpeed = 2.5f;
        [SerializeField, Min(0f)] private float crouchSpeed = 2f;
        [SerializeField, Min(0f)] private float acceleration = 12f;

        [Header("Jump")]
        [SerializeField, Min(0f)] private float jumpHeight = 1.1f;
        [SerializeField] private float gravity = -20f;

        [Header("Crouch")]
        [SerializeField] private bool toggleCrouch;
        [SerializeField, Min(0.5f)] private float crouchHeight = 1.2f;
        [SerializeField, Min(0f)] private float crouchTransitionSpeed = 10f;
        [SerializeField] private LayerMask ceilingMask = ~0;

        private readonly List<SlowSource> slowSources = new();
        private CharacterController controller;
        private Vector3 planarVelocity;
        private float verticalSpeed;
        private float standingHeight;
        private Vector3 standingCenter;
        private float standingViewHeight;
        private bool wantsCrouch;
        private float sprintMultiplier;
        private float boostUntil;

        public void BoostSprint(float multiplier, float duration)
        {
            sprintMultiplier = multiplier;
            boostUntil = Time.time + duration;
        }

        public float BoostMultiplier => sprintMultiplier;
        public float BoostRemaining => Mathf.Max(0f, boostUntil - Time.time);
        public bool SprintBlocked { get; set; }
        public bool InputBlocked { get; set; }
        public bool IsAiming { get; set; }
        public bool IsSprinting { get; private set; }
        public bool IsCrouching { get; private set; }
        public bool IsJumping { get; private set; }
        public bool IsGrounded => controller.isGrounded;
        public float MoveAmount => enabled && !InputBlocked ? Mathf.Clamp01(input.Move.magnitude) : 0f;
        public float PlanarSpeed => new Vector3(controller.velocity.x, 0f, controller.velocity.z).magnitude;

        public float SpeedMultiplier
        {
            get
            {
                float multiplier = 1f;
                for (int i = 0; i < slowSources.Count; i++)
                {
                    if (slowSources[i].Source != null)
                        multiplier = Mathf.Min(multiplier, slowSources[i].Multiplier);
                }

                return multiplier;
            }
        }

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            standingHeight = controller.height;
            standingCenter = controller.center;
            standingViewHeight = viewPivot.localPosition.y;
        }

        private void OnDisable()
        {
            IsSprinting = false;
            planarVelocity = Vector3.zero;
            slowSources.Clear();
        }

        private void Update()
        {
            RemoveDestroyedSlowSources();

            if (InputBlocked)
            {
                IsSprinting = false;
                planarVelocity = Vector3.zero;
                UpdateVerticalSpeed();
                controller.Move(Vector3.up * (verticalSpeed * Time.deltaTime));
                return;
            }

            UpdateCrouch();

            Vector2 moveInput = Vector2.ClampMagnitude(input.Move, 1f);
            IsSprinting = input.SprintHeld && !SprintBlocked && !IsCrouching && stamina.CanSprint && moveInput.y > 0.1f;

            if (IsSprinting)
                stamina.ConsumeSprint(Time.deltaTime);

            float speed = GetCurrentSpeed() * SpeedMultiplier;
            Vector3 targetVelocity = transform.TransformDirection(new Vector3(moveInput.x, 0f, moveInput.y)) * speed;
            planarVelocity = Vector3.Lerp(planarVelocity, targetVelocity, 1f - Mathf.Exp(-acceleration * Time.deltaTime));

            UpdateVerticalSpeed();
            controller.Move((planarVelocity + Vector3.up * verticalSpeed) * Time.deltaTime);
        }

        public void SetSlow(Object source, float multiplier)
        {
            if (source == null || !isActiveAndEnabled)
                return;

            var slow = new SlowSource(source, Mathf.Clamp01(multiplier));
            for (int i = 0; i < slowSources.Count; i++)
            {
                if (slowSources[i].Source != source)
                    continue;

                slowSources[i] = slow;
                return;
            }

            slowSources.Add(slow);
        }

        public void ClearSlow(Object source)
        {
            for (int i = slowSources.Count - 1; i >= 0; i--)
            {
                if (slowSources[i].Source == source)
                    slowSources.RemoveAt(i);
            }
        }

        internal void RestoreCrouch(bool crouching)
        {
            wantsCrouch = crouching;
            IsCrouching = crouching;
            ApplyHeight(crouching ? crouchHeight : standingHeight);
        }

        private void RemoveDestroyedSlowSources()
        {
            for (int i = slowSources.Count - 1; i >= 0; i--)
            {
                if (slowSources[i].Source == null)
                    slowSources.RemoveAt(i);
            }
        }

        private float GetCurrentSpeed()
        {
            if (IsSprinting)
                return Time.time < boostUntil ? sprintSpeed * sprintMultiplier : sprintSpeed;

            float speed = IsAiming ? aimSpeed : walkSpeed;
            return IsCrouching ? Mathf.Min(speed, crouchSpeed) : speed;
        }

        private void UpdateVerticalSpeed()
        {
            if (controller.isGrounded)
            {
                verticalSpeed = GroundedVerticalSpeed;
                IsJumping = false;

                if (!InputBlocked && input.JumpPressed && !IsCrouching && stamina.TryConsumeJump())
                {
                    verticalSpeed = Mathf.Sqrt(-2f * gravity * jumpHeight);
                    IsJumping = true;
                }
            }

            verticalSpeed += gravity * Time.deltaTime;
        }

        private void UpdateCrouch()
        {
            if (toggleCrouch)
            {
                if (input.CrouchPressed)
                    wantsCrouch = !wantsCrouch;
            }
            else
            {
                wantsCrouch = input.CrouchHeld;
            }

            if (wantsCrouch)
                IsCrouching = true;
            else if (IsCrouching && CanStandUp())
                IsCrouching = false;

            float targetHeight = IsCrouching ? crouchHeight : standingHeight;
            float blend = 1f - Mathf.Exp(-crouchTransitionSpeed * Time.deltaTime);
            float height = Mathf.Lerp(controller.height, targetHeight, blend);
            if (Mathf.Abs(height - targetHeight) < 0.001f)
                height = targetHeight;

            ApplyHeight(height);
        }

        private void ApplyHeight(float height)
        {
            float offset = standingHeight - height;

            controller.height = height;
            controller.center = standingCenter - Vector3.up * (offset * 0.5f);

            Vector3 viewPosition = viewPivot.localPosition;
            viewPosition.y = standingViewHeight - offset;
            viewPivot.localPosition = viewPosition;
        }

        private bool CanStandUp()
        {
            float radius = controller.radius;
            float distance = standingHeight - controller.height + StandUpClearance;
            Vector3 origin = transform.TransformPoint(controller.center) + Vector3.up * (controller.height * 0.5f - radius);

            return !PhysicsQuery.SphereCast(new Ray(origin, Vector3.up), radius, distance, ceilingMask, transform, out _);
        }
    }
}
