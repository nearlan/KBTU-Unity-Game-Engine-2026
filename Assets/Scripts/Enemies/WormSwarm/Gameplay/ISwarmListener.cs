using RUSH.Enemies.WormSwarm.Runtime.Core;

namespace RUSH.Enemies.WormSwarm.Gameplay
{
    public interface ISwarmListener
    {
        void Bind(WormSimulation simulation, SwarmHealth health);
        void Unbind();
    }
}
