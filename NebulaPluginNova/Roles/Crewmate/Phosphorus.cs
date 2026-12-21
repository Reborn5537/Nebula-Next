using BepInEx.Unity.IL2CPP.Utils;
using Virial;
using Virial.Assignable;
using Virial.Configuration;
using Virial.Events.Game;
using Virial.Events.Game.Meeting;
using Virial.Events.Player;
using Virial.Game;
using Virial.Helpers;

namespace Nebula.Roles.Crewmate;

[NebulaRPCHolder]
public class Phosphorus : DefinedSingleAbilityRoleTemplate<Phosphorus.Ability>, DefinedRole, IAssignableDocument
{
    private Phosphorus():base("phosphorus", new(249,188,81), RoleCategory.CrewmateRole, Crewmate.MyTeam, [NumOfLampsOption, PlaceCoolDownOption, LampCoolDownOption, LampDurationOption, LampStrengthOption]) {
        ConfigurationHolder?.AddTags(ConfigurationTags.TagFunny);
        ConfigurationHolder!.Illustration = new NebulaSpriteLoader("Assets/NebulaAssets/Sprites/Configurations/Phosphorus.png");

        GameActionTypes.LanternPlacementAction = new("phosphorus.placement", this, isPlacementAction: true);
    }

    public override Ability CreateAbility(GamePlayer player, int[] arguments) => new Ability(player, arguments.GetAsBool(0), RoleAbilityIdManager.GetInheritedId(arguments, 1));
    AbilityAssignmentStatus DefinedRole.AssignmentStatus => AbilityAssignmentStatus.CanLoadToMadmate;

    static private readonly IntegerConfiguration NumOfLampsOption = NebulaAPI.Configurations.Configuration("options.role.phosphorus.numOfLamps", (1, 10), 2);
    static private readonly FloatConfiguration PlaceCoolDownOption = NebulaAPI.Configurations.Configuration("options.role.phosphorus.placeCoolDown", (5f, 60f, 5f), 15f, FloatConfigurationDecorator.Second);
    static private readonly FloatConfiguration LampCoolDownOption = NebulaAPI.Configurations.Configuration("options.role.phosphorus.lampCoolDown", (5f, 60f, 5f), 30f, FloatConfigurationDecorator.Second);
    static private readonly FloatConfiguration LampDurationOption = NebulaAPI.Configurations.Configuration("options.role.phosphorus.lampDuration", (7.5f, 30f, 2.5f), 15f, FloatConfigurationDecorator.Second);
    static private readonly FloatConfiguration LampStrengthOption = NebulaAPI.Configurations.Configuration("options.role.phosphorus.lampStrength", (0.25f, 5f, 0.25f), 1f, FloatConfigurationDecorator.Ratio);

    static public readonly Phosphorus MyRole = new();
    static private readonly GameStatsEntry StatsLantern = NebulaAPI.CreateStatsEntry("stats.phosphorus.lantern", GameStatsCategory.Roles, MyRole);
    static private readonly GameStatsEntry StatsLighting = NebulaAPI.CreateStatsEntry("stats.phosphorus.lighting", GameStatsCategory.Roles, MyRole);

    private static readonly IDividedSpriteLoader lanternSprite = XOnlyDividedSpriteLoader.FromResource("Nebula.Resources.Lantern.png", 100f, 4);

    [NebulaPreprocess(PreprocessPhase.PostRoles)]
    public class Lantern : NebulaSyncStandardObject, IGameOperator
    {
        public const string MyTag = "LanternGlobal";

        /// <summary>持ち主の能力のID。</summary>
        public int OwnerAbilityId { get; private init; }
        public bool Published { get; private set; }
        private float lastAlpha = -1f;

        private Lantern(Vector2 pos, int ownerAbilityId, bool published) : base(pos, ZOption.Just, true, lanternSprite.GetSprite(0), VColor.Clear)
        {
            OwnerAbilityId = ownerAbilityId;
            Published = published;
        }

        private void UpdateVisibility()
        {
            float alpha = Published ? 1f : RoleAbilityIdManager.IsLocalOwned(OwnerAbilityId) ? 0.5f : 0f;
            if (alpha == lastAlpha) return;
            lastAlpha = alpha;
            Color = new(1f, 1f, 1f, alpha);
        }

        public override void OnInstantiated()
        {
            base.OnInstantiated();
            UpdateVisibility();
        }

        void Update(GameUpdateEvent ev) => UpdateVisibility();

        public void Publish()
        {
            Published = true;
            UpdateVisibility();
        }

        static public IEnumerable<Lantern> GetLanterns(int abilityId) => NebulaSyncObject.GetObjects<Lantern>(MyTag).Where(l => l.OwnerAbilityId == abilityId);

        static Lantern()
        {
            NebulaSyncObject.RegisterInstantiater(MyTag, (args) => new Lantern(new(args[0], args[1]), (int)args[2], args[3] > 0f));
        }
    }

    bool IAssignableDocument.HasTips => false;
    bool IAssignableDocument.HasAbility => true;
    IEnumerable<AssignableDocumentImage> IAssignableDocument.GetDocumentImages()
    {
        yield return new(placeButtonSprite, "role.phosphorus.ability.place");
        yield return new(lanternButtonSprite, "role.phosphorus.ability.lantern");
    }

    static private readonly Image placeButtonSprite = SpriteLoader.FromResource("Nebula.Resources.Buttons.LanternPlaceButton.png", 115f);
    static private readonly Image lanternButtonSprite = SpriteLoader.FromResource("Nebula.Resources.Buttons.LanternButton.png", 115f);
    public class Ability : AbstractPlayerUsurpableAbility, IPlayerAbility, IGameOperator
    {
        public int AbilityId { get; private set; }
        int[] IPlayerAbility.AbilityArguments => [IsUsurped.AsInt(), AbilityId];

        private IEnumerable<Lantern> MyLanterns => Lantern.GetLanterns(AbilityId);
        private int[] PublishedLanternIds => MyLanterns.Where(l => l.Published).Select(l => l.ObjectId).ToArray();
        private bool HasPublishedLanterns => MyLanterns.Any(l => l.Published);
        private int LeftLanterns => NumOfLampsOption - MyLanterns.Count();

        /// <summary>
        /// 置いたことが伝わると、全クライアントで同じ識別子の記録が立つ。
        /// </summary>
        [OnlyMyPlayer]
        void OnPlaceLantern(PlayerDoGameActionEvent ev)
        {
            if (ev.ActionType.Id != GameActionTypes.LanternPlacementAction.Id) return;
            if (ev.Argument == null) return;

            //置いた直後は本人にしか見えない。
            ModSingleton<Nebula.Game.Statistics.MapObjectRecorder>.Instance?.Spawn(
                Nebula.Game.Statistics.MapObjectKinds.Lantern, ev.Position, hidden: true, id: ev.Argument.Value);
        }

        public Ability(GamePlayer player, bool isUsurped, int? abilityId) : base(player, isUsurped)
        {
            AbilityId = RoleAbilityIdManager.IssueOrInherit(this, abilityId, id => AbilityId = id);

            if (AmOwner)
            {
                StaticAchievementToken? acTokenChallenge = null;

                var lanternButton = NebulaAPI.Modules.EffectButton(this, MyPlayer, Virial.Compat.VirtualKeyInput.Ability,
                    LampCoolDownOption, LampDurationOption, "lantern", lanternButtonSprite, null, _ => HasPublishedLanterns)
                    .SetAsUsurpableButton(this);
                lanternButton.OnEffectStart = (button) =>
                {
                    var lanternIds = PublishedLanternIds;
                    CombinedRemoteProcess.CombinedRPC.Invoke(false, lanternIds.Select((id)=>RpcLantern.GetInvoker(id)).ToArray());
                    RpcUpdateLantern.Invoke((lanternIds, true, true));

                    StatsLighting.Progress();
                    if (acTokenChallenge == null)
                    {
                        var deadBodies = Helpers.AllDeadBodies();
                        if (MyLanterns.Any(l => l.Published && deadBodies.Any(d => d.TruePosition.Distance(l.Position) < 0.8f))) acTokenChallenge = new("phosphorus.challenge");
                    }
                };
                lanternButton.OnEffectEnd = (button) =>
                {
                    RpcUpdateLantern.Invoke((PublishedLanternIds, true, false));
                    lanternButton.StartCoolDown();
                };

                var placeButton = NebulaAPI.Modules.AbilityButton(this, MyPlayer, Virial.Compat.VirtualKeyInput.Ability,
                    PlaceCoolDownOption, "place", placeButtonSprite, null, _ => !HasPublishedLanterns && LeftLanterns > 0)
                    .SetAsUsurpableButton(this);
                placeButton.OnClick = (button) => {
                    var pos = AmongUsLLImpl.LocalPlayer.GetTruePosition();

                    //置いた時点で全体に生成するが、公開までは持ち主にしか見えない。
                    var placed = NebulaSyncObject.RpcInstantiate(Lantern.MyTag, [pos.x, pos.y, AbilityId, 0f]);
                    NebulaGameManager.Instance?.RpcDoGameAction(MyPlayer, pos, GameActionTypes.LanternPlacementAction, placed.ObjectId);

                    placeButton.UpdateUsesIcon(LeftLanterns.ToString());

                    placeButton.StartCoolDown();

                    StatsLantern.Progress();
                    new StaticAchievementToken("phosphorus.common1");
                    new StaticAchievementToken("phosphorus.common2");
                };
                placeButton.ShowUsesIcon(3, LeftLanterns.ToString());
            }
        }

        void IGameOperator.OnReleased() => RoleAbilityIdManager.Release(AbilityId, this);

        [Local]
        void OnMeetingStart(MeetingStartEvent ev)
        {
            //ランタンを全て設置していたら全員に公開する
            var lanterns = MyLanterns.ToArray();
            if (lanterns.Length < NumOfLampsOption || lanterns.All(l => l.Published)) return;

            RpcPublishLanterns.Invoke(lanterns.Where(l => !l.Published).Select(l => l.ObjectId).ToArray());

            //全体へ公開したので、ここから先は周りにも見える。
            RpcUpdateLantern.Invoke((lanterns.Select(l => l.ObjectId).ToArray(), true, false));
        }
    }

    static readonly RemoteProcess<int[]> RpcPublishLanterns = new("PublishLanterns",
        (message, _) =>
        {
            foreach (var id in message) NebulaSyncObject.GetObject<Lantern>(id)?.Publish();
        });

    /// <summary>
    /// ランタンのありさまを知らせる。置いた本人だけが送る。
    /// </summary>
    static readonly RemoteProcess<(int[] lanternIds, bool visible, bool lit)> RpcUpdateLantern = new("UpdateLantern",
        (message, _) =>
        {
            var recorder = ModSingleton<Nebula.Game.Statistics.MapObjectRecorder>.Instance;
            if (recorder == null) return;

            foreach (var id in message.lanternIds)
            {
                var tracker = recorder.Find(id);
                if (tracker == null) continue;

                tracker.SetHidden(!message.visible);
                tracker.SetStage(message.lit ? 1 : 0);
            }
        });

    public static RemoteProcess<int> RpcLantern = new(
      "Lantern",
      (message, _) =>
      {
          var lantern = NebulaSyncObject.GetObject<Lantern>(message);
          if (lantern != null)
          {
              SpriteRenderer lightRenderer = AmongUsUtil.GenerateCustomLight(lantern.Position);
              lightRenderer.transform.localScale *= LampStrengthOption;

              IEnumerator CoLight()
              {
                  float t = LampDurationOption;
                  float indexT = 0f;
                  int index = 0;
                  while (t > 0f)
                  {
                      t -= Time.deltaTime;
                      indexT -= Time.deltaTime;

                      if (indexT < 0f)
                      {
                          indexT = 0.13f;
                          lantern.Sprite = lanternSprite.GetSprite(index + 1);
                          index = (index + 1) % 3;
                      }
                      yield return null;
                  }

                  lantern.Sprite = lanternSprite.GetSprite(0);
                  t = 1f;

                  while (t > 0f)
                  {
                      t -= Time.deltaTime * 2.9f;
                      lightRenderer.material.color = new Color(1, 1, 1, t);
                      yield return null;
                  }

                  GameObject.Destroy(lightRenderer.gameObject);
              }

              IEnumerator CoLightBegin()
              {
                  float t;

                  t = 0.6f;
                  while (t > 0f)
                  {
                      t -= Time.deltaTime * 1.8f;
                      lightRenderer.material.color = new Color(1, 1, 1, t);
                      yield return null;
                  }

                  t = 0.4f;
                  while (t > 0f)
                  {
                      t -= Time.deltaTime * 0.8f;
                      lightRenderer.material.color = new Color(1, 1, 1, t);
                      yield return null;
                  }

                  while (t < 1f)
                  {
                      t += Time.deltaTime * 0.6f;
                      lightRenderer.material.color = new Color(1, 1, 1, t);
                      yield return null;
                  }

                  lightRenderer.material.color = UnityEngine.Color.white;
              }

              NebulaManager.Instance.StartCoroutine(CoLight());
              NebulaManager.Instance.StartCoroutine(CoLightBegin());
          }
      }
      );
}
