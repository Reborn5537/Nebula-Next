using Virial.Events.Game;
using Virial.Events.Game.Meeting;

namespace Nebula.Roles.Perks;

internal class PlaceTrap : PerkFunctionalInstance
{
    private bool used = false;
    private int? trapId = null;
    private bool isAccel;
    static PerkFunctionalDefinition AccelTrap = new("accelTrap", PerkFunctionalDefinition.Category.Standard, new PerkDefinition("accelTrap", 5, 41, new(65, 122, 186)), (def, instance) => new PlaceTrap(def, instance, true));
    static internal PerkFunctionalDefinition DecelTrap = new("decelTrap", PerkFunctionalDefinition.Category.NoncrewmateOnly, new PerkDefinition("decelTrap", 5, 42, new(184, 45, 51), Virial.Color.ImpostorColor), (def, instance) => new PlaceTrap(def, instance, false));
    

    private PlaceTrap(PerkDefinition def, PerkInstance instance, bool isAccel) : base(def, instance)
    {
        this.isAccel = isAccel;
    }

    public override bool HasAction => true;
    public override void OnClick()
    {
        if (used || MyPlayer.IsDead) return;

        Vector2 pos = (Vector2)MyPlayer.Position + new Vector2(0f, 0.085f);
        var trap = Complex.Trapper.Trap.GenerateTrap(isAccel ? 0 : 1, pos, null);
        trapId = trap.ObjectId;
        used = true;

        //ここも置いた本人しか知らない。会議が終わるまで周りには見えない。
        Complex.Trapper.RpcPlaceTrap.Invoke((trap.ObjectId, isAccel ? 0 : 1, (VVector2)pos));
    }

    void OnUpdate(GameHudUpdateEvent ev)
    {
        PerkInstance.SetDisplayColor(used ? Color.gray : Color.white);
    }

    void OnUpdate(MeetingEndEvent ev)
    {
        if (trapId.HasValue)
        {
            Complex.Trapper.RpcPublishTraps.Invoke([trapId.Value]);
            trapId = null;
        }
    }
}
