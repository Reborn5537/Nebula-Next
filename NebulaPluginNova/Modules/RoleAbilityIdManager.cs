using System.Diagnostics.CodeAnalysis;
using Virial;
using Virial.DI;
using Virial.Game;
using Virial.Runtime;

namespace Nebula.Modules;

/// <summary>
/// 役職の能力に一意なIDを与え、そのIDを今持っている能力を引けるようにする。
/// </summary>
/// <remarks>
/// IDは役職の引数で受け渡され、設置物はこのIDで持ち主の能力を探す。
/// 能力は全クライアントで同じ順番に生成されるので、プレイヤーごとに数えればどのクライアントでも同じIDになる。
/// </remarks>
[NebulaPreprocess(PreprocessPhase.BuildNoSModule)]
internal class RoleAbilityIdManager : AbstractModule<Virial.Game.Game>
{
    static public void Preprocess(NebulaPreprocessor preprocess) =>
        DIManager.Instance.RegisterModule(() => new RoleAbilityIdManager());

    private RoleAbilityIdManager()
    {
        ModSingleton<RoleAbilityIdManager>.Instance = this;
    }

    private const int PlayerIdBits = 5;

    private record Owner(IPlayerAbility Ability, Action<int> OnReassigned);

    private readonly Dictionary<byte, int> issuedCount = [];
    private readonly Dictionary<int, Owner> owners = [];

    public int Issue(byte playerId)
    {
        issuedCount.TryGetValue(playerId, out var count);
        issuedCount[playerId] = count + 1;
        return playerId | (count << PlayerIdBits);
    }

    /// <summary>
    /// 受け取ったIDがあればそれを、無ければ新たに発行したIDを登録して返します。
    /// </summary>
    /// <remarks>
    /// 同じIDを持つ能力が既にあれば、後から登録した能力がIDを引き継ぎ、元の能力には新たなIDが振り直されます。
    /// </remarks>
    /// <param name="onReassigned">IDが振り直されたときに、新たなIDを受け取ります。</param>
    static public int IssueOrInherit(IPlayerAbility ability, int? inheritedId, Action<int> onReassigned)
    {
        var manager = ModSingleton<RoleAbilityIdManager>.Instance;
        if (manager == null) return inheritedId ?? ability.MyPlayer.PlayerId;

        int id = inheritedId ?? manager.Issue(ability.MyPlayer.PlayerId);
        if (manager.owners.TryGetValue(id, out var previous) && previous.Ability != ability)
        {
            int newId = manager.Issue(previous.Ability.MyPlayer.PlayerId);
            manager.owners[newId] = previous;
            previous.OnReassigned(newId);
        }
        manager.owners[id] = new(ability, onReassigned);
        return id;
    }

    static public void Release(int id, IPlayerAbility ability)
    {
        var manager = ModSingleton<RoleAbilityIdManager>.Instance;
        if (manager == null) return;
        if (manager.owners.TryGetValue(id, out var current) && current.Ability == ability) manager.owners.Remove(id);
    }

    static public bool TryGetAbility<T>(int id, [MaybeNullWhen(false)] out T ability) where T : class, IPlayerAbility
    {
        ability = null;
        var manager = ModSingleton<RoleAbilityIdManager>.Instance;
        if (manager == null || !manager.owners.TryGetValue(id, out var found)) return false;
        if (found.Ability.IsDeadObject) return false;
        ability = found.Ability as T;
        return ability != null;
    }

    /// <summary>
    /// IDを持つ能力が、このクライアントのプレイヤーのものであればtrueを返します。
    /// </summary>
    static public bool IsLocalOwned(int id) => TryGetAbility<IPlayerAbility>(id, out var ability) && ability.MyPlayer.AmOwner;

    static public int? GetInheritedId(int[] arguments, int index) => arguments.Length > index ? arguments[index] : null;
}
