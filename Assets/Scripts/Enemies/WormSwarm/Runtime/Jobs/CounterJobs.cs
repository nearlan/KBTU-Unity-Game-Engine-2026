using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace RUSH.Enemies.WormSwarm.Runtime.Jobs
{
    public static class CounterSlot
    {
        public const int Checks = 0;
        public const int Pairs = 1;
        public const int Overflow = 2;
        public const int Resolved = 3;
        public const int Flagged = 4;
        public const int Clean = 5;
        public const int Count = 6;
    }

    [BurstCompile]
    public struct ResetCountersJob : IJob
    {
        public NativeArray<int> Resolved;
        public NativeArray<int> Totals;

        public void Execute()
        {
            for (int i = 0; i < Resolved.Length; i++)
                Resolved[i] = 0;

            for (int i = 0; i < Totals.Length; i++)
                Totals[i] = 0;
        }
    }

    [BurstCompile]
    public struct SumNeighborCountersJob : IJob
    {
        [ReadOnly] public NativeArray<int> Checks;
        [ReadOnly] public NativeArray<int> NeighborCounts;
        [ReadOnly] public NativeArray<int> Overflow;
        public NativeArray<int> Totals;
        public int Count;

        public void Execute()
        {
            int checks = 0;
            int pairs = 0;
            int overflow = 0;
            for (int i = 0; i < Count; i++)
            {
                checks += Checks[i];
                pairs += NeighborCounts[i];
                overflow += Overflow[i];
            }

            Totals[CounterSlot.Checks] += checks;
            Totals[CounterSlot.Pairs] = math.max(Totals[CounterSlot.Pairs], pairs / 2);
            Totals[CounterSlot.Overflow] += overflow;
        }
    }

    [BurstCompile]
    public struct SumResolvedJob : IJob
    {
        [ReadOnly] public NativeArray<int> Resolved;
        public NativeArray<int> Totals;

        public void Execute()
        {
            int total = 0;
            for (int i = 0; i < Resolved.Length; i++)
                total += Resolved[i];
            Totals[CounterSlot.Resolved] = total;
        }
    }

    [BurstCompile]
    public struct CollectFlaggedJob : IJob
    {
        public const byte Skipped = 2;

        [ReadOnly] public NativeArray<byte> Flags;
        [ReadOnly] public NativeArray<byte> Active;
        public NativeArray<int> Indices;
        public NativeArray<int> Totals;
        public int Count;

        public void Execute()
        {
            int flagged = 0;
            int clean = 0;
            for (int i = 0; i < Count; i++)
            {
                byte flag = Flags[i];
                if (Active[i] == 0 || flag == Skipped)
                    continue;

                if (flag != 0)
                    Indices[flagged++] = i;
                else
                    clean++;
            }

            Totals[CounterSlot.Flagged] = flagged;
            Totals[CounterSlot.Clean] += clean;
        }
    }
}
