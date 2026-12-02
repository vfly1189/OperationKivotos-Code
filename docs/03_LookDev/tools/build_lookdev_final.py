# 룩데브 셰이더 설명서 v3 — 개념부터, 비전공자 · 전공자 모두 읽는 판
import math, html
OUT = r'C:/Users/c/Documents/GitHub/OperationKivotos/docs/03_LookDev/LookDev_Final.html'

CSS = r'''
:root{ --ink:#1a1c22; --line:#c9d3e3; --line2:#e7ecf4; --shade:#f5f7fb; --red:#e03131; --blue:#3b5bdb; --box:#8fa3c4; }
*{ box-sizing:border-box; }
@page{ size:A4 landscape; margin:10mm 12mm; }
html{ -webkit-print-color-adjust:exact; print-color-adjust:exact; }
body{ font-family:"Malgun Gothic","맑은 고딕","Segoe UI",sans-serif; color:var(--ink); margin:0; line-height:1.5; font-size:10.2pt; }
.page{ height:188mm; position:relative; overflow:hidden; break-before:page; }
.page:first-child{ break-before:auto; }
.part{ font-size:9pt; font-weight:800; color:var(--blue); letter-spacing:.12em; margin-bottom:2px; }
h1{ font-size:26pt; margin:0 0 4px; font-weight:800; letter-spacing:-.02em; }
h2{ font-size:16pt; margin:0 0 8px; font-weight:800; padding-bottom:5px; border-bottom:2px solid var(--ink); }
h2 .no{ color:var(--red); margin-right:8px; }
b, strong{ font-weight:800; }
.row{ display:flex; gap:12px; align-items:flex-start; }
.col{ flex:1; min-width:0; }
img{ display:block; width:100%; border-radius:10px; border:1px solid var(--line); object-fit:cover; object-position:center top; }
.cap{ font-size:9pt; font-weight:700; margin:3px 0 0; }
svg{ display:block; width:100%; }
svg text{ font-family:"Malgun Gothic","맑은 고딕","Segoe UI",sans-serif; }
.t{ font-size:13px; font-weight:800; } .s{ font-size:11.5px; } .xs{ font-size:10px; }
.t:not([fill]){ fill:#1a1c22; } .s:not([fill]){ fill:#1a1c22; } .xs:not([fill]){ fill:#3d4352; }
.tr{ font-size:13px; font-weight:800; fill:#e03131; }
/* 쉽게 = 노랑, 자세히 = 파랑 */
.easy,.pro{ border-radius:14px; padding:7px 13px; margin-top:7px; font-size:10pt; line-height:1.55; }
.easy{ background:#fff8e1; border:2px solid #f2c94c; }
.pro{ background:#eef2ff; border:2px solid #9fb2f0; }
.easy .lb,.pro .lb{ display:inline-block; color:#fff; font-weight:800; border-radius:20px; padding:0 10px; margin-right:6px; font-size:9pt; }
.easy .lb{ background:#f59f00; } .pro .lb{ background:#3b5bdb; }
.easy p,.pro p{ margin:3px 0; }
.easy b{ color:#b35900; } .pro b{ color:#2b3a8f; }
.lbox{ border:2px solid var(--box); border-radius:16px; padding:9px 15px 7px; background:#fff; }
.lbox .bt{ text-align:center; color:var(--red); font-weight:800; font-size:12pt; margin-bottom:5px; }
.lbox ol{ list-style:none; margin:0; padding:0; counter-reset:n; }
.lbox li{ counter-increment:n; margin:0 0 5px; }
.lbox li::before{ content:counter(n) ". "; color:var(--red); font-weight:800; }
.lbox li .d{ display:block; margin-left:16px; }
pre.code{ font-family:"Cascadia Code","Consolas","Malgun Gothic",monospace; font-size:8.9pt; line-height:1.55; background:#1f2330; color:#e6e9ef; border-radius:12px; padding:9px 13px; margin:0; white-space:pre; overflow:hidden; }
pre.code .c{ color:#c9d6ee; } pre.code .k{ color:#7cc4ff; } pre.code .n{ color:#ffd479; font-weight:700; } pre.code .r{ color:#ff8787; font-weight:800; }
.file{ font-family:"Cascadia Code","Consolas",monospace; font-size:9pt; font-weight:700; color:#2b3a8f; margin:0 0 3px; }
.sw{ display:inline-flex; flex-direction:column; align-items:center; margin:0 3px; vertical-align:middle; }
.sw i{ display:block; width:46px; height:30px; border-radius:7px; border:1px solid #9aa3b5; }
.sw span{ font-size:8pt; font-weight:700; margin-top:2px; white-space:nowrap; }
.op{ display:inline-block; font-weight:800; font-size:13pt; margin:0 3px; vertical-align:middle; color:#475570; }
.chain{ display:flex; align-items:center; flex-wrap:wrap; gap:2px; margin:4px 0; }
.chain .lab{ font-weight:800; margin-right:6px; min-width:64px; }
table.t1{ width:100%; border-collapse:collapse; font-size:9.6pt; }
table.t1 th{ background:#475570; color:#fff; padding:4px 8px; text-align:left; }
table.t1 td{ padding:4px 8px; border-bottom:1px solid var(--line2); }
table.t1 tr:nth-child(even) td{ background:var(--shade); }
.toc{ columns:2; column-gap:18px; font-size:10.5pt; }
.toc div{ margin:0 0 5px; break-inside:avoid; } .toc b{ color:var(--red); }
'''

# ---------- 도우미 ----------
def esc(s): return html.escape(s, quote=False)
def easy(*ps): return '<div class="easy"><span class="lb">쉽게</span>' + ''.join('<p>%s</p>' % p for p in ps) + '</div>'
def pro(*ps): return '<div class="pro"><span class="lb">자세히 · 전공자용</span>' + ''.join('<p>%s</p>' % p for p in ps) + '</div>'
def lbox(title, items):
    return '<div class="lbox"><div class="bt">%s</div><ol>%s</ol></div>' % (title, ''.join('<li><b>%s</b><span class="d">%s</span></li>' % it for it in items))
def page(part, no, title, body):
    return '<section class="page"><div class="part">%s</div><h2><span class="no">%s</span>%s</h2>%s</section>' % (part, no, title, body)
def rgbcss(c): return 'rgb(%d,%d,%d)' % tuple(round(max(0, min(1, v)) * 255) for v in c)
def sw(c, label=None):
    label = label or '(%.2f, %.2f, %.2f)' % tuple(c)
    return '<span class="sw"><i style="background:%s"></i><span>%s</span></span>' % (rgbcss(c), label)
def op(s): return '<span class="op">%s</span>' % s
def chain(lab, *parts): return '<div class="chain"><span class="lab">%s</span>%s</div>' % (lab, ''.join(parts))
def code(title, body): return ('<div class="file">%s</div>' % title if title else '') + '<pre class="code">%s</pre>' % body

def plot(W, H, x0, x1, curves, xt, yt=(0, 0.5, 1), xlabel='', ylabel='', marks=(), vlines=(), hlines=(), legend=None, y0=0, y1=1):
    L, R, T, B = 48, 14, 14, 38
    pw, ph = W - L - R, H - T - B
    X = lambda x: L + (x - x0) / (x1 - x0) * pw
    Y = lambda y: T + (1 - (y - y0) / (y1 - y0)) * ph
    o = ['<svg viewBox="0 0 %d %d">' % (W, H)]
    o.append('<rect x="%g" y="%g" width="%g" height="%g" fill="#fbfcfe" stroke="#c9d3e3"/>' % (L, T, pw, ph))
    for v in yt:
        o.append('<line x1="%g" y1="%g" x2="%g" y2="%g" stroke="#e7ecf4"/>' % (L, Y(v), L + pw, Y(v)))
        o.append('<text class="xs" x="%g" y="%g" text-anchor="end">%s</text>' % (L - 5, Y(v) + 4, ('%g' % v)))
    for v, lab in xt:
        o.append('<line x1="%g" y1="%g" x2="%g" y2="%g" stroke="#e7ecf4"/>' % (X(v), T, X(v), T + ph))
        o.append('<text class="xs" x="%g" y="%g" text-anchor="middle">%s</text>' % (X(v), T + ph + 14, lab))
    for (vx, col, lab) in vlines:
        o.append('<line x1="%g" y1="%g" x2="%g" y2="%g" stroke="%s" stroke-width="1.5" stroke-dasharray="5 4"/>' % (X(vx), T, X(vx), T + ph, col))
        if lab: o.append('<text class="xs" x="%g" y="%g" text-anchor="middle" fill="%s">%s</text>' % (X(vx), T + 11, col, lab))
    for (vy, col, lab) in hlines:
        o.append('<line x1="%g" y1="%g" x2="%g" y2="%g" stroke="%s" stroke-width="1.5" stroke-dasharray="5 4"/>' % (L, Y(vy), L + pw, Y(vy), col))
        if lab: o.append('<text class="xs" x="%g" y="%g" fill="%s">%s</text>' % (L + 4, Y(vy) - 4, col, lab))
    for fn, col, wdt in curves:
        pts = ' '.join('%.1f,%.1f' % (X(x0 + (x1 - x0) * i / 200), Y(max(y0, min(y1, fn(x0 + (x1 - x0) * i / 200))))) for i in range(201))
        o.append('<polyline points="%s" fill="none" stroke="%s" stroke-width="%g"/>' % (pts, col, wdt))
    for (mx, my, col, lab, dx, dy) in marks:
        o.append('<circle cx="%g" cy="%g" r="4.5" fill="%s" stroke="#fff" stroke-width="1.5"/>' % (X(mx), Y(my), col))
        if lab: o.append('<text class="xs" x="%g" y="%g" fill="%s" font-weight="700">%s</text>' % (X(mx) + dx, Y(my) + dy, col, lab))
    o.append('<text class="xs" x="%g" y="%g" text-anchor="middle" font-weight="700">%s</text>' % (L + pw / 2, H - 4, xlabel))
    o.append('<text class="xs" x="12" y="%g" text-anchor="middle" font-weight="700" transform="rotate(-90 12 %g)">%s</text>' % (T + ph / 2, T + ph / 2, ylabel))
    if legend:
        ly = T + 8
        for col, lab in legend:
            o.append('<line x1="%g" y1="%g" x2="%g" y2="%g" stroke="%s" stroke-width="3"/>' % (L + pw - 150, ly, L + pw - 130, ly, col))
            o.append('<text class="xs" x="%g" y="%g">%s</text>' % (L + pw - 125, ly + 4, lab))
            ly += 16
    o.append('</svg>')
    return ''.join(o)

def ss(a, b, x):
    t = min(1, max(0, (x - a) / (b - a))); return t * t * (3 - 2 * t)
hl = lambda th: 0.5 * math.cos(math.radians(th)) + 0.5
MARK = '<defs><marker id="ar" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto"><path d="M0,0 L10,5 L0,10 z" fill="#475570"/></marker></defs>'

P = []

# =============== 표지 ===============
P.append('''<section class="page">
<div class="part">OPERATION KIVOTOS · 룩데브 설명서 · 2026-12-02</div>
<h1>셰이더로 블루 아카이브 느낌 만들기</h1>
<div style="font-size:12pt;margin:0 0 10px">픽셀 하나의 색이 정해지는 과정을 개념부터 코드까지 — 숫자 예시와 그래프로</div>
<div class="row">
 <div style="flex:1.45"><img src="img/final_game.jpg" style="height:96mm"><div class="cap">최종 화면 (게임 카메라 시점)</div>
  <div class="row" style="margin-top:6px">
   <div class="col"><img src="img/final_side.jpg" style="height:46mm"></div>
   <div class="col"><img src="img/final_map.jpg" style="height:46mm"></div>
  </div></div>
 <div style="flex:1">
  <div class="lbox"><div class="bt">목차</div><div class="toc">
   <div><b>1부</b> 기초 개념 — 픽셀 · 색 숫자 · 빛 · 그림자</div>
   <div><b>2부</b> 캐릭터 셰이더 — 다섯 단계로 색 정하기</div>
   <div><b>3부</b> 외곽선 — 바깥 선 · 안쪽 선</div>
   <div><b>4부</b> 계단 현상 — 안티앨리어싱</div>
   <div><b>5부</b> 맵 셰이더와 그림자 색</div>
   <div><b>6부</b> 값을 한 곳에서 조절하는 구조</div>
   <div><b>7부</b> 결과와 바뀐 과정</div>
  </div></div>
  <div class="easy"><span class="lb">쉽게</span><p>노란 상자는 <b>비유로 푼 설명</b>이다. 코드를 몰라도 이것만 읽으면 흐름을 따라갈 수 있다.</p></div>
  <div class="pro"><span class="lb">자세히 · 전공자용</span><p>파란 상자는 <b>수식 · 코드 · 렌더링 용어</b>로 쓴 설명이다. 예시 숫자는 실제 재질 값(몸 재질: 기준선 0.45 · 경계 폭 0.2 · 마스크 세기 1)으로 계산했다.</p></div>
 </div>
</div></section>''')

# =============== 1부 ===============
grid = []
for i in range(14):
    for j in range(9):
        x, y = 20 + i * 26, 30 + j * 26
        cx, cy = x + 13, y + 13
        # 삼각형 (60,250) (200,40) (360,230) 안쪽인지
        def inside(px, py):
            a, b, c = (60, 250), (200, 40), (360, 230)
            def s(p1, p2, p3): return (p1[0] - p3[0]) * (p2[1] - p3[1]) - (p2[0] - p3[0]) * (p1[1] - p3[1])
            d1, d2, d3 = s((px, py), a, b), s((px, py), b, c), s((px, py), c, a)
            return not ((d1 < 0 or d2 < 0 or d3 < 0) and (d1 > 0 or d2 > 0 or d3 > 0))
        fill = '#ffc9b9' if inside(cx, cy) else '#ffffff'
        grid.append('<rect x="%d" y="%d" width="26" height="26" fill="%s" stroke="#d5dbe6"/>' % (x, y, fill))
svg_px = '<svg viewBox="0 0 620 300">' + MARK + ''.join(grid) + '''
<polygon points="60,250 200,40 360,230" fill="none" stroke="#e03131" stroke-width="2.5"/>
<text class="s" x="200" y="290" text-anchor="middle">빨간 삼각형 = 3D 모델 조각 · 칠해진 칸 = 그 조각이 덮는 픽셀</text>
<rect x="420" y="70" width="190" height="150" rx="14" fill="#fff" stroke="#1a1c22" stroke-width="2"/>
<text class="t" x="515" y="98" text-anchor="middle">셰이더</text>
<text class="s" x="515" y="124" text-anchor="middle">"이 칸은 무슨 색?"</text>
<text class="xs" x="515" y="150" text-anchor="middle">칸마다 한 번씩 실행</text>
<text class="xs" x="515" y="168" text-anchor="middle">1920×1080 = 약 207만 칸</text>
<text class="xs" x="515" y="186" text-anchor="middle">× 1초에 60번</text>
<line x1="385" y1="145" x2="416" y2="145" stroke="#475570" stroke-width="2.5" marker-end="url(#ar)"/>
</svg>'''
P.append(page('1부 · 기초 개념', '1-1', '화면은 모자이크, 셰이더는 "칸 하나 색칠 규칙"',
 '<div class="row"><div style="flex:1.25">' + svg_px + '</div><div class="col">' +
 easy('게임 화면은 아주 작은 <b>네모 칸(픽셀)</b> 207만 개로 된 모자이크다.',
      '3D 캐릭터는 수천 개의 <b>삼각형 조각</b>으로 만들어져 있고, 카메라에 비친 조각이 덮는 칸들을 칠해야 한다.',
      '<b>셰이더</b>는 "이 칸은 무슨 색으로 칠할까"를 정하는 <b>짧은 규칙서</b>다. 같은 규칙을 칸마다 한 번씩, 1초에 60번 돌린다.') +
 pro('<b>정점 셰이더</b>가 메시 정점을 화면 좌표(클립 공간)로 옮기고 → GPU가 삼각형이 덮는 픽셀을 고르고(<b>래스터화</b>) → 픽셀마다 <b>프래그먼트 셰이더</b>가 색을 낸다.',
     'Unity URP에서 셰이더는 <code>.shader</code>(패스 목록 · 속성) + <code>.hlsl</code>(실제 계산 함수)로 쓴다. 이 프로젝트의 캐릭터 셰이더 <b>CharToon</b>, 맵 셰이더 <b>MapSoft</b>는 직접 작성했다 (약 1,480줄).') +
 '</div></div>'))

skin = (1.0, 0.86, 0.78)
P.append(page('1부 · 기초 개념', '1-2', '색은 숫자 — "곱하기"와 "섞기"만 알면 된다',
 '<div class="row"><div class="col">' +
 '<div class="lbox"><div class="bt">색 = (빨강, 초록, 파랑) 세 숫자</div>' +
 chain('피부', sw(skin)) + chain('흰색', sw((1, 1, 1))) + chain('검정', sw((0, 0, 0))) +
 '<div style="margin-top:6px"><b>곱하기</b> = 셀로판지를 대는 것</div>' +
 chain('어둡게', sw(skin), op('×'), sw((0.5, 0.5, 0.5)), op('='), sw([v * 0.5 for v in skin])) +
 chain('물들이기', sw(skin), op('×'), sw((1, 0.96, 0.88), '따뜻한 해'), op('='), sw([a * b for a, b in zip(skin, (1, 0.96, 0.88))])) +
 '<div style="margin-top:6px"><b>섞기 (lerp)</b> = 두 물감을 비율대로</div>' +
 chain('t =', *[sw([a + (b - a) * t for a, b in zip((0.9, 0.68, 0.71), skin)], 't=%g' % t) for t in (0, 0.25, 0.5, 0.75, 1)]) +
 '</div></div><div class="col">' +
 easy('컴퓨터 속 색은 <b>빨강 · 초록 · 파랑 세 숫자</b>(각각 0~1)다. 셋 다 1이면 흰색, 0이면 검정.',
      '<b>곱하기</b>는 색 셀로판지를 대는 것과 같다. 회색(0.5)을 대면 반만큼 어두워지고, 노르스름한 빛(파랑이 0.88)을 대면 <b>노랗게 물든다</b> — 이 문서 후반의 "피부가 누렇다" 문제가 바로 이것.',
      '<b>섞기</b>는 두 색을 비율 t로 섞는다. t=0이면 왼쪽 색, 1이면 오른쪽 색. 셰이더는 "그림자 색 ↔ 밝은 색"을 이렇게 섞는다.') +
 pro('<b>lerp(a, b, t) = a + (b − a)·t</b> · <b>saturate(x)</b> = 0~1 밖을 자르기 · 곱하기는 채널별(성분별) 곱.',
     'GPU는 <b>선형 공간</b>에서 계산하고 화면에 낼 때 감마(약 2.2)를 건다. 예: 재질 Color 0.4 → 계산 값 약 0.13. 이 문서의 색 예시는 이해를 위해 <b>화면 값 그대로</b> 곱했다(실제 결과와 수치는 조금 다르다).') +
 '</div></div>'))

# 1-3 빛
svg_sun = '<svg viewBox="0 0 470 300">' + MARK + '''
<rect x="40" y="220" width="390" height="20" fill="#d9dee8"/>
<text class="xs" x="235" y="258" text-anchor="middle">표면</text>
<line x1="235" y1="220" x2="235" y2="90" stroke="#3b5bdb" stroke-width="4" marker-end="url(#ar)"/>
<text class="t" x="245" y="92" fill="#3b5bdb">노멀 N</text>
'''
for th, lab, col in [(0, '0° → 1.00', '#e8590c'), (60, '60° → 0.75', '#f08c00'), (90, '90° → 0.50', '#adb5bd'), (120, '120° → 0.25', '#868e96')]:
    a = math.radians(th)
    x2, y2 = 235 + 150 * math.sin(a), 220 - 150 * math.cos(a)
    svg_sun += '<line x1="%g" y1="%g" x2="235" y2="218" stroke="%s" stroke-width="2.5" stroke-dasharray="6 4" marker-end="url(#ar)"/>' % (x2, y2, col)
    svg_sun += '<text class="xs" x="%g" y="%g" fill="%s" font-weight="700">%s</text>' % (x2 + 4, y2 - 4, col, lab)
svg_sun += '<text class="s" x="235" y="18" text-anchor="middle">해가 노멀과 이루는 각도 → 밝기 점수 (Half-Lambert)</text></svg>'
plot_l = plot(470, 300, 0, 180, [(lambda t: max(0, math.cos(math.radians(t))), '#adb5bd', 2.5), (hl, '#e8590c', 3)],
              [(0, '0°'), (45, '45°'), (90, '90°'), (135, '135°'), (180, '180°')], xlabel='해와 노멀 사이 각도', ylabel='밝기 점수',
              legend=[('#adb5bd', 'Lambert max(0, cos)'), ('#e8590c', 'Half-Lambert')],
              marks=[(60, hl(60), '#e8590c', '0.75', 6, -6), (100, hl(100), '#e8590c', '0.41', 6, -6)])
P.append(page('1부 · 기초 개념', '1-3', '빛 — "해를 얼마나 정면으로 받나"가 밝기다',
 '<div class="row"><div class="col">' + svg_sun + '</div><div class="col">' + plot_l + '</div></div>' +
 '<div class="row"><div class="col">' + easy('손바닥을 해 쪽으로 <b>정면으로</b> 들면 가장 따뜻하고, 비스듬히 들수록 덜 따뜻하고, 등지면 차갑다. 셰이더는 표면마다 이 <b>"정면 정도"를 0~1 점수</b>로 계산한다.',
      '<b>노멀</b> = 표면이 바라보는 방향 화살표. 해 방향과 노멀이 같으면 1점, 직각이면 0.5점, 반대면 0점 (오른쪽 주황 곡선).') +
 '</div><div class="col">' + pro('<b>N·L</b>(내적) = cos θ (두 벡터 모두 길이 1). 기본 <b>Lambert</b>는 max(0, N·L)이라 뒤쪽이 전부 0으로 뭉친다(회색 곡선).',
     '<b>Half-Lambert</b> = N·L × 0.5 + 0.5 → −1~1을 0~1로 접어 뒤쪽에도 값이 남는다. 툰 셰이딩에서 <b>"어디서 끊을지" 기준선</b>을 잡기 좋아서 CharToon이 이걸 쓴다.') + '</div></div>'))

# 1-4 그림자 + 패스
svg_shadow = '<svg viewBox="0 0 470 280">' + MARK + '''
<circle cx="120" cy="140" r="62" fill="#ffd8cc" stroke="#1a1c22" stroke-width="2"/>
<path d="M120,78 A62,62 0 0 1 120,202 Z" fill="#c9a9a6"/>
<line x1="20" y1="60" x2="62" y2="100" stroke="#f08c00" stroke-width="3" marker-end="url(#ar)"/>
<text class="xs" x="10" y="52" fill="#e8590c" font-weight="700">해</text>
<text class="s" x="120" y="232" text-anchor="middle">① 등진 면</text>
<text class="xs" x="120" y="250" text-anchor="middle">점수가 낮아서 어두움</text>
<rect x="300" y="40" width="50" height="60" fill="#868e96"/>
<circle cx="360" cy="170" r="40" fill="#ffd8cc" stroke="#1a1c22" stroke-width="2"/>
<path d="M330,140 L392,140 L400,180 L320,180 Z" fill="#9c8f8c" opacity=".75"/>
<line x1="250" y1="20" x2="296" y2="58" stroke="#f08c00" stroke-width="3" marker-end="url(#ar)"/>
<text class="s" x="360" y="232" text-anchor="middle">② 가려진 면</text>
<text class="xs" x="360" y="250" text-anchor="middle">해와 나 사이에 물체 → 그림자 맵</text>
</svg>'''
svg_pass = '<svg viewBox="0 0 470 280">' + MARK
steps = [('① 거리만 기록', '#eef2ff', '#3b5bdb'), ('② 구석 어둡게 (SSAO)', '#eef2ff', '#3b5bdb'), ('③ 색 칠하기 + 바깥 선', '#fff', '#1a1c22'), ('④ 안쪽 선 덧그리기', '#fff1f1', '#e03131'), ('⑤ 사진 필터 · 계단 지우개', '#ebfbee', '#2b8a3e')]
for i, (lab, f, s) in enumerate(steps):
    y = 30 + i * 48
    svg_pass += '<rect x="90" y="%d" width="290" height="38" rx="10" fill="%s" stroke="%s" stroke-width="2"/><text class="s" x="235" y="%d" text-anchor="middle" font-weight="700">%s</text>' % (y, f, s, y + 24, lab)
    if i < 4: svg_pass += '<line x1="235" y1="%d" x2="235" y2="%d" stroke="#475570" stroke-width="2" marker-end="url(#ar)"/>' % (y + 38, y + 48)
svg_pass += '<text class="xs" x="235" y="276" text-anchor="middle">한 장면 = 같은 캔버스에 다섯 번 칠하기</text></svg>'
P.append(page('1부 · 기초 개념', '1-4', '그림자 두 종류, 그리고 "한 장면은 여러 번 칠한다"',
 '<div class="row"><div class="col">' + svg_shadow + easy('① 해를 <b>등진 면</b>은 점수가 낮아서 어둡다. ② 해와 나 사이에 <b>다른 물체가 있으면</b> 점수와 상관없이 그림자가 진다.',
      '②는 해 위치에서 찍은 <b>"거리 사진"(그림자 맵)</b>으로 판단한다. 사진에 찍힌 거리보다 내가 더 멀면 = 무언가에 가려졌다 = 그림자.') +
 '</div><div class="col">' + svg_pass + pro('URP는 프레임마다 <b>패스</b>를 순서대로 돈다: DepthNormals 프리패스 → SSAO → 불투명(ForwardLit · Outline, MSAA 4x) → 우리 Renderer Feature(안쪽 선) → 후처리(Color Adjustments · SMAA).',
     'CharToon 한 재질 안에 패스 <b>7개</b>가 있다: ForwardLit · Outline · ShadowCaster · DepthOnly · DepthNormals · MotionVectors(TAA용) · CharLineNormals(안쪽 선용).') + '</div></div>'))

# =============== 2부 CharToon ===============
P.append(page('2부 · 캐릭터 셰이더 CharToon', '2-0', '목표와 전체 흐름 — 색은 다섯 단계로 정해진다',
 '<div class="row"><div style="flex:0.7"><img src="img/final_close.jpg" style="height:120mm"><div class="cap">최종 캐릭터 (호시노)</div></div><div class="col">' +
 lbox('원작 SD 캐릭터의 세 가지 특징', [('밝은 면 = 텍스처 색 그대로', '빛 때문에 하얗게 뜨거나 누렇게 물들지 않는다'), ('그림자는 연하고 부드럽다', '진한 회색이 아니라 같은 색을 조금 진하게 한 색, 경계는 그라데이션'), ('외곽선은 그 자리 색을 진하게', '검정 테두리가 아니라 분홍 머리엔 진한 분홍 선')]) +
 '<svg viewBox="0 0 640 120" style="margin-top:8px">' + MARK + ''.join(
  '<rect x="%d" y="20" width="112" height="70" rx="12" fill="%s" stroke="#1a1c22" stroke-width="2"/><text class="t" x="%d" y="50" text-anchor="middle">%s</text><text class="xs" x="%d" y="72" text-anchor="middle">%s</text>' % (
   4 + i * 128, f, 60 + i * 128, a, 60 + i * 128, b) + ('<line x1="%d" y1="55" x2="%d" y2="55" stroke="#475570" stroke-width="2" marker-end="url(#ar)"/>' % (116 + i * 128, 130 + i * 128) if i < 4 else '')
  for i, (a, b, f) in enumerate([('① 점수', '해를 얼마나 받나', '#fff4ec'), ('② 끊기', '밝음/그림자 판정', '#fff4ec'), ('③ 두 색', '밝은 색 · 그림자 색', '#f3f0ff'), ('④ 섞기', '점수만큼 섞음', '#fff'), ('⑤ 더하기', '환경광 · 조명 · 림', '#f5f7fb')])) +
 '<text class="xs" x="320" y="112" text-anchor="middle">CharToonForwardPass.hlsl의 CharToonFragment() 한 함수가 이 순서대로 계산한다</text></svg>' +
 easy('다음 다섯 쪽은 픽셀 하나를 골라 <b>실제 숫자로 한 단계씩</b> 따라간다. 예시는 호시노 피부색 (1.00, 0.86, 0.78).') +
 '</div></div>'))

# 2-1 점수
pl_mask = plot(500, 300, 0, 180, [(hl, '#e8590c', 3), (lambda t: hl(t) + 0.2, '#2b8a3e', 2), (lambda t: hl(t) - 0.2, '#7048e8', 2)],
               [(0, '0°'), (45, '45°'), (90, '90°'), (135, '135°'), (180, '180°')], yt=(0, 0.25, 0.45, 0.75, 1),
               xlabel='해와 노멀 사이 각도', ylabel='점수 shade', hlines=[(0.45, '#e03131', '기준선 0.45')],
               legend=[('#2b8a3e', '마스크 0.7 (잘 밝아짐)'), ('#e8590c', '마스크 0.5 (중립)'), ('#7048e8', '마스크 0.3 (잘 어두워짐)')])
P.append(page('2부 · 캐릭터 셰이더 CharToon', '2-1', '① 점수 매기기 — 해 방향 + 원작 마스크',
 '<div class="row"><div class="col">' + pl_mask +
 '<table class="t1" style="margin-top:4px"><tr><th>각도</th><th>N·L</th><th>Half-Lambert</th><th>마스크 0.5일 때 점수</th></tr>' +
 ''.join('<tr><td>%d°</td><td>%.2f</td><td>%.2f</td><td>%.2f</td></tr>' % (t, math.cos(math.radians(t)), hl(t), hl(t)) for t in (0, 60, 90, 100, 120)) + '</table>' +
 '</div><div class="col">' + code('CharToonForwardPass.hlsl', '''<span class="c">// <span class="r">①</span> 해를 얼마나 정면으로 받나 (0~1)</span>
<span class="k">half</span> halfLambert = <span class="n">dot</span>(normalWS, mainLight.direction) * 0.5h + 0.5h;
<span class="c">// <span class="r">②</span> 원작 마스크 G로 점수를 밀고 당긴다</span>
<span class="k">half</span> shade = halfLambert + (mask - 0.5h) * _MaskShadowStrength;''') +
 easy('점수는 1-3의 "정면 정도" 그대로다. 여기에 원작 그림쟁이가 그려 둔 <b>마스크 텍스처</b>로 한 번 더 손을 본다.',
      '마스크가 밝은 곳(0.7)은 점수를 올려 <b>잘 밝아지게</b>, 어두운 곳(0.3)은 내려 <b>잘 어두워지게</b> 한다. 그래서 목 밑 · 머리카락 사이처럼 원작에서 늘 그늘진 곳이 그대로 그늘진다(그래프: 곡선이 위아래로 평행 이동).') +
 pro('shade = HL + (G − 0.5) × 세기(몸 재질 1.0). G는 텍스처의 초록 채널.',
     '주의: 마스크는 <b>색이 아니라 데이터</b>라 sRGB 변환을 꺼야 한다. 켜져 있으면 0.5가 약 0.21로 읽혀 점수가 −0.29 깎인다 → 실제로 노노미 머리 얼룩의 원인이었다(마스크 25개 수정).') + '</div></div>'))

# 2-2 끊기
pl_step = plot(500, 290, 0, 1, [(lambda x: ss(0.42, 0.48, x), '#adb5bd', 3), (lambda x: ss(0.25, 0.65, x), '#e03131', 3)],
               [(0, '0'), (0.25, '0.25'), (0.45, '0.45'), (0.65, '0.65'), (1, '1')], xlabel='점수 shade', ylabel='밝음 정도 lit',
               vlines=[(0.45, '#e03131', '')], legend=[('#adb5bd', '예전: 폭 0.03 (계단)'), ('#e03131', '지금: 폭 0.2 (그라데이션)')],
               marks=[(0.5, ss(0.25, 0.65, 0.5), '#e03131', '90° → 0.68', 6, 14), (0.413, ss(0.25, 0.65, 0.413), '#e03131', '100° → 0.36 (지금)', -122, -8),
                      (0.413, 0, '#868e96', '100° 예전엔 0', -92, -8)])
P.append(page('2부 · 캐릭터 셰이더 CharToon', '2-2', '② 끊기 — 계단에서 그라데이션으로',
 '<div class="row"><div class="col">' + pl_step +
 '<img src="img/cmp_soft.jpg" style="height:46mm;margin-top:4px"><div class="cap">폭 0.03 / 0.10 / 0.20 — 옆에서 해를 받는 시점</div></div><div class="col">' +
 code('CharToonForwardPass.hlsl', '''<span class="k">half</span> <span class="n">CelStep</span>(<span class="k">half</span> value, <span class="k">half</span> midPoint, <span class="k">half</span> softness)
{
    <span class="k">return</span> <span class="n">smoothstep</span>(midPoint - softness, midPoint + softness, value);
}
<span class="c">// <span class="r">③</span> 0 = 그림자, 1 = 밝음. 받는 그림자(castShadow)도 곱한다</span>
<span class="k">half</span> lit = <span class="n">CelStep</span>(shade, _CelMidPoint, _CelSoftness) * castShadow;''') +
 easy('만화처럼 보이려면 "여기부터 그림자"라고 <b>선을 그어야</b> 한다. 그 기준선이 0.45.',
      '예전엔 기준선 ± <b>0.03</b>에서 뚝 끊어서, 100° 지점은 바로 0(그림자)이 됐다 → 경계가 칼로 자른 듯했다.',
      '지금은 ± <b>0.2</b> 구간을 S자로 부드럽게 넘긴다. 같은 100° 지점이 0.36(조금 밝은 그림자)이 되어 <b>그라데이션</b>이 생긴다.') +
 pro('smoothstep(a, b, x): t = clamp((x−a)/(b−a)) → t²(3 − 2t). 양 끝 기울기가 0이라 이어지는 부분이 매끈하다.',
     '예: 90° → shade 0.50 → t = (0.50−0.25)/0.4 = 0.625 → 0.68.  castShadow는 그림자 맵 결과(0~1), 해 쪽으로 위치를 살짝 띄워 검사해 얼굴의 지저분한 자기 그림자를 줄였다.') + '</div></div>'))

# 2-3 두 색
sat = (1.0, 0.858, 0.770); tint = (0.78, 0.74, 0.86); shc = (0.897, 0.73, 0.761); shs = (0.897, 0.682, 0.706)
P.append(page('2부 · 캐릭터 셰이더 CharToon', '2-3', '③ 두 색 준비 — 밝은 색과 그림자 색',
 '<div class="row"><div style="flex:1.15">' +
 '<div class="lbox"><div class="bt">밝은 색</div>' +
 chain('그냥 하면', sw(skin, '피부'), op('×'), sw((1, 0.96, 0.88), '해 색'), op('='), sw((1.0, 0.826, 0.686), '누렇다')) +
 chain('피부 보정', sw(skin, '피부'), op('×'), sw((1, 1, 1), '흰 해'), op('×'), sw((1, 0.93, 0.95), '분홍기'), op('='), sw((1.0, 0.80, 0.741), '최종')) +
 '<div class="xs" style="font-size:9.5pt;margin-top:2px">해 세기는 최대 1.0까지만 받는다 → 텍스처 색보다 밝아지지 않음</div></div>' +
 '<div class="lbox" style="margin-top:8px"><div class="bt">그림자 색</div>' +
 chain('채도 ×1.1', sw(skin, '피부'), op('→'), sw(sat, '조금 진하게')) +
 chain('색 · 밝기', sw(sat), op('×'), sw(tint, '그림자 색'), op('×'), '<b>1.15</b>', op('='), sw(shc)) +
 chain('피부 붉게', sw(shc), op('→'), sw(shs, '30%만 붉게')) + '</div>' +
 '</div><div class="col">' + code('CharToonForwardPass.hlsl (간략)', '''<span class="c">// <span class="r">④</span> 그림자 색 = 채도 올린 재질 색 × 그림자 색 × 밝기</span>
<span class="k">half3</span> s = <span class="n">AdjustSaturation</span>(albedo, _ShadowSaturation);
<span class="k">half3</span> shadowAlbedo = <span class="n">saturate</span>(s) * <span class="n">GetShadowTint</span>()
                   * shadowBrightness;
<span class="c">// <span class="r">⑤</span> 해 색: 가장 밝은 채널이 1.0을 넘지 않게</span>
<span class="k">half</span>  peak = <span class="n">max</span>(c.r, <span class="n">max</span>(c.g, c.b));
<span class="k">half3</span> lightColor = c * <span class="n">min</span>(1, _MainLightMax / peak);
<span class="c">// <span class="r">⑥</span> 피부 픽셀만: 해 → 흰빛, 그리고 (1, 0.93, 0.95)</span>
lightColor = <span class="n">lerp</span>(lightColor, peak.xxx, skin * amount);''') +
 easy('그림자 색은 <b>회색을 덮는 게 아니라 같은 색을 진하게</b> 만든 것이다. 그래서 그림자 속 피부도 살색이다.',
      '밝은 색은 텍스처 색 그대로가 목표인데, 해가 노르스름해서 <b>피부가 누렇게</b> 됐다. 피부로 판별된 칸만 흰 빛 + 아주 약한 분홍기를 줬다.') +
 pro('AdjustSaturation: 밝기 L = 0.2126R + 0.7152G + 0.0722B를 두고 L + (C − L) × s. 피부 L = 0.884.',
     '피부 판별 skin = 재질 색이 "밝고 R > G > B"인 정도(smoothstep 4개 곱). 원작 캡처 피부 G−B 16 vs 우리 24 → 18. 해 상한 1.2 → 1.0: 원색의 1.3배로 떠서 분홍 머리가 흰색이 되던 문제.') + '</div></div>'))

# 2-4 섞기 + 더하기
mix = [(0.897, 0.682, 0.706), (0.935, 0.725, 0.719), (1.0, 0.80, 0.741)]
bars = '<svg viewBox="0 0 480 190">' + '''
<text class="t" x="240" y="18" text-anchor="middle">추가 조명: 다 더한 뒤 상한 0.2로 줄이기</text>
<rect x="60" y="40" width="300" height="34" fill="#ffd8a8" stroke="#e8590c"/><text class="s" x="210" y="62" text-anchor="middle">보스 던전 포인트라이트 71개 합 ≈ 3.0</text>
<rect x="60" y="96" width="20" height="34" fill="#2b8a3e"/><text class="s" x="90" y="118">→ 0.2로 비율 축소 (색조 유지)</text>
<line x1="80" y1="34" x2="80" y2="140" stroke="#e03131" stroke-width="2" stroke-dasharray="5 4"/><text class="xs" x="84" y="152" fill="#e03131">상한 0.2</text>
<text class="xs" x="20" y="178">addSum ×= min(1, 0.2 / 가장 밝은 채널) — 없으면 캐릭터가 하얗게 날아갔다</text></svg>'''
P.append(page('2부 · 캐릭터 셰이더 CharToon', '2-4', '④ 섞기와 ⑤ 더하기 — 최종 색',
 '<div class="row"><div class="col">' +
 '<div class="lbox"><div class="bt">④ 점수(lit)만큼 두 색을 섞는다</div>' +
 chain('lit = 0', sw(mix[0], '그림자 색')) + chain('lit = 0.36', sw(mix[1], '100° 지점')) + chain('lit = 1', sw(mix[2], '밝은 색')) +
 '<div style="margin-top:4px">색 = lerp(그림자 색, 밝은 색, lit) × 해 색</div></div>' + bars +
 '</div><div class="col">' + code('CharToonForwardPass.hlsl', '''<span class="c">// <span class="r">⑦</span> 섞기</span>
<span class="k">half3</span> color = <span class="n">lerp</span>(shadowAlbedo, albedo, lit) * lightColor;
<span class="c">// <span class="r">⑧</span> 더하기</span>
color += albedo * <span class="n">SampleSH</span>(0) * _AmbientStrength; <span class="c">// 환경광</span>
color += albedo * addSum;                       <span class="c">// 추가 조명</span>
color += hairColor * spec;                      <span class="c">// 머리 빛</span>
color += albedo * _RimColor * rim;              <span class="c">// 깊이 림</span>''') +
 easy('④ 1-2에서 본 <b>섞기</b> 그대로다. 점수가 0이면 그림자 색, 1이면 밝은 색, 0.36이면 그 사이.',
      '⑤ 마지막으로 <b>조금씩 더한다</b>: 하늘에서 오는 약한 빛(환경광 0.1), 가로등 같은 주변 조명, 머리카락 반짝임, 테두리 안쪽 얇은 빛(림).') +
 pro('환경광은 SH(구면 조화)의 <b>평균값만</b>(방향 0) 써서 툰 명암 위에 그라데이션이 생기지 않게 했다. 0.25 → 0.1(밝은 면 ≈ 원색 목표).',
     '림: 노멀의 화면 방향으로 2px 옆 깊이를 읽어 0.08m 이상 멀면(= 실루엣 바로 안쪽) 테두리로 본다. 깊이 텍스처는 SSAO 프리패스 결과를 쓴다.') + '</div></div>'))

# 2-5 파일 구조
svg_files = '<svg viewBox="0 0 640 300">' + MARK + '''
<rect x="10" y="10" width="260" height="280" rx="16" fill="#fff" stroke="#1a1c22" stroke-width="2.5"/>
<text class="t" x="140" y="38" text-anchor="middle">CharToon.shader = 목차</text>
<text class="s" x="28" y="64">Properties: 인스펙터 슬라이더</text>''' + ''.join(
 '<rect x="30" y="%d" width="220" height="26" rx="8" fill="%s" stroke="%s"/><text class="s" x="42" y="%d">%s</text>' % (78 + i * 30, f, s, 96 + i * 30, t)
 for i, (t, f, s) in enumerate([('ForwardLit — 색 (2부)', '#fff4ec', '#e8590c'), ('Outline — 바깥 선 (3부)', '#fff4ec', '#e8590c'), ('ShadowCaster · DepthOnly', '#f5f7fb', '#8fa3c4'),
                                 ('DepthNormals — 깊이 · 노멀', '#f5f7fb', '#8fa3c4'), ('MotionVectors — TAA용', '#eef2ff', '#3b5bdb'), ('CharLineNormals — 안쪽 선', '#fff1f1', '#e03131')])) + '''
<rect x="330" y="10" width="300" height="120" rx="16" fill="#eef2ff" stroke="#3b5bdb" stroke-width="2"/>
<text class="t" x="480" y="36" text-anchor="middle">CharToonInput.hlsl = 공용 사전</text>
<text class="s" x="346" y="62">재질 값 전부 (CBUFFER 한 블록)</text>
<text class="s" x="346" y="84">전역값 (LookSettings가 적는 값)</text>
<text class="s" x="346" y="106">공용 함수: 채도 · LookMul · 외곽선 부풀리기</text>
<rect x="330" y="150" width="300" height="140" rx="16" fill="#fff" stroke="#8fa3c4" stroke-width="2"/>
<text class="t" x="480" y="176" text-anchor="middle">패스 파일 = 본문 (패스마다 1개)</text>
<text class="s" x="346" y="202">ForwardPass.hlsl 189줄 — 2부 내용</text>
<text class="s" x="346" y="224">OutlinePass.hlsl 66줄 — 3부</text>
<text class="s" x="346" y="246">LineNormalsPass.hlsl 58줄 — 3부</text>
<text class="s" x="346" y="268">MotionVectorsPass.hlsl 67줄 — 4부</text>
<line x1="250" y1="91" x2="326" y2="70" stroke="#475570" stroke-width="2" marker-end="url(#ar)"/>
<line x1="250" y1="121" x2="326" y2="210" stroke="#475570" stroke-width="2" marker-end="url(#ar)"/>
</svg>'''
P.append(page('2부 · 캐릭터 셰이더 CharToon', '2-5', '코드는 어떻게 나눠 놓았나',
 '<div class="row"><div style="flex:1.2">' + svg_files + '</div><div class="col">' +
 easy('<b>.shader 파일은 목차</b>, <b>.hlsl 파일은 본문</b>이다. 목차에는 "이 재질은 붓 7자루(패스)를 쓴다"만 적고, 각 붓이 어떻게 칠하는지는 본문에 있다.',
      '색 · 굵기 같은 <b>재질 값은 사전(Input) 한 곳</b>에 모아, 어느 붓이든 같은 값을 읽는다.') +
 pro('<b>CBUFFER 통일</b>: 모든 패스가 같은 UnityPerMaterial 블록을 써야 URP의 SRP Batcher가 캐릭터 여러 명을 묶어 그린다.',
     '<b>공용 함수</b>: 외곽선 부풀리기(CharOutlinePush)는 Outline 패스와 MotionVectors 패스가 같이 쓴다 → 굵기 계산이 한 곳.',
     '<b>URP 파일 재사용</b>: 그림자 · 깊이 패스는 URP가 준 hlsl을 그대로 include (재질 값 이름 _BaseMap · _Cutoff만 맞춤).') +
 '</div></div>'))

# =============== 3부 외곽선 ===============
svg_hull = '<svg viewBox="0 0 640 250">' + MARK + ''.join(
 '<g transform="translate(%d,0)">%s<text class="s" x="80" y="232" text-anchor="middle" font-weight="700">%s</text></g>' % (i * 160, g, lab)
 for i, (g, lab) in enumerate([
  ('<ellipse cx="80" cy="120" rx="50" ry="75" fill="#ffd8cc" stroke="#1a1c22"/>', '① 원래 몸'),
  ('<ellipse cx="80" cy="120" rx="58" ry="83" fill="#5c3d3d"/><text class="xs" x="80" y="124" text-anchor="middle" fill="#fff">부풀린 복사본</text>', '② 1.5px 부풀린 뒷면'),
  ('<ellipse cx="80" cy="120" rx="58" ry="83" fill="#5c3d3d"/><ellipse cx="80" cy="120" rx="50" ry="75" fill="#ffd8cc" stroke="#1a1c22"/>', '③ 몸이 앞에서 가림'),
  ('<ellipse cx="80" cy="120" rx="58" ry="83" fill="none" stroke="#5c3d3d" stroke-width="8"/><ellipse cx="80" cy="120" rx="50" ry="75" fill="#ffd8cc"/>', '④ 가장자리만 = 외곽선')])) + '</svg>'
P.append(page('3부 · 외곽선', '3-1', '바깥 선 — 살짝 부풀린 "그림자 인형"을 뒤에 세운다',
 '<div style="width:66%;margin:0 auto">' + svg_hull + '</div>' + '<div class="row"><div class="col">' + code('CharToonInput.hlsl — CharOutlinePush (간략)', '''<span class="k">half</span> width = _OutlineWidth * lineLook.x        <span class="c">// <span class="r">①</span> 1 × 1.5</span>
           * (_ScreenParams.y / 1080.0);        <span class="c">// <span class="r">②</span> 해상도 환산</span>
positionCS.xy += <span class="n">normalize</span>(normalDirCS)      <span class="c">// <span class="r">③</span> 화면 위 노멀 방향</span>
               * width * 2.0 / _ScreenParams.xy <span class="c">// <span class="r">④</span> 픽셀 → 화면 좌표</span>
               * positionCS.w;                 <span class="c">// <span class="r">⑤</span> 원근 나눗셈 상쇄</span>
<span class="c">// Outline 패스: Cull Front (뒷면만 그림)</span>''') +
 '</div><div class="col">' + easy('캐릭터를 <b>1.5픽셀만큼 부풀린 복사본</b>을 하나 더 그리고, 그중 <b>뒷면만</b> 칠한다. 앞의 진짜 몸이 가운데를 가리니 <b>가장자리만 삐져나와</b> 테두리가 된다.',
      '얼마나 부풀릴지를 미터가 아니라 <b>화면 픽셀</b>로 정해서, 멀든 가깝든 선 굵기가 똑같다.') +
 pro('화면 좌표(NDC)는 −1~1이라 1픽셀 = 2 / 화면 크기. 1080p에서 1.5px = 1.5 × 2 / 1080 ≈ 0.0028. GPU가 나중에 ÷w(원근 나눗셈)를 하므로 미리 ×w 해 둔다.',
     '4K(2160)에선 ×(2160/1080) = 3px → 화면 대비 같은 굵기. Cull Front = 앞면을 버리고 뒷면만 래스터화.') + '</div></div>'))

hair = (0.98, 0.75, 0.78)
P.append(page('3부 · 외곽선', '3-2', '선 색은 검정이 아니라 "그 자리 색을 진하게"',
 '<div class="row"><div class="col">' +
 '<div class="lbox"><div class="bt">분홍 머리 위의 선 색</div>' +
 chain('검정 선', sw((0.1, 0.1, 0.1), '예전 느낌')) +
 chain('지금', sw(hair, '머리'), op('×'), sw((0.4, 0.36, 0.42), '선 색'), op('×'), '<b>1.3</b>', op('='), sw([min(1, h * c * 1.3) for h, c in zip(hair, (0.4, 0.36, 0.42))], '진한 분홍')) + '</div>' +
 '<img src="img/cmp_oc_c.jpg" style="height:66mm;margin-top:6px"><div class="cap">선 밝기 ×1 / ×1.8 / ×2.6 (최종 ×1.3)</div>' +
 '</div><div class="col">' + code('CharToonOutlinePass.hlsl — 선 색', '''<span class="k">half4</span> base = <span class="n">SampleCharAlbedo</span>(input.uv);  <span class="c">// 그 자리 색</span>
<span class="k">half3</span> s = <span class="n">AdjustSaturation</span>(base.rgb, _OutlineSaturation);
<span class="k">half3</span> color = <span class="n">saturate</span>(s)
            * _OutlineColor.rgb              <span class="c">// (0.4, 0.36, 0.42)</span>
            * <span class="n">LookMul</span>(_LookCharLine).y;      <span class="c">// 밝기 1.3</span>''') +
 easy('원작 그림을 보면 테두리가 새까맣지 않고 <b>분홍 머리엔 진한 분홍, 피부엔 진한 살색</b>이다. 그래서 선 색을 "그 자리 색 × 어두운 색"으로 만든다.',
      '예전 값(×1)은 원색의 30~40% 밝기라 거의 검게 보였다 → ×1.3으로 살짝 밝혔다.') +
 pro('선형 공간에서 Color (0.4, 0.36, 0.42)는 약 (0.13, 0.11, 0.15) → 생각보다 훨씬 어둡다. 채도 ×1.4로 먼저 진하게 한 뒤 곱해 탁해지지 않게 했다.') + '</div></div>'))

# 3-3 안쪽 선
cell = lambda x, y, f, t1, t2='': '<rect x="%d" y="%d" width="130" height="70" rx="8" fill="%s" stroke="#8fa3c4" stroke-width="1.5"/><text class="xs" x="%d" y="%d" text-anchor="middle" font-weight="700">%s</text><text class="xs" x="%d" y="%d" text-anchor="middle">%s</text>' % (x, y, f, x + 65, y + 30, t1, x + 65, y + 48, t2)
svg_nb = '<svg viewBox="0 0 520 290">' + cell(195, 10, '#f2f2f2', '위: 캐릭터 밖', '→ 건너뜀') + cell(55, 100, '#ffd8cc', '왼쪽: 5° 차이', '1−cos = 0.004 → 선 X') + \
 '<rect x="195" y="100" width="130" height="70" rx="8" fill="#fff" stroke="#e03131" stroke-width="3"/><text class="t" x="260" y="132" text-anchor="middle">나</text><text class="xs" x="260" y="152" text-anchor="middle">거리 6.0m</text>' + \
 cell(335, 100, '#f2b8a8', '오른쪽: 50° 차이', '1−cos = 0.36 → 선 ○') + cell(195, 190, '#e9c2b6', '아래: 거리 6.3m', '0.3 &gt; 0.18 → 선 ○') + \
 '<text class="s" x="260" y="284" text-anchor="middle">상하좌우 이웃과 비교 (노멀 문턱 0.25 · 거리 문턱 3%)</text></svg>'
P.append(page('3부 · 외곽선', '3-3', '안쪽 선 — 다 그린 뒤 "옆 칸과 많이 다른 곳"에 선',
 '<div class="row"><div class="col">' + svg_nb +
 easy('그림자 인형 방식은 허벅지끼리 <b>딱 붙은 곳</b>에선 인형이 가려져 선이 안 생긴다.',
      '그래서 다 그린 뒤 픽셀마다 <b>옆 칸을 비교</b>한다. 면 방향이 확 꺾이거나(오른쪽) 거리가 확 달라지면(아래) 선을 긋고, 거의 같으면(왼쪽) 안 긋는다. 캐릭터 밖은 바깥 선 담당이라 건너뛴다(위).') +
 '</div><div class="col">' + code('CharLineComposite.shader — Frag()', '''<span class="k">for</span> (<span class="k">int</span> i = 0; i &lt; 4; i++) {
  <span class="k">float4</span> q = <span class="n">LOAD</span>(_CharLineTex, p + dirs[i]);   <span class="c">// 이웃</span>
  <span class="k">if</span> (q.a &lt;= 0 || q.a &lt; c.a) <span class="k">continue</span>;        <span class="c">// 밖 · 더 앞 → 건너뜀</span>
  <span class="k">float</span> nE = <span class="n">smoothstep</span>(0.25, 0.375, 1 - <span class="n">dot</span>(n, nq)); <span class="c">// 꺾임</span>
  <span class="k">float</span> dE = <span class="n">step</span>(0.03 * c.a, q.a - c.a);          <span class="c">// 거리 튐</span>
  edge = <span class="n">max</span>(edge, <span class="n">max</span>(nE, dE));
}
<span class="k">return</span> <span class="n">lerp</span>(1, lineColor, edge);   <span class="c">// 화면 색에 곱할 값</span>''') +
 pro('<b>CharLineFeature</b>(Renderer Feature, Render Graph): ① LightMode "CharLineNormals" 패스만 그려 캐릭터 전용 버퍼(RGBA16F: 노멀 옥타 인코딩 · 재질 가중치 · 뷰 깊이) → ② 후처리 직전 전체 화면 1회 합성.',
     '결과는 <b>곱하기 블렌드</b>(Blend DstColor Zero): 1이면 그대로, 선이면 화면 색 × 선 색 → 피부 위는 진한 살색. 50° 예: 1−cos50° = 0.357 → smoothstep → 0.95.') + '</div></div>'))

# =============== 4부 AA ===============
aa = '<svg viewBox="0 0 640 260">' + MARK
for i in range(10):
    for j in range(6):
        x, y = 10 + i * 26, 20 + j * 26
        cx, cy = x + 13, y + 13
        inside = cy > 20 + 156 - (cx - 10) * 0.55
        aa += '<rect x="%d" y="%d" width="26" height="26" fill="%s" stroke="#d5dbe6"/>' % (x, y, '#5c3d3d' if inside else '#fff')
aa += '<line x1="10" y1="176" x2="270" y2="33" stroke="#e03131" stroke-width="2"/><text class="s" x="140" y="200" text-anchor="middle">칸 단위로 칠하니 계단</text>'
aa += '<rect x="330" y="20" width="120" height="120" fill="#fff" stroke="#8fa3c4" stroke-width="2"/><polygon points="330,140 450,20 450,140" fill="#5c3d3d" opacity=".85"/>'
for (sx, sy, ins) in [(360, 50, False), (420, 50, True), (360, 110, True), (420, 110, True)]:
    aa += '<circle cx="%d" cy="%d" r="7" fill="%s" stroke="#e03131" stroke-width="2"/>' % (sx, sy, '#e03131' if ins else '#fff')
aa += '<text class="s" x="390" y="160" text-anchor="middle">MSAA: 한 칸에 4점 → 3점 걸림</text><text class="s" x="390" y="178" text-anchor="middle">→ 75%만큼 섞은 색</text>'
aa += '<rect x="500" y="40" width="40" height="40" fill="#5c3d3d"/><rect x="540" y="40" width="40" height="40" fill="#fff" stroke="#d5dbe6"/><rect x="500" y="80" width="40" height="40" fill="#5c3d3d"/><rect x="540" y="80" width="40" height="40" fill="#a38d8d"/>'
aa += '<text class="s" x="560" y="146" text-anchor="middle">SMAA: 다 그린 뒤</text><text class="s" x="560" y="164" text-anchor="middle">경계 칸을 흐림</text></svg>'
P.append(page('4부 · 계단 현상', '4-1', '왜 계단이 생기고, 어떻게 지우나',
 '<div style="width:72%;margin:0 auto">' + aa + '</div>' + '<div class="row"><div class="col">' + easy('칸(픽셀)은 "선 안이냐 밖이냐" <b>둘 중 하나로만</b> 칠해져서 비스듬한 선이 계단이 된다.',
      '<b>MSAA</b>: 한 칸 안에 점 4개를 찍어 몇 개가 걸렸는지로 색을 섞는다. 외곽선처럼 <b>모양 테두리</b>에 강하다.',
      '<b>SMAA</b>: 다 그린 그림에서 경계를 찾아 살짝 흐린다. 셰이더가 만든 <b>안쪽 경계</b>까지 잡는다.',
      '<b>TAA</b>: 매 프레임 카메라를 아주 조금 흔들어 여러 장을 평균낸다. 가장 부드럽지만 움직이면 잔상.') +
 pro('PC_RPAsset MSAA 4x(불투명 패스 멀티샘플) + 카메라 SMAA High(후처리). 모션 벡터 패스는 외곽선과 같은 CharOutlinePush로 현재 · 이전 위치를 둘 다 부풀려 선 영역도 캐릭터 움직임을 갖게 했다.') +
 '</div><div class="col">' + lbox('우리 선택: MSAA 4x + SMAA', [('1px 선은 AA로도 못 살린다', '선이 칸보다 가늘면 걸렸다 안 걸렸다 → 끊김. 그래서 선을 1.5px로'),
   ('서 있어도 계단이 기어감', '한 프레임 AA는 "프레임 사이" 흔들림을 못 막음 → TAA 시험'),
   ('TAA는 선이 깜빡였다', '캐릭터의 "지난 위치"(모션 벡터)가 없어서 → 외곽선까지 덮는 MotionVectors 패스 작성'),
   ('최종 결정', '선명함을 위해 MSAA 4x + SMAA, 약간의 흔들림은 감수. MotionVectors 패스는 남겨 둠')]) + '</div></div>'))

# =============== 5부 맵 ===============
wrap = lambda th: max(0, (math.cos(math.radians(th)) + 0.3) / 1.3)
pl_wrap = plot(470, 260, 0, 180, [(lambda t: max(0, math.cos(math.radians(t))), '#adb5bd', 2.5), (wrap, '#2b8a3e', 3)],
               [(0, '0°'), (90, '90°'), (180, '180°')], xlabel='해와 노멀 사이 각도', ylabel='빛 받는 양',
               legend=[('#adb5bd', 'Lambert'), ('#2b8a3e', '감싼 Lambert (0.3)')])
bar = '<svg viewBox="0 0 470 260">'
bar += '<text class="t" x="235" y="18" text-anchor="middle">흰 벽 결(0.6 · 0.7 · 0.8) × 해</text>'
for gi, (mx, col, lab) in enumerate([(1.7, '#e03131', '해 상한 1.7'), (1.3, '#2b8a3e', '해 상한 1.3')]):
    for k, v in enumerate((0.6, 0.7, 0.8)):
        val = v * mx; h = min(val, 1) * 150
        x = 40 + gi * 220 + k * 50
        bar += '<rect x="%d" y="%g" width="38" height="%g" fill="%s" opacity=".85"/>' % (x, 210 - h, h, col)
        bar += '<text class="xs" x="%d" y="%g" text-anchor="middle">%.2f</text>' % (x + 19, 205 - h, val)
    bar += '<text class="s" x="%d" y="232" text-anchor="middle" font-weight="700">%s</text>' % (40 + gi * 220 + 69, lab)
bar += '<line x1="30" y1="60" x2="460" y2="60" stroke="#1a1c22" stroke-dasharray="5 4"/><text class="xs" x="235" y="36" text-anchor="middle">점선 = 1.0 = 화면 최대 밝기 (넘으면 잘림)</text>'
bar += '<text class="xs" x="235" y="252" text-anchor="middle">1.7은 셋 다 잘려 결이 사라지고, 1.3은 결이 남는다</text></svg>'
P.append(page('5부 · 맵 셰이더와 그림자', '5-1', '맵 셰이더 MapSoft — 부드러운 명암, 흰 면을 살리기',
 '<div class="row"><div class="col">' + pl_wrap + '</div><div class="col">' + bar + '</div></div>' +
 '<div class="row"><div class="col">' + easy('배경은 캐릭터처럼 칼같이 끊지 않고 <b>부드럽게</b> 칠한다. 빛이 등진 쪽으로 <b>조금 감겨 들어가게</b> 해서(초록 곡선) 그늘 쪽도 납작하게 죽지 않는다.',
      '해가 너무 세면 흰 벽이 전부 <b>최대 밝기에서 잘려</b> 무늬가 사라진다. 해 상한을 1.3으로 낮춰 벽의 결을 살렸더니 주변 강조색이 더 쨍해 보였다.') +
 '</div><div class="col">' + pro('감싼(Wrap) Lambert = (N·L + w) / (1 + w), w = 0.3 → 그 뒤 smoothstep(0.35 ± 0.2)로 한 번 부드럽게 접는다(반셀).',
     '톤매핑 없이 HDR 값이 1을 넘으면 화면에서 잘린다. 맵 채도 ×1.2는 보조 — 측정해 보니 평균 채도는 이미 원작보다 높았고(0.26 vs 0.21) 문제는 흰 면 잘림이었다.') + '</div></div>'))

brick = (0.6, 0.38, 0.32)
P.append(page('5부 · 맵 셰이더와 그림자', '5-2', '그림자 색 — 캐릭터와 맵의 물감을 나눴다',
 '<div class="row"><div class="col">' +
 '<div class="lbox"><div class="bt">벽돌 하나로 비교</div>' +
 chain('햇빛', sw(brick, '벽돌'), op('×'), sw((1, 0.96, 0.88), '해'), op('='), sw((0.6, 0.365, 0.282))) +
 chain('예전 그늘', sw(brick), op('×'), sw((0.825, 0.783, 0.91), '보라 · 연함'), op('='), sw((0.495, 0.298, 0.291), '거의 안 어두움')) +
 chain('지금 그늘', sw(brick), op('×'), sw((0.54, 0.56, 0.62), '진한 회색'), op('='), sw((0.324, 0.213, 0.198), '확실히 어두움')) + '</div>' +
 '<img src="img/cmp_sh_map.jpg" style="height:52mm;margin-top:6px"><div class="cap">예전(보라) / 중립 회색 / 진한 회색(채택)</div>' +
 '</div><div class="col">' + easy('예전엔 캐릭터 그림자와 맵 그림자가 <b>물감 하나</b>를 같이 썼다. 캐릭터에 맞춰 <b>연한 보라</b>를 쓰니 맵 그늘이 어두워지지 않고 보라로만 물들었다.',
      '지금은 물감을 둘로 나눴다 — 캐릭터는 연한 보라 그대로, 맵은 <b>진한 회색</b>. 원작 그늘처럼 햇빛 면의 약 60%로 어둡다.') +
 code('MapSoftInput.hlsl', '''<span class="k">half3</span> <span class="n">GetShadowColor</span>() {
  <span class="c">// LookSettings가 켜져 있으면 맵 전용 그림자 색, 아니면 재질 값</span>
  <span class="k">return</span> <span class="n">lerp</span>(_ShadowColor.rgb * _ShadowBrightness,
              _LookMapShadow.rgb, _LookMapShadow.a * _LookActive);
}''') +
 pro('원작 측정: 차 밑 그늘 (62, 64, 70) vs 아스팔트 (103, 107, 126) → 약 0.6배 · 거의 무채색. 맵 그림자 채도 1.5 → 1.0, 그늘 경계 분홍 띠 0.4 → 0도 같이 정리.',
     '"색"과 "밝기"를 한 슬라이더로 묶었던 게 원인 → 캐릭터 전용(_LookShadowTint · _LookShadow)과 맵 전용(_LookMapShadow)으로 분리.') + '</div></div>'))

# =============== 6부 조절 구조 ===============
svg_board = '<svg viewBox="0 0 640 260">' + MARK + '''
<rect x="10" y="40" width="170" height="150" rx="14" fill="#fff" stroke="#1a1c22" stroke-width="2.5"/>
<text class="t" x="95" y="66" text-anchor="middle">LookSettings</text>
<text class="s" x="26" y="92">캐릭터 채도 1.05</text><text class="s" x="26" y="114">외곽선 밝기 1.3</text><text class="s" x="26" y="136">맵 그림자 색</text><text class="s" x="26" y="158">피부 보정 1</text>
<text class="xs" x="95" y="182" text-anchor="middle">슬라이더</text>
<line x1="180" y1="115" x2="236" y2="115" stroke="#475570" stroke-width="2.5" marker-end="url(#ar)"/>
<rect x="240" y="20" width="160" height="190" rx="14" fill="#fff8e1" stroke="#f2c94c" stroke-width="2.5"/>
<text class="t" x="320" y="46" text-anchor="middle">게시판 (전역값)</text>
<text class="xs" x="256" y="72">_LookActive = 1</text><text class="xs" x="256" y="92">_LookChar</text><text class="xs" x="256" y="112">_LookCharLine</text><text class="xs" x="256" y="132">_LookMapShadow</text><text class="xs" x="256" y="152">_LookCharSkin …</text>
<text class="xs" x="320" y="196" text-anchor="middle">Shader.SetGlobal</text>
<g stroke="#475570" stroke-width="2.5" marker-end="url(#ar)"><line x1="400" y1="70" x2="456" y2="50"/><line x1="400" y1="115" x2="456" y2="115"/><line x1="400" y1="160" x2="456" y2="180"/></g>
<rect x="460" y="24" width="170" height="46" rx="12" fill="#fff4ec" stroke="#e8590c" stroke-width="2"/><text class="s" x="545" y="52" text-anchor="middle" font-weight="700">CharToon 재질 101개</text>
<rect x="460" y="92" width="170" height="46" rx="12" fill="#ebfbee" stroke="#2b8a3e" stroke-width="2"/><text class="s" x="545" y="120" text-anchor="middle" font-weight="700">MapSoft 재질 3개</text>
<rect x="460" y="160" width="170" height="46" rx="12" fill="#fff1f1" stroke="#e03131" stroke-width="2"/><text class="s" x="545" y="188" text-anchor="middle" font-weight="700">안쪽 선 합성</text>
<text class="xs" x="320" y="248" text-anchor="middle">LookRig 프리팹(해 + 볼륨 + LookSettings) 하나를 빌드 씬 6개 · LookDev에 배치</text>
</svg>'''
P.append(page('6부 · 조절 구조', '6-1', '값은 한 곳에서 — 슬라이더 → 게시판 → 모든 셰이더',
 '<div style="width:70%;margin:0 auto">' + svg_board + '</div>' + '<div class="row"><div class="col">' + code('CharToonInput.hlsl — 안전장치 LookMul', '''<span class="k">half4</span> <span class="n">LookMul</span>(<span class="k">half4</span> v) {
  <span class="k">return</span> <span class="n">lerp</span>(<span class="k">half4</span>(1,1,1,1), v, _LookActive);
}
<span class="c">// 쓰는 쪽: 재질 값 × 배율</span>
_ShadowSaturation * <span class="n">LookMul</span>(_LookChar).y''') +
 '<table class="t1" style="margin-top:6px"><tr><th>_LookActive</th><th>슬라이더 v</th><th>LookMul 결과</th><th>뜻</th></tr><tr><td>1 (켜짐)</td><td>1.2</td><td>1.2</td><td>재질 값 × 1.2</td></tr><tr><td>0 (LookRig 없음)</td><td>1.2</td><td>1.0</td><td>재질 값 그대로</td></tr></table>' +
 '</div><div class="col">' + easy('색감 손잡이를 재질 101개에 흩어두지 않고 <b>LookSettings 하나</b>에 모았다. 손잡이를 돌리면 모든 셰이더가 보는 <b>게시판</b>에 숫자가 적히고, 셰이더는 자기 값에 그 숫자를 <b>곱한다</b>.',
      'LookRig가 없는 씬에선 게시판이 "꺼짐"이라 셰이더는 <b>1을 곱한다</b>(= 아무것도 안 바꿈). 실수로 빠져도 화면이 깨지지 않는다.') +
 pro('배율로 곱하므로 재질마다 다른 값(머리 그림자 채도 1.0 · 몸 1.1)은 유지된다. 숫자 배율은 SetGlobalVector(색 공간 변환 없음), 색은 SetGlobalColor(감마→선형). 배율 1 vs 끔 = 픽셀 차이 0을 캡처로 확인.',
     '적용 범위: 씬 Main Camera 6개 · Select/정보창 모델 카메라(렌더 텍스처, 후처리 알파 유지) · EX 컷인 카메라 12개. 컷인 배경 메시는 그림자 드리우기 Off(호시노가 통째로 그늘지던 원인).') + '</div></div>'))

# =============== 7부 결과 ===============
P.append(page('7부 · 결과와 바뀐 과정', '7-1', '시작 전과 최종',
 '<div class="row"><div class="col"><img src="img/before_game.jpg" style="height:80mm"><div class="cap">시작 전 — 후처리 없음 · 캐릭터 밝은 면 1.3배 · 보라 그늘</div></div>'
 '<div class="col"><img src="img/final_game.jpg" style="height:80mm"><div class="cap">최종 — 원색 캐릭터 · 진한 무채색 그늘 · 자리 색 외곽선</div></div></div>'
 '<div class="row" style="margin-top:8px"><div class="col"><img src="img/cmp_il_close.jpg" style="height:62mm"><div class="cap">안쪽 선 끔 / 켬</div></div>'
 '<div class="col"><img src="img/cmp_skin_fix2.jpg" style="height:62mm"><div class="cap">피부 보정 전 / 후 (G−B 24 → 18)</div></div></div>'))

timeline = [('목표', '컨셉아트 → 블루 아카이브 인게임 화면 → 원작 캡처와 숫자 비교'),
            ('맵 조명', '원본 라이트맵 재사용 불가 → 실시간 해 + SSAO · 구운 데이터 삭제'),
            ('맵 셰이더', 'Lit → 툰(MapToon) → 부드러운 MapSoft → 해 상한 1.3 · 맵 전용 진한 그늘'),
            ('캐릭터 셰이더', '직접 작성 → 마스크 sRGB 수정 → 조명 합 상한 → 원색 밝은 면 → 피부 보정 → 그라데이션 경계'),
            ('외곽선', '1px → 1.5px(1080p 기준) → (가까울수록 굵게: 기각) → 화면 공간 안쪽 선 → 자리 색 ×1.3'),
            ('AA', '없음 → SMAA → +MSAA 4x → TAA 시험(+모션 벡터) → MSAA 4x + SMAA'),
            ('조절 구조', 'LookSettings → LookRig 프리팹 → 비어 있던 볼륨 재생성 → 모든 씬 · 컷인 적용')]
P.append(page('7부 · 결과와 바뀐 과정', '7-2', '바뀐 과정 한눈에 (자세한 이유: Shader_History.md)',
 '<table class="t1"><tr><th style="width:16%">축</th><th>흐름</th></tr>' + ''.join('<tr><td><b>%s</b></td><td>%s</td></tr>' % t for t in timeline) + '</table>' +
 '<div class="row" style="margin-top:8px"><div class="col">' + lbox('반복된 교훈', [('원인이 여럿이면 하나씩 끄기로는 안 잡힌다', '조합으로 꺼 볼 것 (노노미 머리 얼룩)'),
   ('값을 바꾼 뒤 파일에 저장됐는지 확인', '저장 안 된 값 · 하위 에셋 누락이 두 번 문제를 만들었다'),
   ('"색"과 "밝기"를 한 손잡이로 묶지 말 것', '캐릭터용 연한 그림자가 맵까지 번졌다'),
   ('눈대중 대신 측정', '피부 G−B · 그늘 비율처럼 숫자로 맞추면 "조금 더/덜"을 설명할 수 있다')]) +
 '</div><div class="col">' + easy('처음부터 정답을 안 게 아니라, <b>보고 → 재고 → 원인 찾고 → 고치는</b> 걸 반복했다. 문서의 모든 값은 그 과정에서 비교 캡처와 측정으로 고른 것이다.') +
 pro('실험 기록 원문: LookDev.md 실험 1~17 · 축별 변천: Shader_History.md · 코드: Assets/Shaders/(CharToon · MapSoft · CharLine), Assets/Scripts/Rendering/(CharLineFeature · LookSettings).') + '</div></div>'))

doc = '<!DOCTYPE html><html lang="ko"><head><meta charset="utf-8"><title>셰이더로 블루 아카이브 느낌 만들기 — 룩데브 설명서</title><style>' + CSS + '</style></head><body>' + '\n'.join(P) + '</body></html>'
doc = doc.replace('<code>', '<b style="font-family:Consolas,monospace">').replace('</code>', '</b>')
open(OUT, 'w', encoding='utf-8').write(doc)
print('pages', len(P))
