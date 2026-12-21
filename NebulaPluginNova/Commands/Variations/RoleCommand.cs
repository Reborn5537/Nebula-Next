using Nebula.Commands.Tokens;
using Virial.Command;
using Virial.Compat;

namespace Nebula.Commands.Variations;

public class RoleCommand : ICommand
{
    IEnumerable<CommandComplement> ICommand.Complement(string label, IReadOnlyArray<ICommandToken> arguments, string? last, ICommandExecutor executor)
    {
        return [];
    }

    CoTask<ICommandToken> ICommand.Evaluate(string label, IReadOnlyArray<ICommandToken> arguments, CommandEnvironment env)
    {
        if (CommandHelper.DenyByOpPermission(env, out var p)) return p;

        string usage = label + " get <player>\n" + label + " set <player> <role> [<arguments>]\n" + label + " swap <from> <to>";
        if (arguments.Count == 0) return new CoImmediateErrorTask<ICommandToken>(env.Logger, usage);

        return arguments[0] switch
        {
            StringCommandToken { Token: "get" } => EvaluateGet(label, arguments, env),
            StringCommandToken { Token: "set" } => EvaluateSet(label, arguments, env),
            StringCommandToken { Token: "swap" } => EvaluateSwap(label, arguments, env),
            _ => new CoImmediateErrorTask<ICommandToken>(env.Logger, usage)
        };
    }

    private CoTask<ICommandToken> EvaluateGet(string label, IReadOnlyArray<ICommandToken> arguments, CommandEnvironment env)
    {
        if (arguments.Count != 2)
            return new CoImmediateErrorTask<ICommandToken>(env.Logger, label + " get <player>");

        IEnumerable<GamePlayer> players = null!;
        return arguments[1].AsEnumerable(env).AsParallel<GamePlayer>(env).Action(p => players = p).Chain(_ =>
        {
            var role = players.FirstOrDefault()?.Role.Role;
            if (role == null) return new CoImmediateErrorTask<ICommandToken>();
            return (CoTask<ICommandToken>) new CoImmediateTask<ICommandToken>(new RoleCommandToken(role));
        });
    }

    private CoTask<ICommandToken> EvaluateSet(string label, IReadOnlyArray<ICommandToken> arguments, CommandEnvironment env)
    {
        if (arguments.Count != 3 && arguments.Count != 4)
            return new CoImmediateErrorTask<ICommandToken>(env.Logger, label + " set <player> <role> [<arguments>]");

        IEnumerable<GamePlayer> players = null!;
        CoTask<ICommandToken> task = arguments[1].AsEnumerable(env).AsParallel<GamePlayer>(env).Action(p => players = p);

        int[] roleArgs = new int[0];
        if (arguments.Count == 4)
            task = task.Chain(_ => arguments[3].AsEnumerable(env).As<int>(env).Action(vals => roleArgs = vals.ToArray()));

        return task.Chain(_ => arguments[2].AsValue<Virial.Assignable.DefinedRole>(env).Action(role => {
            using (RPCRouter.CreateSection("RoleCommand"))
            {
                foreach (var p in players) PlayerModInfo.RpcSetAssignable.Invoke((p.PlayerId, role.Id, roleArgs, RoleType.Role, Virial.Assignable.RoleAssignType.Standard));
            }
        }));
    }

    private CoTask<ICommandToken> EvaluateSwap(string label, IReadOnlyArray<ICommandToken> arguments, CommandEnvironment env)
    {
        if (arguments.Count != 3)
            return new CoImmediateErrorTask<ICommandToken>(env.Logger, label + " swap <from> <to>");

        GamePlayer from = null!, to = null!;
        return arguments[1].AsValue<GamePlayer>(env).Action(p => from = p)
            .Chain(_ => arguments[2].AsValue<GamePlayer>(env).Action(p => to = p))
            .Chain(_ =>
            {
                if (from == to) return new CoImmediateErrorTask<ICommandToken>(env.Logger, "The same player is specified.");

                IEnumerator CoSwap(CoBuiltInTask<ICommandToken> task)
                {
                    var role = from.Role.Role;
                    int[] roleArgs = [];
                    yield return from.Unbox().CoGetRoleArgument(args => roleArgs = args);

                    using (RPCRouter.CreateSection("RoleCommandSwap"))
                    {
                        PlayerModInfo.RpcSetAssignable.Invoke((to.PlayerId, role.Id, roleArgs, RoleType.Role, Virial.Assignable.RoleAssignType.Standard));
                        PlayerModInfo.RpcSetAssignable.Invoke((from.PlayerId, (Roles.Crewmate.Crewmate.MyRole as Virial.Assignable.DefinedRole).Id, [], RoleType.Role, Virial.Assignable.RoleAssignType.Standard));
                    }
                    task.Result = EmptyCommandToken.Token;
                }
                return (CoTask<ICommandToken>)new CoBuiltInTask<ICommandToken>(CoSwap);
            });
    }
}
