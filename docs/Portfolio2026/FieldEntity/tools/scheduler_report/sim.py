# 판단 예산 스케줄러 예측 시뮬레이션 — 맵 전체 약 2천 마리(원본 맵 슬롯 363 × 밀도 6 = 2,178)
#  python -B sim.py  (gen.py가 import해서 씀, 단독 실행 시 요약 출력)
#  입력: ../maps/original.json(스포너 중심 · 슬롯 좌표), 하네스 ⓐ 팔 순회 경로(HarnessRoute.Sweep), LOD_Result 실측 계수.
#  몬스터는 집(슬롯)에 서 있다고 본다. 교전 몹이 플레이어를 따라오는 효과는 "원래대로 반경 RP"를 실측 비율에 맞춰 흡수한다.
import os, json, math
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
MAP = os.path.join(HERE, '..', 'maps', 'original.json')

# ---- 실측 계수 (개발 빌드 2026-10-13, LOD_Result · CostOff_Result) ---------------------------------
FIXED_US = 1110.0        # 고정 비용 (×8 직선 절편 1.11ms)
FULL_US = 15.4           # 원래대로 도는 몹 1마리 (×8 LOD 켬, 화면 안 · 교전)
FULL_NOLOD_US = 15.8     # 같은 몹, LOD 끔
IDLE_NOLOD_US = 9.18     # 화면 밖 · 가만히 있는 몹, LOD 끔 (×8)
RED_US = 3.84            # 같은 몹, 지금 LOD (판단 8프레임에 한 번 · Animator · HP바 끔) (×8)
BT_US = 4.14             # 판단(행동 트리) 1회 — 끄기 실험 ×4: 11.81 − 7.67 (가정: 대기 몹도 같은 값)
LOD_INTERVAL = 8
FLOOR_US = RED_US - BT_US / LOD_INTERVAL   # 판단을 뺀 줄임 몹 바닥 = 3.32
SELECT_US = 0.1          # 스케줄러 우선순위 계산 · 고르기 (가정, 마리당)
MEASURED_FULL_RATIO = 1 - 56 / 216          # ×8 실측: 생존 216 중 줄임 56 → 원래대로 74%

DENSITY = 6
SPEED = 5.0
SWEEP = [(68, 93), (-5, 93), (-5, 55), (-70, 50), (-5, 48), (-5, 22), (66, 21), (-5, 21), (-5, 0), (-80, -3),
         (-5, -3), (-5, -22), (51, -22)]
ON_R, OFF_R = 20.0, 25.0
BUDGETS_MS = (0.5, 1.0, 2.0)
BANDS = ((0, 25), (25, 50), (50, 100), (100, 999))
BAND_NAMES = ('25m 안', '25~50m', '50~100m', '100m 밖')
FPS144, FPS60 = 1000 / 144, 1000 / 60


def load_map(density=DENSITY):
    d = json.load(open(MAP, encoding='utf-8'))
    centers, slots, owner = [], [], []
    for i, s in enumerate(d['spawners']):
        centers.append((s['pos'][0], s['pos'][2]))
        for k in s['kids']:
            ox, oz = k[0], k[2]
            slots.append((ox, oz)); owner.append(i)
            for c in range(1, density):   # MonsterSpawner.TryCopyPosition 과 같은 해바라기 나선 (NavMesh 보정 생략)
                r = 1.1 * math.sqrt(c); a = math.radians(c * 137.508)
                slots.append((ox + math.cos(a) * r, oz + math.sin(a) * r)); owner.append(i)
    return np.array(centers), np.array(slots), np.array(owner)


def path_points(step):
    pts = []
    for (ax, az), (bx, bz) in zip(SWEEP, SWEEP[1:]):
        n = max(1, int(math.hypot(bx - ax, bz - az) / step))
        for j in range(n): pts.append((ax + (bx - ax) * j / n, az + (bz - az) * j / n))
    pts.append(SWEEP[-1])
    return np.array(pts)


class Walker:
    """경로를 속도 5m/s로 걷는다 — 프레임 시간만큼 전진."""
    def __init__(self):
        self.w = SWEEP; self.i = 0; self.p = np.array(SWEEP[0], float)
    def step(self, dist):
        while dist > 0 and self.i < len(self.w) - 1:
            tgt = np.array(self.w[self.i + 1], float); v = tgt - self.p; L = float(np.hypot(*v))
            if L <= dist: self.p = tgt; self.i += 1; dist -= L
            else: self.p = self.p + v / L * dist; dist = 0
        return self.i >= len(self.w) - 1


class Activation:
    """⑤ 거리: 스포너 중심이 20m 안이면 켬, 25m 밖이면 끔 (히스테리시스)."""
    def __init__(self, centers): self.c = centers; self.on = np.zeros(len(centers), bool)
    def update(self, p):
        d = np.hypot(*(self.c - p).T)
        self.on = np.where(d <= ON_R, True, np.where(d >= OFF_R, False, self.on))
        return self.on


def calibrate_rp():
    """존재 판정(⑤) · ×8에서 '원래대로' 비율이 실측 74%가 되는 반경 — 따라오는 교전 몹까지 흡수한 유효 반경."""
    centers, slots, owner = load_map(8)
    pts = path_points(0.5); act = Activation(centers)
    ons, ds = [], []
    for p in pts:
        on = act.update(p); m = on[owner]
        ons.append(m); ds.append(np.hypot(*(slots - p).T))
    lo, hi = 10.0, 30.0
    for _ in range(30):
        rp = (lo + hi) / 2
        full = sum(int((m & (d < rp)).sum()) for m, d in zip(ons, ds)); pres = sum(int(m.sum()) for m in ons)
        if full / pres < MEASURED_FULL_RATIO: lo = rp
        else: hi = rp
    return (lo + hi) / 2


def run(mode, rp, budget_ms=None, existence=False, seed=7):
    """mode: 'nolod' | 'lod' | 'sched'. 프레임마다: 플레이어 이동 → 누가 있나 · 누가 원래대로인가 → 판단 대상 고르기 → 프레임 시간.
    반환: 프레임별 (시각, 존재 수, 원래대로 수, 프레임 ms, 성분) + 판단 간격 기록(거리, 간격 ms)."""
    centers, slots, owner = load_map()
    n = len(slots); rng = np.random.default_rng(seed)
    act = Activation(centers); walker = Walker()
    last = -rng.uniform(0, 0.1, n)               # 마지막으로 판단한 시각(초) — 시작 엇갈림
    phase = np.arange(n) % LOD_INTERVAL          # 지금 LOD: 8프레임에 한 번, 엇갈린 위상
    k_cap = int(budget_ms * 1000 / BT_US) if budget_ms else 0
    t, f = 0.0, 0
    frames, gaps_d, gaps_ms = [], [], []
    while True:
        p = walker.p
        d = np.hypot(*(slots - p).T)
        present = act.update(p)[owner] if existence else np.ones(n, bool)
        full = present & (d < rp)
        red = present & ~full
        P, R = int(full.sum()), int(red.sum())

        think = full.copy()                      # 원래대로 몹은 매 프레임 판단 (예산 밖 보장)
        if mode == 'nolod':
            think |= red
            comp = (FIXED_US, P * FULL_NOLOD_US, R * IDLE_NOLOD_US, 0.0)
        elif mode == 'lod':
            think |= red & (phase == f % LOD_INTERVAL)
            comp = (FIXED_US, P * FULL_US, R * FLOOR_US, R * BT_US / LOD_INTERVAL)
        else:
            idx = np.flatnonzero(red)
            if len(idx) <= k_cap: chosen = idx
            else:
                score = (t - last[idx]) * (rp / np.maximum(d[idx], rp))   # 기다린 시간 × 가까울수록 큰 가중치
                chosen = idx[np.argpartition(-score, k_cap - 1)[:k_cap]]
            think[chosen] = True
            comp = (FIXED_US, P * FULL_US, R * (FLOOR_US + SELECT_US), len(chosen) * BT_US)
        ms = sum(comp) / 1000

        sel = think & red                        # 줄임 몹의 판단 간격만 기록 (원래대로 몹은 늘 1프레임)
        if t > 3.0 and sel.any():
            gaps_d.append(d[sel]); gaps_ms.append((t - last[sel]) * 1000)
        last[think] = t
        frames.append((t, int(present.sum()), P, ms) + tuple(c / 1000 for c in comp))
        t += ms / 1000; f += 1
        if walker.step(SPEED * ms / 1000): break
    gd = np.concatenate(gaps_d) if gaps_d else np.zeros(0)
    gm = np.concatenate(gaps_ms) if gaps_ms else np.zeros(0)
    return np.array(frames), gd, gm


def band_stats(gd, gm):
    out = []
    for lo, hi in BANDS:
        m = (gd >= lo) & (gd < hi)
        out.append((np.percentile(gm[m], 50), np.percentile(gm[m], 95), int(m.sum())) if m.any() else (np.nan, np.nan, 0))
    return out


def time_pct(ms, q):
    s = np.sort(ms); c = np.cumsum(s); return s[np.searchsorted(c, c[-1] * q / 100)]


def curve(rp_full, ns):
    """존재 수 N → 프레임 ms (원래대로 수는 2천 마리 시뮬 평균으로 고정)."""
    out = {}
    for name in ('nolod', 'lod', 'sched1'):
        ys = []
        for N in ns:
            P = min(rp_full, N); R = N - P
            if name == 'nolod': us = FIXED_US + P * FULL_NOLOD_US + R * IDLE_NOLOD_US
            elif name == 'lod': us = FIXED_US + P * FULL_US + R * RED_US
            else: us = FIXED_US + P * FULL_US + R * (FLOOR_US + SELECT_US) + min(1000.0, R * BT_US)
            ys.append(us / 1000)
        out[name] = np.array(ys)
    out['floor'] = np.array([(N - min(rp_full, N)) * FLOOR_US / 1000 for N in ns])
    return out


if __name__ == '__main__':
    rp = calibrate_rp(); print('RP', round(rp, 2))
    for label, kw in (('A ⑤ lod', dict(mode='lod', existence=True)), ('A ⑤ sched1', dict(mode='sched', budget_ms=1.0, existence=True)),
                      ('B nolod', dict(mode='nolod')), ('B lod', dict(mode='lod')),
                      ('B sched0.5', dict(mode='sched', budget_ms=0.5)), ('B sched1', dict(mode='sched', budget_ms=1.0)),
                      ('B sched2', dict(mode='sched', budget_ms=2.0))):
        fr, gd, gm = run(rp=rp, **kw)
        print(label, 'frames', len(fr), 'present', round(fr[:, 1].mean()), 'max', int(fr[:, 1].max()), 'full', round(fr[:, 2].mean(), 1),
              'p50', round(time_pct(fr[:, 3], 50), 2), 'p99', round(time_pct(fr[:, 3], 99), 2),
              'comp', [round(x, 2) for x in fr[:, 4:].mean(0)])
        if len(gd): print("   bands", [(a if a!=a else round(a), b if b!=b else round(b), c) for a, b, c in band_stats(gd, gm)])
