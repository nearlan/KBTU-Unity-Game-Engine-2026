using RUSH.Players.Interaction;
using RUSH.Weapons.Attachments;
using UnityEngine;

namespace RUSH.Players.Movement
{
    [DefaultExecutionOrder(-50)]
    public class PlayerLook : MonoBehaviour
    {
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private Transform pitchPivot;
        [SerializeField] private Camera viewCamera;
        [SerializeField] private Camera armsCamera;

        [Header("Sensitivity")]
        [SerializeField, Min(0f)] private float sensitivity = 0.1f;
        [SerializeField] private Vector2 pitchLimits = new(-80f, 80f);

        [Header("Field Of View")]
        [SerializeField, Range(30f, 120f)] private float defaultFieldOfView = 70f;
        [SerializeField, Range(30f, 120f)] private float aimFieldOfView = 55f;
        [SerializeField, Min(0f)] private float fieldOfViewSpeed = 10f;

        [Header("Recoil")]
        [SerializeField, Min(0f)] private float recoilSnappiness = 25f;
        [SerializeField, Min(0f)] private float recoilReturnSpeed = 6f;
        [SerializeField, Min(0f)] private float recoilReturnDelay = 0.15f;

        private float pitch;
        private bool isAiming;
        private AimView? aimView;
        private float defaultArmsFieldOfView;
        private Vector3 eyePosition;
        private float eyeHeight;
        private Vector2 targetRecoil;
        private Vector2 currentRecoil;
        private float recoilReturnCooldown;
        private bool inputBlocked;

        public float Pitch => pitch;

        public bool InputBlocked
        {
            get => inputBlocked;
            set
            {
                inputBlocked = value;
                if (isActiveAndEnabled)
                    SetCursorLocked(!value);
            }
        }

        private void OnEnable()
        {
            SetCursorLocked(!inputBlocked);
        }

        private void OnDisable()
        {
            SetCursorLocked(false);
        }

        private void Start()
        {
            viewCamera.fieldOfView = defaultFieldOfView;
            eyePosition = viewCamera.transform.localPosition;
            if (armsCamera != null)
                defaultArmsFieldOfView = armsCamera.fieldOfView;
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            Vector2 delta = inputBlocked ? Vector2.zero : input.Look * (sensitivity * ZoomSensitivity());

            transform.Rotate(0f, delta.x, 0f, Space.Self);
            delta.y += AbsorbRecoilCompensation(delta.y);
            pitch = Mathf.Clamp(pitch - delta.y, pitchLimits.x, pitchLimits.y);

            UpdateRecoil(deltaTime);
            float viewPitch = Mathf.Clamp(pitch - currentRecoil.x, pitchLimits.x, pitchLimits.y);
            pitchPivot.localRotation = Quaternion.Euler(viewPitch, currentRecoil.y, 0f);

            UpdateView(deltaTime);
        }

        public void SetAiming(bool aiming, AimView? view = null)
        {
            isAiming = aiming;
            aimView = aiming ? view : null;
        }

        private void UpdateView(float deltaTime)
        {
            float blend = 1f - Mathf.Exp(-fieldOfViewSpeed * deltaTime);
            float ironSightFieldOfView = isAiming ? aimFieldOfView : defaultFieldOfView;
            viewCamera.fieldOfView = Mathf.Lerp(viewCamera.fieldOfView, aimView?.FieldOfView ?? ironSightFieldOfView, blend);

            if (armsCamera != null)
                armsCamera.fieldOfView = Mathf.Lerp(armsCamera.fieldOfView, aimView?.ArmsFieldOfView ?? defaultArmsFieldOfView, blend);

            eyeHeight = Mathf.Lerp(eyeHeight, aimView?.EyeHeight ?? 0f, blend);
            Transform view = viewCamera.transform;
            view.localPosition = eyePosition + view.localRotation * (Vector3.up * eyeHeight);
        }

        private float ZoomSensitivity()
        {
            if (aimView is not { } view || view.FieldOfView >= aimFieldOfView)
                return 1f;

            return Mathf.Tan(view.FieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(aimFieldOfView * 0.5f * Mathf.Deg2Rad);
        }

        internal void SetView(float yaw, float newPitch)
        {
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            pitch = Mathf.Clamp(newPitch, pitchLimits.x, pitchLimits.y);
            pitchPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        public void AddRecoil(Vector2 kick)
        {
            targetRecoil += kick;
            recoilReturnCooldown = recoilReturnDelay;
        }

        private void UpdateRecoil(float deltaTime)
        {
            if (recoilReturnCooldown > 0f)
                recoilReturnCooldown -= deltaTime;
            else
                targetRecoil = Vector2.Lerp(targetRecoil, Vector2.zero, 1f - Mathf.Exp(-recoilReturnSpeed * deltaTime));

            currentRecoil = Vector2.Lerp(currentRecoil, targetRecoil, 1f - Mathf.Exp(-recoilSnappiness * deltaTime));
        }

        private float AbsorbRecoilCompensation(float verticalDelta)
        {
            if (verticalDelta >= 0f || targetRecoil.x <= 0f)
                return 0f;

            float absorbed = Mathf.Min(-verticalDelta, targetRecoil.x);
            targetRecoil.x -= absorbed;
            currentRecoil.x -= absorbed;
            return absorbed;
        }

        private static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
