using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;

namespace RUSH.Enemies.WormSwarm.Runtime.Jobs
{
    public static class BurstDiagnostics
    {
        public static bool JobsRunWithBurst()
        {
            NativeArray<int> flag = new(1, Allocator.TempJob);
            try
            {
                new ProbeJob { Flag = flag }.Schedule().Complete();
                return flag[0] == 0;
            }
            finally
            {
                flag.Dispose();
            }
        }

        [BurstCompile]
        private struct ProbeJob : IJob
        {
            public NativeArray<int> Flag;

            public void Execute()
            {
                MarkManaged(Flag);
            }

            [BurstDiscard]
            private static void MarkManaged(NativeArray<int> flag)
            {
                flag[0] = 1;
            }
        }
    }
}
