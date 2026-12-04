using UnityEngine;

/// <summary>UI 音效 —— 脚本：Scriptings/Sounds/SFX/UI｜文件：Resources/Sounds/SFX/UI</summary>
public static class UiSounds
{
    public const string Hover = "SFX/UI/SFX_UI_Hover";
    public const string Click = "SFX/UI/SFX_UI_Click";

    public static AudioSource PlayHover(float volume = 0.6f) => SoundKit.Play(Hover, volume);

    public static AudioSource PlayClick(float volume = 1f) => SoundKit.Play(Click, volume);

    public static bool HasHover => SoundKit.Load(Hover) != null;

    public static bool HasClick => SoundKit.Load(Click) != null;
}
