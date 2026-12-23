#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace RUSH.Enemies.Threats.Tests
{
    public class ThreatMechanicsTests
    {
        private const float TrapRadius = 2.2f;
        private const float WatcherStrikeRange = 2.2f;
        private static readonly Vector3 Origin = new Vector3(1500, 120, 1500);

        private GameObject root;
        private Transform player;
        private Transform view;
        private MonoBehaviour movement;
        private IThreatSlowable slow;
        private NavMeshData data;
        private NavMeshDataInstance instance;
        private Keyboard keyboard;
        private InputSettings.BackgroundBehavior backgroundBehavior;
        private InputSettings.EditorInputBehaviorInPlayMode editorInput;
        private bool runInBackground;
        private float speed;

        [UnitySetUp]
        public IEnumerator Setup()
        {
            speed = Time.timeScale;
            runInBackground = Application.runInBackground;
            backgroundBehavior = InputSystem.settings.backgroundBehavior;
            editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            Application.runInBackground = true;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard = InputSystem.AddDevice<Keyboard>("Threat test keyboard");

            yield return VillageThreatTests.Load();
            Time.timeScale = 1;
            VillageThreatTests.World.Clear();
            yield return null;
            root = new GameObject("Threat test arena");
            Box(Origin - Vector3.up * 0.5f, new Vector3(40, 1, 40));
            data = VillageThreatTests.BuildNavMesh(Origin, new Vector3(40, 1, 40));
            Assert.IsNotNull(data);
            instance = NavMesh.AddNavMeshData(data);
            Assert.IsTrue(instance.valid);

            player = GameObject.FindWithTag("Player").transform;
            slow = player.GetComponent<IThreatSlowable>();
            movement = (MonoBehaviour)slow;
            movement.enabled = false;
            ((MonoBehaviour)player.GetComponent("PlayerLook")).enabled = false;
            var camera = player.GetComponentInChildren<Camera>();
            view = (camera ? camera : Camera.main).transform;
            player.rotation = Quaternion.identity;
            Move(Origin);
        }

        private void Move(Vector3 position)
        {
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.position = position + Vector3.up * 0.08f;
            controller.enabled = true;
            Physics.SyncTransforms();
        }

        private void HoldRight(bool held)
        {
            InputSystem.QueueStateEvent(keyboard, held ? new KeyboardState(Key.D) : new KeyboardState());
        }

        private void LookAway() => view.rotation = Quaternion.LookRotation(Vector3.back);

        private void LookAt(Transform body) => view.LookAt(body.position + Vector3.up * 1.4f);

        private Transform Box(Vector3 position, Vector3 size)
        {
            Transform box = new GameObject("Collider", typeof(BoxCollider)).transform;
            box.SetParent(root.transform);
            box.position = position;
            box.localScale = size;
            Physics.SyncTransforms();
            return box;
        }

        private IThreat Spawn(string kind, Vector3 offset)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Enemies/Threats/{kind}.prefab");
            var enemy = Object.Instantiate(prefab, Origin + offset,
                Quaternion.LookRotation(-offset), root.transform).GetComponent<IThreat>();
            enemy.SetTarget(player);
            return enemy;
        }

        private IThreat Spawn(string kind, float distance) => Spawn(kind, Vector3.forward * distance);

        private IThreat PassiveWeaver()
        {
            IThreat weaver = Spawn("Weaver", 9);
            Configure(weaver, "maxOwnTraps", 0);
            return weaver;
        }

        private static void Configure(object component, string name, float value)
        {
            var serialized = new SerializedObject((Object)component);
            SerializedProperty property = serialized.FindProperty(name);
            Assert.IsNotNull(property, name);
            if (property.propertyType == SerializedPropertyType.Integer)
                property.intValue = (int)value;
            else
                property.floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private MonoBehaviour PlayerEntity()
        {
            MonoBehaviour entity = player.GetComponents<MonoBehaviour>()
                .SingleOrDefault(m => m && m.GetType().FullName == "RUSH.Players.Player");
            Assert.IsNotNull(entity, "Player entity is missing");
            return entity;
        }

        private static float Health(object entity) => VillageThreatTests.Get<float>(entity, "CurrentHealth");

        private static float Flat(Vector3 a, Vector3 b) => Vector3.ProjectOnPlane(a - b, Vector3.up).magnitude;

        private void Fire(Vector3 from, Vector3 to)
        {
            MonoBehaviour weapon = player.GetComponentsInChildren<MonoBehaviour>(true)
                .FirstOrDefault(m => m && m.GetType().Name == "Weapon");
            Assert.IsNotNull(weapon, "Player has no starting weapon");
            Physics.SyncTransforms();
            weapon.GetType().GetMethod("Fire").Invoke(weapon, new object[] { new Ray(from, (to - from).normalized) });
        }

        private static IEnumerator Until(System.Func<bool> condition, string reason, float seconds = 5)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < end)
                yield return null;
            Assert.IsTrue(condition(), reason);
        }

        private static IThreatTrap[] Traps() => VillageThreatTests.Behaviours().OfType<IThreatTrap>().ToArray();

        private IEnumerator SidestepCharge(IThreat ram)
        {
            movement.enabled = true;
            yield return Until(() => ram.Phase == ThreatPhase.Windup, "Ram did not prepare a charge");
            yield return new WaitForSeconds(0.8f);
            Assert.AreEqual(ThreatPhase.Windup, ram.Phase, "No reaction time left");
            Transform body = ((Component)ram).transform;
            Vector3 locked = body.forward;
            float start = player.position.x;
            HoldRight(true);
            yield return Until(() => ram.Phase == ThreatPhase.Attack, "Ram did not charge");
            Assert.Less(Vector3.Angle(locked, body.forward), 1f, "Charge direction changed after the lock");
            yield return Until(() => ram.Phase != ThreatPhase.Attack, "Charge never ended");
            HoldRight(false);
            Assert.Greater(player.position.x - start, 1f, "Virtual input did not move the player");
            Assert.Zero(ram.HitsLanded, "Walking sideways did not avoid the charge");
        }

        [UnityTest]
        public IEnumerator RamDodgedByWalkingFromMinimumDistance()
        {
            IThreat ram = Spawn("Ram", 4.1f);
            yield return SidestepCharge(ram);
            Assert.AreEqual(ThreatPhase.Recover, ram.Phase);
        }

        [UnityTest]
        public IEnumerator RamBlockedByWallThenStunned([Values(3f, 0.45f)] float height)
        {
            Transform wall = Box(Origin + new Vector3(0, height * 0.5f, 4), new Vector3(12, height, 0.5f));
            IThreat ram = Spawn("Ram", 8);
            yield return new WaitForSeconds(0.45f);
            Assert.AreNotEqual(ThreatPhase.Windup, ram.Phase, "Charge started through an obstacle");
            wall.position = Origin + new Vector3(0, height * 0.5f, -3);
            Physics.SyncTransforms();
            yield return SidestepCharge(ram);
            Assert.AreEqual(ThreatPhase.Stunned, ram.Phase, "Wall did not stun ram");
            Assert.Greater(((Component)ram).transform.position.z, Origin.z - 2.75f, "Ram passed through the wall");
        }

        [UnityTest]
        public IEnumerator RamRefusesPassageNarrowerThanBody()
        {
            Transform post = Box(Origin + new Vector3(0.75f, 1, 4), new Vector3(0.2f, 2, 1));
            IThreat ram = Spawn("Ram", 8);
            float end = Time.time + 0.6f;
            while (Time.time < end)
            {
                yield return null;
                Assert.AreNotEqual(ThreatPhase.Windup, ram.Phase, "Charge started through a narrow gap");
                Assert.AreNotEqual(ThreatPhase.Attack, ram.Phase);
            }

            post.position = Origin + new Vector3(15, 1, -15);
            Physics.SyncTransforms();
            yield return Until(() => ram.Phase == ThreatPhase.Windup, "Clear lane did not allow a charge");
        }

        [UnityTest]
        public IEnumerator RamHitsOnce()
        {
            IThreat ram = Spawn("Ram", 8);
            yield return Until(() => ram.HitsLanded > 0, "No contact");
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(1, ram.HitsLanded);
        }

        [UnityTest]
        public IEnumerator RamShieldTakesWeaponHits()
        {
            IThreat ram = Spawn("Ram", 8);
            ((MonoBehaviour)ram).enabled = false;
            yield return null;
            Transform body = ((Component)ram).transform;
            float health = Health(ram);
            Fire(body.TransformPoint(new Vector3(2, 1.03f, 0.95f)), body.TransformPoint(new Vector3(0, 1.03f, 0.95f)));
            Assert.Less(Health(ram), health, "Side shot passed through the shield");
            health = Health(ram);
            Fire(body.TransformPoint(new Vector3(0, 1.1f, 3)), body.TransformPoint(new Vector3(0, 1.1f, 0)));
            Assert.Less(Health(ram), health, "Front shot passed through the shield");
        }

        [UnityTest]
        public IEnumerator WatcherInterruptedByGaze()
        {
            LookAway();
            IThreat watcher = Spawn("Watcher", 6);
            yield return Until(() => watcher.Phase == ThreatPhase.Windup, "Watcher did not approach");
            Transform body = ((Component)watcher).transform;
            LookAt(body);
            yield return Until(() => watcher.Phase == ThreatPhase.Frozen, "Gaze failed");
            Vector3 stopped = body.position;
            yield return new WaitForSeconds(1);
            Assert.AreEqual(ThreatPhase.Frozen, watcher.Phase);
            Assert.Less(Vector3.Distance(stopped, body.position), 0.15f);
            Assert.Zero(watcher.HitsLanded);
            Box((body.position + player.position) * 0.5f + Vector3.up, new Vector3(6, 6, 0.15f));
            yield return Until(() => watcher.Phase != ThreatPhase.Frozen, "Wall did not occlude gaze");
        }

        [UnityTest]
        public IEnumerator WatcherStrikesOnceWithoutWall()
        {
            LookAway();
            MonoBehaviour entity = PlayerEntity();
            float health = Health(entity);
            IThreat watcher = Spawn("Watcher", 6);
            yield return Until(() => watcher.Phase == ThreatPhase.Windup, "Watcher did not approach");
            float started = Time.time;
            Assert.Zero(watcher.HitsLanded);
            Assert.AreEqual(health, Health(entity), "Player was hurt before the warning");
            yield return Until(() => watcher.Phase != ThreatPhase.Windup, "Windup never ended");
            Assert.AreEqual(ThreatPhase.Attack, watcher.Phase, "Unseen windup did not become an attack");
            Assert.GreaterOrEqual(Time.time - started, 0.8f, "No reaction time before the strike");
            Assert.AreEqual(1, watcher.HitsLanded, "Clear strike missed");
            float wounded = Health(entity);
            Assert.Less(wounded, health, "Strike did not hurt the player");
            yield return Until(() => watcher.Phase == ThreatPhase.Recover, "Attack never ended");
            Assert.AreEqual(1, watcher.HitsLanded);
            Assert.AreEqual(wounded, Health(entity), "One attack hurt the player twice");
        }

        [UnityTest]
        public IEnumerator WatcherCannotStrikeThroughWall()
        {
            LookAway();
            MonoBehaviour entity = PlayerEntity();
            float health = Health(entity);
            IThreat watcher = Spawn("Watcher", 6);
            Transform body = ((Component)watcher).transform;
            yield return Until(() => watcher.Phase == ThreatPhase.Windup, "Watcher did not approach");
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(ThreatPhase.Windup, watcher.Phase);
            Box((body.position + player.position) * 0.5f + Vector3.up, new Vector3(6, 6, 0.15f));
            yield return Until(() => watcher.Phase != ThreatPhase.Windup, "Windup never ended");
            Assert.AreEqual(ThreatPhase.Attack, watcher.Phase, "Windup was interrupted before the strike");
            Assert.Less(Flat(body.position, player.position), WatcherStrikeRange, "Player was out of reach");
            yield return Until(() => watcher.Phase == ThreatPhase.Recover, "Attack never ended");
            Assert.Zero(watcher.HitsLanded, "Watcher struck through the wall");
            Assert.AreEqual(health, Health(entity), "Player was hurt through the wall");
        }

        [UnityTest]
        public IEnumerator WatcherFreezesWhenSeenDuringAttack()
        {
            LookAway();
            MonoBehaviour entity = PlayerEntity();
            IThreat watcher = Spawn("Watcher", 6);
            Transform body = ((Component)watcher).transform;
            yield return Until(() => watcher.Phase == ThreatPhase.Attack, "Watcher did not attack");
            float attacked = Time.time;
            Assert.AreEqual(1, watcher.HitsLanded);
            float health = Health(entity);
            LookAt(body);
            int frame = Time.frameCount;
            yield return Until(() => watcher.Phase != ThreatPhase.Attack, "Attack never ended");
            Assert.AreEqual(ThreatPhase.Frozen, watcher.Phase, "Gaze did not stop the attack");
            Assert.LessOrEqual(Time.frameCount - frame, 2, "Attack continued under the gaze");
            Vector3 stopped = body.position;
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(ThreatPhase.Frozen, watcher.Phase);
            Assert.Less(Vector3.Distance(stopped, body.position), 0.15f);
            Assert.AreEqual(1, watcher.HitsLanded, "Frozen watcher struck again");
            Assert.AreEqual(health, Health(entity));
            LookAway();
            yield return Until(() => watcher.Phase == ThreatPhase.Windup, "Watcher did not resume the hunt");
            Assert.GreaterOrEqual(Time.time - attacked, 1.4f, "Gaze reset the attack cooldown");
            Assert.AreEqual(1, watcher.HitsLanded);
        }

        [UnityTest]
        public IEnumerator WatcherMovesBehindAnotherMonster()
        {
            var cover = (MonoBehaviour)Spawn("Ram", 3);
            cover.enabled = false;
            cover.GetComponent<NavMeshAgent>().enabled = false;
            cover.transform.localScale = Vector3.one * 2;
            Physics.SyncTransforms();
            IThreat watcher = Spawn("Watcher", 8);
            Transform body = ((Component)watcher).transform;
            LookAt(body);
            Vector3 start = body.position;
            float end = Time.time + 0.4f;
            while (Time.time < end)
            {
                yield return null;
                Assert.AreNotEqual(ThreatPhase.Frozen, watcher.Phase, "Watcher was seen through another monster");
            }

            Assert.Greater(Flat(start, body.position), 0.3f, "Hidden watcher did not move");
            cover.gameObject.SetActive(false);
            LookAt(body);
            yield return Until(() => watcher.Phase == ThreatPhase.Frozen, "Uncovered watcher ignored the gaze", 1);
        }

        [UnityTest]
        public IEnumerator WeaverTrapEscapedByWalking()
        {
            movement.enabled = true;
            IThreat weaver = Spawn("Weaver", 9);
            Configure(weaver, "trapCooldown", 30);
            yield return Until(() => Traps().Length > 0, "Missing trap");
            IThreatTrap trap = Traps().Single();
            Vector3 center = ((Component)trap).transform.position;
            Assert.Less(Flat(center, player.position), 0.2f, "Escape must start from the center");
            Assert.IsFalse(trap.IsArmed);
            yield return new WaitForSeconds(0.25f);
            HoldRight(true);
            yield return Until(() => trap.IsArmed, "Trap never armed");
            HoldRight(false);
            Assert.Greater(Flat(center, player.position), TrapRadius, "Walking was too slow to leave the web");
            Assert.IsFalse(trap.IsPlayerInside);
            Assert.AreEqual(1f, slow.SpeedMultiplier);
            Assert.Zero(weaver.HitsLanded);

            Move(center);
            yield return Until(() => slow.SpeedMultiplier < 1f, "Web did not slow the player");
            Assert.AreEqual(trap.PlayerSpeedMultiplier, slow.SpeedMultiplier);
            HoldRight(true);
            yield return Until(() => slow.SpeedMultiplier == 1f, "Slow persisted after walking out");
            HoldRight(false);
            Assert.IsTrue((Object)trap, "Trap expired before the player left");

            Move(center);
            yield return Until(() => slow.SpeedMultiplier < 1f, "Re-entering web did not slow player");
            weaver.Damage(9999);
            Assert.AreEqual(1f, slow.SpeedMultiplier);
            yield return null;
            Assert.IsEmpty(Traps());
        }

        [UnityTest]
        public IEnumerator CocoonDestroyedByWeapon([Values(false, true)] bool armed)
        {
            movement.enabled = true;
            IThreat weaver = PassiveWeaver();
            yield return null;
            IThreatTrap trap = VillageThreatTests.Deploy(weaver, Origin + Vector3.right * 1.5f);
            Vector3 center = ((Component)trap).transform.position + Vector3.up * 0.45f;
            if (armed)
                yield return Until(() => slow.SpeedMultiplier < 1f, "Web did not slow the player");
            else
                yield return null;
            Assert.AreEqual(armed, trap.IsArmed);
            for (int i = 0; i < 30 && Traps().Length > 0; i++)
            {
                Fire(view.position, center);
                yield return null;
            }

            Assert.IsEmpty(Traps(), "Weapon did not destroy the cocoon");
            Assert.AreEqual(1f, slow.SpeedMultiplier);
            yield return new WaitForSeconds(1.6f);
            Assert.AreEqual(1f, slow.SpeedMultiplier);
            Assert.AreEqual(armed ? 1 : 0, weaver.HitsLanded);
        }

        [UnityTest]
        public IEnumerator OverlappingWebsUseStrongestSlow()
        {
            movement.enabled = true;
            IThreat weaver = PassiveWeaver();
            yield return null;
            IThreatTrap strong = VillageThreatTests.Deploy(weaver, Origin);
            Configure(strong, "slowMultiplier", 0.3f);
            IThreatTrap first = VillageThreatTests.Deploy(weaver, Origin + Vector3.right);
            IThreatTrap second = VillageThreatTests.Deploy(weaver, Origin + Vector3.left);
            var all = new[] { strong, first, second };
            yield return Until(() => all.All(t => t.PlayerSpeedMultiplier < 1f), "Webs did not overlap");
            Assert.AreEqual(0.3f, slow.SpeedMultiplier, 0.001f);
            strong.Damage(9999);
            Assert.AreEqual(0.5f, slow.SpeedMultiplier, 0.001f);
            first.Damage(9999);
            Assert.AreEqual(0.5f, slow.SpeedMultiplier, 0.001f);
            second.Damage(9999);
            Assert.AreEqual(1f, slow.SpeedMultiplier);
        }

        [UnityTest]
        public IEnumerator TrapLimitsAreReachedAndHeld([Values(1, 3)] int weavers)
        {
            var offsets = new[] { Vector3.forward, Vector3.right, Vector3.left };
            for (int i = 0; i < weavers; i++)
            {
                IThreat weaver = Spawn("Weaver", offsets[i] * 9);
                Configure(weaver, "trapCooldown", 0.1f);
                Configure(weaver, "trapSpread", 5);
            }

            int limit = Mathf.Min(weavers * 3, 6);
            int most = 0;
            float end = Time.time + 8.5f;
            while (Time.time < end)
            {
                yield return null;
                most = Mathf.Max(most, Traps().Length);
                Assert.LessOrEqual(most, limit);
            }

            Assert.AreEqual(limit, most, "Limit was never reached");
        }

        [UnityTest]
        public IEnumerator ExpiredWebReleasesPlayer()
        {
            movement.enabled = true;
            IThreat weaver = PassiveWeaver();
            yield return null;
            VillageThreatTests.Deploy(weaver, Origin);
            yield return Until(() => slow.SpeedMultiplier < 1f, "Web did not slow the player");
            yield return Until(() => Traps().Length == 0, "Web never expired", 12);
            Assert.AreEqual(1f, slow.SpeedMultiplier);
            Assert.AreEqual(1, weaver.HitsLanded);
        }

        [UnityTest]
        public IEnumerator PlayerDeathReleasesSlow()
        {
            movement.enabled = true;
            IThreat weaver = PassiveWeaver();
            yield return null;
            IThreatTrap trap = VillageThreatTests.Deploy(weaver, Origin);
            yield return Until(() => slow.SpeedMultiplier < 1f, "Web did not slow the player");
            int hits = weaver.HitsLanded;
            MonoBehaviour entity = PlayerEntity();
            var takeDamage = entity.GetType().GetMethod("TakeDamage");
            Assert.IsNotNull(takeDamage, "Player cannot take damage");
            object damage = System.Activator.CreateInstance(takeDamage.GetParameters()[0].ParameterType,
                9999f, player.position, Vector3.forward, null);
            takeDamage.Invoke(entity, new[] { damage });
            Assert.IsTrue(VillageThreatTests.Get<bool>(entity, "IsDead"));
            Assert.AreEqual(1f, slow.SpeedMultiplier);
            Time.timeScale = 1;
            yield return Until(() => trap.PlayerSpeedMultiplier == 1f && !trap.IsPlayerInside,
                "Web kept a dead player");
            Assert.AreEqual(1f, slow.SpeedMultiplier);
            Assert.AreEqual(hits, weaver.HitsLanded);
        }

        [UnityTest]
        public IEnumerator ZombieLimbsMoveIndependentlyAfterDeath()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/Enemy.prefab");
            GameObject zombie = Object.Instantiate(prefab, Origin + Vector3.forward * 5, Quaternion.identity, root.transform);
            yield return null;
            var agent = zombie.GetComponent<NavMeshAgent>();
            var skin = zombie.GetComponent<SkinnedMeshRenderer>();
            Transform[] bones = skin.bones;
            Transform foot = bones.Single(b => b.name == "leftFoot");
            Vector3 start = foot.position;
            agent.SetDestination(Origin + Vector3.forward);
            yield return Until(() => Vector3.Distance(foot.position, start) > 0.35f, "Zombie did not move");
            Vector3[] positions = bones.Select(b => b.position).ToArray();
            var hitboxes = zombie.GetComponentsInChildren<Collider>();
            Component enemy = zombie.GetComponent("Enemy");
            var damage = enemy.GetType().GetMethod("TakeDamage");
            object hit = System.Activator.CreateInstance(damage.GetParameters()[0].ParameterType,
                9999f, skin.rootBone.position + Vector3.up * 0.5f, Vector3.forward, player.gameObject);
            damage.Invoke(enemy, new[] { hit });

            Assert.IsFalse(agent.enabled);
            Assert.IsTrue(hitboxes.All(c => !c.gameObject.activeInHierarchy || !c.enabled));
            Assert.AreEqual(bones.Length - 1, zombie.GetComponentsInChildren<CharacterJoint>().Length);
            for (int i = 0; i < bones.Length; i++)
            {
                Assert.Less(Vector3.Distance(positions[i], bones[i].position), 0.002f, bones[i].name);
                Assert.IsFalse(bones[i].GetComponent<Rigidbody>().isKinematic);
            }

            CharacterJoint[] joints = bones.Where(b => b.name.EndsWith("Elbow") || b.name.EndsWith("Knee"))
                .Select(b => b.GetComponent<CharacterJoint>()).ToArray();
            Assert.AreEqual(4, joints.Length);
            Quaternion Angle(CharacterJoint joint) =>
                Quaternion.Inverse(joint.connectedBody.rotation) * joint.transform.rotation;
            Quaternion[] initial = joints.Select(Angle).ToArray();
            var changes = new float[joints.Length];
            for (int frame = 0; frame < 60; frame++)
            {
                yield return new WaitForFixedUpdate();
                for (int i = 0; i < joints.Length; i++)
                    changes[i] = Mathf.Max(changes[i], Quaternion.Angle(initial[i], Angle(joints[i])));
            }

            for (int i = 0; i < joints.Length; i++)
                Assert.Greater(changes[i], 3f, joints[i].name + " remained locked");
            Assert.Less(skin.rootBone.position.y, Origin.y + 0.65f);
            foreach (Transform bone in bones)
                Assert.Greater(bone.GetComponent<Rigidbody>().worldCenterOfMass.y, Origin.y - 0.05f, bone.name);
        }

        private static readonly string[] RagdollKinds = { "Ram", "Watcher", "Weaver" };

        [UnityTest]
        public IEnumerator DeathTransfersCurrentPoseToPhysics([ValueSource(nameof(RagdollKinds))] string kind)
        {
            IThreat enemy = Spawn(kind, 7);
            GameObject actor = ((Component)enemy).gameObject;
            yield return null;
            var hitboxes = actor.GetComponentsInChildren<Collider>();
            Transform[] pieces = actor.GetComponentInChildren<SkinnedMeshRenderer>().bones;
            Vector3[] positions = pieces.Select(piece => piece.position).ToArray();
            Assert.IsNotEmpty(positions);
            Assert.IsFalse(actor.GetComponentsInChildren<Rigidbody>().Any(b => !b.isKinematic));
            enemy.Damage(9999);
            Assert.IsTrue(enemy.IsDead);
            Assert.AreEqual(ThreatPhase.Dead, enemy.Phase);
            Assert.IsFalse(actor.GetComponent<NavMeshAgent>().enabled);
            Assert.IsTrue(hitboxes.All(c => !c.enabled));
            for (int i = 0; i < pieces.Length; i++)
                Assert.Less(Vector3.Distance(pieces[i].position, positions[i]), 0.002f);

            Rigidbody[] bones = actor.GetComponentsInChildren<Rigidbody>().Where(b => !b.isKinematic).ToArray();
            var joints = actor.GetComponentsInChildren<CharacterJoint>();
            Assert.GreaterOrEqual(bones.Length, 10);
            Assert.AreEqual(bones.Length - 1, joints.Length);
            Assert.IsTrue(joints.All(j => j.connectedBody && !j.connectedBody.isKinematic));
            Assert.IsTrue(bones.All(b => b.useGravity && b.GetComponentInChildren<CapsuleCollider>().enabled));
            enemy.Damage(9999);
            Assert.AreEqual(joints.Length, actor.GetComponentsInChildren<CharacterJoint>().Length);

            Vector3[] initial = bones.Select(b => b.position).ToArray();
            yield return new WaitForSeconds(1.5f);
            Assert.IsTrue(bones.Where((b, i) => Vector3.Distance(initial[i], b.position) > 0.15f).Any(),
                "Ragdoll stayed in its animated pose");
            foreach (Rigidbody bone in bones)
            {
                Assert.Greater(bone.worldCenterOfMass.y, Origin.y - 0.05f, bone.name + " fell through floor");
                Assert.Less(Vector3.Distance(actor.transform.position, bone.position), 5f, bone.name);
            }

            foreach (CharacterJoint joint in joints)
                Assert.Less(Vector3.Distance(joint.transform.TransformPoint(joint.anchor),
                    joint.connectedBody.transform.TransformPoint(joint.connectedAnchor)), 0.1f, joint.name);
            yield return Until(() => !actor, "Corpse lifetime expired but ragdoll survived", 8);
            Assert.IsTrue(bones.All(b => !b));
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            Time.timeScale = speed;
            if (keyboard != null && keyboard.added)
                InputSystem.RemoveDevice(keyboard);
            keyboard = null;
            InputSystem.settings.backgroundBehavior = backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = editorInput;
            Application.runInBackground = runInBackground;
            if (root)
                Object.Destroy(root);
            yield return null;
            if (instance.valid)
                instance.Remove();
            if (data)
                Object.Destroy(data);
        }
    }
}
#endif
