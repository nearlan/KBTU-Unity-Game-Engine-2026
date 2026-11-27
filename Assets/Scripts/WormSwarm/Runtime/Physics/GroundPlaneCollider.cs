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
            Vector3[] positions = simulation.Positions;
            float[] radii = simulation.Radii;
            byte[] active = simulation.PointActive;

            for (int i = 0; i < simulation.PointCount; i++)
            {
                if (active[i] == 0)
                    continue;

                float floor = height + radii[i];
                if (positions[i].y >= floor + EnvironmentCollisionSolver.ContactMargin)
                    continue;

                positions[i].y = Mathf.Max(positions[i].y, floor);
                simulation.MarkContact(i, Vector3.up);
            }
        }
    }
}
