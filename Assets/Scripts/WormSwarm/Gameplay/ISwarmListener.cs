namespace RUSH.WormSwarm
{
    public interface ISwarmListener
    {
        void Bind(WormSimulation simulation, SwarmHealth health);
        void Unbind();
    }
}
