using UnityEngine;

/// <summary>战斗音效 —— 脚本：Scriptings/Sounds/SFX/Combat｜文件：Resources/Sounds/SFX/Combat</summary>
public static class CombatSounds
{
    public const string BladeSlash = "SFX/Combat/SFX_Blade_Slash";
    public const string HitBreak = "SFX/Combat/SFX_Enemy_HitBreak";
    public const string ShieldBlock = "SFX/Combat/SFX_Enemy_ShieldBlock";
    public const string EnemyAlert = "SFX/Combat/SFX_Enemy_Alert";

    public static AudioSource PlayBladeSlash(float volume = 1f) => SoundKit.Play(BladeSlash, volume);

    public static AudioSource PlayHitBreak(float volume = 1f) => SoundKit.Play(HitBreak, volume);

    public static AudioSource PlayShieldBlock(float volume = 1f) => SoundKit.Play(ShieldBlock, volume);

    public static AudioSource PlayEnemyAlert(float volume = 0.9f) => SoundKit.Play(EnemyAlert, volume);
}
