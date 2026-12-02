using MremoteLP.Core.QuickConnect;

namespace MremoteLP.App.Services.Tabs;

/// <summary>Ce qu'il faut pour rouvrir un onglet fermé.</summary>
public sealed record ClosedTabInfo(Guid? SessionId, QuickConnectRequest? Request);

/// <summary>Pile bornée des onglets fermés (Ctrl+Maj+T).</summary>
public sealed class ClosedTabStack(int capacity = 20)
{
    private readonly LinkedList<ClosedTabInfo> _items = new();

    public int Count => _items.Count;

    public void Push(ClosedTabInfo info)
    {
        _items.AddFirst(info);
        while (_items.Count > capacity)
        {
            _items.RemoveLast();
        }
    }

    public bool TryPop(out ClosedTabInfo? info)
    {
        info = _items.First?.Value;
        if (info is null)
        {
            return false;
        }

        _items.RemoveFirst();
        return true;
    }
}
