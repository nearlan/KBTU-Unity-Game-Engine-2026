using System.Collections.Generic;
using UnityEngine;

namespace RUSH.Enemies.Threats
{
    public delegate bool ThreatPointCheck(Vector3 candidate, out Vector3 position);

    public readonly struct ThreatKeepOut
    {
        public ThreatKeepOut(Vector3 position, float distance)
        {
            Position = position;
            Distance = Mathf.Max(0f, distance);
        }

        public Vector3 Position { get; }
        public float Distance { get; }

        public bool Blocks(Vector3 point)
        {
            float x = point.x - Position.x;
            float z = point.z - Position.z;
            return x * x + z * z < Distance * Distance;
        }
    }

    public sealed class ThreatPlacementRequest
    {
        public System.Random Random { get; set; }
        public IReadOnlyList<Vector3> Primary { get; set; }
        public IReadOnlyList<Vector3> Reserve { get; set; }
        public IReadOnlyList<ThreatKeepOut> KeepOuts { get; set; }
        public int Limit { get; set; }
        public float MinSpacing { get; set; }
        public int MaxAttempts { get; set; }
        public ThreatPointCheck Check { get; set; }
    }

    public sealed class ThreatPlacementResult
    {
        public static readonly ThreatPlacementResult Empty =
            new ThreatPlacementResult(System.Array.Empty<Vector3>(), string.Empty, 0);

        public ThreatPlacementResult(IReadOnlyList<Vector3> positions, string skipReason, int attempts)
        {
            Positions = positions;
            SkipReason = skipReason;
            Attempts = attempts;
        }

        public IReadOnlyList<Vector3> Positions { get; }
        public string SkipReason { get; }
        public int Attempts { get; }
        public bool HasShortage => SkipReason.Length > 0;
    }

    public static class ThreatPlacement
    {
        private const int ReserveAttemptShare = 4;

        public static ThreatPlacementResult Select(ThreatPlacementRequest request)
        {
            if (request == null)
                throw new System.ArgumentNullException(nameof(request));
            if (request.Limit <= 0)
                return ThreatPlacementResult.Empty;
            if (request.Random == null)
                throw new System.ArgumentException("Random is required.", nameof(request));
            if (request.Check == null)
                throw new System.ArgumentException("Check is required.", nameof(request));

            List<Vector3> primary = Shuffle(request.Primary, request.Random);
            List<Vector3> reserve = Shuffle(request.Reserve, request.Random);
            int maxAttempts = Mathf.Max(0, request.MaxAttempts);
            int heldForReserve = Mathf.Min(reserve.Count, maxAttempts / ReserveAttemptShare);

            var search = new Search(request);
            int nextPrimary = search.Run(primary, 0, maxAttempts - heldForReserve);
            search.Run(reserve, 0, maxAttempts);
            search.Run(primary, nextPrimary, maxAttempts);
            return search.ToResult(primary.Count + reserve.Count, maxAttempts);
        }

        private static List<Vector3> Shuffle(IReadOnlyList<Vector3> source, System.Random random)
        {
            var points = source == null ? new List<Vector3>() : new List<Vector3>(source);
            for (int i = points.Count - 1; i > 0; i--)
            {
                int other = random.Next(i + 1);
                (points[i], points[other]) = (points[other], points[i]);
            }

            return points;
        }

        private sealed class Search
        {
            private readonly ThreatPlacementRequest _request;
            private readonly List<Vector3> _positions = new List<Vector3>();
            private int _attempts;
            private int _tooClose;
            private int _rejected;

            public Search(ThreatPlacementRequest request)
            {
                _request = request;
            }

            public int Run(List<Vector3> candidates, int start, int attemptLimit)
            {
                for (int i = start; i < candidates.Count; i++)
                {
                    if (_positions.Count >= _request.Limit || _attempts >= attemptLimit)
                        return i;

                    TryPlace(candidates[i]);
                }

                return candidates.Count;
            }

            public ThreatPlacementResult ToResult(int candidateCount, int maxAttempts)
            {
                return new ThreatPlacementResult(
                    _positions.AsReadOnly(), DescribeShortage(candidateCount, maxAttempts), _attempts);
            }

            private void TryPlace(Vector3 candidate)
            {
                if (!HasClearance(candidate))
                {
                    _tooClose++;
                    return;
                }

                _attempts++;
                if (!_request.Check(candidate, out Vector3 position))
                {
                    _rejected++;
                    return;
                }

                if (!HasClearance(position))
                {
                    _tooClose++;
                    return;
                }

                _positions.Add(position);
            }

            private bool HasClearance(Vector3 point)
            {
                if (_request.KeepOuts != null)
                {
                    for (int i = 0; i < _request.KeepOuts.Count; i++)
                    {
                        if (_request.KeepOuts[i].Blocks(point))
                            return false;
                    }
                }

                for (int i = 0; i < _positions.Count; i++)
                {
                    if (new ThreatKeepOut(_positions[i], _request.MinSpacing).Blocks(point))
                        return false;
                }

                return true;
            }

            private string DescribeShortage(int candidateCount, int maxAttempts)
            {
                if (_positions.Count >= _request.Limit)
                    return string.Empty;

                string placed = $"placed {_positions.Count} of {_request.Limit}";
                if (candidateCount == 0)
                    return $"{placed}: no candidate points";

                string cause = _attempts >= maxAttempts ? "attempt limit reached" : "candidates exhausted";
                return $"{placed}: {cause} (candidates {candidateCount}, attempts {_attempts}/{maxAttempts}, " +
                       $"too close {_tooClose}, rejected {_rejected})";
            }
        }
    }
}
