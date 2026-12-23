using NUnit.Framework;
using UnityEngine;

namespace RUSH.Enemies.Threats.Tests
{
    public class ThreatPlacementTests
    {
        private static ThreatPlacementRequest Request(int seed) => new ThreatPlacementRequest
        {
            Random = new System.Random(seed),
            Primary = new[] { Vector3.zero, Vector3.right*10, Vector3.right*11, Vector3.right*20, Vector3.right*30 },
            KeepOuts = new[] { new ThreatKeepOut(Vector3.zero, 5) },
            Limit = 3, MinSpacing = 4, MaxAttempts = 10,
            Check = (Vector3 p, out Vector3 hit) => { hit = p; return true; }
        };

        [TestCase(428591), TestCase(77), TestCase(1838)]
        public void StableAndSpaced(int seed)
        {
            var points = ThreatPlacement.Select(Request(seed)).Positions;
            CollectionAssert.AreEqual(points, ThreatPlacement.Select(Request(seed)).Positions);
            Assert.AreEqual(3, points.Count);
            for (int i = 0; i < points.Count; ++i)
            {
                Assert.GreaterOrEqual(points[i].magnitude, 5);
                for (int j = 0; j < i; ++j)
                    Assert.GreaterOrEqual(Vector3.Distance(points[i], points[j]), 4);
            }
        }

        [Test]
        public void ReserveAndBudget()
        {
            ThreatPlacementRequest request = Request(77);
            request.MaxAttempts = 4;
            request.Reserve = new[] { Vector3.forward * 25 };
            request.Check = (Vector3 p, out Vector3 hit) => { hit = p; return p.z > 0; };
            ThreatPlacementResult result = ThreatPlacement.Select(request);
            CollectionAssert.AreEqual(request.Reserve, result.Positions);
            Assert.IsTrue(result.HasShortage);
            Assert.LessOrEqual(result.Attempts, 4);
            request.Limit = 0;
            Assert.IsEmpty(ThreatPlacement.Select(request).Positions);
            Assert.AreEqual(0, ThreatPlacement.Select(request).Attempts);
        }
    }
}
