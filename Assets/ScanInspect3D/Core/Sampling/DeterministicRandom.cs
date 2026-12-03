namespace ScanInspect3D.Core.Sampling
{
    /// <summary>
    /// 결정적 의사난수 생성기 (xorshift128+ 계열).
    ///
    /// <b>왜 System.Random 을 쓰지 않는가</b>
    /// .NET 문서는 Random 의 내부 알고리즘이 버전에 따라 바뀔 수 있다고 명시한다.
    /// 실제로 .NET Core 이후 구현이 변경된 전례가 있다.
    /// 이 프로젝트의 전제는 "같은 Seed 면 항상 같은 점군"이고,
    /// 그 위에 순차/병렬 결과 비교와 회귀 테스트가 올라간다.
    /// 재현성의 기반을 런타임 구현에 맡길 수 없으므로 알고리즘을 직접 소유한다.
    ///
    /// 암호학적 안전성은 목표가 아니다. 합성 데이터 생성용이다.
    /// </summary>
    public sealed class DeterministicRandom
    {
        private ulong _s0;
        private ulong _s1;

        public int Seed { get; }

        public DeterministicRandom(int seed)
        {
            Seed = seed;

            // splitmix64 로 시드를 확산시킨다.
            // 시드를 그대로 상태에 넣으면 작은 시드값에서 초기 출력이 편향된다.
            ulong x = unchecked((ulong)seed + 0x9E3779B97F4A7C15UL);
            _s0 = SplitMix64(ref x);
            _s1 = SplitMix64(ref x);

            // 상태가 전부 0이면 xorshift 는 영원히 0만 낸다.
            if (_s0 == 0UL && _s1 == 0UL) _s1 = 0x9E3779B97F4A7C15UL;
        }

        private static ulong SplitMix64(ref ulong x)
        {
            unchecked
            {
                x += 0x9E3779B97F4A7C15UL;
                ulong z = x;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        private ulong NextULong()
        {
            unchecked
            {
                ulong s1 = _s0;
                ulong s0 = _s1;
                _s0 = s0;
                s1 ^= s1 << 23;
                _s1 = s1 ^ s0 ^ (s1 >> 18) ^ (s0 >> 5);
                return _s1 + s0;
            }
        }

        /// <summary>[0, 1) 구간의 double. 상위 53비트를 사용해 double 의 정밀도에 맞춘다.</summary>
        public double NextDouble()
        {
            // 2^-53 을 곱해 [0,1) 로 만든다. double 의 가수부가 53비트이므로 손실이 없다.
            return (NextULong() >> 11) * (1.0 / 9007199254740992.0);
        }

        /// <summary>[min, max) 구간의 double.</summary>
        public double NextDouble(double min, double max) => min + NextDouble() * (max - min);

        /// <summary>[-amplitude, +amplitude] 구간의 대칭 노이즈.</summary>
        public double NextSymmetric(double amplitude) => NextDouble(-amplitude, amplitude);
    }
}
