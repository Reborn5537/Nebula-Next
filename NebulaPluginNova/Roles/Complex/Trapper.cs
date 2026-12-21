using Nebula.Game.Statistics;
using Virial;
using Virial.Assignable;
using Virial.Configuration;
using Virial.Events.Game;
using Virial.Events.Game.Meeting;
using Virial.Game;

namespace Nebula.Roles.Complex;


file static class TrapperSystem
{
    private static SpriteLoader?[] buttonSprites = [
        SpriteLoader.FromResource("Nebula.Resources.Buttons.AccelTrapButton.png",115f),
        SpriteLoader.FromResource("Nebula.Resources.Buttons.DecelTrapButton.png",115f),
        SpriteLoader.FromResource("Nebula.Resources.Buttons.CommTrapButton.png",115f),
        SpriteLoader.FromResource("Nebula.Resources.Buttons.KillTrapButton.png",115f),
        null
    ];

    public const int AccelTrapId = 0;
    public const int DecelTrapId = 1;
    public const int CommTrapId = 2;
    public const int KillTrapId = 3;
    public static void OnActivated(Trapper.ITrapperAbility myRole, bool isEvil, (int id,int cost)[] buttonVariation)
    {
        Vector2? pos = null;
        int buttonIndex = 0;
        var placeButton = NebulaAPI.Modules.EffectButton(myRole, myRole.MyPlayer, Virial.Compat.VirtualKeyInput.Ability, "trapper.place",
            Trapper.PlaceCoolDownOption, Trapper.PlaceDurationOption, "place", buttonSprites[buttonVariation[0].id]!,
            _ => myRole.LeftCost >= buttonVariation[buttonIndex].cost, _ => myRole.LeftCost > 0).SetAsUsurpableButton(myRole);
        placeButton.BindSubKey(Virial.Compat.VirtualKeyInput.AidAction, "trapper.switch", true);
        int iconVariation = isEvil ? 0 : 3;
        placeButton.ShowUsesIcon(iconVariation, myRole.LeftCost.ToString());
        placeButton.OnEffectStart = (button) =>
        {
            float duration = Trapper.PlaceDurationOption;
            NebulaAsset.PlaySE(duration < 3f ? NebulaAudioClip.Trapper2s : NebulaAudioClip.Trapper3s);

            pos = (Vector2)myRole.MyPlayer.TruePosition + new Vector2(0f, 0.085f);
            myRole.MyPlayer.GainSpeedAttribute(0f, duration, false, 10);
        };
        placeButton.OnEffectEnd = (button) => 
        {
            NebulaGameManager.Instance?.RpcDoGameAction(myRole.MyPlayer, myRole.MyPlayer.Position, myRole.MyPlayer.IsImpostor ? Trapper.EvilTrapPlacementAction : Trapper.NiceTrapPlacementAction);

            placeButton.StartCoolDown();

            var type = buttonVariation[buttonIndex].id;
            var placed = Trapper.Trap.GenerateTrap(type, pos!.Value, myRole.AbilityId);
            Trapper.RpcPlaceTrap.Invoke((placed.ObjectId, type, (VVector2)pos!.Value));
            Trapper.RpcSyncCost.Invoke((myRole.AbilityId, myRole.LeftCost - buttonVariation[buttonIndex].cost));
            button.UpdateUsesIcon(myRole.LeftCost.ToString());
            Trapper.GetPlaceStats(isEvil, buttonVariation[buttonIndex].id)?.Progress();

            if (Trapper.KillTrapSoundDistanceOption > 0f)
            {
                if (buttonVariation[buttonIndex].id == KillTrapId) NebulaAsset.RpcPlaySE.Invoke((NebulaAudioClip.TrapperKillTrap, GamePlayer.LocalPlayer?.Position ?? VVector2.Zero, Trapper.KillTrapSoundDistanceOption * 0.6f, Trapper.KillTrapSoundDistanceOption));
            }

            if (isEvil && buttonVariation[buttonIndex].id == DecelTrapId)
                new StaticAchievementToken("evilTrapper.common1");
            if (!isEvil && buttonVariation[buttonIndex].id == AccelTrapId)
                new StaticAchievementToken("niceTrapper.common1");

        };
        ButtonEffect.SetAidAction(placeButton, myRole, myRole, myRole.MyPlayer,() =>
        {
            if (placeButton.IsInEffect) return;
            buttonIndex = (buttonIndex + 1) % buttonVariation.Length;
            placeButton.SetImage(buttonSprites[buttonVariation[buttonIndex].id]!);
        });
    }

    public static IEnumerable<Trapper.Trap> GetTraps(int abilityId) => NebulaSyncObject.GetObjects<Trapper.Trap>(Trapper.Trap.MyTag).Where(t => t.OwnerAbilityId == abilityId);

    public static IEnumerable<Trapper.Trap> GetActiveTraps(int abilityId, int typeId) => GetTraps(abilityId).Where(t => t.Published && !t.IsUsed && t.TypeId == typeId);

    public static void PublishTraps(int abilityId)
    {
        var ids = GetTraps(abilityId).Where(t => !t.Published).Select(t => t.ObjectId).ToArray();
        if (ids.Length > 0) Trapper.RpcPublishTraps.Invoke(ids);
    }
}

[NebulaRPCHolder]
public class Trapper : DefinedSingleAbilityRoleTemplate<IUsurpableAbility>, DefinedRole, IAssignableDocument
{
    private Trapper(bool isEvil) : base(
        isEvil ? "evilTrapper" : "niceTrapper",
        isEvil ? VColor.ImpostorColor : new(206,219,96),
        isEvil ? RoleCategory.ImpostorRole : RoleCategory.CrewmateRole,
        isEvil ? Impostor.Impostor.MyTeam : Crewmate.Crewmate.MyTeam,
        [NumOfChargesOption, isEvil ? CostOfKillTrapOption : CostOfCommTrapOption, PlaceCoolDownOption, PlaceDurationOption, SpeedTrapSizeOption, isEvil ? KillTrapSizeOption : CommTrapSizeOption, SpeedTrapDurationOption, AccelRateOption, DecelRateOption])
    {
        //IsEvil = isEvil;

        if(IsEvil) ConfigurationHolder?.AppendConfiguration(KillTrapSoundDistanceOption);
        ConfigurationHolder?.ScheduleAddRelated(() => [isEvil ? MyNiceRole.ConfigurationHolder! : MyEvilRole.ConfigurationHolder!]);

        if (IsEvil)
            EvilTrapPlacementAction = new("trapper.placement.evil", this, isPlacementAction: true);
        else
            NiceTrapPlacementAction = new("trapper.placement.nice", this, isPlacementAction: true);
    }
    
    static internal GameActionType NiceTrapPlacementAction;
    static internal GameActionType EvilTrapPlacementAction;

    static private Image iconImage = new NebulaSpriteLoader("Assets/NebulaAssets/Sprites/Icons/trapper.png");
    Image DefinedAssignable.IconImage => iconImage;

    public bool IsEvil => Category == RoleCategory.ImpostorRole;
    AbilityAssignmentStatus DefinedRole.AssignmentStatus => IsEvil ? AbilityAssignmentStatus.KillersSide : AbilityAssignmentStatus.CanLoadToMadmate;
    public override IUsurpableAbility CreateAbility(GamePlayer player, int[] arguments) => IsEvil ?
        new EvilAbility(player, arguments.GetAsBool(0), arguments.Get(1, NumOfChargesOption), RoleAbilityIdManager.GetInheritedId(arguments, 2)) :
        new NiceAbility(player, arguments.GetAsBool(0), arguments.Get(1, NumOfChargesOption), RoleAbilityIdManager.GetInheritedId(arguments, 2));

    internal interface ITrapperAbility : IUsurpableAbility
    {
        int AbilityId { get; }
        int LeftCost { get; set; }
    }

    static internal readonly IntegerConfiguration NumOfChargesOption = NebulaAPI.Configurations.Configuration("options.role.trapper.numOfCharges", (1, 15), 3);
    static internal readonly FloatConfiguration PlaceCoolDownOption = NebulaAPI.Configurations.Configuration("options.role.trapper.placeCoolDown", (5f, 60f, 5f), 20f, FloatConfigurationDecorator.Second);
    static internal readonly FloatConfiguration PlaceDurationOption = NebulaAPI.Configurations.Configuration("options.role.trapper.placeDuration", (1f, 3f, 0.5f), 2f, FloatConfigurationDecorator.Second);
    static private readonly FloatConfiguration SpeedTrapDurationOption = NebulaAPI.Configurations.Configuration("options.role.trapper.speedDuration", (2.5f, 40f, 2.5f), 10f, FloatConfigurationDecorator.Second);

    static private readonly FloatConfiguration SpeedTrapSizeOption = NebulaAPI.Configurations.Configuration("options.role.trapper.speedTrapSize", (0.25f, 5f, 0.25f), 1f, FloatConfigurationDecorator.Ratio);
    static private readonly FloatConfiguration CommTrapSizeOption = NebulaAPI.Configurations.Configuration("options.role.niceTrapper.commTrapSize", (0.25f, 5f, 0.25f), 1f, FloatConfigurationDecorator.Ratio);
    static private readonly FloatConfiguration KillTrapSizeOption = NebulaAPI.Configurations.Configuration("options.role.evilTrapper.killTrapSize", (0.25f, 5f, 0.25f), 1f, FloatConfigurationDecorator.Ratio);

    static private readonly FloatConfiguration AccelRateOption = NebulaAPI.Configurations.Configuration("options.role.trapper.accelRate", (1f, 5f, 0.125f), 1.5f, FloatConfigurationDecorator.Ratio);
    static private readonly FloatConfiguration DecelRateOption = NebulaAPI.Configurations.Configuration("options.role.trapper.decelRate", (0.125f, 1f, 0.125f), 0.5f, FloatConfigurationDecorator.Ratio);

    static internal readonly FloatConfiguration KillTrapSoundDistanceOption = NebulaAPI.Configurations.Configuration("options.role.evilTrapper.killTrapSoundDistance", (0f, 20f, 2.5f), 10f, FloatConfigurationDecorator.Ratio);
    static private readonly IntegerConfiguration CostOfKillTrapOption = NebulaAPI.Configurations.Configuration("options.role.evilTrapper.costOfKillTrap", (1, 5), 2);
    static private readonly IntegerConfiguration CostOfCommTrapOption = NebulaAPI.Configurations.Configuration("options.role.niceTrapper.costOfCommTrap", (1, 5), 2);

    static public readonly Trapper MyNiceRole = new(false);
    static public readonly Trapper MyEvilRole = new(true);

    static private readonly GameStatsEntry StatsNicePlaceAccel = NebulaAPI.CreateStatsEntry("stats.niceTrapper.placeAccel", GameStatsCategory.Roles, MyNiceRole, annotation: GameStatsAnnotation.From2611);
    static private readonly GameStatsEntry StatsNicePlaceDecel = NebulaAPI.CreateStatsEntry("stats.niceTrapper.placeDecel", GameStatsCategory.Roles, MyNiceRole, annotation: GameStatsAnnotation.From2611);
    static private readonly GameStatsEntry StatsNicePlaceComm = NebulaAPI.CreateStatsEntry("stats.niceTrapper.placeComm", GameStatsCategory.Roles, MyNiceRole, annotation: GameStatsAnnotation.From2611);
    static private readonly GameStatsEntry StatsNiceDetect = NebulaAPI.CreateStatsEntry("stats.niceTrapper.detect", GameStatsCategory.Roles, MyNiceRole, annotation: GameStatsAnnotation.From2611);
    static private readonly GameStatsEntry StatsEvilPlaceAccel = NebulaAPI.CreateStatsEntry("stats.evilTrapper.placeAccel", GameStatsCategory.Roles, MyEvilRole, annotation: GameStatsAnnotation.From2611);
    static private readonly GameStatsEntry StatsEvilPlaceDecel = NebulaAPI.CreateStatsEntry("stats.evilTrapper.placeDecel", GameStatsCategory.Roles, MyEvilRole, annotation: GameStatsAnnotation.From2611);
    static private readonly GameStatsEntry StatsEvilPlaceKill = NebulaAPI.CreateStatsEntry("stats.evilTrapper.placeKill", GameStatsCategory.Roles, MyEvilRole, annotation: GameStatsAnnotation.From2611);
    static private readonly GameStatsEntry StatsEvilKillTrap = NebulaAPI.CreateStatsEntry("stats.evilTrapper.killTrap", GameStatsCategory.Roles, MyEvilRole, annotation: GameStatsAnnotation.From2611);

    static internal GameStatsEntry? GetPlaceStats(bool isEvil, int trapId) => trapId switch
    {
        0 => isEvil ? StatsEvilPlaceAccel : StatsNicePlaceAccel,
        1 => isEvil ? StatsEvilPlaceDecel : StatsNicePlaceDecel,
        2 => isEvil ? null : StatsNicePlaceComm,
        3 => isEvil ? StatsEvilPlaceKill : null,
        _ => null
    };

    bool IAssignableDocument.HasTips => true;
    bool IAssignableDocument.HasAbility => true;
    IEnumerable<AssignableDocumentImage> IAssignableDocument.GetDocumentImages()
    {
        yield return new(Trap.GetTrapSprite(0), "role.trapper.ability.accelTrap");
        yield return new(Trap.GetTrapSprite(1), "role.trapper.ability.decelTrap");
        if (IsEvil)
        {
            yield return new(Trap.GetTrapSprite(3), "role.evilTrapper.ability.killTrap");
            yield return new(Trap.GetTrapSprite(4), "role.evilTrapper.ability.killTrapBroken");
        }
        else
        {
            yield return new(Trap.GetTrapSprite(2), "role.niceTrapper.ability.commTrap");
        }
    }

    IEnumerable<AssignableDocumentReplacement> IAssignableDocument.GetDocumentReplacements()
    {
        yield return IAssignableDocument.GetKeyInput("%KEY%", Virial.Compat.VirtualKeyInput.AidAction);
        yield return new("%SEC%", PlaceDurationOption.GetValue().DecimalToString("1"));
        yield return new("%SE%", KillTrapSoundDistanceOption > 0f ? Language.Translate("role.evilTrapper.ability.killTrap.se") : "");
        yield return IAssignableDocument.GetDeathCause("%STATE_TRAPPED%", PlayerState.Trapped);
    }

    [NebulaPreprocess(PreprocessPhase.PostRoles)]
    public class Trap : NebulaSyncStandardObject, IGameOperator
    {
        public const string MyTag = "TrapGlobal";

        static readonly SpriteLoader[] trapSprites = [
            SpriteLoader.FromResource("Nebula.Resources.AccelTrap.png",150f),
            SpriteLoader.FromResource("Nebula.Resources.DecelTrap.png",150f),
            SpriteLoader.FromResource("Nebula.Resources.CommTrap.png",150f),
            SpriteLoader.FromResource("Nebula.Resources.KillTrap.png",150f),
            SpriteLoader.FromResource("Nebula.Resources.KillTrapBroken.png",150f)
        ];
        static internal Image GetTrapSprite(int index) => trapSprites[index];

        public int TypeId;

        /// <summary>持ち主の能力のID。能力を持たない設置者(パーク)のトラップではnull。</summary>
        public int? OwnerAbilityId { get; private init; }
        public bool Published { get; private set; }
        public bool IsUsed { get; private set; } = false;

        private float lastAccelTime = 0f;
        private float lastAlpha = -1f;
        private Trap(Vector2 pos, int type, int? ownerAbilityId, bool published) : base(pos, ZOption.Back, true, trapSprites[type].GetSprite(), VColor.Clear) {
            TypeId = type;
            OwnerAbilityId = ownerAbilityId;
            Published = published;
        }

        private bool IsMine => OwnerAbilityId.HasValue ? RoleAbilityIdManager.IsLocalOwned(OwnerAbilityId.Value) : AmOwner;

        private float GetAlpha()
        {
            if (IsUsed) return 1f;
            if (!Published) return IsMine ? 0.5f : 0f;
            if (TypeId < 2) return 1f;
            return IsMine ? 1f : 0f;
        }

        private void UpdateVisibility()
        {
            float alpha = GetAlpha();
            if (alpha == lastAlpha) return;
            lastAlpha = alpha;
            Color = new(1f, 1f, 1f, alpha);
        }

        public override void OnInstantiated()
        {
            base.OnInstantiated();
            UpdateVisibility();
        }

        static Trap()
        {
            NebulaSyncObject.RegisterInstantiater(MyTag, (args) => new Trap(new(args[1], args[2]), (int)args[0], args[3] < 0f ? null : (int)args[3], args[4] > 0f));
        }

        static public Trap GenerateTrap(int type, Vector2 pos, int? ownerAbilityId)
        {
            return (NebulaSyncObject.RpcInstantiate(MyTag, [(float)type, pos.x, pos.y, ownerAbilityId ?? -1, 0f]).SyncObject as Trap)!;
        }

        public void Publish()
        {
            Published = true;
            UpdateVisibility();

            //加速・減速トラップは全体公開と同時に周りからも見えるようになる。
            if (TypeId < 2) ModSingleton<Nebula.Game.Statistics.MapObjectRecorder>.Instance?.Find(ObjectId)?.SetHidden(false);
        }

        public void SetSpriteAsUsedKillTrap()
        {
            IsUsed = true;
            Sprite = trapSprites[4].GetSprite();
            UpdateVisibility();

            //使った跡は周りからも見える。
            var tracker = ModSingleton<Nebula.Game.Statistics.MapObjectRecorder>.Instance?.Find(ObjectId);
            tracker?.SetStage(1);
            tracker?.SetHidden(false);
        }

        void Update(GameUpdateEvent ev)
        {
            UpdateVisibility();

            if (TypeId < 2 && Published)
            {
                //加減速トラップはそれぞれで処理する

                var localPlayer = GamePlayer.LocalPlayer;
                if (localPlayer == null) return;

                if (Position.Distance(localPlayer.Position) < SpeedTrapSizeOption*0.35f)
                {
                    var invoker = PlayerModInfo.RpcAttrModulator.GetInvoker((localPlayer.PlayerId,
                        new SpeedModulator(TypeId == 0 ? AccelRateOption : DecelRateOption, VVector2.One, true, Trapper.SpeedTrapDurationOption, false, 50, "nebula.trap" + TypeId), false));

                    if(NebulaGameManager.Instance?.HavePassed(lastAccelTime, 0.3f) ?? false)
                    {
                        lastAccelTime = NebulaGameManager.Instance!.CurrentTime;
                        invoker.InvokeSingle();
                    }
                    else
                    {
                        invoker.InvokeLocal();
                    }
                }
            }
        }
    }

    public class NiceAbility : AbstractPlayerUsurpableAbility, ITrapperAbility, IGameOperator
    {
        public int AbilityId { get; private set; }
        public int LeftCost { get; set; }

        AchievementToken<(bool cleared, int playerMask)>? acTokenChallenge = null;
        int[] IPlayerAbility.AbilityArguments => [IsUsurped.AsInt(), LeftCost, AbilityId];
        public NiceAbility(GamePlayer player, bool isUsurped, int leftCost, int? abilityId) : base(player, isUsurped)
        {
            AbilityId = RoleAbilityIdManager.IssueOrInherit(this, abilityId, id => AbilityId = id);
            LeftCost = leftCost;
            if (AmOwner)
            {
                TrapperSystem.OnActivated(this, false, [(0, 1), (1, 1), (2, CostOfCommTrapOption)]);
                acTokenChallenge = new("niceTrapper.challenge", (false, 0), (val, _) => val.cleared);
            }
        }

        void IGameOperator.OnReleased() => RoleAbilityIdManager.Release(AbilityId, this);

        [Local]
        void OnMeetingStart(MeetingStartEvent ev)
        {
            TrapperSystem.PublishTraps(AbilityId);
            acTokenChallenge!.Value.playerMask = 0;
        }

        private uint lastCommPlayersMask = 0;

        [Local]
        void LocalUpdate(GameUpdateEvent ev)
        {
            //会議中はなにもしない
            if (MeetingHud.Instance.AsBoolFast() || ExileController.Instance.AsBoolFast()) return;

            uint commMask = 0;
            foreach(var commTrap in TrapperSystem.GetActiveTraps(AbilityId, TrapperSystem.CommTrapId))
            {
                foreach (var p in NebulaGameManager.Instance!.AllPlayerInfo)
                {
                    if (p.AmOwner) continue;
                    if (p.IsDead || p.IsInvisible) continue;
                    if (p.Position.Distance(commTrap.Position) < CommTrapSizeOption * 0.35f)
                    {
                        //直前にトラップを踏んでいるプレイヤーは無視する
                        commMask |= 1u << p.PlayerId;
                        if ((lastCommPlayersMask & (1u << p.PlayerId)) != 0) continue;

                        //Camo貫通(Morphingまで効果を受ける)
                        var arrow = new Arrow().SetColorByOutfit(p.GetOutfit(OutfitPriority.TransformedThrethold).outfit).RegisterSelf();
                        arrow.TargetPos = commTrap.Position;
                        NebulaManager.Instance.StartCoroutine(arrow.CoWaitAndDisappear(3f).WrapToIl2Cpp());
                        StatsNiceDetect.Progress();

                        acTokenChallenge!.Value.playerMask |= 1 << p.PlayerId;
                        if(!acTokenChallenge.Value.cleared && NebulaGameManager.Instance.AllPlayerInfo.Count(p => (acTokenChallenge!.Value.playerMask & (1 << p.PlayerId)) != 0) >= 8)
                            acTokenChallenge.Value.cleared = true;
                    }
                }
            }

            lastCommPlayersMask = commMask;
        }
    }

    public class EvilAbility : AbstractPlayerUsurpableAbility, ITrapperAbility, IGameOperator
    {
        public int AbilityId { get; private set; }
        public int LeftCost { get; set; }

        AchievementToken<int>? acTokenChallenge = null;
        int[] IPlayerAbility.AbilityArguments => [IsUsurped.AsInt(), LeftCost, AbilityId];
        public EvilAbility(GamePlayer player, bool isUsurped, int leftCost, int? abilityId) : base(player, isUsurped)
        {
            AbilityId = RoleAbilityIdManager.IssueOrInherit(this, abilityId, id => AbilityId = id);
            LeftCost = leftCost;
            if (AmOwner)
            {
                TrapperSystem.OnActivated(this, true, [(0, 1), (1, 1), (3, CostOfKillTrapOption)]);
                acTokenChallenge = new("evilTrapper.challenge", 0, (val, _) => val >= 2 && NebulaGameManager.Instance!.EndState!.Winners.Test(MyPlayer) && !MyPlayer.IsDead);
            }
        }

        void IGameOperator.OnReleased() => RoleAbilityIdManager.Release(AbilityId, this);

        [Local]
        void OnMeetingStart(MeetingStartEvent ev) => TrapperSystem.PublishTraps(AbilityId);

        [Local]
        void LocalUpdate(GameUpdateEvent ev)
        {
            //会議中はなにもしない
            if (MeetingHud.Instance.AsBoolFast() || ExileController.Instance.AsBoolFast()) return;

            var killButton = NebulaAPI.CurrentGame?.KillButtonLikeHandler.KillButtonLike.FirstOrDefault();
            if (killButton == null || killButton.Cooldown > 0f) return;

            foreach (var killTrap in TrapperSystem.GetActiveTraps(AbilityId, TrapperSystem.KillTrapId).ToArray())
            {
                foreach (var p in NebulaGameManager.Instance!.AllPlayerInfo)
                {
                    if (p.AmOwner) continue;
                    if (p.IsDead || !MyPlayer.CanKill(p)) continue;

                    if (p.Position.Distance(killTrap.Position) < KillTrapSizeOption * 0.35f)
                    {
                        using (RPCRouter.CreateSection("TrapKill"))
                        {
                            MyPlayer.MurderPlayer(p, PlayerState.Trapped, EventDetail.Trap, KillParameter.RemoteKill);
                            NebulaAPI.CurrentGame?.KillButtonLikeHandler.StartCooldown();
                            RpcTrapKill.Invoke(killTrap.ObjectId);
                            acTokenChallenge!.Value++;
                            StatsEvilKillTrap.Progress();
                        }
                        return;
                    }
                }
            }
        }

    }

    static internal readonly RemoteProcess<(int abilityId, int cost)> RpcSyncCost = new(
        "TrapperSyncCost",
        (message, _) =>
        {
            if (RoleAbilityIdManager.TryGetAbility<ITrapperAbility>(message.abilityId, out var ability)) ability.LeftCost = message.cost;
        }
        );

    static internal readonly RemoteProcess<int[]> RpcPublishTraps = new(
        "PublishTraps",
        (message, _) =>
        {
            foreach (var id in message) NebulaSyncObject.GetObject<Trap>(id)?.Publish();
        }
        );

    /// <summary>
    /// トラップを置いたことを知らせる。置いた本人だけが送る。
    /// </summary>
    /// <remarks>会議まで周りには見えないので、記録の上でも見えていない扱いで始める。</remarks>
    static internal RemoteProcess<(int trapId, int typeId, VVector2 position)> RpcPlaceTrap = new(
        "PlaceTrap",
        (message, _) =>
        {
            var kinds = Nebula.Game.Statistics.MapObjectKinds.Traps;
            var kind = kinds[Mathn.Clamp(message.typeId, 0, kinds.Length - 1)];
            ModSingleton<Nebula.Game.Statistics.MapObjectRecorder>.Instance?.Spawn(kind, message.position, hidden: true, id: message.trapId);
        }
        );

    static private RemoteProcess<int> RpcTrapKill = new(
        "UseKillTrap",
        (message, _) =>
        {
            NebulaSyncObject.GetObject<Trap>(message)?.SetSpriteAsUsedKillTrap();
        }
        );
}
