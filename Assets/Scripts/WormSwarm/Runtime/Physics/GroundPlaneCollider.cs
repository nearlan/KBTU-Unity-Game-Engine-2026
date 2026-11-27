using Unity.Collections;
using UnityEngine;

namespace RUSH.WormSwarm
{
    public sealed class GroundPlaneCollider : IEnvironmentCollider
    {
        private readonly float height;

        public GroundPlaneCollider(float height)
        {
            this.height = height;
        }

        public void Resolve(WormSimulation simulation, float deltaTime)
        {
            NativeArray<Vector3> positions = simulation.Positions;
            NativeArray<float> radii = simulation.Radii;
            NativeArray<byte> active = simulation.PointActive;

            for (int i = 0; i < simulation.PointCount; i++)
            {
                if (active[i] == 0)
                    continue;

                float floor = height + radii[i];
                if (positions[i].y >= floor + EnvironmentCollisionSolver.ContactMargin)
                    continue;

                Vector3 position = positions[i];
                position.y = Mathf.Max(position.y, floor);
                positions[i] = position;
                simulation.MarkContact(i, Vector3.up);
            }
        }
    }
}
