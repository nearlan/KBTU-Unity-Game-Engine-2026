using RUSH.Enemies.WormSwarm.Runtime.Core;

namespace RUSH.Enemies.WormSwarm.Runtime.Physics
{
    public interface IEnvironmentCollider
    {
        void Resolve(WormSimulation simulation, float deltaTime);
    }
}
