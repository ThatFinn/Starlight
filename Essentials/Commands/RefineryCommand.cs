using System;

namespace Starlight.Commands;

internal class RefineryCommand : StarlightCommand
{
    private static readonly List<string> Actions = new() { "add", "remove", "set", "get" };

    public override string ID => "refinery";
    public override string Usage => "refinery <add/remove/set/get> <item/*> [amount]";
    public override CommandType type => CommandType.Cheat;

    public override List<string> GetAutoComplete(int argIndex, string[] args)
    {
        if (argIndex == 0) return Actions;

        if (argIndex == 1)
        {
            if (!inGame) return null;

            var partial = args?[1] ?? string.Empty;
            var list    = new List<string>();

            foreach (var item in Items())
            {
                var name = item.GetCompactName();
                if (!list.Contains(name) && name.Contains(partial, StringComparison.OrdinalIgnoreCase)) list.Add(name);
            }

            list.Sort();

            var max = MAX_AUTOCOMPLETE.Get();
            if (list.Count > max) list.RemoveRange(max, list.Count - max);

            list.Add("*");
            return list;
        }

        if (argIndex == 2 && args[0] != "get") return new List<string> { "1", "5", "10", "20", "30", "50" };

        return null;
    }

    public override bool Execute(string[] args)
    {
        if (!args.IsBetween(2, 3)) return SendUsage();
        if (!inGame) return SendLoadASaveFirst();
        if (!Actions.Contains(args[0])) return SendNotValidOption(args[0]);

        var action = args[0];

        if (args.Length == 2 && action == "set") return SendUsage();
        if (args.Length == 3 && action == "get") return SendErrorToManyArgs(action);

        var amount = 1;
        if (args.Length == 3 && !TryParseInt(args[2], out amount, action == "set" ? 0 : 1, true)) return false;

        if (args[1] == "*")
        {
            foreach (var item in Items())
            {
                if (action == "get") SendCount(item);
                else Change(item, action, amount);
            }

            if (action != "get") SendMessage(Tr($"cmd.refinery.successall{action}", amount));
            return true;
        }

        var ident = LookupEUtil.GetIdentifiableTypeByName(args[1]);
        if (ident == null) return SendNotValidIdentType(args[1]);

        var itemName = ident.GetName();
        if (!sceneContext.GadgetDirector._refineryTypeGroup.IsMember(ident))
            return SendError(Tr("cmd.refinery.notrefineryitem", itemName));

        if (action == "get")
        {
            SendCount(ident);
            return true;
        }

        var changed = Change(ident, action, amount);

        SendMessage(action == "set"
            ? Tr("cmd.refinery.successset", itemName, changed)
            : Tr($"cmd.refinery.success{action}", changed, itemName));

        return true;
    }

    private static List<IdentifiableType> Items()
    {
        var items = new List<IdentifiableType>();

        foreach (var item in sceneContext.GadgetDirector._refineryTypeGroup.GetAllMembersHashSet())
            if (item != null) items.Add(item);

        return items;
    }

    private void SendCount(IdentifiableType item) =>
        SendMessage(Tr("cmd.refinery.successget", sceneContext.GadgetDirector.GetItemCount(item), item.GetName()));

    /// <summary>
    /// Changes how many of an item are in the refinery
    /// </summary>
    /// <returns> The new count for "set", otherwise how many were added or removed </returns>
    private static int Change(IdentifiableType item, string action, int amount)
    {
        var director = sceneContext.GadgetDirector;
        var oldCount = director.GetItemCount(item);

        var wanted = action switch
        {
            "add"    => (long)oldCount + amount,
            "remove" => (long)oldCount - amount,
            _        => amount
        };

        var newCount = (int)Math.Clamp(wanted, 0L, Math.Max(oldCount, GadgetDirector.REFINERY_MAX));

        if (newCount != oldCount) director._model.SetCount(item, newCount);

        return action == "set" ? newCount : Math.Abs(newCount - oldCount);
    }
}