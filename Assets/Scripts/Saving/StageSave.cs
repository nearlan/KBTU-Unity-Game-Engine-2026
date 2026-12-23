using System;
using System.Collections.Generic;
using RUSH.Core.Combat;
using RUSH.Enemies.Common;
using RUSH.Enemies.Threats;
using RUSH.Enemies.WormSwarm.Gameplay;
using RUSH.Items;
using RUSH.Items.Definitions;
using RUSH.Items.Inventory;
using RUSH.Level;
using RUSH.Players;
using RUSH.Players.Interaction;
using RUSH.Players.Movement;
using RUSH.Weapons;
using UnityEngine;

namespace RUSH.Saving
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(1000)]
    [RequireComponent(typeof(WorldGenerator))]
    public sealed class StageSave : MonoBehaviour
    {
        [SerializeField] private SaveCatalog catalog;

        private WorldGenerator world;
        private Player player;
        private PlayerLook look;
        private PlayerStamina stamina;
        private PlayerMovement movement;
        private PlayerWeaponHandler weapons;
        private Inventory backpack;
        private float previousTime;

        public static StageSave Current { get; private set; }
        public static float ElapsedTime => Time.timeSinceLevelLoad + (Current != null ? Current.previousTime : 0f);

        public bool CanSave => catalog != null && world.Objective != null && player != null && !player.IsDead;

        private void Awake()
        {
            world = GetComponent<WorldGenerator>();
            if (world.player == null)
                return;

            player = world.player.GetComponent<Player>();
            look = player.GetComponent<PlayerLook>();
            stamina = player.GetComponent<PlayerStamina>();
            movement = player.GetComponent<PlayerMovement>();
            weapons = player.GetComponent<PlayerWeaponHandler>();
            backpack = player.GetComponent<PlayerItemActions>().Inventory;
        }

        private void OnEnable() => Current = this;

        private void OnDisable()
        {
            if (Current == this)
                Current = null;
        }

        private void Start()
        {
            SaveData data = SaveSystem.Pending;
            SaveSystem.ClearPending();
            if (data != null && data.scene == gameObject.scene.name && CanSave)
                Restore(data);
        }

        public bool Save()
        {
            return CanSave && SaveSystem.TryWrite(Capture());
        }

        private SaveData Capture()
        {
            var data = new SaveData
            {
                scene = gameObject.scene.name,
                seed = world.ActiveSeed,
                elapsedTime = ElapsedTime,
                stageCompleted = world.Objective.Completed,
                player = CapturePlayer()
            };

            CaptureEnemies(data);
            CaptureFuel(data);
            CapturePickups(data);
            CaptureDroppedWeapons(data);
            return data;
        }

        private PlayerData CapturePlayer()
        {
            return new PlayerData
            {
                position = player.transform.position,
                yaw = player.transform.eulerAngles.y,
                pitch = look.Pitch,
                health = player.CurrentHealth,
                stamina = stamina.Current,
                exhausted = stamina.IsExhausted,
                crouching = movement.IsCrouching,
                boostMultiplier = movement.BoostMultiplier,
                boostRemaining = movement.BoostRemaining,
                backpack = CaptureItems(backpack),
                hands = CaptureItems(weapons.Hands),
                activeItem = IndexOf(weapons.Hands.Items, weapons.ActiveItem)
            };
        }

        private void CaptureEnemies(SaveData data)
        {
            foreach (Enemy zombie in world.Zombies)
                data.zombies.Add(CaptureEntity(zombie));
            foreach (Monster monster in world.Monsters)
                data.monsters.Add(CaptureEntity(monster));
            foreach (WormSwarmController swarm in world.Swarms)
                data.swarms.Add(CaptureSwarm(swarm));
        }

        private void CaptureFuel(SaveData data)
        {
            foreach (LargeItem can in world.Objective.Fuel)
            {
                data.fuel.Add(new FuelData
                {
                    index = world.Objective.FuelIndex(can),
                    position = can.transform.position,
                    rotation = can.transform.rotation,
                    resting = can.GetComponent<Rigidbody>().isKinematic,
                    carried = can == weapons.CarriedItem
                });
            }
        }

        private void CapturePickups(SaveData data)
        {
            foreach (ItemPickup pickup in FindObjectsByType<ItemPickup>())
            {
                if (!IsKnown(pickup.Definition))
                    continue;

                data.pickups.Add(new PickupData
                {
                    id = pickup.Definition.name,
                    count = pickup.Count,
                    position = pickup.transform.position,
                    rotation = pickup.transform.rotation,
                    resting = pickup.TryGetComponent(out Rigidbody body) && body.isKinematic
                });
            }
        }

        private void CaptureDroppedWeapons(SaveData data)
        {
            foreach (Weapon weapon in FindObjectsByType<Weapon>())
            {
                if (weapon.IsEquipped || !IsKnown(weapon.ItemDefinition))
                    continue;

                data.droppedWeapons.Add(new DroppedWeaponData
                {
                    id = weapon.ItemDefinition.name,
                    ammunition = weapon.Ammunition,
                    position = weapon.transform.position,
                    rotation = weapon.transform.rotation,
                    attachments = CaptureAttachments(weapon)
                });
            }
        }

        private List<ItemData> CaptureItems(Inventory source)
        {
            var result = new List<ItemData>();
            foreach (InventoryItem item in source.Items)
            {
                IsKnown(item.Definition);
                var weapon = item.Instance as Weapon;
                result.Add(new ItemData
                {
                    id = item.Definition.name,
                    count = item.Count,
                    ammunition = weapon != null ? weapon.Ammunition : 0,
                    position = item.Position,
                    rotated = item.Rotated,
                    attachments = weapon != null ? CaptureAttachments(weapon) : null
                });
            }

            return result;
        }

        private List<string> CaptureAttachments(Weapon weapon)
        {
            var result = new List<string>();
            foreach (AttachmentSlot slot in Enum.GetValues(typeof(AttachmentSlot)))
            {
                WeaponAttachmentDefinition attachment = weapon.Attachments.Get(slot);
                if (attachment != null && IsKnown(attachment))
                    result.Add(attachment.name);
            }

            return result;
        }

        private static EntityData CaptureEntity(Entity entity)
        {
            if (entity == null || entity.IsDead)
                return default;

            return new EntityData
            {
                alive = true,
                position = entity.transform.position,
                yaw = entity.transform.eulerAngles.y,
                health = entity.CurrentHealth
            };
        }

        private static SwarmData CaptureSwarm(WormSwarmController swarm)
        {
            var data = new SwarmData();
            if (swarm != null && swarm.IsSpawned && !swarm.IsDead)
                swarm.Simulation.Capture(data.health, data.points);
            return data;
        }

        private bool IsKnown(ItemDefinition definition)
        {
            if (catalog.Contains(definition))
                return true;

            Debug.LogError($"[StageSave] '{(definition != null ? definition.name : "null")}' is missing from the save catalog.", this);
            return false;
        }

        private void Restore(SaveData data)
        {
            previousTime = data.elapsedTime;
            RestoreEnemies(data);
            RestoreLoot(data);
            RestorePlayer(data.player);
            RestoreFuel(data);
            Physics.SyncTransforms();
        }

        private void RestoreEnemies(SaveData data)
        {
            for (int i = 0; i < world.Zombies.Count && i < data.zombies.Count; i++)
            {
                Enemy zombie = world.Zombies[i];
                EntityData saved = data.zombies[i];
                if (!saved.alive)
                {
                    Discard(zombie);
                    continue;
                }

                zombie.GetComponent<EnemyChaser>().Place(saved.position, saved.yaw);
                zombie.RestoreHealth(saved.health);
            }

            for (int i = 0; i < world.Monsters.Count && i < data.monsters.Count; i++)
            {
                Monster monster = world.Monsters[i];
                EntityData saved = data.monsters[i];
                if (!saved.alive)
                {
                    Discard(monster);
                    continue;
                }

                monster.Place(saved.position, saved.yaw);
                monster.RestoreHealth(saved.health);
            }

            for (int i = 0; i < world.Swarms.Count && i < data.swarms.Count; i++)
            {
                WormSwarmController swarm = world.Swarms[i];
                SwarmData saved = data.swarms[i];
                if (saved.points.Count == 0)
                    Discard(swarm);
                else if (!swarm.Restore(saved.health, saved.points))
                    Debug.LogWarning($"[StageSave] Could not restore '{swarm.name}'.", this);
            }
        }

        private void RestoreLoot(SaveData data)
        {
            foreach (ItemPickup pickup in FindObjectsByType<ItemPickup>())
                Discard(pickup);

            foreach (PickupData saved in data.pickups)
            {
                ItemDefinition definition = catalog.FindItem(saved.id);
                if (definition == null)
                    continue;

                ItemPickup pickup = ItemPickup.Spawn(new ItemStack(definition, saved.count), saved.position,
                    saved.rotation, Vector3.zero, world.Ground.transform.parent);
                if (pickup != null && pickup.TryGetComponent(out Rigidbody body))
                    body.isKinematic = saved.resting;
            }

            foreach (DroppedWeaponData saved in data.droppedWeapons)
            {
                Weapon weapon = CreateWeapon(saved.id, saved.ammunition, saved.attachments);
                if (weapon != null)
                    weapon.transform.SetPositionAndRotation(saved.position, saved.rotation);
            }
        }

        private void RestorePlayer(PlayerData data)
        {
            CharacterController controller = world.player;
            bool wasEnabled = controller.enabled;
            controller.enabled = false;
            player.transform.position = data.position;
            movement.RestoreCrouch(data.crouching);
            movement.BoostSprint(data.boostMultiplier, data.boostRemaining);
            controller.enabled = wasEnabled;

            look.SetView(data.yaw, data.pitch);
            player.RestoreHealth(data.health);
            stamina.Restore(data.stamina, data.exhausted);

            ClearItems(weapons.Hands);
            ClearItems(backpack);
            RestoreItems(backpack, data.backpack);
            RestoreItems(weapons.Hands, data.hands);

            if (data.activeItem >= 0 && data.activeItem < data.hands.Count)
                weapons.Select(weapons.Hands.GetAt(data.hands[data.activeItem].position));
        }

        private void RestoreFuel(SaveData data)
        {
            var generated = new List<LargeItem>(world.Objective.Fuel);
            var kept = new HashSet<LargeItem>();
            LargeItem carried = null;
            foreach (FuelData saved in data.fuel)
            {
                if (saved.index < 0 || saved.index >= generated.Count)
                    continue;

                LargeItem can = generated[saved.index];
                kept.Add(can);
                can.transform.SetPositionAndRotation(saved.position, saved.rotation);
                can.GetComponent<Rigidbody>().isKinematic = saved.resting && !saved.carried;
                if (saved.carried)
                    carried = can;
            }

            foreach (LargeItem can in generated)
            {
                if (kept.Contains(can))
                    continue;

                world.Objective.RemoveFuel(can);
                Discard(can);
            }

            world.Objective.RestoreCompleted(data.stageCompleted);
            if (carried != null)
                weapons.TryCarry(carried);
        }

        private void RestoreItems(Inventory target, List<ItemData> saved)
        {
            foreach (ItemData item in saved)
            {
                Weapon weapon = CreateWeapon(item.id, item.ammunition, item.attachments);
                bool added = weapon != null
                    ? weapons.RestoreWeapon(weapon, target, item.position, item.rotated)
                    : target.TryAddAt(catalog.FindItem(item.id), null, item.position, item.rotated, item.count);

                if (added)
                    continue;

                Debug.LogWarning($"[StageSave] Could not restore '{item.id}'.", this);
                if (weapon != null)
                    Discard(weapon);
            }
        }

        private Weapon CreateWeapon(string id, int ammunition, List<string> attachments)
        {
            Weapon prefab = catalog.FindWeapon(id);
            if (prefab == null)
                return null;

            Weapon weapon = Instantiate(prefab);
            if (attachments != null)
            {
                foreach (string attachment in attachments)
                {
                    if (!weapon.Attachments.Install(catalog.FindItem(attachment) as WeaponAttachmentDefinition))
                        Debug.LogWarning($"[StageSave] Could not restore '{attachment}' on '{id}'.", this);
                }
            }

            weapon.FillAmmunition(ammunition - weapon.Ammunition);
            return weapon;
        }

        private static void ClearItems(Inventory target)
        {
            foreach (InventoryItem item in new List<InventoryItem>(target.Items))
            {
                target.Remove(item);
                if (item.Instance != null)
                    Discard(item.Instance);
            }
        }

        private static void Discard(Component target)
        {
            if (target == null)
                return;

            target.gameObject.SetActive(false);
            Destroy(target.gameObject);
        }

        private static int IndexOf(IReadOnlyList<InventoryItem> items, InventoryItem target)
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] == target)
                    return i;
            }

            return -1;
        }
    }
}
