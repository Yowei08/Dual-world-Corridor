"""
make_boss_ready_music.py —— Boss 登场（BossReady 视频）10 秒配乐生成器

用途：和 BossReady 入场视频叠播的背景配乐，长度对齐视频（10.04s → 这里做 10.0s）。
风格：机械巨像苏醒 —— 低频轰鸣 + 军鼓/太鼓脉冲 + 上升 riser + 收尾金属撞击。

可复现参数集中在下面 CONFIG 里，改完直接重跑即可。

用法：
  python make_boss_ready_music.py <输出路径.wav>
"""

import sys
import wave
import numpy as np

# ---------------------------------------------------------------- 参数
CONFIG = dict(
    duration=10.0,        # 秒（视频 10.04s，留 0.04s 余量）
    sample_rate=48000,
    channels=2,
    seed=20261207,
    peak=0.89,            # 峰值（留 headroom，避免和视频音轨叠加后削顶）
)

SR = CONFIG["sample_rate"]
DUR = CONFIG["duration"]
N = int(SR * DUR)
T = np.arange(N) / SR


def env_adsr(n, a=0.01, d=0.1, s=0.7, r=0.2):
    """简化包络：起音/衰减/保持/释放"""
    e = np.ones(n) * s
    na, nd, nr = int(a * SR), int(d * SR), int(r * SR)
    na, nd, nr = max(1, na), max(1, nd), max(1, nr)
    if na + nd + nr >= n:
        k = n // 3
        na = nd = nr = max(1, k)
    e[:na] = np.linspace(0.0, 1.0, na)
    e[na:na + nd] = np.linspace(1.0, s, nd)
    e[n - nr:] = np.linspace(e[n - nr], 0.0, nr)
    return e


def lowpass(x, cutoff, order=2):
    """一阶/二阶低通（FFT 近似，够用）"""
    if cutoff >= SR / 2:
        return x
    spec = np.fft.rfft(x)
    freqs = np.fft.rfftfreq(len(x), 1.0 / SR)
    resp = 1.0 / np.sqrt(1.0 + (freqs / cutoff) ** (2 * order))
    return np.fft.irfft(spec * resp, n=len(x))


def highpass(x, cutoff, order=2):
    spec = np.fft.rfft(x)
    freqs = np.fft.rfftfreq(len(x), 1.0 / SR)
    resp = 1.0 - 1.0 / np.sqrt(1.0 + (freqs / cutoff) ** (2 * order))
    return np.fft.irfft(spec * resp, n=len(x))


def place(buf, sig, start_sec):
    """把 sig 叠加到 buf 的 start_sec 处（超界自动裁剪）"""
    i = int(start_sec * SR)
    if i >= len(buf):
        return
    n = min(len(sig), len(buf) - i)
    buf[i:i + n] += sig[:n]


def drum_hit(level=1.0, f0=54.0, decay=0.42):
    """太鼓：低频正弦下滑 + 噪声击打"""
    n = int(SR * decay)
    t = np.arange(n) / SR
    body = np.sin(2 * np.pi * (f0 * np.exp(-t * 7) + f0 * 0.55) * t)
    body *= np.exp(-t * 11.0)
    click = np.random.RandomState(7).randn(n) * np.exp(-t * 90.0) * 0.35
    sig = (body + click) * 0.9 * level
    return sig * env_adsr(n, a=0.002, d=0.05, s=0.95, r=0.22)


def metal_hit(level=1.0, base=228.0, decay=2.0):
    """金属撞击（非谐泛音）"""
    n = int(SR * decay)
    t = np.arange(n) / SR
    ratios = [1.0, 2.41, 3.83, 5.17, 6.71]
    amps = [1.0, 0.62, 0.42, 0.28, 0.18]
    sig = np.zeros(n)
    for r, a in zip(ratios, amps):
        sig += a * np.sin(2 * np.pi * base * r * t + np.random.RandomState(int(r * 10)).rand()).astype(np.float64)
    sig *= np.exp(-t * (2.4 / decay))
    return sig * 0.30 * level


def noise_riser(level=1.0, dur=2.2, f_lo=300.0, f_hi=4200.0):
    """上升噪声：带通中心随时间上移 + 音量渐强"""
    n = int(SR * dur)
    t = np.arange(n) / SR
    noise = np.random.RandomState(11).randn(n)
    # 用三段不同低通的混合模拟带通上移
    out = np.zeros(n)
    seg = n // 6
    for k in range(6):
        f = f_lo * (f_hi / f_lo) ** (k / 5.0)
        a, b = k * seg, (k + 1) * seg if k < 5 else n
        part = lowpass(noise[a:b], f)
        part = highpass(part, f * 0.4)
        out[a:b] = part
    grow = (t / dur) ** 1.8
    return out * grow * 0.42 * level


def ostinato(level=1.0, freq=110.0, dur=5.4, step=0.25):
    """低音弦乐式八分音符脉冲（D 小调）"""
    out = np.zeros(int(SR * (dur + 0.3)))
    pattern = [1.0, 0.0, 1.0, 0.0, 1.0, 1.0, 0.0, 1.0]   # 8 步
    steps = int(dur / step)
    for i in range(steps):
        if pattern[i % len(pattern)] < 0.5:
            continue
        n = int(SR * step * 1.6)
        t = np.arange(n) / SR
        f = freq * (2 ** ((i % 4) // 2) * 0)      # 保持基频
        saw = 2.0 * ((t * f) % 1.0) - 1.0          # 锯齿波
        sig = lowpass(saw, 900.0) * np.exp(-t * 9.0)
        sig *= env_adsr(n, a=0.004, d=0.06, s=0.8, r=0.06)
        place(out, sig * 0.22 * level, i * step)
    return out


def main():
    out_path = sys.argv[1] if len(sys.argv) > 1 else "BossReady_Intro_Music.wav"
    rng = np.random.RandomState(CONFIG["seed"])
    np.random.seed(CONFIG["seed"])

    mix = np.zeros(N)

    # ① 低频轰鸣：41Hz(D1)+55Hz(A1)+82Hz(E2)，前 9s 缓慢涌动
    drone = np.zeros(N)
    for f, a in [(41.2, 0.55), (55.0, 0.32), (82.4, 0.18)]:
        drone += a * np.sin(2 * np.pi * f * T + rng.rand() * 6.28)
    swell = np.clip(T / 2.5, 0, 1) * (0.55 + 0.45 * np.sin(2 * np.pi * 0.12 * T))
    drone *= swell * 0.30
    mix += drone

    # ② 太鼓脉冲：1.0s 起，越往后越密，到 6.4s 收
    hits = [1.00, 1.75, 2.50, 3.25, 4.00, 4.50, 4.75, 5.00, 5.25, 5.50, 5.75, 6.00, 6.20, 6.35]
    for i, h in enumerate(hits):
        lvl = 0.45 + 0.55 * (i / (len(hits) - 1.0))
        place(mix, drum_hit(lvl), h)

    # ③ 低音脉冲（1.0~6.4s）
    place(mix, ostinato(1.0, 110.0, 5.4, 0.25), 1.0)

    # ④ 上升 riser（6.4~8.6s）
    place(mix, noise_riser(1.0, 2.2), 6.4)

    # ⑤ 收尾重击 + 金属音（8.6s 与 8.62s）
    place(mix, drum_hit(1.35, 46.0, 1.6), 8.60)
    place(mix, metal_hit(1.0, 228.0, 1.35), 8.62)
    place(mix, metal_hit(0.55, 342.0, 1.0), 8.64)

    # ⑥ 尾音：8.6s 之后低频慢慢衰减到 10s，避免硬切
    tail = np.ones(N)
    tix = np.arange(N) / SR
    fade = np.clip((DUR - tix) / 1.0, 0, 1) ** 1.2
    tail = np.where(tix > 8.6, fade, 1.0)
    mix *= tail

    # ⑦ 整体淡入（避免 0 秒爆音）
    fi = np.clip(tix / 0.12, 0, 1)
    mix *= fi

    # ⑧ 归一化到目标峰值 + 立体声轻微展宽
    peak = np.max(np.abs(mix))
    if peak > 1e-6:
        mix = mix / peak * CONFIG["peak"]

    left = mix.copy()
    right = np.roll(mix, int(0.006 * SR)) * 0.97      # 6ms 偏移做轻微宽度
    right[:int(0.006 * SR)] = 0.0

    stereo = np.stack([left, right], axis=1)
    pcm = np.clip(stereo, -1.0, 1.0)
    pcm16 = (pcm * 32767.0).astype(np.int16)

    with wave.open(out_path, "wb") as w:
        w.setnchannels(CONFIG["channels"])
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm16.tobytes())

    print("wrote %s  %.2fs  %d Hz  %d ch  peak=%.2f"
          % (out_path, DUR, SR, CONFIG["channels"], CONFIG["peak"]))


if __name__ == "__main__":
    main()
