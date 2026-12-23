using System;
using System.Collections.Generic;
using UnityEngine;

namespace RUSH.Saving
{
    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentVersion = 2;

        public int version = CurrentVersion;
        public string scene;
        public int seed;
        public float elapsedTime;
        public bool stageCompleted;
        public PlayerData player = new();
        public List<EntityData> zombies = new();
        public List<EntityData> monsters = new();
        public List<SwarmData> swarms = new();
        public List<FuelData> fuel = new();
        public List<PickupData> pickups = new();
        public List<DroppedWeaponData> droppedWeapons = new();
    }

    [Serializable]
    public sealed class PlayerData
    {
        public Vector3 position;
        public float yaw;
        public float pitch;
        public float health;
        public float stamina;
        public bool exhausted;
        public bool crouching;
        public float boostMultiplier;
        public float boostRemaining;
        public List<ItemData> backpack = new();
        public List<ItemData> hands = new();
        public int activeItem = -1;
    }

    [Serializable]
    public struct ItemData
    {
        public string id;
        public int count;
        public int ammunition;
        public Vector2Int position;
        public bool rotated;
        public List<string> attachments;
    }

    [Serializable]
    public struct EntityData
    {
        public bool alive;
        public Vector3 position;
        public float yaw;
        public float health;
    }

    [Serializable]
    public sealed class SwarmData
    {
        public List<float> health = new();
        public List<Vector3> points = new();
    }

    [Serializable]
    public struct FuelData
    {
        public int index;
        public Vector3 position;
        public Quaternion rotation;
        public bool resting;
        public bool carried;
    }

    [Serializable]
    public struct PickupData
    {
        public string id;
        public int count;
        public Vector3 position;
        public Quaternion rotation;
        public bool resting;
    }

    [Serializable]
    public struct DroppedWeaponData
    {
        public string id;
        public int ammunition;
        public Vector3 position;
        public Quaternion rotation;
        public List<string> attachments;
    }
}
