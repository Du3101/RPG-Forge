using RpgForge.Domain.Characters;

namespace RpgForge.Application.Commands;

public sealed record CharacterEditEntry(
    IAppCommand Command,
    CharacterDocument Before,
    CharacterDocument After);

public sealed class UndoRedoCommandHistory
{
    public const int DefaultMaxSteps = 100;

    private readonly int _maxSteps;
    private readonly LinkedList<CharacterEditEntry> _undoList = new();
    private readonly Stack<CharacterEditEntry> _redoStack = new();

    public int MaxSteps => _maxSteps;
    public int UndoCount => _undoList.Count;
    public int RedoCount => _redoStack.Count;
    public bool CanUndo => _undoList.Count > 0;
    public bool CanRedo => _redoStack.Count > 0;

    public UndoRedoCommandHistory(int maxSteps = DefaultMaxSteps)
    {
        if (maxSteps <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxSteps));
        }

        _maxSteps = maxSteps;
    }

    public void Push(IAppCommand command, CharacterDocument before, CharacterDocument after)
    {
        ArgumentNullException.ThrowIfNull(command);
        _undoList.AddLast(new CharacterEditEntry(command, before, after));
        while (_undoList.Count > _maxSteps)
        {
            _undoList.RemoveFirst();
        }

        _redoStack.Clear();
    }

    public CharacterEditEntry? Undo()
    {
        if (_undoList.Last is null)
        {
            return null;
        }

        var entry = _undoList.Last.Value;
        _undoList.RemoveLast();
        _redoStack.Push(entry);
        return entry;
    }

    public CharacterEditEntry? Redo()
    {
        if (_redoStack.Count == 0)
        {
            return null;
        }

        var entry = _redoStack.Pop();
        _undoList.AddLast(entry);
        return entry;
    }

    public void Clear()
    {
        _undoList.Clear();
        _redoStack.Clear();
    }
}
