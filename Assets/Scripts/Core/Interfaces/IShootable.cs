using RUSH.Core.Combat;
using UnityEngine;

namespace RUSH.Core.Interfaces
{
    public interface IShootable
    {
        bool Raycast(Ray ray, float maxDistance, out ShootableHit hit);

        void ApplyHit(in ShootableHit hit, DamageInfo damage);
    }

    public struct ShootableHit
    {
        public IShootable Target;
        public Vector3 Point;
        public Vector3 Normal;
        public float Distance;
        public int Element;
    }
}
