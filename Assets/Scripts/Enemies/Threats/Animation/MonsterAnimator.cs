using System.Collections.Generic;
using UnityEngine;

namespace RUSH.Enemies.Threats
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    [DefaultExecutionOrder(-100)]
    public abstract class MonsterAnimator : MonoBehaviour
    {
        protected const float Tau = Mathf.PI * 2f;

        protected sealed class Joint
        {
            public readonly MonsterBody.PartPose Rest;
            public Vector3 Position;
            public Quaternion Rotation;
            public Vector3 Scale;
            private MonsterBody.PartPose start;

            public Joint(MonsterBody.PartPose rest)
            {
                Rest = rest;
                Capture();
            }

            public void Capture()
            {
                start = new MonsterBody.PartPose(Rest.Transform);
                Position = Rest.Position;
                Rotation = Rest.Rotation;
                Scale = Rest.Scale;
            }

            public void Pose(float pitch = 0f, float yaw = 0f, float roll = 0f,
                Vector3 offset = default)
            {
                Position = Rest.Position + offset;
                Rotation = Rest.Rotation * Quaternion.Euler(pitch, yaw, roll);
            }

            public void Apply(float weight)
            {
                Transform part = Rest.Transform;
                Vector3 position = Vector3.LerpUnclamped(start.Position, Position, weight);
                Quaternion rotation = Quaternion.SlerpUnclamped(start.Rotation, Rotation, weight);
                part.SetLocalPositionAndRotation(position, rotation);
                Vector3 scale = Vector3.LerpUnclamped(start.Scale, Scale, weight);
                if (part.localScale != scale)
                    part.localScale = scale;
            }
        }

        protected sealed class Leg
        {
            private readonly Joint parent;
            private readonly Joint upper;
            private readonly Joint knee;
            private readonly Joint foot;
            private readonly Vector3 thigh;
            private readonly Vector3 shin;
            private readonly Vector3 chain;
            private readonly Vector3 pole;
            private readonly Vector3 restAnkle;
            private readonly float a;
            private readonly float b;

            public Leg(Joint parent, Joint upper, Joint knee, Joint foot)
            {
                this.parent = parent;
                this.upper = upper;
                this.knee = knee;
                this.foot = foot;
                thigh = knee.Rest.Position;
                shin = foot.Rest.Position;
                chain = thigh + shin;
                a = thigh.magnitude;
                b = shin.magnitude;
                pole = Vector3.ProjectOnPlane(thigh, chain).normalized;
                restAnkle = parent.Rest.Position + parent.Rest.Rotation * (upper.Rest.Position + chain);
            }

            public void Place(Vector3 offset, float pitch = 0f, float roll = 0f)
            {
                Quaternion inverseParent = Quaternion.Inverse(parent.Rotation);
                Vector3 target = inverseParent * (restAnkle + offset - parent.Position) - upper.Rest.Position;
                float length = target.magnitude;
                Vector3 axis = length > 0.0001f ? target / length : chain.normalized;
                float distance = Mathf.Clamp(length, Mathf.Abs(a - b) + 0.0001f, a + b - 0.0001f);
                float along = (a * a - b * b + distance * distance) / (2f * distance);
                float height = Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
                Vector3 bend = Quaternion.FromToRotation(chain, axis) * pole;
                Vector3 elbow = axis * along + bend * height;
                Quaternion upperRotation = Quaternion.FromToRotation(thigh, elbow);
                Quaternion lowerRotation = Quaternion.FromToRotation(shin, axis * distance - elbow);
                upper.Rotation = upperRotation;
                knee.Rotation = Quaternion.Inverse(upperRotation) * lowerRotation;
                foot.Rotation = Quaternion.Inverse(lowerRotation) * inverseParent * Quaternion.Euler(pitch, 0f, roll);
            }
        }

        private readonly List<Joint> joints = new();
        private MonsterBody body;
        private AudioSource warningSource;
        private AudioClip warningClip;
        private ThreatPhase currentPhase;
        private float phaseDuration;
        private float phaseAge;
        private float transitionDuration;
        private float transitionAge;
        private float previousGlow = 1f;
        private float speed;
        private float hitAge = 1f;
        private int enteredFrame = -1;
        private bool initialized;
        private bool settled;
        private bool warningPaused;
        private bool pendingWarning;

        protected ThreatPhase Phase => currentPhase;
        protected float Age => phaseAge;
        protected float Progress => phaseDuration > 0f ? Mathf.Clamp01(phaseAge / phaseDuration) : 1f;
        protected float Speed => speed;
        protected float Clock { get; private set; }
        protected float Cycle { get; private set; }
        protected float Glow { get; set; } = 1f;
        protected float Hit => hitAge >= 0.2f ? 0f : Mathf.Sin(Mathf.PI * hitAge / 0.2f);
        protected abstract float Cadence { get; }
        protected abstract void BindParts();
        protected abstract void Animate();
        protected abstract void AnimateDeath(float progress);
        protected abstract float WarningSample(float seconds, float progress, float noise);

        protected virtual void Awake()
        {
            body = GetComponent<MonsterBody>();
            warningSource = GetComponent<AudioSource>();
            if (!body || !body.IsBuilt || !warningSource)
            {
                Debug.LogError($"{name}: a built MonsterBody and an AudioSource are required.", this);
                enabled = false;
                return;
            }

            BindParts();
            warningSource.playOnAwake = false;
            warningSource.loop = false;
            warningSource.spatialBlend = 1f;
            warningSource.dopplerLevel = 0f;
            warningSource.rolloffMode = AudioRolloffMode.Linear;
            warningSource.minDistance = 3f;
            warningSource.maxDistance = 28f;
            warningSource.ignoreListenerPause = false;
            warningSource.priority = 64;
            warningClip = CreateWarning();
            initialized = true;
            transitionDuration = 0.12f;
        }

        protected Joint Bind(string partName)
        {
            var joint = new Joint(body.Rest(partName));
            joints.Add(joint);
            return joint;
        }

        protected Leg BindLeg(Joint parent, string prefix, string suffix)
        {
            return new Leg(parent, Bind(prefix + "Leg" + suffix),
                Bind(prefix + "Knee" + suffix), Bind(prefix + "Foot" + suffix));
        }

        public void SetPhase(ThreatPhase phase, float duration)
        {
            if (!initialized || currentPhase == ThreatPhase.Dead || currentPhase == phase)
                return;

            for (int i = 0; i < joints.Count; i++)
                joints[i].Capture();
            previousGlow = body.GlowIntensity;
            currentPhase = phase;
            phaseAge = 0f;
            transitionAge = 0f;
            enteredFrame = Time.frameCount;
            phaseDuration = Mathf.Max(0f, duration);
            if (phase == ThreatPhase.Dead)
            {
                phaseDuration = duration > 0f ? Mathf.Min(duration, 0.85f) : 0.75f;
                speed = 0f;
                hitAge = 1f;
            }

            float blend = phase switch
            {
                ThreatPhase.Attack => 0.065f,
                ThreatPhase.Windup => 0.12f,
                ThreatPhase.Recover => 0.14f,
                ThreatPhase.Stunned => 0.09f,
                ThreatPhase.Dead => 0.1f,
                _ => 0.14f
            };
            transitionDuration = phaseDuration > 0f ? Mathf.Min(blend, phaseDuration * 0.35f) : blend;
            if (warningSource && warningSource.isActiveAndEnabled)
                warningSource.Stop();
            warningPaused = false;
            pendingWarning = phase == ThreatPhase.Windup;
            if (pendingWarning && Time.timeScale > 0f)
                PlayWarning();
        }

        public void SetSpeed(float metersPerSecond)
        {
            if (currentPhase == ThreatPhase.Dead)
                return;

            speed = Mathf.Clamp(metersPerSecond, 0f, 30f);
        }

        public void Flash()
        {
            if (!initialized || currentPhase == ThreatPhase.Dead)
                return;

            body.Flash();
            if (currentPhase != ThreatPhase.Frozen)
                hitAge = 0f;
        }

        protected virtual void LateUpdate()
        {
            if (!initialized || settled)
                return;

            float dt = Time.deltaTime;
            if (Time.timeScale <= 0f || dt <= 0f)
            {
                PauseWarning();
                return;
            }

            if (currentPhase == ThreatPhase.Frozen)
                return;

            ResumeWarning();
            AdvanceTime(dt);
            Glow = 1f;
            if (currentPhase == ThreatPhase.Dead)
            {
                AnimateDeath(Progress);
                Glow = 1f - Ease(0f, 0.65f, Progress);
            }
            else
            {
                Animate();
            }

            float weight = transitionDuration > 0f ? Ease(0f, transitionDuration, transitionAge) : 1f;
            for (int i = 0; i < joints.Count; i++)
                joints[i].Apply(weight);
            body.SetGlow(Mathf.Lerp(previousGlow, Glow, weight));
            if (currentPhase == ThreatPhase.Dead && Progress >= 1f)
                settled = true;
        }

        private void AdvanceTime(float dt)
        {
            if (enteredFrame != Time.frameCount)
            {
                phaseAge += dt;
                transitionAge += dt;
            }

            Clock = Mathf.Repeat(Clock + dt, 3600f);
            if (currentPhase == ThreatPhase.Move || currentPhase == ThreatPhase.Attack)
                Cycle = Mathf.Repeat(Cycle + Cadence * dt, 1f);
            hitAge = Mathf.Min(1f, hitAge + dt);
        }

        private void PauseWarning()
        {
            if (warningPaused || !warningSource || !warningSource.isPlaying)
                return;

            warningSource.Pause();
            warningPaused = true;
        }

        private void ResumeWarning()
        {
            if (warningPaused)
            {
                warningSource.UnPause();
                warningPaused = false;
            }

            if (pendingWarning)
                PlayWarning();
        }

        protected static float Ease(float from, float to, float value)
        {
            float t = Mathf.InverseLerp(from, to, value);
            return t * t * (3f - 2f * t);
        }

        protected static Vector3 Step(float cycle, float travel, float lift, float stance)
        {
            float t = Mathf.Repeat(cycle, 1f);
            if (t < stance)
                return new Vector3(0f, 0f, (0.5f - t / stance) * travel);

            float swing = (t - stance) / (1f - stance);
            float arc = Mathf.Sin(Mathf.PI * swing);
            float ratio = (1f - stance) / stance;
            float reach = -0.5f - ratio * swing + (1f + ratio) * Ease(0f, 1f, swing);
            return new Vector3(0f, lift * arc * arc, travel * reach);
        }

        private AudioClip CreateWarning()
        {
            const int rate = 22050;
            const int count = 11466;
            var samples = new float[count];
            var random = new System.Random(81273);
            float filteredNoise = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate;
                float u = i / (float)(count - 1);
                filteredNoise = 0.62f * filteredNoise + 0.38f * ((float)random.NextDouble() * 2f - 1f);
                float fade = Ease(0f, 0.035f, u) * (1f - Ease(0.69f, 1f, u));
                samples[i] = Mathf.Clamp(WarningSample(t, u, filteredNoise) * fade, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create(GetType().Name + " Windup", count, 1, rate, false);
            if (!clip)
                return null;

            clip.hideFlags = HideFlags.DontSave;
            if (clip.SetData(samples, 0))
                return clip;

            Destroy(clip);
            return null;
        }

        private void PlayWarning()
        {
            if (!warningClip || !warningSource || !warningSource.isActiveAndEnabled)
                return;

            warningSource.PlayOneShot(warningClip, 0.9f);
            pendingWarning = false;
        }

        protected virtual void OnDisable()
        {
            if (warningSource && warningSource.isActiveAndEnabled)
                warningSource.Stop();
            warningPaused = false;
            pendingWarning = false;
        }

        protected virtual void OnDestroy()
        {
            if (!warningClip)
                return;

            if (Application.isPlaying)
                Destroy(warningClip);
            else
                DestroyImmediate(warningClip);
            warningClip = null;
        }
    }
}
