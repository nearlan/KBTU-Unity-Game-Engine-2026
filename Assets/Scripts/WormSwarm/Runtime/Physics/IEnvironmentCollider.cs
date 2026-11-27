namespace RUSH.WormSwarm
{
    public interface IEnvironmentCollider
    {
        void Resolve(WormSimulation simulation, float deltaTime);
    }
}
