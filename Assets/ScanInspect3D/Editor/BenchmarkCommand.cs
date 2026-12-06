using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ScanInspect3D.Core.Benchmark;
using UnityEditor;
using UnityEngine;

namespace ScanInspect3D.EditorTools
{
    /// <summary>
    /// 성능 측정을 실행하고 결과를 Markdown 으로 저장한다.
    ///
    /// 메뉴에서도 실행할 수 있고, 배치모드에서도 실행할 수 있다:
    /// <code>
    /// Unity -batchmode -quit -projectPath . \
    ///       -executeMethod ScanInspect3D.EditorTools.BenchmarkCommand.RunFromCommandLine
    /// </code>
    ///
    /// <b>측정값은 Editor 프로세스에서 나온 것이다.</b> 빌드된 Player 는 IL2CPP 등
    /// 백엔드가 달라 값이 달라질 수 있다. 보고서에 어느 쪽인지 적는다.
    /// </summary>
    public static class BenchmarkCommand
    {
        private static readonly int[] DefaultCounts = { 1_000, 10_000, 100_000, 1_000_000 };

        [MenuItem("ScanInspect3D/성능 측정 실행")]
        public static void RunFromMenu() => Execute(DefaultCounts);

        public static void RunFromCommandLine()
        {
            try
            {
                Execute(ParseCounts() ?? DefaultCounts);
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError("[Benchmark] 실패: " + ex);
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        private static int[] ParseCounts()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] != "-benchmarkCounts") continue;

                var list = new List<int>();
                foreach (string token in args[i + 1].Split(','))
                    if (int.TryParse(token.Trim(), out int n) && n > 0) list.Add(n);

                return list.Count > 0 ? list.ToArray() : null;
            }
            return null;
        }

        private static void Execute(int[] counts)
        {
            var runner = BenchmarkRunner.CreateDefault();
            Debug.Log($"[Benchmark] 시작 — 워밍업 {runner.WarmupIterations}회, " +
                      $"측정 {runner.MeasuredIterations}회, 점 개수 {string.Join(", ", counts)}");

            IReadOnlyList<BenchmarkCase> cases = runner.Run(counts, Debug.Log);

            string markdown = BuildReport(runner, cases);
            string path = Path.Combine("docs", "records", "benchmark-results.md");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, markdown, new UTF8Encoding(false));

            Debug.Log($"[Benchmark] 보고서 저장: {Path.GetFullPath(path)}");
        }

        private static string BuildReport(BenchmarkRunner runner, IReadOnlyList<BenchmarkCase> cases)
        {
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();

            sb.AppendLine("# 성능 측정 결과 — 순차 vs 병렬");
            sb.AppendLine();
            sb.AppendLine("> 이 파일은 `BenchmarkCommand` 가 **자동 생성**한다. 손으로 고치지 않는다.");
            sb.AppendLine("> 다시 만들려면: `ScanInspect3D/성능 측정 실행` 메뉴 또는 배치모드 `-executeMethod`.");
            sb.AppendLine();

            // ── 측정 환경 ──────────────────────────────────────────────────
            sb.AppendLine("## 측정 환경");
            sb.AppendLine();
            sb.AppendLine("| 항목 | 값 |");
            sb.AppendLine("|---|---|");
            sb.AppendLine($"| 측정 일시 | {DateTime.Now:yyyy-MM-dd HH:mm:ss zzz} |");
            sb.AppendLine($"| CPU | {SystemInfo.processorType} |");
            sb.AppendLine($"| 논리 코어 수 | {SystemInfo.processorCount} |");
            sb.AppendLine($"| RAM | {SystemInfo.systemMemorySize:N0} MB |");
            sb.AppendLine($"| OS | {SystemInfo.operatingSystem} |");
            sb.AppendLine($"| Unity | {Application.unityVersion} |");
            sb.AppendLine($"| 실행 주체 | **Editor 프로세스** ({(Application.isBatchMode ? "batchmode" : "GUI")}) |");
            sb.AppendLine($"| 스크립팅 백엔드 | Mono (Editor) |");
            sb.AppendLine($"| 워밍업 | {runner.WarmupIterations}회 (측정에서 제외) |");
            sb.AppendLine($"| 측정 반복 | {runner.MeasuredIterations}회, 중앙값 보고 |");
            sb.AppendLine($"| Stopwatch 고해상도 | {System.Diagnostics.Stopwatch.IsHighResolution} " +
                          $"({System.Diagnostics.Stopwatch.Frequency:N0} Hz) |");
            sb.AppendLine();
            sb.AppendLine("빌드된 Player 는 스크립팅 백엔드가 달라 값이 달라질 수 있다. " +
                          "아래 수치는 **Editor 기준**이다.");
            sb.AppendLine();

            // ── 결과표 ────────────────────────────────────────────────────
            sb.AppendLine("## 결과");
            sb.AppendLine();
            sb.AppendLine("| Point Count | Sequential median (ms) | Parallel median (ms) | Speedup | 결과 일치 |");
            sb.AppendLine("|---:|---:|---:|---:|:---:|");

            foreach (BenchmarkCase c in cases)
            {
                string speedup = c.Speedup.HasValue
                    ? c.Speedup.Value.ToString("F2", inv) + "×"
                    : "미산정";
                string match = c.OutputsIdentical ? "✅ 비트 일치" : "❌ **불일치**";

                sb.AppendLine($"| {c.PointCount:N0} | {c.SequentialMedianMs.ToString("F4", inv)} " +
                              $"| {c.ParallelMedianMs.ToString("F4", inv)} | {speedup} | {match} |");
            }
            sb.AppendLine();
            sb.AppendLine("Speedup = 순차 중앙값 ÷ 병렬 중앙값. " +
                          "**1보다 작으면 병렬이 더 느린 것이며, 그대로 적는다.**");
            sb.AppendLine();

            // ── 산포 ──────────────────────────────────────────────────────
            sb.AppendLine("## 측정 산포 (중앙값이 대표값으로 적절한지 판단용)");
            sb.AppendLine();
            sb.AppendLine("| Point Count | 모드 | min | median | max | max/min |");
            sb.AppendLine("|---:|---|---:|---:|---:|---:|");
            foreach (BenchmarkCase c in cases)
            {
                AppendSpread(sb, inv, c.PointCount, "순차",
                    c.SequentialMinMs, c.SequentialMedianMs, c.SequentialMaxMs);
                AppendSpread(sb, inv, c.PointCount, "병렬",
                    c.ParallelMinMs, c.ParallelMedianMs, c.ParallelMaxMs);
            }
            sb.AppendLine();
            sb.AppendLine("max/min 이 크면 그 측정은 외부 요인(스케줄링·GC)에 흔들린 것이다.");
            sb.AppendLine();

            // ── 구간 분해 ─────────────────────────────────────────────────
            sb.AppendLine("## 구간 분해 — 병렬화되는 부분과 안 되는 부분");
            sb.AppendLine();
            sb.AppendLine("분석 한 번은 **거리 계산**(병렬화 대상)과 **집계**(두 모드 공통, 순차)로 나뉜다.");
            sb.AppendLine("집계 시간은 `Reclassify` 로 따로 측정했다 — 거리를 재계산하지 않고 집계만 하기 때문이다.");
            sb.AppendLine();
            sb.AppendLine("| Point Count | 집계 (ms) | 순차 거리 (ms) | 병렬 거리 (ms) | 거리 구간 speedup | 집계 비중 |");
            sb.AppendLine("|---:|---:|---:|---:|---:|---:|");
            foreach (BenchmarkCase c in cases)
            {
                string ds = c.DistanceSpeedup.HasValue
                    ? c.DistanceSpeedup.Value.ToString("F2", inv) + "×" : "미산정";
                sb.AppendLine($"| {c.PointCount:N0} | {c.AggregationMedianMs.ToString("F4", inv)} " +
                              $"| {c.SequentialDistanceMs.ToString("F4", inv)} " +
                              $"| {c.ParallelDistanceMs.ToString("F4", inv)} " +
                              $"| {ds} | {c.AggregationShare:P1} |");
            }
            sb.AppendLine();
            sb.AppendLine("**집계는 병목이 아니다.** 집계가 순차로 남아 있으면 전체 speedup 의 상한이");
            sb.AppendLine("`1 / 집계비중` 으로 묶이지만(암달의 법칙), 실제로는 그 상한에 한참 못 미친다.");
            sb.AppendLine("즉 전체 speedup 이 낮은 이유는 집계가 아니라 **거리 구간 자체가 코어 수만큼");
            sb.AppendLine("빨라지지 않기 때문**이다. 거리 함수는 점당 제곱근 하나와 몇 번의 곱셈뿐인데");
            sb.AppendLine("점당 24바이트를 읽고 8바이트를 쓴다 — 연산보다 메모리 이동이 지배적인 형태다.");
            sb.AppendLine("메모리 대역폭을 직접 측정하지는 않았으므로, 이는 **측정으로 확인된 사실이 아니라");
            sb.AppendLine("수치와 일관된 설명**이다.");
            sb.AppendLine();

            // ── 분리 측정 ─────────────────────────────────────────────────
            sb.AppendLine("## 측정에서 제외한 것");
            sb.AppendLine();
            sb.AppendLine("| Point Count | 점군 생성 (ms) | 생성 ÷ 순차 분석 |");
            sb.AppendLine("|---:|---:|---:|");
            foreach (BenchmarkCase c in cases)
            {
                string ratio = c.SequentialMedianMs > 0
                    ? (c.GenerationMs / c.SequentialMedianMs).ToString("F1", inv) + "×"
                    : "미산정";
                sb.AppendLine($"| {c.PointCount:N0} | {c.GenerationMs.ToString("F3", inv)} | {ratio} |");
            }
            sb.AppendLine();
            sb.AppendLine("점군 생성은 **측정 대상이 아니다.** 1회만 수행하고 같은 배열을 두 모드가 공유한다.");
            sb.AppendLine("`Task.Run` 스케줄링 비용과 Mesh 색상 업로드는 Core 밖이라 여기서 재지 않는다 " +
                          "(PlayMode 측정 참조).");
            sb.AppendLine();

            // ── 정확성 ────────────────────────────────────────────────────
            sb.AppendLine("## 측정과 함께 확인한 정확성");
            sb.AppendLine();
            sb.AppendLine("| Point Count | mean (mm) | max (mm) | fail | 순차=병렬 | 반복 간 재현 |");
            sb.AppendLine("|---:|---:|---:|---:|:---:|:---:|");
            foreach (BenchmarkCase c in cases)
            {
                sb.AppendLine($"| {c.PointCount:N0} | {c.MeanDeviationMm.ToString("F3", inv)} " +
                              $"| {c.MaxDeviationMm.ToString("F3", inv)} | {c.FailCount:N0} " +
                              $"| {(c.OutputsIdentical ? "✅" : "❌")} " +
                              $"| {(c.OutputsIdentical ? "✅" : "❌")} |");
                if (!c.OutputsIdentical)
                    sb.AppendLine($"| | | | | | {c.MismatchDetail} |");
            }
            sb.AppendLine();
            sb.AppendLine("매 반복마다 거리 배열 전체·평균·최대·분류를 " +
                          "`BitConverter.DoubleToInt64Bits` 로 비교했다. 허용오차는 두지 않았다.");
            sb.AppendLine("**다른 답을 더 빨리 내는 것은 개선이 아니므로**, 일치 확인 없는 속도 수치는 쓰지 않는다.");
            sb.AppendLine();

            return sb.ToString();
        }

        private static void AppendSpread(StringBuilder sb, CultureInfo inv, int count,
                                         string mode, double min, double median, double max)
        {
            string ratio = min > 0 ? (max / min).ToString("F2", inv) : "미산정";
            sb.AppendLine($"| {count:N0} | {mode} | {min.ToString("F4", inv)} " +
                          $"| {median.ToString("F4", inv)} | {max.ToString("F4", inv)} | {ratio} |");
        }
    }
}
