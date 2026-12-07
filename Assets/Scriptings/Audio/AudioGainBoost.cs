// AudioGainBoost.cs —— 把某个 AudioSource 的音量"往大里推"。
//
// 为什么要自己算：Unity 的 AudioSource.volume 被限制在 0~1，
// 视频自带的音轨如果混得偏小，光调 volume 是补不回来的（调到 1 也还是原来那么小）。
// OnAudioFilterRead 拿到的是"送进混音之前"的采样，直接乘一个增益就能超过 1 倍；
// 再配一层软削波（tanh），避免放大后硬削爆音。
//
// 用法：挂在**和 AudioSource 同一个 GameObject** 上
//（Unity 只把同物体上 AudioSource 的音频喂给这个回调）。
// 注意：OnAudioFilterRead 跑在音频线程，里面只能做纯数学，不能碰 Unity 对象。

using UnityEngine;

[DisallowMultipleComponent]
public class AudioGainBoost : MonoBehaviour
{
    [Header("增益")]
    [Tooltip("增益倍数：1 = 原样，2 ≈ +6dB，3.16 ≈ +10dB")]
    [Range(0.5f, 8f)]
    public float gain = 1f;

    [Header("软削波")]
    [Tooltip("超过阈值的部分用 tanh 压回去，避免硬削爆音")]
    public bool softClip = true;

    [Tooltip("从多大振幅开始软削波")]
    [Range(0.5f, 0.99f)]
    public float clipStart = 0.92f;

    /// <summary>当前实际生效的增益（调试用）</summary>
    public float Gain
    {
        get { return gain; }
        set { gain = Mathf.Clamp(value, 0.5f, 8f); }
    }

    private void OnAudioFilterRead(float[] data, int channels)
    {
        if (data == null || data.Length == 0)
        {
            return;
        }

        float g = gain;
        if (Mathf.Abs(g - 1f) < 0.0001f && !softClip)
        {
            return;
        }

        float start = Mathf.Clamp(clipStart, 0.5f, 0.99f);
        float span = 1f - start;

        for (int i = 0; i < data.Length; i++)
        {
            float v = data[i] * g;

            if (softClip)
            {
                if (v > start)
                {
                    v = start + span * (float)System.Math.Tanh((v - start) / span);
                }
                else if (v < -start)
                {
                    v = -start - span * (float)System.Math.Tanh((-v - start) / span);
                }
            }

            data[i] = Mathf.Clamp(v, -1f, 1f);
        }
    }
}
