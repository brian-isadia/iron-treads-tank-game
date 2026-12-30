using System.Collections.Generic;
using IronTreads.Core.Math;

namespace IronTreads.Runtime.Environment
{
    /// <summary>
    /// Zero-allocation scene registry of intact DestructibleCover instances so retreating AI tanks
    /// can locate unbroken obstacles without FindObjectsByType calls.
    /// </summary>
    public static class CoverRegistry
    {
        private static readonly List<DestructibleCover> ActiveCovers = new List<DestructibleCover>(64);
        private static readonly List<Float3> ReusablePositionBuffer = new List<Float3>(64);

        public static int ActiveCount => ActiveCovers.Count;

        public static void Register(DestructibleCover cover)
        {
            if (cover != null && !ActiveCovers.Contains(cover))
            {
                ActiveCovers.Add(cover);
            }
        }

        public static void Unregister(DestructibleCover cover)
        {
            if (cover != null)
            {
                ActiveCovers.Remove(cover);
            }
        }

        public static IReadOnlyList<Float3> GetIntactCoverCenters()
        {
            ReusablePositionBuffer.Clear();
            for (int i = ActiveCovers.Count - 1; i >= 0; i--)
            {
                DestructibleCover c = ActiveCovers[i];
                if (c == null || !c.IsAlive)
                {
                    ActiveCovers.RemoveAt(i);
                    continue;
                }
                ReusablePositionBuffer.Add(c.transform.position.ToFloat3());
            }
            return ReusablePositionBuffer;
        }
    }
}
