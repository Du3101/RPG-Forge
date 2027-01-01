namespace RpgForge.Application.Commands;

public sealed class CommandHistory
{
    private readonly List<IAppCommand> _entries = [];

    public IReadOnlyList<IAppCommand> Entries => _entries;

    public void Record(IAppCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        _entries.Add(command);
    }

    public void Clear() => _entries.Clear();
}
