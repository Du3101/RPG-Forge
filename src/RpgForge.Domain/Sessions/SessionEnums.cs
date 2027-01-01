namespace RpgForge.Domain.Sessions;

public enum SessionTokenSourceKind
{
    ProjectCharacter,
    InternalCreature,
    ImportedCreature
}

public enum TokenHudDensityMode
{
    AllTokens,
    SelectedOrActiveTurn,
    Hidden
}

public enum SceneSwitchTokenPolicy
{
    KeepAll,
    KeepPcsOnly,
    ClearAll
}

public enum InitiativeMutationKind
{
    MoveUp,
    MoveDown,
    SortByNumericDescending
}

public enum TurnAdvanceDirection
{
    Next,
    Previous
}
