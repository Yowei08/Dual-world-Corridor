using UnityEngine;

/// <summary>玩家音效 —— 脚本：Scriptings/Sounds/SFX/Player｜文件：Resources/Sounds/SFX/PlayerMove</summary>
public static class PlayerSounds
{
    private static readonly string[] StepStone =
    {
        "SFX/PlayerMove/SFX_Step_Stone_01",
        "SFX/PlayerMove/SFX_Step_Stone_02",
        "SFX/PlayerMove/SFX_Step_Stone_03",
    };

    private static readonly string[] StepCarpet =
    {
        "SFX/PlayerMove/SFX_Step_Carpet_01",
        "SFX/PlayerMove/SFX_Step_Carpet_02",
        "SFX/PlayerMove/SFX_Step_Carpet_03",
    };

    public const string Jump = "SFX/PlayerMove/SFX_Jump_Single";
    public const string DoubleJump = "SFX/PlayerMove/SFX_Jump_Double";
    public const string Hurt = "SFX/PlayerMove/SFX_Player_Hurt";
    public const string Clone = "SFX/PlayerMove/SFX_Clone_Spawn";

    public static AudioSource PlayStepStone(float volume = 0.75f) => SoundKit.PlayRandom(StepStone, volume, 0.08f);

    public static AudioSource PlayStepCarpet(float volume = 0.75f) => SoundKit.PlayRandom(StepCarpet, volume, 0.08f);

    public static AudioSource PlayStep(bool is3D, float volume = 0.75f) =>
        is3D ? PlayStepStone(volume) : PlayStepCarpet(volume);

    public static AudioSource PlayJump(float volume = 1f) => SoundKit.Play(Jump, volume);

    public static AudioSource PlayDoubleJump(float volume = 1f) => SoundKit.Play(DoubleJump, volume);

    public static AudioSource PlayHurt(float volume = 1f) => SoundKit.Play(Hurt, volume);

    public static AudioSource PlayClone(float volume = 1f) => SoundKit.Play(Clone, volume);
}
