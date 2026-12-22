using UnityEngine;

namespace RUSH.Enemies.Threats
{
    [RequireComponent(typeof(WatcherAnimator))]
    public sealed class WatcherMonster : Monster
    {
        private static readonly string[] GazePartNames = { "Head", "Chest", "Pelvis" };

        [Header("Movement")]
        [SerializeField, Min(0.1f)] private float moveSpeed = 5.2f;

        [Header("Attack")]
        [SerializeField, Min(0.1f)] private float attackRange = 1.9f;
        [SerializeField, Min(0.1f)] private float strikeRange = 2.2f;
        [SerializeField, Min(0.1f)] private float strikeHeight = 2f;
        [SerializeField, Min(0.1f)] private float windupDuration = 0.9f;
        [SerializeField, Min(0.05f)] private float attackDuration = 0.35f;
        [SerializeField, Min(0.1f)] private float recoverDuration = 1.1f;
        [SerializeField, Min(0f)] private float damage = 22f;

        [Header("Gaze")]
        [SerializeField, Min(0f)] private float interruptPause = 1.2f;
        [SerializeField, Min(0f)] private float gazeReleaseDelay = 0.15f;

        private readonly Transform[] gazeParts = new Transform[GazePartNames.Length];
        private Camera viewCamera;
        private Transform viewOwner;
        private float nextAttackTime;
        private float unseenTime;

        public override ThreatKind Kind => ThreatKind.Watcher;
        protected override float MoveSpeed => moveSpeed;

        protected override void Awake()
        {
            base.Awake();
            if (Body == null)
                return;

            for (int i = 0; i < gazeParts.Length; i++)
            {
                if (Body.TryGetPart(GazePartNames[i], out MonsterBody.PartPose pose))
                    gazeParts[i] = pose.Transform;
            }
        }

        protected override void Tick(float deltaTime)
        {
            if (Phase != ThreatPhase.Attack && !UpdateAwareness())
            {
                Rest();
                return;
            }

            if (IsWatched())
            {
                Freeze();
                return;
            }

            switch (Phase)
            {
                case ThreatPhase.Frozen:
                    TickFrozen(deltaTime);
                    break;
                case ThreatPhase.Windup:
                    TickWindup(deltaTime);
                    break;
                case ThreatPhase.Attack:
                    Halt();
                    if (PhaseFinished)
                        Enter(ThreatPhase.Recover, recoverDuration);
                    break;
                case ThreatPhase.Recover:
                    Halt();
                    if (PhaseFinished)
                        Enter(ThreatPhase.Idle);
                    break;
                default:
                    TickHunt(deltaTime);
                    break;
            }
        }

        private void Freeze()
        {
            if (Phase == ThreatPhase.Windup)
                nextAttackTime = Time.time + interruptPause;

            unseenTime = 0f;
            Halt();
            EnsurePhase(ThreatPhase.Frozen);
        }

        private void TickFrozen(float deltaTime)
        {
            Halt();
            unseenTime += deltaTime;
            if (unseenTime >= gazeReleaseDelay)
                Enter(ThreatPhase.Idle);
        }

        private void TickHunt(float deltaTime)
        {
            if (!CanReach(attackRange) || !CanSeeTarget())
            {
                Pursue();
                return;
            }

            Halt();
            Face(Target.position - Position, deltaTime);

            if (Time.time >= nextAttackTime)
                Enter(ThreatPhase.Windup, windupDuration);
            else
                EnsurePhase(ThreatPhase.Idle);
        }

        private void TickWindup(float deltaTime)
        {
            Halt();
            Face(Target.position - Position, deltaTime);
            if (!PhaseFinished)
                return;

            nextAttackTime = Time.time + attackDuration + recoverDuration;
            Enter(ThreatPhase.Attack, attackDuration);

            if (CanReach(strikeRange) && CanSeeTarget())
                Strike(damage);
        }

        private bool CanReach(float range)
        {
            return TargetDistance <= range && Mathf.Abs(Target.position.y - Position.y) <= strikeHeight;
        }

        private bool IsWatched()
        {
            Camera view = FindView();
            if (view == null)
                return false;

            Vector3 origin = view.transform.position;
            for (int i = 0; i < gazeParts.Length; i++)
            {
                if (gazeParts[i] == null)
                    continue;

                Vector3 point = gazeParts[i].position;
                if (IsInFrame(view, point) && HasClearView(origin, point))
                    return true;
            }

            return false;
        }

        private static bool IsInFrame(Camera view, Vector3 point)
        {
            Vector3 frame = view.WorldToViewportPoint(point);
            return frame.z > 0f && frame.z <= view.farClipPlane &&
                   frame.x >= 0f && frame.x <= 1f && frame.y >= 0f && frame.y <= 1f;
        }

        private Camera FindView()
        {
            if (viewOwner == Target && Renders(viewCamera))
                return viewCamera;

            viewOwner = Target;
            viewCamera = null;
            foreach (Camera candidate in Target.GetComponentsInChildren<Camera>())
            {
                if (!Renders(candidate))
                    continue;

                viewCamera = candidate;
                return viewCamera;
            }

            Camera main = Camera.main;
            if (Renders(main))
                viewCamera = main;

            return viewCamera;
        }

        private bool Renders(Camera candidate)
        {
            return candidate != null && candidate.isActiveAndEnabled &&
                   (candidate.cullingMask & (1 << gameObject.layer)) != 0;
        }
    }
}
