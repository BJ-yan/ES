using System;

namespace MingCounty.Core
{
    /// <summary>
    /// MingCounty.Core 程序集基线信息与纯 C# 确定性基础工具。
    /// 本程序集启用 noEngineReferences，严禁依赖 UnityEngine / UnityEditor。
    /// </summary>
    public static class CoreAssemblyInfo
    {
        public const string AssemblyName = "MingCounty.Core";
        public const string ArchitectureStage = "R1";
    }

    /// <summary>
    /// 轻量确定性伪随机数生成器（SplitMix64），供纯 C# 核心模拟层在脱离 Unity 引擎时实现可复现演进。
    /// </summary>
    public sealed class DeterministicRng
    {
        private ulong _state;

        public DeterministicRng(ulong seed)
        {
            _state = seed;
        }

        public ulong NextUInt64()
        {
            ulong z = (_state += 0x9E3779B97F4A7C15UL);
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        public int NextInt(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive)
            {
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), "maxExclusive must be greater than minInclusive.");
            }

            ulong range = (ulong)((long)maxExclusive - minInclusive);
            return (int)((long)(NextUInt64() % range) + minInclusive);
        }

        /// <summary>
        /// 返回 [0.0, 1.0) 区间内均匀分布的双精度浮点数。
        /// </summary>
        public double NextDouble()
        {
            return (NextUInt64() >> 11) * (1.0 / (1UL << 53));
        }
    }
}
