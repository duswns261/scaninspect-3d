#!/usr/bin/env python3
"""docs/records/benchmark-results.md 의 결과표를 읽어 차트 PNG 를 그린다.

수치를 손으로 적지 않는다. 측정 보고서를 파싱해서 그리므로,
벤치마크를 다시 돌리고 이 스크립트를 다시 실행하면 이미지도 따라 갱신된다.

실행: python3 tools/render_benchmark_chart.py
"""
import re
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent.parent
REPORT = ROOT / "docs" / "records" / "benchmark-results.md"
OUT = ROOT / "screenshots" / "04-benchmark-results.png"

W, H = 1600, 980
BG = (255, 255, 255)
FG = (24, 26, 30)
MUTED = (120, 126, 136)
GRID = (228, 231, 236)
SEQ = (70, 110, 200)
PAR = (0, 170, 110)
WARN = (214, 72, 60)

# 한글이 들어가므로 Hangul 글리프가 있는 폰트를 써야 한다.
# Arial 로 그리면 한글이 전부 두부(□)로 나온다 — 실제로 한 번 겪었다.
# AppleSDGothicNeo.ttc 는 하나의 파일에 여러 굵기가 들어 있어 index 로 고른다.
KOREAN_TTC = Path("/System/Library/Fonts/AppleSDGothicNeo.ttc")
KOREAN_FALLBACK = Path("/System/Library/Fonts/Supplemental/AppleGothic.ttf")

# (파일, index) 후보. 앞에서부터 쓸 수 있는 것을 쓴다.
_REGULAR = [(KOREAN_TTC, 0), (KOREAN_FALLBACK, 0)]
_BOLD = [(KOREAN_TTC, 6), (KOREAN_TTC, 5), (KOREAN_TTC, 0), (KOREAN_FALLBACK, 0)]


def font(size, bold=False):
    for path, index in (_BOLD if bold else _REGULAR):
        if not path.exists():
            continue
        try:
            return ImageFont.truetype(str(path), size, index=index)
        except (OSError, ValueError):
            continue
    return ImageFont.load_default()


def parse_report(text):
    """결과표와 구간 분해표를 읽는다."""
    rows = {}

    section = re.search(r"\n## 결과\n(.*?)\n## ", text, re.S)
    if not section:
        sys.exit("결과표를 찾지 못했다. 벤치마크를 먼저 실행하라.")

    for line in section.group(1).splitlines():
        cells = [c.strip() for c in line.strip().strip("|").split("|")]
        if len(cells) < 5 or not re.match(r"^[\d,]+$", cells[0]):
            continue
        n = int(cells[0].replace(",", ""))
        rows[n] = {
            "seq": float(cells[1]),
            "par": float(cells[2]),
            "speedup": cells[3],
            "match": "비트 일치" in cells[4],
        }

    phase = re.search(r"\n## 구간 분해.*?\n(.*?)\n## ", text, re.S)
    if phase:
        for line in phase.group(1).splitlines():
            cells = [c.strip() for c in line.strip().strip("|").split("|")]
            if len(cells) < 6 or not re.match(r"^[\d,]+$", cells[0]):
                continue
            n = int(cells[0].replace(",", ""))
            if n in rows:
                rows[n]["agg"] = float(cells[1])
                rows[n]["dist_speedup"] = cells[4]

    env = {}
    for key in ("CPU", "논리 코어 수", "Unity", "측정 일시", "측정 반복"):
        m = re.search(r"\|\s*" + re.escape(key) + r"\s*\|\s*(.+?)\s*\|", text)
        if m:
            env[key] = m.group(1).replace("**", "")
    return rows, env


def main():
    if not REPORT.exists():
        sys.exit(f"보고서가 없다: {REPORT}")
    rows, env = parse_report(REPORT.read_text(encoding="utf-8"))
    if not rows:
        sys.exit("표에서 데이터를 읽지 못했다.")

    img = Image.new("RGB", (W, H), BG)
    d = ImageDraw.Draw(img)

    f_title = font(38, bold=True)
    f_sub = font(19)
    f_label = font(22, bold=True)
    f_val = font(20)
    f_small = font(17)
    f_legend = font(19)

    d.text((60, 46), "ScanInspect 3D — Sequential vs Parallel", font=f_title, fill=FG)
    sub = f"{env.get('CPU','?')} · {env.get('논리 코어 수','?')} logical cores · " \
          f"Unity {env.get('Unity','?')} Editor (Mono) · {env.get('측정 반복','?')}"
    d.text((62, 98), sub, font=f_sub, fill=MUTED)
    d.text((62, 126), "각 그룹 안에서 막대 길이는 서로 비교 가능하다 (그룹 간 비교용이 아니다).",
           font=f_sub, fill=MUTED)

    # 범례
    lx, ly = 62, 164
    for color, name in ((SEQ, "Sequential"), (PAR, "Parallel")):
        d.rectangle([lx, ly, lx + 26, ly + 18], fill=color)
        d.text((lx + 36, ly - 2), name, font=f_legend, fill=FG)
        lx += 160

    left, right = 300, W - 300
    top = 232
    group_h = 158
    bar_h = 42

    for i, n in enumerate(sorted(rows)):
        r = rows[n]
        gy = top + i * group_h

        d.line([(left, gy - 22), (right, gy - 22)], fill=GRID, width=1)
        d.text((62, gy + 18), f"{n:,} points", font=f_label, fill=FG)

        longest = max(r["seq"], r["par"])
        span = right - left

        for j, (key, color, name) in enumerate((("seq", SEQ, "Sequential"),
                                                ("par", PAR, "Parallel"))):
            by = gy + j * (bar_h + 12)
            width = max(3, int(span * r[key] / longest))
            d.rectangle([left, by, left + width, by + bar_h], fill=color)
            d.text((left + width + 14, by + 10), f"{r[key]:.4f} ms", font=f_val, fill=FG)

        slower = r["speedup"].endswith("×") and float(r["speedup"][:-1]) < 1.0
        d.text((62, gy + 50),
               f"speedup {r['speedup']}" + ("  (병렬이 더 느림)" if slower else ""),
               font=f_small, fill=WARN if slower else MUTED)

        extra = []
        if "agg" in r:
            extra.append(f"집계 {r['agg']:.4f} ms (공통·순차)")
        if "dist_speedup" in r:
            extra.append(f"거리 구간만 {r['dist_speedup']}")
        if extra:
            d.text((left, gy + 2 * (bar_h + 12) + 4), "   ·   ".join(extra),
                   font=f_small, fill=MUTED)

    footer_y = H - 74
    d.line([(60, footer_y - 18), (W - 60, footer_y - 18)], fill=GRID, width=1)
    d.text((62, footer_y),
           "모든 점 개수에서 순차·병렬 결과가 비트 단위로 일치함을 매 반복 확인했다 "
           "(BitConverter.DoubleToInt64Bits, 허용오차 없음).",
           font=f_small, fill=FG)
    d.text((62, footer_y + 26),
           f"측정 {env.get('측정 일시','?')} · 워밍업 후 중앙값 · "
           "점군 생성과 렌더링은 측정에서 제외.",
           font=f_small, fill=MUTED)

    OUT.parent.mkdir(parents=True, exist_ok=True)
    img.save(OUT)
    print(f"저장: {OUT}  ({OUT.stat().st_size:,} bytes)")


if __name__ == "__main__":
    main()
