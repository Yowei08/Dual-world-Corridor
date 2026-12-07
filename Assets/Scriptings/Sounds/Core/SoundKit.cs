using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 音效播放内核 —— 脚本：Scriptings/Sounds/Core，音频：Resources/Sounds/SFX/…
///
/// 设计约束（按需求表「Unity 音频交付规范」）：
///  · BGM / 环境音走 Streaming，绝不解压进内存（避免上百 MB 卡死）
///  · 短音效走 DecompressOnLoad + PCM，保证按键零延迟
///  · 所有取用都做 null 保护：素材缺失时只警告，不允许影响游戏运行
///  · 只在真正调用时加载，不做任何开机预热
/// </summary>
public static class SoundKit
{
    public const string Root = "Sounds/";

    /// <summary>音效总线音量</summary>
    public static float SfxVolume { get; set; } = 0.9f;

    private static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();
    private static SoundKitHost host;

    private static SoundKitHost Host
    {
        get
        {
            if (host != null)
            {
                return host;
            }

            GameObject found = GameObject.Find("[SoundKit]");

            if (found == null)
            {
                found = new GameObject("[SoundKit]");
                Object.DontDestroyOnLoad(found);
            }

            host = found.GetComponent<SoundKitHost>();

            if (host == null)
            {
                host = found.AddComponent<SoundKitHost>();
            }

            return host;
        }
    }

    /// <summary>加载音频（带缓存）。找不到只警告，不抛异常</summary>
    public static AudioClip Load(string pathUnderSounds)
    {
        if (string.IsNullOrEmpty(pathUnderSounds))
        {
            return null;
        }

        if (cache.TryGetValue(pathUnderSounds, out AudioClip cached) && cached != null)
        {
            return cached;
        }

        AudioClip clip = Resources.Load<AudioClip>(Root + pathUnderSounds);

        if (clip == null)
        {
            Debug.LogWarning("[SoundKit] 缺少音频: Resources/" + Root + pathUnderSounds);
            return null;
        }

        cache[pathUnderSounds] = clip;
        return clip;
    }

    /// <summary>播一次性音效（短音效，DecompressOnLoad 已常驻，零延迟）</summary>
    public static AudioSource Play(string pathUnderSounds, float volume = 1f, float pitch = 1f)
    {
        AudioClip clip = Load(pathUnderSounds);
        return clip == null ? null : Play(clip, volume, pitch);
    }

    public static AudioSource Play(AudioClip clip, float volume = 1f, float pitch = 1f)
    {
        if (clip == null)
        {
            return null;
        }

        AudioSource source = Host.TakeSource();

        if (source == null)
        {
            return null;
        }

        // ★ 关键：复用音源前先撤掉它身上没完成的淡变 ★
        // 切世界时场景 BGM 会做交叉淡变，淡变任务每帧都在写 source.volume；
        // 如果这个音源被 TakeSource 拿去播 boss 攻击音，淡变会把音量继续压到目标值（常常是 0），
        // 表现就是"切世界之后攻击音效丢失"。
        Host.CancelFade(source);

        source.clip = clip;
        source.loop = false;
        source.pitch = Mathf.Clamp(pitch, 0.2f, 3f);
        source.volume = Mathf.Clamp01(volume) * SfxVolume;
        source.spatialBlend = 0f;
        source.Play();
        return source;
    }

    /// <summary>从多个变体里随机挑一个（脚步等，防听觉疲劳）</summary>
    public static AudioSource PlayRandom(string[] options, float volume = 1f, float pitchJitter = 0.06f)
    {
        if (options == null || options.Length == 0)
        {
            return null;
        }

        int index = Random.Range(0, options.Length);
        float pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
        return Play(options[index], volume, pitch);
    }

    /// <summary>建一条常驻音源（BGM / 环境音，配合 Streaming 使用）</summary>
    public static AudioSource CreateSource(string pathUnderSounds, float volume, bool loop)
    {
        AudioClip clip = Load(pathUnderSounds);

        if (clip == null)
        {
            return null;
        }

        AudioSource source = Host.NewSource();

        if (source == null)
        {
            return null;
        }

        source.clip = clip;
        source.loop = loop;
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.volume = Mathf.Clamp01(volume);

        // 常驻音源（BGM / 环境音）不参与一次性音效的复用，
        // 否则 SFX 会把正在淡变的 BGM 抢过来，或者被 BGM 的淡变压掉音量。
        Host.Reserve(source);

        return source;
    }

    /// <summary>音量淡变（真实时间，timeScale=0 也能淡）</summary>
    public static void FadeTo(AudioSource source, float target, float duration)
    {
        if (source == null || host == null)
        {
            return;
        }

        Host.StartFade(source, Mathf.Clamp01(target), duration);
    }

    /// <summary>取消某音源上未完成的淡变（压制时用，防止残留淡变把音量拉回来）</summary>
    public static void CancelFade(AudioSource source)
    {
        if (source == null || host == null)
        {
            return;
        }

        Host.CancelFade(source);
    }

    /// <summary>
    /// 预热：预建 N 条音源，并把它们的输出准备好。
    /// 不做这一步时，第一次 Play 会在同一帧里 AddComponent + 初始化音频源，
    /// 在低帧率场景下会表现为"第一声音效迟到"。
    /// </summary>
    public static void Warmup(int count = 8)
    {
        SoundKitHost h = Host;

        if (h == null)
        {
            return;
        }

        h.WarmupSources(Mathf.Clamp(count, 1, SoundKitHost.MaxPool));
    }

    /// <summary>音源池规模（调试用，确认没有无限增长）</summary>
    public static int PoolSize => Host.SourceCount;
}

/// <summary>音源池（运行时自动创建，只给 SoundKit 用；音源数量有上限）</summary>
public class SoundKitHost : MonoBehaviour
{

    private readonly List<AudioSource> pool = new List<AudioSource>();
    private readonly List<FadeTask> fades = new List<FadeTask>();

    // 常驻音源（BGM / 环境音）：一次性音效不许复用它们
    private readonly List<AudioSource> reserved = new List<AudioSource>();

    /// <summary>把音源标记成"常驻"，之后 TakeSource 不会再拿它播一次性音效</summary>
    public void Reserve(AudioSource source)
    {
        if (source != null && !reserved.Contains(source))
        {
            reserved.Add(source);
        }
    }

    private bool IsReserved(AudioSource source)
    {
        return source != null && reserved.Contains(source);
    }

    private class FadeTask
    {
        public AudioSource source;
        public float from;
        public float to;
        public float time;
        public float duration;
    }

    public int SourceCount => pool.Count;

    /// <summary>音源池上限（供 SoundKit 预热使用）</summary>
    public const int MaxPool = 16;

    /// <summary>预建音源，并让音频线程先把它们跑起来（消除首次播放延迟）</summary>
    public void WarmupSources(int count)
    {
        while (pool.Count < count)
        {
            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.loop = false;
            source.volume = 0f;

            // 用一段 1 采样的静音把音频源"点亮"，之后复用就没有初始化开销
            source.clip = AudioClip.Create("warmup", 256, 1, 44100, false);
            source.Play();
            source.Stop();
            source.clip = null;

            pool.Add(source);
        }
    }

    /// <summary>取一个空闲音源；池满时复用最早的那个（绝不无限新建）</summary>
    public AudioSource TakeSource()
    {
        for (int i = 0; i < pool.Count; i++)
        {
            // 常驻音源（BGM/环境音）和带未完成淡变的音源都不参与复用
            if (pool[i] != null && !pool[i].isPlaying && !IsReserved(pool[i]) && !HasFade(pool[i]))
            {
                return pool[i];
            }
        }

        // 第二遍：允许借用"带淡变但没在播"的（取用时会被 CancelFade 撤掉淡变）
        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i] != null && !pool[i].isPlaying && !IsReserved(pool[i]))
            {
                return pool[i];
            }
        }

        if (pool.Count >= MaxPool)
        {
            AudioSource oldest = pool[0];
            pool.RemoveAt(0);
            pool.Add(oldest);
            return oldest;
        }

        return NewSource();
    }

    private bool HasFade(AudioSource source)
    {
        for (int i = 0; i < fades.Count; i++)
        {
            if (fades[i].source == source) return true;
        }

        return false;
    }

    /// <summary>新建音源</summary>
    public AudioSource NewSource()
    {
        if (pool.Count >= MaxPool + 8)
        {
            return pool[0];
        }

        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        pool.Add(source);
        return source;
    }

    /// <summary>移除该音源的全部待执行淡变</summary>
    public void CancelFade(AudioSource source)
    {
        if (source == null)
        {
            return;
        }

        for (int i = fades.Count - 1; i >= 0; i--)
        {
            if (fades[i].source == source)
            {
                fades.RemoveAt(i);
            }
        }
    }

    public void StartFade(AudioSource source, float target, float duration)
    {
        if (source == null)
        {
            return;
        }

        for (int i = fades.Count - 1; i >= 0; i--)
        {
            if (fades[i].source == source)
            {
                fades.RemoveAt(i);
            }
        }

        if (duration <= 0.01f)
        {
            source.volume = target;
            return;
        }

        fades.Add(new FadeTask { source = source, from = source.volume, to = target, time = 0f, duration = duration });
    }

    private void Update()
    {
        if (fades.Count == 0)
        {
            return;
        }

        float dt = Time.unscaledDeltaTime;

        for (int i = fades.Count - 1; i >= 0; i--)
        {
            FadeTask task = fades[i];

            if (task.source == null)
            {
                fades.RemoveAt(i);
                continue;
            }

            task.time += dt;
            float t = Mathf.Clamp01(task.time / task.duration);
            task.source.volume = Mathf.Lerp(task.from, task.to, t);

            if (t >= 1f)
            {
                fades.RemoveAt(i);
            }
        }
    }
}