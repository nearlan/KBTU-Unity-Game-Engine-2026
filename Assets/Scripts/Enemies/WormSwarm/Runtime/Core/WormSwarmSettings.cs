using System.Text;
using UnityEngine;

namespace RUSH.Enemies.WormSwarm.Runtime.Core
{
    [CreateAssetMenu(menuName = "RUSH/Enemies/Worm Swarm Settings", fileName = "WormSwarmSettings")]
    public class WormSwarmSettings : ScriptableObject
    {
        public const int MinPointsPerWorm = 4;
        public const int MaxPointsPerWorm = 16;

        [Header("Colony")]
        [Tooltip("Number of worms spawned by the colony.")]
        [Range(1, 1000)] public int wormCount = 100;
        [Tooltip("Simulation points per worm. 8-12 gives a good balance of shape and cost.")]
        [Range(MinPointsPerWorm, MaxPointsPerWorm)] public int pointsPerWorm = 10;
        [Tooltip("Seed for the per-worm random variation.")]
        public int seed = 12345;
        [Tooltip("Radius of the disc the worms are spawned in.")]
        [Min(0.1f)] public float spawnRadius = 3f;

        [Header("Body")]
        [Tooltip("Rest distance between neighbouring points, in metres.")]
        [Min(0.01f)] public float segmentLength = 0.12f;
        [Tooltip("Relative random variation of the segment length per worm.")]
        [Range(0f, 0.5f)] public float segmentLengthVariation = 0.15f;
        [Tooltip("Collision and visual radius of the thickest body point, in metres.")]
        [Min(0.005f)] public float bodyRadius = 0.07f;
        [Tooltip("Relative random variation of the body radius per worm.")]
        [Range(0f, 0.5f)] public float bodyRadiusVariation = 0.2f;
        [Tooltip("Radius multiplier at the head and tail.")]
        [Range(0.1f, 1f)] public float headTaper = 0.75f;
        [Range(0.1f, 1f)] public float tailTaper = 0.35f;

        [Header("Movement")]
        [Tooltip("Target crawling speed of the head, in m/s.")]
        [Min(0f)] public float moveSpeed = 2f;
        [Tooltip("Relative random variation of the speed per worm.")]
        [Range(0f, 0.8f)] public float moveSpeedVariation = 0.3f;
        [Tooltip("Speed multiplier while chasing the target.")]
        [Min(0f)] public float chaseSpeedMultiplier = 1.5f;
        [Tooltip("Speed multiplier while attacking the target.")]
        [Min(0f)] public float attackSpeedMultiplier = 1.8f;
        [Tooltip("Speed multiplier while searching the place where the target was last seen.")]
        [Min(0f)] public float searchSpeedMultiplier = 0.8f;
        [Tooltip("Speed multiplier of the main group while it waits for separated worms to regroup.")]
        [Min(0f)] public float regroupHoldSpeedMultiplier = 0.35f;
        [Tooltip("Upper limit of the crawl speed in m/s, whatever the state and the per-worm variation. Keep it below the player's sprint speed so the player can outrun the colony.")]
        [Min(0f)] public float maxCrawlSpeed = 5.5f;
        [Tooltip("Steering acceleration of the head towards its target, in m/s^2.")]
        [Min(0f)] public float acceleration = 14f;
        [Tooltip("Forward push of body points on surfaces, as a fraction of the along-body friction at the worm's speed. 1 lets the body keep up with the head.")]
        [Range(0f, 2f)] public float bodyPush = 1f;
        [Tooltip("Lateral acceleration of the travelling body wave, in m/s^2.")]
        [Min(0f)] public float wiggleAmplitude = 9f;
        [Tooltip("Frequency of the body wave, in Hz.")]
        [Min(0f)] public float wiggleFrequency = 2.2f;
        [Tooltip("Relative random variation of the wiggle frequency per worm.")]
        [Range(0f, 0.8f)] public float wiggleFrequencyVariation = 0.35f;
        [Tooltip("Phase shift of the body wave between neighbouring points, in radians.")]
        [Range(0f, 3.14f)] public float wavePhasePerPoint = 0.7f;
        [Tooltip("Speed multiplier while the colony idles.")]
        [Min(0f)] public float idleSpeedMultiplier = 0.5f;

        [Header("Climbing")]
        [Tooltip("Worms crawl up walls, over obstacles, over each other and onto the target. The colony heads straight for its goal instead of following the navigation path.")]
        public bool climbing = true;
        [Tooltip("Acceleration pressing points that touch a surface onto it, in m/s^2.")]
        [Min(0f)] public float adhesion = 30f;
        [Tooltip("Fraction of gravity acting on points that touch level geometry or the target. 0 lets worms hang on walls and ceilings.")]
        [Range(0f, 1f)] public float surfaceGravity = 0f;
        [Tooltip("Fraction of gravity acting on points resting only on other worms. Lower values build taller piles.")]
        [Range(0f, 1f)] public float pileGravity = 0.35f;
        [Tooltip("Average seconds between two rearing motions of a worm, when the head lifts and sways in the air. 0 disables rearing.")]
        [Min(0f)] public float rearInterval = 7f;
        [Tooltip("Duration of one rearing motion, in seconds.")]
        [Min(0f)] public float rearDuration = 1.4f;
        [Tooltip("Extra upward acceleration of the head while rearing, in m/s^2.")]
        [Min(0f)] public float rearLift = 12f;
        [Tooltip("Fraction of the body that lifts while rearing.")]
        [Range(0.1f, 0.8f)] public float rearLength = 0.4f;

        [Header("Leap")]
        [Tooltip("Worms close to the target leap at it while chasing or attacking.")]
        public bool enableLeap = true;
        [Tooltip("Worms closer than this to the target crawl onto it instead of leaping.")]
        [Min(0f)] public float leapMinDistance = 1.2f;
        [Tooltip("Worms farther than this from the target do not leap.")]
        [Min(0f)] public float leapMaxDistance = 3.5f;
        [Tooltip("Height of the leap arc above the straight line from the worm to its aim, in metres.")]
        [Min(0.05f)] public float leapArcHeight = 0.7f;
        [Tooltip("Seconds a worm rears its front up before it springs.")]
        [Range(0f, 0.5f)] public float leapWindup = 0.15f;
        [Tooltip("Strength of the writhing while a worm is in the air, in m/s^2.")]
        [Min(0f)] public float leapWiggle = 35f;
        [Tooltip("Seconds a worm waits before it can leap again.")]
        [Min(0f)] public float leapCooldown = 2.5f;
        [Tooltip("Upper limit of leaps the whole colony starts per second.")]
        [Min(0f)] public float leapsPerSecond = 5f;
        [Tooltip("How much a leap leads a moving target. 1 aims where the target will be when the worm lands.")]
        [Range(0f, 1.5f)] public float leapLead = 1f;

        [Header("Physics")]
        [Tooltip("Gravity acceleration, in m/s^2.")]
        public Vector3 gravity = new(0f, -14f, 0f);
        [Tooltip("Air drag rate, in 1/s. Velocity is multiplied by exp(-damping * dt) every substep.")]
        [Range(0f, 10f)] public float damping = 0.4f;
        [Tooltip("Maximum speed of any point, in m/s.")]
        [Min(0.1f)] public float maxPointSpeed = 12f;
        [Tooltip("Fixed simulation step, in seconds.")]
        [Range(1f / 240f, 1f / 20f)] public float fixedTimestep = 1f / 60f;
        [Tooltip("Substeps per fixed step.")]
        [Range(1, 8)] public int substeps = 2;
        [Tooltip("Constraint solver iterations per substep.")]
        [Range(1, 16)] public int solverIterations = 4;
        [Tooltip("Maximum fixed steps per rendered frame, to avoid a spiral of death.")]
        [Range(1, 10)] public int maxStepsPerFrame = 3;
        [Tooltip("Stiffness of the bending constraint between points i and i+2.")]
        [Range(0f, 1f)] public float bendingStiffness = 0.15f;
        [Tooltip("Fraction of the worm-to-worm overlap resolved per iteration.")]
        [Range(0f, 1f)] public float collisionStiffness = 0.7f;
        [Tooltip("Surface friction rate along the body, in 1/s.")]
        [Range(0f, 60f)] public float frictionAlong = 2.5f;
        [Tooltip("Surface friction rate across the body, in 1/s. Higher than along-body friction lets the body wave propel the worm.")]
        [Range(0f, 60f)] public float frictionLateral = 25f;
        [Tooltip("Layers the worms collide with through physics queries, outside baked SDF volumes.")]
        public LayerMask environmentMask = ~0;
        [Tooltip("Use baked WormSdfVolume fields for static geometry when they are present in the scene.")]
        public bool useSdf = true;
        [Tooltip("Layers of moving obstacles that are always checked with physics queries, also inside SDF volumes.")]
        public LayerMask dynamicObstacleMask = 0;

        [Header("Spatial Grid")]
        [Tooltip("Cell size of the worm-to-worm spatial hash. Must be at least twice the largest point radius plus the pair margin.")]
        [Min(0.01f)] public float gridCellSize = 0.22f;
        [Tooltip("Number of hash buckets. Rounded up to a power of two.")]
        [Min(64)] public int gridBuckets = 16384;

        [Header("Navigation")]
        [Tooltip("Seconds between path recalculations.")]
        [Min(0.05f)] public float navigationUpdateInterval = 0.5f;
        [Tooltip("A worm moves on to the next path corner once its head is this close to the current one.")]
        [Min(0.1f)] public float waypointReachDistance = 0.7f;
        [Tooltip("Radius of the personal offset of each worm around the shared waypoint.")]
        [Min(0f)] public float formationSpread = 1.2f;
        [Tooltip("Heads closer than this belong to the same navigation group.")]
        [Min(0.1f)] public float groupLinkDistance = 4f;
        [Tooltip("Maximum number of separately navigating groups.")]
        [Range(1, 8)] public int maxNavigationGroups = 4;
        [Tooltip("Seconds without progress before a worm tries to unstick itself.")]
        [Min(0.1f)] public float stuckTime = 1.5f;

        [Header("Behaviour")]
        [Tooltip("The colony notices the target within this distance.")]
        [Min(0f)] public float detectionRadius = 30f;
        [Tooltip("Seconds without the target in range before the colony gives up searching.")]
        [Min(0f)] public float searchTime = 6f;
        [Tooltip("Worms farther than this from the main group regroup.")]
        [Min(0.5f)] public float regroupRadius = 8f;
        [Tooltip("The colony starts attacking when its closest worm is within this distance of the target.")]
        [Min(0f)] public float attackRange = 2.5f;

        [Header("Combat")]
        [Tooltip("Health of a single worm.")]
        [Min(1f)] public float healthPerWorm = 20f;
        [Tooltip("Damage per worm touching the target, per attack.")]
        [Min(0f)] public float attackDamage = 2f;
        [Tooltip("Upper limit of damage dealt by the whole colony per attack.")]
        [Min(0f)] public float maxAttackDamage = 20f;
        [Tooltip("Seconds between colony attacks.")]
        [Min(0.05f)] public float attackCooldown = 0.75f;
        [Tooltip("A worm head within this distance of the target surface counts as touching.")]
        [Min(0f)] public float contactDistance = 0.15f;
        [Tooltip("Hit radius multiplier for weapon raycasts, so thin worms are not too hard to hit.")]
        [Min(1f)] public float hitRadiusScale = 1.6f;
        [Tooltip("Velocity added to the hit worm along the shot direction, in m/s.")]
        [Min(0f)] public float hitImpulse = 3f;

        [Header("Level Of Detail")]
        [Tooltip("Simulate distant worms less often. Their time step grows by the same factor, so they keep the same speed.")]
        public bool enableLod = true;
        [Tooltip("Worms closer than this to the player are simulated every step.")]
        [Min(0f)] public float lodNearDistance = 20f;
        [Tooltip("Worms farther than this from the player use the far update interval.")]
        [Min(0f)] public float lodFarDistance = 45f;
        [Tooltip("Steps between updates for worms between the near and far distances.")]
        [Range(1, 8)] public int lodMidInterval = 2;
        [Tooltip("Steps between updates for worms beyond the far distance.")]
        [Range(1, 8)] public int lodFarInterval = 4;

        [Header("Rendering")]
        [Tooltip("Vertices per body ring. 4-6 gives a low-poly look.")]
        [Range(3, 8)] public int meshSides = 5;
        public Color[] palette =
        {
            new(0.2f, 0.025f, 0.04f),
            new(0.13f, 0.025f, 0.085f),
            new(0.06f, 0.03f, 0.05f),
            new(0.26f, 0.045f, 0.04f)
        };
        [Tooltip("Random brightness variation per worm.")]
        [Range(0f, 0.5f)] public float colorVariation = 0.15f;

        public float MaxPointRadius => bodyRadius * (1f + bodyRadiusVariation);
        public float PairMargin => MaxPointRadius * 0.5f;
        public float MinimumGridCellSize => 2f * MaxPointRadius + PairMargin;
        public int GridBucketsPowerOfTwo => Mathf.NextPowerOfTwo(Mathf.Max(64, gridBuckets));

        public bool Validate(out string message)
        {
            StringBuilder errors = new();

            if (gridCellSize < MinimumGridCellSize)
                errors.AppendLine($"Grid cell size {gridCellSize:0.###} is smaller than the minimum {MinimumGridCellSize:0.###} for the largest point radius.");

            if (segmentLength < MaxPointRadius * 0.5f)
                errors.AppendLine("Segment length is much smaller than the body radius; worms will be unstable.");

            if (tailTaper > 1f || headTaper > 1f)
                errors.AppendLine("Tapers must not exceed 1.");

            if (enableLod && lodFarDistance < lodNearDistance)
                errors.AppendLine("LOD far distance must not be smaller than the near distance.");

            if (enableLeap && leapMaxDistance < leapMinDistance)
                errors.AppendLine("Leap max distance must not be smaller than the min distance.");

            if (enableLod && lodFarInterval < lodMidInterval)
                errors.AppendLine("LOD far interval must not be smaller than the mid interval.");

            if (palette == null || palette.Length == 0)
                errors.AppendLine("Palette needs at least one color.");

            if ((long)wormCount * (pointsPerWorm * meshSides + 2) > int.MaxValue / 4)
                errors.AppendLine("Mesh would be too large.");

            message = errors.ToString();
            return errors.Length == 0;
        }

        private void OnValidate()
        {
            pointsPerWorm = Mathf.Clamp(pointsPerWorm, MinPointsPerWorm, MaxPointsPerWorm);
            gridCellSize = Mathf.Max(gridCellSize, MinimumGridCellSize);
            maxAttackDamage = Mathf.Max(maxAttackDamage, attackDamage);
            lodFarDistance = Mathf.Max(lodFarDistance, lodNearDistance);
            leapMaxDistance = Mathf.Max(leapMaxDistance, leapMinDistance);
            lodFarInterval = Mathf.Max(lodFarInterval, lodMidInterval);

            if (!Validate(out string message))
                Debug.LogWarning($"[WormSwarmSettings] {name}: {message}", this);
        }
    }
}
