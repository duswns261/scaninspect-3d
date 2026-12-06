using System.Collections;
using NUnit.Framework;
using ScanInspect3D.Core.Analysis;
using ScanInspect3D.Runtime.Controllers;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ScanInspect3D.Tests.PlayMode
{
    /// <summary>
    /// 설치 오차 → 정합 흐름을 씬에서 확인한다. 시연에서 보여줄 순서 그대로다.
    ///
    /// 1. 기본 상태 — 생성기가 심은 결함만 불합격
    /// 2. M (설치 오차 적용) — 멀쩡한 배관이 대량 불합격
    /// 3. A (정합 적용) — 원래 결함만 다시 남음
    /// </summary>
    public sealed class RegistrationFlowTests
    {
        private ScanSceneController _scene;
        private AnalysisController _analysis;

        [UnitySetUp]
        public IEnumerator LoadScene()
        {
            yield return SceneManager.LoadSceneAsync("InspectionScene", LoadSceneMode.Single);
            yield return null;

            _scene = Object.FindAnyObjectByType<ScanSceneController>();
            _analysis = Object.FindAnyObjectByType<AnalysisController>();

            _scene.SetPointCount(10000);
            yield return null;
        }

        [Test]
        public void DefaultState_HasNoMisalignmentAndNoRegistration()
        {
            // 기준 상태가 흔들리면 아래 비교가 전부 의미를 잃는다.
            Assert.That(_scene.IsMisaligned, Is.False, "설치 오차 기본값은 꺼짐이어야 한다.");
            Assert.That(_analysis.UseRegistration, Is.False, "정합 기본값은 꺼짐이어야 한다.");
        }

        [UnityTest]
        public IEnumerator Step1_Baseline_OnlySeededDefectsFail()
        {
            yield return Run(AnalysisMode.Sequential);

            Assert.That(_analysis.LastResult.FailCount, Is.EqualTo(1500),
                "정합 문제가 없을 때는 생성기가 심은 15%만 불합격이어야 한다.");
            Assert.That(_analysis.LastAlignment, Is.Null, "정합이 꺼져 있으면 추정값이 없어야 한다.");
        }

        [UnityTest]
        public IEnumerator Step2_Misalignment_CausesMassFailure()
        {
            yield return Run(AnalysisMode.Sequential);
            int baseline = _analysis.LastResult.FailCount;

            _scene.SetMisalignmentEnabled(true);
            yield return null;
            Assert.That(_scene.IsMisaligned, Is.True);
            Assert.That(_analysis.LastResult, Is.Null, "점군이 바뀌면 이전 결과는 무효다.");

            yield return Run(AnalysisMode.Sequential);

            Assert.That(_analysis.LastResult.FailCount, Is.GreaterThan(baseline * 3),
                $"설치 오차만으로 불합격이 폭증해야 한다 (기준 {baseline}, " +
                $"실제 {_analysis.LastResult.FailCount}).");
        }

        [UnityTest]
        public IEnumerator Step3_Registration_RestoresBaseline()
        {
            _scene.SetMisalignmentEnabled(true);
            yield return null;
            yield return Run(AnalysisMode.Sequential);
            int withoutRegistration = _analysis.LastResult.FailCount;

            _analysis.SetRegistrationEnabled(true);
            yield return Run(AnalysisMode.Sequential);

            int withRegistration = _analysis.LastResult.FailCount;

            Assert.That(_analysis.LastAlignment, Is.Not.Null, "정합 추정 결과가 기록되어야 한다.");
            Assert.That(_analysis.LastAlignment.EstimatedOffsetMagnitude,
                Is.EqualTo(_scene.Misalignment.TranslationMagnitude).Within(1.5),
                "추정한 밀림이 실제 설치 오차와 크게 다르다.");

            Assert.That(withRegistration, Is.LessThan(withoutRegistration / 2),
                $"정합 후 불합격이 크게 줄어야 한다 ({withoutRegistration} → {withRegistration}).");
            Assert.That(withRegistration, Is.EqualTo(1500).Within(500),
                $"정합 후에는 원래 결함 수준으로 돌아와야 한다 (실제 {withRegistration}).");
        }

        [UnityTest]
        public IEnumerator Registration_OnAlignedCloud_BarelyChangesResult()
        {
            // 이미 정렬된 점군에 정합을 걸어도 결과가 크게 달라지면 안 된다.
            yield return Run(AnalysisMode.Sequential);
            int plain = _analysis.LastResult.FailCount;

            _analysis.SetRegistrationEnabled(true);
            yield return Run(AnalysisMode.Sequential);

            Assert.That(_analysis.LastResult.FailCount, Is.EqualTo(plain).Within(300),
                "정렬된 점군에 정합을 적용했더니 결과가 크게 바뀌었다.");
        }

        [UnityTest]
        public IEnumerator ColorMode_SignedDeviation_UsesDivergingColors()
        {
            yield return Run(AnalysisMode.Sequential);

            _analysis.SetColorMode(DeviationColorMode.SignedDeviation);
            yield return null;

            var renderer = Object.FindAnyObjectByType<
                ScanInspect3D.Runtime.Rendering.PointCloudRenderer>();
            Color32[] colors = renderer.GetComponent<MeshFilter>().sharedMesh.colors32;

            Assert.That(colors.Length, Is.EqualTo(_analysis.LastResult.Count));

            // 부호 색상은 파랑 계열과 빨강 계열이 모두 나와야 한다.
            bool hasBlue = false, hasRed = false;
            foreach (Color32 c in colors)
            {
                if (c.b > c.r + 20) hasBlue = true;
                if (c.r > c.b + 20) hasRed = true;
            }

            Assert.That(hasBlue, Is.True, "설계면 안쪽(파랑) 점이 없다.");
            Assert.That(hasRed, Is.True, "설계면 바깥쪽(빨강) 점이 없다.");

            _analysis.SetColorMode(DeviationColorMode.Classification);
            yield return null;
        }

        private IEnumerator Run(AnalysisMode mode)
        {
            _analysis.Run(mode);
            float deadline = Time.realtimeSinceStartup + 120f;
            while (_analysis.IsRunning)
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("분석이 끝나지 않았다.");
                yield return null;
            }
            yield return null;
            Assert.That(_analysis.LastError, Is.Null.Or.Empty, "에러: " + _analysis.LastError);
        }
    }
}
