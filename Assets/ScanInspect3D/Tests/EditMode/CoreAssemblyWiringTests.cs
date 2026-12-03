using System;
using System.Linq;
using NUnit.Framework;
using ScanInspect3D.Core;

namespace ScanInspect3D.Tests.EditMode
{
    /// <summary>
    /// STEP 01 검증용. 기능 테스트가 아니라 "구조가 의도대로 묶였는지"를 확인한다.
    /// 거리 계산 / 공차 / 병렬 동등성 테스트는 STEP 04 에서 추가한다.
    /// </summary>
    public sealed class CoreAssemblyWiringTests
    {
        [Test]
        public void TestAssembly_CanReference_CoreAssembly()
        {
            // Core 타입을 컴파일 시점에 쓸 수 있다는 것 자체가 asmdef 참조의 증거다.
            Assert.That(CoreAssemblyMarker.AssemblyName, Is.EqualTo("ScanInspect3D.Core"));
        }

        [Test]
        public void CoreAssembly_DoesNotReference_UnityEngine()
        {
            // asmdef 의 noEngineReferences 설정이 유지되는지 자동으로 감시한다.
            // 누군가 Core 에 UnityEngine 타입을 끌어오면 이 테스트가 깨진다.
            var core = typeof(CoreAssemblyMarker).Assembly;

            var engineRefs = core
                .GetReferencedAssemblies()
                .Select(a => a.Name)
                .Where(n =>
                    n.StartsWith("UnityEngine", StringComparison.Ordinal) ||
                    n.StartsWith("UnityEditor", StringComparison.Ordinal))
                .ToArray();

            Assert.That(engineRefs, Is.Empty,
                "Core 어셈블리가 Unity 엔진 어셈블리를 참조하고 있다: " + string.Join(", ", engineRefs));
        }
    }
}
