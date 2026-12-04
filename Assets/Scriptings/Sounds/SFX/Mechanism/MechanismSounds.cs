using UnityEngine;

/// <summary>机关音效 —— 脚本：Scriptings/Sounds/SFX/Mechanism｜文件：Resources/Sounds/SFX/Mechanism</summary>
public static class MechanismSounds
{
    public const string GearLever = "SFX/Mechanism/SFX_Gear_LeverAndTurn";
    public const string ChainCut = "SFX/Mechanism/SFX_Chain_CutAndDrop";
    public const string TreeWater = "SFX/Mechanism/SFX_Tree_WaterAndGrow";
    public const string PrismTurn = "SFX/Mechanism/SFX_Prism_TurnAndBeam";
    public const string GateOpen = "SFX/Mechanism/SFX_Gate_PlateAndOpen";

    public static AudioSource PlayGearLever(float volume = 1f) => SoundKit.Play(GearLever, volume);

    public static AudioSource PlayChainCut(float volume = 1f) => SoundKit.Play(ChainCut, volume);

    public static AudioSource PlayTreeWater(float volume = 1f) => SoundKit.Play(TreeWater, volume);

    public static AudioSource PlayPrism(float volume = 1f) => SoundKit.Play(PrismTurn, volume);

    public static AudioSource PlayGateOpen(float volume = 1f) => SoundKit.Play(GateOpen, volume);
}
