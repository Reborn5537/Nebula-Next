using Virial.Attributes;

namespace Virial.Events.Player;

/// <summary>
/// プレイヤーがタスクコンソールを使用できるか判定するときに発火します。
/// </summary>
/// <remarks>
/// 自身のプレイヤーについてのみ、頻繁に発火します。
/// </remarks>
[RecyclableEvent]
public class PlayerCheckCanUseConsoleLocalEvent : AbstractPlayerEvent
{
    internal Console Console { get; private set; }

    /// <summary>
    /// コンソールの使用が阻止されているかどうかです。
    /// </summary>
    public bool IsBlocked { get; private set; }

    /// <summary>
    /// コンソールの使用を阻止します。
    /// </summary>
    public void Block() => IsBlocked = true;

    private PlayerCheckCanUseConsoleLocalEvent() : base(null!)
    {
        Console = null!;
    }

    static PlayerCheckCanUseConsoleLocalEvent ev = new();
    static internal PlayerCheckCanUseConsoleLocalEvent Get(Virial.Game.Player player, Console console)
    {
        ev.Recycle(player);
        ev.Console = console;
        ev.IsBlocked = false;
        return ev;
    }
}
