using UnityEngine;

/// <summary>
/// Boss 与叙事音效 —— 脚本：Scriptings/Sounds/SFX/Boss｜文件：Resources/Sounds/SFX/BossNarrative
/// 两条素材都是"多段合一"，用 PlaySegment 按时间偏移取段。
/// </summary>
public static class BossSounds
{
    public const string BossAttacks = "SFX/BossNarrative/SFX_Boss_AttacksAndBreak";
    public const string FragmentAndBolt = "SFX/BossNarrative/SFX_Fragment_And_Bolt";

    public const float BossSlamOffset = 0f;
    public const float BossLaserOffset = 1.6f;
    public const float BossBreakOffset = 4.6f;

    public const float FragmentOffset = 0f;
    public const float TapeOffset = 2.4f;
    public const float BoltOffset = 3.0f;

    public static AudioSource PlayBossAttacks(float volume = 1f) => SoundKit.Play(BossAttacks, volume);

    public static AudioSource PlayBossSlam(float volume = 1f) => PlaySegment(BossAttacks, BossSlamOffset, volume);

    public static AudioSource PlayBossLaser(float volume = 1f) => PlaySegment(BossAttacks, BossLaserOffset, volume);

    public static AudioSource PlayBossBreak(float volume = 1f) => PlaySegment(BossAttacks, BossBreakOffset, volume);

    public static AudioSource PlayFragment(float volume = 1f) => PlaySegment(FragmentAndBolt, FragmentOffset, volume);

    public static AudioSource PlayTape(float volume = 1f) => PlaySegment(FragmentAndBolt, TapeOffset, volume);

    public static AudioSource PlayBolt(float volume = 1f) => PlaySegment(FragmentAndBolt, BoltOffset, volume);

    public static AudioSource PlayFragmentAndBolt(float volume = 1f) => SoundKit.Play(FragmentAndBolt, volume);

    /// <summary>多段素材按时间偏移起播</summary>
    public static AudioSource PlaySegment(string pathUnderSounds, float offsetSeconds, float volume = 1f)
    {
        AudioClip clip = SoundKit.Load(pathUnderSounds);

        if (clip == null)
        {
            return null;
        }

        AudioSource source = SoundKit.Play(clip, volume);

        if (source != null && offsetSeconds > 0.01f && offsetSeconds < clip.length)
        {
            source.time = offsetSeconds;
        }

        return source;
    }
}
