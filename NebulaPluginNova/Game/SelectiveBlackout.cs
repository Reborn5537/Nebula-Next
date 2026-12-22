using Virial;
using Virial.Events.Game;

namespace Nebula.Game;

/// <summary>
/// 選択式停電サボタージュ。停電を修理できる配電盤を1つに限定します。
/// </summary>
[NebulaRPCHolder]
internal static class SelectiveBlackout
{
    static public bool IsEnabled => GeneralConfigurations.SelectiveBlackoutOption && NebulaAPI.AmongUs.MapId is 4 or 5;

    static private int? currentConsoleId = null;
    static private readonly Dictionary<byte, int> requests = [];

    static public void Reset()
    {
        currentConsoleId = null;
        requests.Clear();
    }

    static public Console[] GetConsoles() => AmongUsLLImpl.ShipStatusInstance.AllConsoles.Where(c => c.TaskTypes.Contains(TaskTypes.FixLights)).ToArray();

    static public bool CanFixAt(Console console) => !IsEnabled || currentConsoleId == null || console.ConsoleId == currentConsoleId.Value;

    static public int? PopRequest(byte playerId) => requests.Remove(playerId, out var consoleId) ? consoleId : null;

    /// <summary>
    /// 停電を起こす配電盤を確定します。ホストが停電を発生させる直前に呼び出します。
    /// </summary>
    static public void DetermineConsole(int? requested)
    {
        if (!IsEnabled) return;
        var consoles = GetConsoles();
        if (consoles.Length == 0) return;
        RpcSetConsole.Invoke(requested != null && consoles.Any(c => c.ConsoleId == requested.Value) ? requested.Value : consoles.Random().ConsoleId);
    }

    /// <summary>
    /// 自身にのみ見える偽の停電について、配電盤をランダムに選びます。
    /// </summary>
    static public void SetFakeConsole()
    {
        if (!IsEnabled) return;
        var consoles = GetConsoles();
        if (consoles.Length > 0) currentConsoleId = consoles.Random().ConsoleId;
    }

    static private readonly RemoteProcess<(byte playerId, int consoleId)> RpcRequest = new("RequestSelectiveBlackout", (message, _) => requests[message.playerId] = message.consoleId);

    static private readonly RemoteProcess<int> RpcSetConsole = RemotePrimitiveProcess.OfInteger("SetSelectiveBlackout", (consoleId, _) =>
    {
        currentConsoleId = consoleId;

        foreach (var task in AmongUsLLImpl.LocalPlayer.myTasks.GetFastEnumerator())
        {
            var electricTask = task.TryCast<ElectricTask>();
            if (electricTask == null) continue;
            foreach (var arrow in electricTask.Arrows) arrow.gameObject.SetActive(false);
            electricTask.SetupArrows();
        }
    });

    /// <param name="room">指定した場合、同じ部屋のボタンとまとめて拡大縮小されるよう、このオブジェクトの子にします。</param>
    static public void CreateSabotageButton(string name, Vector3 localPos, int? consoleId, Transform? room = null)
    {
        var infected = MapBehaviour.Instance.infectedOverlay;
        var lightOut = GameObject.Instantiate(VanillaAsset.MapAsset[0].MapPrefab.infectedOverlay.transform.GetChild(3).GetChild(1).gameObject, infected.transform);
        lightOut.name = name;
        lightOut.transform.localPosition = localPos;
        lightOut.transform.localScale = new(0.8f, 0.8f, 1f);
        if (room != null) lightOut.transform.SetParent(room, true);
        var renderer = lightOut.GetComponent<SpriteRenderer>();
        renderer.SetCooldownNormalizedUvs();
        var button = lightOut.GetComponent<ButtonBehavior>();
        button.OnClick = new();
        button.OnClick.AddListener(() =>
        {
            if (!infected.CanUseSabotage) return;
            if (consoleId != null) RpcRequest.Invoke((AmongUsLLImpl.LocalPlayer.PlayerId, consoleId.Value));
            AmongUsLLImpl.ShipStatusInstance.RpcUpdateSystem(SystemTypes.Sabotage, (byte)SystemTypes.Electrical);
        });
        var allButtons = infected.allButtons.ToList();
        allButtons.Add(button);
        infected.allButtons = allButtons.ToArray();

        GameOperatorManager.Instance?.Subscribe<GameHudUpdateEvent>(ev =>
        {
            if (infected.sabSystem != null)
            {
                var perc = infected.DoorsPreventingSabotage ? 1f : infected.sabSystem.PercentCool;
                if (renderer.AsBoolFast()) renderer.material.SetFloat("_Percent", perc);
            }
        }, new GameObjectLifespan(MapBehaviour.Instance.gameObject));
    }
}

[HarmonyPatch(typeof(ElectricTask), nameof(ElectricTask.ValidConsole))]
internal static class SelectiveBlackoutValidConsolePatch
{
    static void Postfix([HarmonyArgument(0)] Console console, ref bool __result)
    {
        if (__result && !SelectiveBlackout.CanFixAt(console)) __result = false;
    }
}
