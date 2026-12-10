using System;
using UnityEngine;

public class EventManage
{
    private static EventManage instance = new EventManage();
    public static EventManage Instance
    {
        get
        {
            return instance;
        }
    }

    // 世界转换前检查事件
    private event Func<bool> checkSwitch;
    // 世界转换事件
    private event Action worldSwitch;
    // 玩家死亡事件
    private event Action playerDie;


    public void AddCheckEvent(Func<bool> func)
    {
        if (func != null)
        {
            checkSwitch += func;
        }
    }

    /// <summary>场景卸载时必须移除，否则旧 PlayerCenter 的委托会残留到下一次进游戏。</summary>
    public void RemoveCheckEvent(Func<bool> func)
    {
        if (func != null)
        {
            checkSwitch -= func;
        }
    }

    public bool UseCheckEvent()
    {
        if (checkSwitch != null)
        {
            return checkSwitch();
        }
        return false;
    }

    public void AddSwitchEvent(Action action)
    {
        if (action != null)
        {
            worldSwitch += action;
        }
    }

    /// <summary>场景卸载时必须移除，否则旧对象的 SwitchWorld 会残留。</summary>
    public void RemoveSwitchEvent(Action action)
    {
        if (action != null)
        {
            worldSwitch -= action;
        }
    }

    public void UseSwitchEvent()
    {
        worldSwitch?.Invoke();
    }

    public void AddDieEvent(Action action)
    {
        if (action != null)
        {
            playerDie += action;
        }
    }

    public void RemoveDieEvent(Action action)
    {
        if (action != null)
        {
            playerDie -= action;
        }
    }

    public void UseDieEvent()
    {
        playerDie?.Invoke();
    }
}
