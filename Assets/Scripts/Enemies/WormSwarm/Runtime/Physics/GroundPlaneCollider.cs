using RUSH.Enemies.WormSwarm.Runtime.Core;
using Unity.Collections;
using UnityEngine;

namespace RUSH.Enemies.WormSwarm.Runtime.Physics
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
            NativeArray<float> scale = simulation.PointScale;

            for (int i = 0; i < simulation.PointCount; i++)
            {
                if (scale[i] <= 0f)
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
