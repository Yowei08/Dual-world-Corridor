using UnityEngine;

/// <summary>世界切换音效 —— 脚本：Scriptings/Sounds/SFX/WorldSwitch｜文件：Resources/Sounds/SFX/DimensionSwitch</summary>
public static class WorldSwitchSounds
{
    public const string To2D = "SFX/DimensionSwitch/SFX_Switch_To2D";
    public const string To3D = "SFX/DimensionSwitch/SFX_Switch_To3D";
    public const string Denied = "SFX/DimensionSwitch/SFX_Switch_Denied";

    /// <summary>按目标维度播放切换音（is3D = 切完是不是 3D）</summary>
    public static AudioSource PlaySwitch(bool is3D, float volume = 1f) =>
        SoundKit.Play(is3D ? To3D : To2D, volume);

    public static AudioSource PlayTo2D(float volume = 1f) => SoundKit.Play(To2D, volume);

    public static AudioSource PlayTo3D(float volume = 1f) => SoundKit.Play(To3D, volume);

    /// <summary>禁止切换（脚下暗红光圈时按 Q）</summary>
    public static AudioSource PlayDenied(float volume = 1f) => SoundKit.Play(Denied, volume);
}