using System.Collections.Generic;
using RUSH.Core.Interfaces;
using UnityEngine;

namespace RUSH.Core.Combat
{
    public static class ShootableRegistry
    {
        private static readonly List<IShootable> Targets = new();

        public static void Register(IShootable target)
        {
            if (target != null && !Targets.Contains(target))
                Targets.Add(target);
        }

        public static void Unregister(IShootable target)
        {
            Targets.Remove(target);
        }

        public static bool Raycast(Ray ray, float maxDistance, out ShootableHit closest)
        {
            closest = default;
            bool found = false;
            float limit = maxDistance;

            for (int i = 0; i < Targets.Count; i++)
            {
                if (!Targets[i].Raycast(ray, limit, out ShootableHit hit) || hit.Distance > limit)
                    continue;

                closest = hit;
                closest.Target = Targets[i];
                limit = hit.Distance;
                found = true;
            }

            return found;
        }
    }
}
