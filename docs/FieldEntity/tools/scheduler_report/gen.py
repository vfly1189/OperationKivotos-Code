# Scheduler_Prediction.html 생성 — python -B gen.py (이 폴더에서) → docs/FieldEntity/Scheduler_Prediction.html
#  맵 전체 약 2천 마리에서 판단 예산 스케줄러를 넣으면 어떻게 될지 — 측정 전 예측(실측 계수 + 시뮬레이션).
#  PDF: Chrome headless로 인쇄 (입출력 모두 Windows 절대경로)
import sys, os, io, re
sys.dont_write_bytecode = True
import numpy as np
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import sim

REPO = os.path.abspath(os.path.join(HERE, '..', '..', '..', '..')).replace(os.sep, '/')

# ---- 시뮬레이션 -----------------------------------------------------------------------------------
RP = sim.calibrate_rp()
RUNS = {
    'A_lod': dict(mode='lod', existence=True), 'A_s1': dict(mode='sched', budget_ms=1.0, existence=True),
    'B_nolod': dict(mode='nolod'), 'B_lod': dict(mode='lod'),
    'B_s05': dict(mode='sched', budget_ms=0.5), 'B_s1': dict(mode='sched', budget_ms=1.0), 'B_s2': dict(mode='sched', budget_ms=2.0),
}
S = {}
for k, kw in RUNS.items():
    fr, gd, gm = sim.run(rp=RP, **kw)
    S[k] = dict(fr=fr, bands=sim.band_stats(gd, gm), p50=sim.time_pct(fr[:, 3], 50), p99=sim.time_pct(fr[:, 3], 99),
                comp=fr[:, 4:].mean(0), present=fr[:, 1].mean(), pmax=fr[:, 1].max(), full=fr[:, 2].mean(),
                over=fr[fr[:, 3] > sim.FPS144, 3].sum() / fr[:, 3].sum() * 100)
N_TOTAL = len(sim.load_map()[1])
FULL_B = S['B_lod']['full']
RED_B = N_TOTAL - FULL_B
centers, slots, owner = sim.load_map()

INK, MUTED, FAINT, LINE = '#1a1c22', '#5b6270', '#8a91a0', '#e3e6ec'
OFF, ON, GREEN, VIOLET, GREY = '#e8590c', '#3b5bdb', '#2b8a3e', '#7048e8', '#c9ced8'
plt.rcParams.update({
    'font.family': 'Malgun Gothic', 'svg.fonttype': 'none', 'font.size': 8.5,
    'axes.edgecolor': LINE, 'axes.labelcolor': MUTED, 'xtick.color': MUTED, 'ytick.color': MUTED,
    'axes.spines.top': False, 'axes.spines.right': False, 'axes.grid': True, 'grid.color': '#eef0f4', 'grid.linewidth': 0.8,
    'axes.axisbelow': True, 'xtick.major.size': 0, 'ytick.major.size': 0, 'axes.titlesize': 9, 'axes.titleweight': 'bold',
    'axes.titlecolor': INK, 'axes.titlelocation': 'left', 'legend.frameon': False, 'legend.fontsize': 8, 'axes.unicode_minus': False,
})


def svg(fig):
    b = io.StringIO()
    fig.savefig(b, format='svg', bbox_inches='tight', pad_inches=0.04)
    plt.close(fig)
    s = b.getvalue(); s = s[s.index('<svg'):]
    return re.sub(r'<svg([^>]*?) width="[^"]*" height="[^"]*"', r'<svg\1 width="100%"', s, count=1)


# ---- 그림 1: 맵 위의 2천 마리 + 경로 + 한 순간의 세 무리
def fig_map():
    fr = S['A_lod']['fr']
    pts = sim.path_points(0.5)
    p = np.array((-5.0, 21.0))          # 예시 순간: 통로 가운데
    d = np.hypot(*(slots - p).T)
    fig, ax = plt.subplots(figsize=(7.2, 3.6))
    ax.set_aspect('equal'); ax.grid(False)
    far = d >= RP
    ax.scatter(slots[far, 0], slots[far, 1], s=2.2, color=GREY, lw=0, label=f'나머지 (예산 줄에 선다)')
    ax.scatter(slots[~far, 0], slots[~far, 1], s=3.5, color=OFF, lw=0, label=f'원래대로 ({RP:.0f}m 안 · 화면 · 교전)')
    ax.plot(pts[:, 0], pts[:, 1], color=ON, lw=1.1, alpha=.55, label='플레이어 경로 (팔 순회 655m)')
    for r, ls, c in ((RP, '-', OFF), (sim.OFF_R, '--', MUTED)):
        ax.add_patch(plt.Circle(p, r, fill=False, ls=ls, lw=1, color=c))
    ax.scatter([p[0]], [p[1]], s=40, color=ON, zorder=5, edgecolor='white', lw=1.2)
    ax.text(p[0] + sim.OFF_R * .72, p[1] + sim.OFF_R * .74, '존재 판정 25m', fontsize=7.4, color=MUTED)
    ax.set_xlabel('x (m)'); ax.set_ylabel('z (m)')
    ax.legend(loc='upper left', bbox_to_anchor=(1.0, 1.0), fontsize=7.6, markerscale=3)
    return svg(fig)


# ---- 그림 2: 장면 A(존재 판정 켬) — 존재 수 · 프레임 시간
def fig_a():
    fr = S['A_lod']['fr']
    fig, axs = plt.subplots(1, 2, figsize=(7.2, 2.2))
    ax = axs[0]
    ax.fill_between(fr[:, 0], fr[:, 1], color=GREY, lw=0, label='존재 (살아 있는 몬스터)')
    ax.fill_between(fr[:, 0], fr[:, 2], color=OFF, lw=0, alpha=.85, label='그중 원래대로')
    ax.set_title('맵 2,178마리 중 실제로 있는 몬스터'); ax.set_xlabel('시간 (초)'); ax.set_ylabel('마리')
    ax.legend(loc='upper right', fontsize=7.4)
    ax = axs[1]
    ax.plot(fr[:, 0], fr[:, 3], color=ON, lw=.8)
    ax.axhline(sim.FPS144, color=OFF, lw=1, ls='--'); ax.text(fr[0, 0] + 1, sim.FPS144 + .3, '144fps 6.94ms', ha='left', fontsize=7.2, color=OFF)
    ax.set_ylim(0, 10); ax.set_title('프레임 시간 (지금 LOD)'); ax.set_xlabel('시간 (초)'); ax.set_ylabel('ms')
    fig.tight_layout(w_pad=2)
    return svg(fig)


# ---- 그림 3: 장면 B(전부 켬) — 프레임 시간 성분 쌓기
VAR = [('B_nolod', 'LOD 없음'), ('B_lod', '지금 LOD\n(8프레임에 한 번)'), ('B_s05', '스케줄러\n0.5ms'), ('B_s1', '스케줄러\n1ms'), ('B_s2', '스케줄러\n2ms')]


def fig_stack():
    fig, ax = plt.subplots(figsize=(7.2, 2.7))
    x = np.arange(len(VAR)); names = ['고정 비용', f'원래대로 몬스터 (평균 {FULL_B:.0f}마리)', f'나머지 몬스터의 바닥 비용 ({RED_B:.0f}마리)', '나머지 몬스터의 판단']
    cols = ['#dee2e6', OFF, '#868e96', VIOLET]
    for i, (k, _) in enumerate(VAR):
        c = S[k]['comp']; bottom = 0
        for j in range(4):
            ax.bar(x[i], c[j], 0.58, bottom=bottom, color=cols[j], label=names[j] if i == 0 else None)
            if c[j] > 0.55:
                ax.text(x[i], bottom + c[j] / 2, f'{c[j]:.1f}', ha='center', va='center', fontsize=7.2,
                        color='white' if j in (1, 2, 3) else INK)
            bottom += c[j]
        ax.text(x[i], bottom + .4, f'{bottom:.1f}ms', ha='center', fontsize=8, fontweight='bold', color=INK)
    for y, lab in ((sim.FPS144, '144fps 6.94ms'), (sim.FPS60, '60fps 16.7ms')):
        ax.axhline(y, color=OFF if y < 10 else MUTED, lw=1, ls='--')
        ax.text(.5, y + .35, lab.split(' ')[1], ha='center', fontsize=7.2, color=OFF if y < 10 else MUTED)
    ax.set_xticks(x); ax.set_xticklabels([v for _, v in VAR], fontsize=7.8)
    ax.set_ylim(0, 25.5); ax.set_ylabel('평균 프레임 ms'); ax.grid(axis='x', visible=False)
    ax.legend(loc='upper left', bbox_to_anchor=(1.0, 1.0), fontsize=7.4)
    return svg(fig)


# ---- 그림 4: 장면 B — 거리별 판단 간격
def fig_gap():
    fig, ax = plt.subplots(figsize=(7.2, 2.5))
    keys = [('B_lod', '지금 LOD', MUTED), ('B_s05', '스케줄러 0.5ms', '#b197fc'), ('B_s1', '스케줄러 1ms', VIOLET), ('B_s2', '스케줄러 2ms', '#4c2a9e')]
    x = np.arange(len(sim.BANDS)); w = 0.2
    for i, (k, lab, c) in enumerate(keys):
        med = [b[0] for b in S[k]['bands']]; p95 = [b[1] for b in S[k]['bands']]
        xs = x + (i - 1.5) * w
        ax.bar(xs, med, w * .92, color=c, label=lab)
        ax.errorbar(xs, med, yerr=[np.zeros(len(med)), np.array(p95) - np.array(med)], fmt='none', ecolor=INK, elinewidth=.7, capsize=1.6)
        for xx, m in zip(xs, med): ax.text(xx, m / 2, f'{m:.0f}', ha='center', va='center', fontsize=6.4, color='white', rotation=90)
    ax.set_xticks(x); ax.set_xticklabels([f'{n}' for n in sim.BAND_NAMES])
    ax.set_ylabel('판단 사이 간격 (ms)'); ax.grid(axis='x', visible=False)
    ax.legend(loc='upper left', fontsize=7.4, ncol=4)
    ax.set_ylim(0, 470)
    return svg(fig)


# ---- 그림 5: 존재 수 N → 프레임 시간 (선형 외삽)
NS = np.arange(100, 6001, 50)


def fig_curve():
    cv = sim.curve(FULL_B, NS)
    fig, ax = plt.subplots(figsize=(7.2, 2.5))
    ax.plot(NS, cv['nolod'], color=OFF, lw=1.6, label='LOD 없음')
    ax.plot(NS, cv['lod'], color=MUTED, lw=1.6, label='지금 LOD')
    ax.plot(NS, cv['sched1'], color=VIOLET, lw=1.8, label='스케줄러 1ms')
    ax.plot(NS, cv['floor'], color='#868e96', lw=1, ls=':', label='그중 바닥 비용만')
    for y, lab in ((sim.FPS144, '6.94ms'), (sim.FPS60, '16.7ms')):
        ax.axhline(y, color=OFF if y < 10 else MUTED, lw=.9, ls='--'); ax.text(6000, y + .4, lab, ha='right', fontsize=7.2, color=OFF if y < 10 else MUTED)
    ax.axvline(N_TOTAL, color=INK, lw=.6, alpha=.4); ax.text(N_TOTAL + 40, 27, f'{N_TOTAL:,}마리', fontsize=7.2, color=INK)
    ax.set_xlim(0, 6000); ax.set_ylim(0, 30); ax.set_xlabel('동시에 있는 몬스터 (마리)'); ax.set_ylabel('프레임 ms')
    ax.legend(loc='upper left', fontsize=7.4)
    return svg(fig)


def cross(key, y):
    cv = sim.curve(FULL_B, np.arange(100, 20001, 10))
    i = np.argmax(cv[key] > y); return int(np.arange(100, 20001, 10)[i]) if cv[key].max() > y else None


map_svg, a_svg, stack_svg, gap_svg, curve_svg = fig_map(), fig_a(), fig_stack(), fig_gap(), fig_curve()
cv5k = sim.curve(FULL_B, np.array([5000]))

style = open(REPO + '/docs/FieldEntity/Shadow_Result.html', encoding='utf-8').read()
style = style[style.index('<style>'):style.index('</style>') + 8]
style = style.replace('</style>', '''  body{ font-size:10.2pt; line-height:1.58; }
  .fig svg{ margin:2px 0; }
  .big{ display:grid; grid-template-columns:repeat(4,1fr); gap:8px; margin:10px 0 6px; }
  .big div{ border:1px solid var(--line); border-radius:12px; padding:9px 11px; }
  .big .q{ font-size:8.3pt; color:var(--muted); display:block; min-height:2.6em; }
  .big .v{ font-size:13.5pt; font-weight:800; display:block; margin-top:2px; letter-spacing:-.02em; }
  .big .v .b{ color:#e8590c; } .big .v .a{ color:#7048e8; } .big .v .ar{ color:var(--faint); font-weight:400; }
  .big .n{ font-size:8pt; color:var(--green-ink); font-weight:800; }
  .word{ display:grid; grid-template-columns:repeat(3,1fr); gap:8px; margin:6px 0; }
  .word div{ background:var(--shade); border-radius:10px; padding:7px 10px; font-size:8.8pt; line-height:1.45; }
  .word b{ display:block; font-size:9.2pt; margin-bottom:1px; }
  table td, table th{ font-size:8.9pt; } td.r{ text-align:right; white-space:nowrap; }
  ol.steps{ margin:4px 0 6px; padding-left:20px; } ol.steps li{ margin:3px 0; }
</style>''')

A, B = S['A_lod'], S['B_lod']
bl, b1 = S['B_lod']['bands'], S['B_s1']['bands']
x_lod = cross('lod', sim.FPS144); x_s1 = cross('sched1', sim.FPS144); x_lod60 = cross('lod', sim.FPS60); x_s160 = cross('sched1', sim.FPS60)
floor_ms = S['B_s1']['comp'][2]

gap_rows = ''.join(
    f'<tr><td><strong>{n}</strong></td>' + ''.join(f'<td class="r">{S[k]["bands"][i][0]:.0f} <span style="color:var(--faint)">/ {S[k]["bands"][i][1]:.0f}</span></td>' for k in ('B_lod', 'B_s05', 'B_s1', 'B_s2')) + '</tr>'
    for i, n in enumerate(sim.BAND_NAMES))

html = f'''<!doctype html><html lang="ko"><head><meta charset="utf-8"><title>판단 예산 예측</title>{style}</head><body>

<div class="kicker">FieldEntity · 판단 예산 스케줄러 · 예측 · 2026-11-15</div>
<h1>맵에 몬스터가 2천 마리라면</h1>
<p class="lead">원본 맵 스폰 자리 363개를 6배로 늘려 <strong>{N_TOTAL:,}마리</strong>를 깔았다고 가정하고, 지금 구조(존재 판정 ⑤ + 갱신 LOD)와
<strong>판단 예산 스케줄러</strong>를 넣은 구조를 미리 계산했다. 숫자는 10-13 개발 빌드에서 잰 한 마리 비용을 그대로 쓰고,
플레이어는 하네스의 맵 한 바퀴 경로(655m)를 5m/s로 걷는다. <strong>아직 구현 · 측정 전</strong>이다.</p>

<div class="big">
  <div><span class="q">존재 판정을 켜면 {N_TOTAL:,}마리 중 실제로 있는 몬스터</span><span class="v"><span class="a">평균 {A["present"]:.0f}마리</span></span><span class="n">최대 {A["pmax"]:.0f} · 보통 프레임 {A["p50"]:.1f}ms</span></div>
  <div><span class="q">존재 판정을 끄고 전부 돌리면 (지금 LOD)</span><span class="v"><span class="b">{B["p50"]:.1f}ms</span></span><span class="n">144fps 예산 6.94ms 초과 · 60fps는 안</span></div>
  <div><span class="q">그중 화면 밖 몬스터의 바닥 비용</span><span class="v"><span class="b">{floor_ms:.1f}ms</span></span><span class="n">판단을 아무리 줄여도 남는 몫</span></div>
  <div><span class="q">같은 판단 비용(1ms)에서 25m 안 몬스터의 판단 간격</span><span class="v"><span class="b">{bl[0][0]:.0f}</span><span class="ar"> → </span><span class="a">{b1[0][0]:.0f}ms</span></span><span class="n">가까운 몬스터가 약 {bl[0][0] / b1[0][0]:.1f}배 자주 생각</span></div>
</div>

<div class="callout c-violet"><span class="lbl">한 줄로</span>
2천 마리를 실제로 버티는 건 <strong>존재 판정</strong>이다 — 평균 {A["present"]:.0f}마리만 남겨 예산 안에 들어온다. 존재 판정 없이 2천 마리를 전부 돌리면,
스케줄러는 판단 비용을 <strong>1ms로 묶고 가까운 몬스터에게 몰아주지만</strong> 프레임은 지금 LOD와 비슷하다({S["B_s1"]["p50"]:.1f} vs {B["p50"]:.1f}ms).
그때 프레임을 잡아먹는 건 판단이 아니라 <strong>화면 밖 몬스터가 가만히 있어도 내는 바닥 비용 {floor_ms:.1f}ms</strong>다.</div>

<div class="fig"><div class="figt">가정한 맵 — {N_TOTAL:,}마리와 플레이어 경로 (위에서 본 그림)</div>
{map_svg}
<div class="figcap">점 하나 = 몬스터 한 마리의 집(스폰 자리). 스폰 자리마다 6마리(원래 1 + 해바라기 나선 복제 5, 하네스 밀도 배율과 같은 배치).
파란 점 = 예시 순간의 플레이어. 주황 = 원래대로 도는 몬스터({RP:.1f}m 안, 아래 '가정' 참고), 회색 = 나머지.</div></div>

<h2>읽기 전에 — 용어 세 개</h2>
<div class="word">
  <div><b>원래대로 몬스터</b>화면 안이거나 교전 중이라 매 프레임 판단 · 애니메이션 · HP바를 다 도는 몬스터. 스케줄러도 이들은 줄 세우지 않고 늘 돌린다.</div>
  <div><b>바닥 비용</b>화면 밖에서 판단도 애니메이션도 HP바도 끈 몬스터가 그래도 내는 비용. 실측 {sim.RED_US}μs에서 판단 몫을 뺀 약 {sim.FLOOR_US:.1f}μs.</div>
  <div><b>판단 간격</b>한 몬스터가 행동 트리를 한 번 돌고 다음에 돌 때까지 걸린 시간. 길수록 반응이 늦다.</div>
</div>

<h2 class="pb">1. 존재 판정을 켜면 — 2천 마리여도 평균 {A["present"]:.0f}마리</h2>
<div class="fig"><div class="figt">장면 A — 지금 구조 그대로 (존재 판정 ⑤ + 갱신 LOD)</div>
{a_svg}
<div class="figcap">왼쪽: 플레이어 25m 둘레의 스포너만 켜지므로 맵 전체 {N_TOTAL:,}마리 중 평균 {A["present"]:.0f}마리만 있다. 몬스터가 가장 몰린 곳을 지날 때 최대 {A["pmax"]:.0f}마리.
오른쪽: 보통 프레임 {A["p50"]:.1f}ms, 느린 프레임(p99) {A["p99"]:.1f}ms — 최대로 몰린 순간만 6.94ms 근처까지 간다.</div></div>
<p>이 장면에서는 스케줄러가 할 일이 거의 없다. 화면 밖 몬스터가 평균 {A["present"] - A["full"]:.0f}마리뿐이라 1ms 예산이면 <strong>전부 매 프레임</strong> 돈다
(판단 간격 {S["A_s1"]["bands"][0][0]:.0f}ms, 지금 LOD는 {A["bands"][0][0]:.0f}ms). 대신 판단을 더 자주 하는 만큼 프레임이 약 {S["A_s1"]["p50"] - A["p50"]:.1f}ms 늘어난다 —
<strong>몬스터가 적을 때는 남는 예산으로 품질을 산다.</strong></p>

<h2>2. 존재 판정을 끄고 2천 마리를 전부 돌리면</h2>
<p>스케줄러가 의미 있는 건 존재하는 몬스터가 아주 많을 때다. 그래서 일부러 존재 판정을 끄고(전부 켜기) {N_TOTAL:,}마리를 동시에 둔 극한 상황을 계산했다.</p>
<div class="fig"><div class="figt">장면 B — 무엇이 프레임을 잡아먹나 (평균 프레임 ms를 성분별로 쌓음)</div>
{stack_svg}
<div class="figcap">LOD가 없으면 {S["B_nolod"]["p50"]:.0f}ms(약 {1000 / S["B_nolod"]["p50"]:.0f}fps). 지금 LOD로 {B["p50"]:.1f}ms. 스케줄러는 보라색(나머지 몬스터의 판단)만 예산값으로 바꾼다 —
1ms 예산은 지금 LOD의 판단 비용({B["comp"][3]:.2f}ms)과 거의 같아서 총합도 거의 같다. 어떤 방식이든 <strong>회색 바닥 {floor_ms:.1f}ms</strong>가 가장 크다.</div></div>

<div class="fig"><div class="figt">장면 B — 같은 비용, 다른 배분: 거리별 판단 간격 (막대 = 가운데 값, 선 = 느린 5%)</div>
{gap_svg}
<div class="figcap">지금 LOD는 거리와 상관없이 모두 8프레임에 한 번(이 장면은 프레임이 약 11ms라 약 {bl[1][0]:.0f}ms). 스케줄러 1ms는 같은 비용으로
25m 안을 {b1[0][0]:.0f}ms, 100m 밖을 {b1[3][0]:.0f}ms마다 돌린다. 가까운 몬스터에게 판단을 몰아주고 먼 몬스터는 더 기다린다.
우선순위 = 기다린 시간 × ({RP:.0f}m ÷ 거리) — 먼 몬스터도 기다린 만큼 순서가 올라와 영영 멈추지는 않는다.</div></div>

<table><thead><tr><th style="width:20%">거리</th><th>지금 LOD</th><th>스케줄러 0.5ms</th><th>스케줄러 1ms</th><th>스케줄러 2ms</th></tr></thead><tbody>
{gap_rows}
<tr><td><strong>프레임 (p50)</strong></td><td class="r">{S["B_lod"]["p50"]:.1f}ms</td><td class="r">{S["B_s05"]["p50"]:.1f}ms</td><td class="r">{S["B_s1"]["p50"]:.1f}ms</td><td class="r">{S["B_s2"]["p50"]:.1f}ms</td></tr>
</tbody></table>
<p class="s" style="color:var(--muted);font-size:8.3pt">칸 = 판단 간격 가운데 값 / 느린 5% (ms). '25m 안'은 원래대로 반경 {RP:.1f}m 밖 ~ 25m의 줄임 몬스터.
원래대로 몬스터는 모든 방식에서 매 프레임 판단한다(표에 없음).</p>

<h2>3. 몬스터가 더 늘면 — 스케줄러의 진짜 몫</h2>
<div class="fig"><div class="figt">동시에 있는 몬스터 수 → 프레임 시간 (원래대로 몬스터 {FULL_B:.0f}마리 고정, 실측 계수로 직선 외삽)</div>
{curve_svg}
<div class="figcap">2천 마리 아래에서는 스케줄러가 조금 더 비싸다 — 남는 예산을 다 써서 더 자주 생각하기 때문이다(그래서 144fps를 넘는 마릿수는 오히려 {x_s1} &lt; {x_lod}). 2천 마리 부근에서 두 선이 겹치고, 그 뒤로는 지금 LOD의 판단 비용이 마릿수에 비례해 계속 늘고(5,000마리에서 약 {(5000 - FULL_B) * sim.BT_US / 8 / 1000:.1f}ms),
스케줄러는 1ms에서 멈춘다. 하지만 두 선 모두 점선(바닥 비용)을 따라 올라간다 — 기울기를 정하는 건 바닥이다.</div></div>

<table><thead><tr><th style="width:34%">144fps(6.94ms) · 60fps(16.7ms)를 넘는 마릿수</th><th>LOD 없음</th><th>지금 LOD</th><th>스케줄러 1ms</th></tr></thead><tbody>
<tr><td>144fps</td><td class="r">{cross("nolod", sim.FPS144)}</td><td class="r">{x_lod}</td><td class="r">{x_s1}</td></tr>
<tr><td>60fps</td><td class="r">{cross("nolod", sim.FPS60)}</td><td class="r">{x_lod60}</td><td class="r">{x_s160}</td></tr>
</tbody></table>

<div class="callout c-amber"><span class="lbl">예측이 말하는 것 — 세 가지</span>
<ol class="steps">
<li><strong>2천 마리를 버티게 하는 건 존재 판정이다.</strong> 맵에 {N_TOTAL:,}마리가 있어도 평균 {A["present"]:.0f}마리만 존재해 지금 구조로 예산 안이다. 이건 이미 만든 것의 힘을 보여 주는 숫자다.</li>
<li><strong>스케줄러는 '아끼는 장치'가 아니라 '묶고 나누는 장치'다.</strong> 2천 마리에서 총 비용은 지금 LOD와 비슷하다. 달라지는 건
판단 비용이 마릿수와 상관없이 예산값으로 고정된다는 것, 그리고 같은 비용을 가까운 몬스터에게 몰아준다는 것(25m 안 {bl[0][0]:.0f} → {b1[0][0]:.0f}ms).
몬스터가 적을 때는 반대로 남는 예산을 써서 모두 매 프레임 생각하게 한다.</li>
<li><strong>천 단위의 진짜 벽은 바닥 비용이다.</strong> 화면 밖에서 아무것도 안 하는 몬스터 한 마리가 약 {sim.FLOOR_US:.1f}μs, 2천 마리면 {floor_ms:.1f}ms —
144fps 예산 하나를 혼자 넘는다. 스케줄러로는 못 줄이고, 몬스터를 재우거나(NavMeshAgent · 스크립트 Update · 콜라이더까지 끔) 가벼운 대역으로 바꿔야 줄어든다.</li>
</ol></div>

<h2>그래서 측정한다면</h2>
<ol class="steps">
<li><strong>바닥 비용 쪼개기 먼저</strong> — 지금 아는 건 "{sim.RED_US}μs가 남는다"뿐이고 무엇이 내는지는 안 재 봤다. 전부 켜기 · 밀도 ×6에서 NavMeshAgent · 몬스터 스크립트 Update · 렌더러 · 콜라이더를 하나씩 끄는 끄기 실험(CostOff와 같은 방식)으로 내역을 본다. 이 결과가 "재우기" 층을 만들지 말지를 정한다.</li>
<li><strong>스케줄러 구현 · 측정</strong> — 지금 LOD의 "8프레임에 한 번"을 예산 줄로 교체. 판정: ① 판단 시간이 예산선에서 평평한가 ② 거리별 판단 간격이 이 문서 예측과 맞는가 ③ 화면 안에서 늦게 반응한 경우 0.</li>
<li><strong>이 문서와 대조</strong> — 예측을 먼저 박제하고 실측과 비교하는 기존 방식 그대로(Predictions → Shadow_Result처럼).</li>
</ol>

<h2>가정 — 무엇을 어디서 가져왔나</h2>
<table><tbody>
<tr><td style="width:24%"><strong>한 마리 비용</strong></td><td>LOD_Result(×8 개발 빌드): 고정 {sim.FIXED_US / 1000:.2f}ms · 원래대로 {sim.FULL_US}μs(LOD 끔 {sim.FULL_NOLOD_US}) · 화면 밖 대기 몹 LOD 끔 {sim.IDLE_NOLOD_US} / 켬 {sim.RED_US}μs.
판단 1회 {sim.BT_US}μs는 CostOff_Result ×4의 행동 트리 끄기 절감(11.81 − 7.67)을 대기 몹에도 같다고 둔 값 — 대기 몹 판단은 더 쌀 수 있어, 그러면 같은 예산에 더 많이 돈다.</td></tr>
<tr><td><strong>원래대로 반경 {RP:.1f}m</strong></td><td>시뮬레이션에선 몬스터가 집에 서 있다. 실제로는 교전 몹이 플레이어를 따라와 더 많다 → 존재 판정 · ×8에서 원래대로 비율이 실측 74%(생존 216 중 줄임 56)가 되도록 반경을 맞췄다.</td></tr>
<tr><td><strong>선형 외삽</strong></td><td>한 마리 비용은 밀도 따라 오른다(LOD 끔 ×1 10.2 → ×8 13.6μs). 그래서 2천 마리 전부 켜기의 실제 값은 이 예측보다 클 가능성이 높다. 특히 원래대로 몬스터가 한곳에 몰리면 회피 비용이 비선형으로 는다.</td></tr>
<tr><td><strong>스케줄러</strong></td><td>예산 ÷ 판단 1회 비용 = 한 프레임에 돌릴 줄임 몬스터 수(1ms → {int(1000 / sim.BT_US)}마리). 우선순위 계산 · 고르기 마리당 {sim.SELECT_US}μs(가정). 원래대로 몬스터의 판단은 예산 밖.</td></tr>
<tr><td><strong>뺀 것</strong></td><td>사망 · 리스폰, 스폰 순간의 스파이크, 렌더링(쿼터뷰라 화면 안 몬스터가 수십 마리 — 화면 밖은 컬링), 메모리(×4 프리웜 +230MB → 2천 마리면 수백 MB 더).
생성 <code>tools/scheduler_report/gen.py</code> · 시뮬레이션 <code>sim.py</code>.</td></tr>
</tbody></table>

</body></html>'''

out = REPO + '/docs/FieldEntity/Scheduler_Prediction.html'
open(out, 'w', encoding='utf-8').write(html)
print('written', out, 'RP', round(RP, 2))
for k in S: print(k, round(S[k]['p50'], 2), round(S[k]['present']), [round(b[0]) if b[0] == b[0] else None for b in S[k]['bands']])
print('cross', cross('nolod', sim.FPS144), x_lod, x_s1, cross('nolod', sim.FPS60), x_lod60, x_s160)
