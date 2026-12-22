using Nebula.Behavior;
using Nebula.Roles.Crewmate;
using Nebula.Roles.Modifier;
using Nebula.VoiceChat;
using Virial;
using Virial.Assignable;
using Virial.Configuration;
using Virial.DI;
using Virial.Events.Game;
using Virial.Events.Player;
using Virial.Game;
using Virial.Runtime;
using Virial.Text;

namespace Nebula.Roles.Impostor;

public class Impostor : DefinedRoleTemplate, DefinedRole, IAssignableDocument
{
    static readonly public RoleTeam MyTeam = NebulaAPI.Preprocessor!.CreateTeam("teams.impostor", VColor.ImpostorColor.ToUnityColor(), TeamRevealType.Teams);
    
    private Impostor():base("impostor", VColor.ImpostorColor, RoleCategory.ImpostorRole, MyTeam, [CanKillHidingPlayerOption, CanSwitchToCrewmateVisionOption]) {
        ConfigurationHolder!.Illustration = new NebulaSpriteLoader("Assets/NebulaAssets/Sprites/Configurations/Impostor.png");
    }

    RuntimeRole RuntimeAssignableGenerator<RuntimeRole>.CreateInstance(GamePlayer player, int[] arguments) => new Instance(player);

    static public BoolConfiguration CanKillHidingPlayerOption = NebulaAPI.Configurations.Configuration("options.role.impostor.canKillHidingPlayer", false);
    static public BoolConfiguration CanSwitchToCrewmateVisionOption = NebulaAPI.Configurations.Configuration("options.role.impostor.canSwitchToCrewmateVision", false);

    static public Impostor MyRole = new Impostor();
    bool ISpawnable.IsSpawnable => true;
    bool IAssignableDocument.HasTips => true;
    public class Instance : RuntimeAssignableTemplate, RuntimeRole
    {
        DefinedRole RuntimeRole.Role => MyRole;
        public Instance(GamePlayer player) : base(player)
        {
        }

        void RuntimeAssignable.OnActivated()
        {
        }
    }
}

[NebulaPreprocess(PreprocessPhase.BuildNoSModule)]
public class ImpostorGameRule : AbstractModule<IGameModeStandard>, IGameOperator
{
    static ImpostorGameRule() => DIManager.Instance.RegisterModule(() => new ImpostorGameRule());
    static private CommunicableTextTag ImpostorWinDetail = null!;

    static void Preprocess(NebulaPreprocessor preprocessor)
    {
        ImpostorWinDetail = preprocessor.RegisterCommunicableText("end.detail.impostor.win");
    }

    public ImpostorGameRule() => this.RegisterPermanently();
    void CheckWins(PlayerCheckWinEvent ev)
    {
        if (ev.SetWinIf(ev.Player.IsImpostor && ev.GameEnd == NebulaGameEnd.ImpostorWin)) ev.Recorder.AddReason(ev.Player.PlayerId, ImpostorWinDetail);
    }
    
    void DecoratePlayerColor(PlayerDecorateNameEvent ev)
    {
        if (GamePlayer.LocalPlayer?.IsImpostor ?? false) {
            if (ev.Player.IsImpostorlike) ev.Color = VColor.ImpostorColor;
        }
    }

    [OnlyHost]
    void CheckSabotageWin(GameUpdateEvent ev)
    {
        if (AmongUsLLImpl.TryGetShipStatus(out var ship))
        {
            if (ship.Systems != null)
            {
                ISystemType? systemType = ship.Systems.ContainsKey(SystemTypes.LifeSupp) ? ship.Systems[SystemTypes.LifeSupp] : null;
                if (systemType != null)
                {
                    LifeSuppSystemType lifeSuppSystemType = systemType.TryCast<LifeSuppSystemType>()!;
                    if (lifeSuppSystemType != null && lifeSuppSystemType.Countdown < 0f)
                    {
                        lifeSuppSystemType.Countdown = 10000f;
                        NebulaAPI.CurrentGame?.TriggerGameEnd(NebulaGameEnd.ImpostorWin, GameEndReason.Sabotage);
                    }
                }

                foreach (ISystemType systemType2 in ShipStatus.Instance.Systems.Values)
                {
                    ICriticalSabotage? criticalSabotage = systemType2.TryCast<ICriticalSabotage>();
                    if (criticalSabotage != null && criticalSabotage.Countdown < 0f)
                    {
                        criticalSabotage.ClearSabotage();
                        NebulaAPI.CurrentGame?.TriggerGameEnd(NebulaGameEnd.ImpostorWin, GameEndReason.Sabotage);
                    }
                }
            }
        }
    }

    [OnlyHost]
    void CheckKillWin(GameUpdateEvent ev)
    {
        //他陣営が生き残っていれば勝利しない
        if (GameOperatorManager.Instance?.Run(new KillerTeamCallback(NebulaTeams.ImpostorTeam)).RemainingOtherTeam ?? false) return;

        int impostors = 0;
        int totalAlive = 0;

        foreach (var p in NebulaGameManager.Instance!.AllPlayerInfo)
        {
            if (p.IsDead) continue;
            totalAlive++;

            //相方生存Loversではないインポスターのみカウントに入れる
            if (p.Role.Role.Team == Impostor.MyTeam && (!p.TryGetModifier<Lover.Instance>(out var lover) || lover.IsAloneLover)) impostors++;
        }

        if (impostors * 2 >= totalAlive) NebulaAPI.CurrentGame?.TriggerGameEnd(NebulaGameEnd.ImpostorWin, GameEndReason.Situation);
    }
}

[NebulaPreprocess(PreprocessPhase.BuildNoSModule)]
public class ImpostorBasicRuleOperator : AbstractModule<Virial.Game.Game>, IGameOperator
{
    static ImpostorBasicRuleOperator() => DIManager.Instance.RegisterModule(() => new ImpostorBasicRuleOperator());

    private ImpostorBasicRuleOperator() => this.RegisterPermanently();

    [OnlyLocalPlayer]
    void OnSetRole(PlayerRoleSetEvent ev)
    {
        if (ev.Role.Role.Category == RoleCategory.ImpostorRole)
        {
            ModSingleton<RadioManager>.Instance?.Register(RadioKind.Impostor, Language.Translate("voiceChat.info.impostorRadio"), p => p.Role.Role.Category == RoleCategory.ImpostorRole, ev.Role, VColor.ImpostorColor);
            if (Impostor.CanSwitchToCrewmateVisionOption) new ImpostorVisionSwitcher(ev.Role).Register(ev.Role);
        }
    }

    bool thereIsSpy = false;

    void OnCheckCanKill(PlayerCheckCanKillLocalEvent ev)
    {
        thereIsSpy |= GamePlayer.AllPlayers.Any(p => !p.IsImpostor && p.IsImpostorlike);
        if (thereIsSpy) return; //Spyが存在するならフレンドリーファイアを強制で有効化
        if (ev.Player.IsImpostor && ev.Target.IsImpostor) ev.SetAsCannotKillBasically(); 
    }

    void OnPlayerDie(PlayerDieEvent ev)
    {
        ModSingleton<IWinningOpportunity>.Instance.SetOpportunity(NebulaTeams.ImpostorTeam, KillerOpportunityHelpers.CalcTeamOpportunity(p => p.IsImpostor, p => p.IsMadmate));
    }

    void ClaimImpostorRemaining(KillerTeamCallback callback)
    {
        if (callback.ExcludedTeam != NebulaTeams.ImpostorTeam && GamePlayer.AllPlayers.Any(p => p.IsImpostor && p.IsAlive)) callback.MarkRemaining();
    }

    void CheckSameSide(PlayerIsSameSideCallback ev)
    {
        if ((ev.Player1.IsImpostor || ev.Player1.IsMadmate) && (ev.Player2.IsImpostor || ev.Player2.IsMadmate)) ev.MarkAsSameSide();
    }
}

internal class ImpostorVisionSwitcher : IGameOperator
{
    static private readonly Image buttonSprite = SpriteLoader.FromResource("Nebula.Resources.Buttons.ImpostorLightButton.png", 115f);
    static private readonly IDividedSpriteLoader noticeIcons = DividedSpriteLoader.FromResource("Nebula.Resources.UpperInfoIcons.png", 100f, 50, 50, true);
    static public bool UsingCrewmateVision { get; private set; } = false;

    public ImpostorVisionSwitcher(RuntimeRole role)
    {
        UsingCrewmateVision = false;
        var player = role.MyPlayer;
        var button = NebulaAPI.Modules.AbilityButton(role, isLeftSideButton: true)
            .BindKey(Virial.Compat.VirtualKeyInput.VisionSwitch, "impostor.switchVision")
            .SetLabel("switchVision")
            .SetImage(buttonSprite);
        button.Visibility = _ => !player.IsDead;
        button.Availability = _ => !player.IsDead;
        button.OnClick = button =>
        {
            UsingCrewmateVision = !UsingCrewmateVision;
            ShowNotice();
        };
        myPlayer = role.MyPlayer;
    }

    private GamePlayer myPlayer;

    private void ShowNotice()
    {
        DefinedRole role = UsingCrewmateVision ? Nebula.Roles.Crewmate.Crewmate.MyRole : Impostor.MyRole;
        var text = Language.Translate(UsingCrewmateVision ? "ui.visionSwitch.crewmate" : "ui.visionSwitch.impostor").Color(role.Color);
        UpperNotice.Show(UpperNotice.IconWidget(noticeIcons.GetSprite(UsingCrewmateVision ? 1 : 0), "ui.visionSwitch.header", text), 1.2f);
    }

    void OnTaskPhaseRestart(TaskPhaseRestartEvent ev)
    {
        if (!myPlayer.IsDead) ShowNotice();
    }

    void IGameOperator.OnReleased() => UsingCrewmateVision = false;
}

internal static class KillerOpportunityHelpers { 
    static public float CalcTeamOpportunity(Predicate<GamePlayer> isKiller, Predicate<GamePlayer> isFriend,float coeff = 0.15f)
    {
        float killerScore = 0f, allPlayerScore = 0f;
        foreach (var p in GamePlayer.AllPlayers)
        {
            if (p.IsAlive)
            {
                allPlayerScore += 1f;
                if (isKiller.Invoke(p)) killerScore += 2f;
                else if (isFriend.Invoke(p)) killerScore += 1f;
            }
        }
        return 1f + (killerScore - allPlayerScore) * coeff;
    }
}
