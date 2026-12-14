namespace RUSH.Enemies.WormSwarm.Runtime.Core
{
    public struct SwarmStats
    {
        public int ActiveWorms;
        public int ActivePoints;
        public int CollisionChecks;
        public int ResolvedCollisions;
        public int EnvironmentQueries;
        public int SdfPoints;
        public int UpdatedWorms;
        public int NearWorms;
        public int MidWorms;
        public int FarWorms;
        public int StepsLastFrame;
        public float SimulationMilliseconds;
        public float RenderingMilliseconds;
        public int MeshVertices;
        public int MeshTriangles;
    }
}
