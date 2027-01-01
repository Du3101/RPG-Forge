using RpgForge.Domain.Scenes;

namespace RpgForge.Domain.Sessions;

public sealed record SessionSceneOverrides
{
    public static SessionSceneOverrides Empty { get; } = new(
        new Dictionary<Guid, bool>(),
        new Dictionary<Guid, bool>(),
        new HashSet<Guid>(),
        new HashSet<Guid>(),
        null);

    public IReadOnlyDictionary<Guid, bool> DoorStates { get; }
    public IReadOnlyDictionary<Guid, bool> LightStates { get; }
    public IReadOnlySet<Guid> HiddenObjectIds { get; }
    public IReadOnlySet<Guid> HiddenGroupIds { get; }
    public AtmosphereConfig? AtmosphereOverride { get; }

    public SessionSceneOverrides(
        IReadOnlyDictionary<Guid, bool>? doorStates = null,
        IReadOnlyDictionary<Guid, bool>? lightStates = null,
        IReadOnlySet<Guid>? hiddenObjectIds = null,
        IReadOnlySet<Guid>? hiddenGroupIds = null,
        AtmosphereConfig? atmosphereOverride = null)
    {
        DoorStates = doorStates is null
            ? new Dictionary<Guid, bool>()
            : new Dictionary<Guid, bool>(doorStates);
        LightStates = lightStates is null
            ? new Dictionary<Guid, bool>()
            : new Dictionary<Guid, bool>(lightStates);
        HiddenObjectIds = hiddenObjectIds is null
            ? new HashSet<Guid>()
            : new HashSet<Guid>(hiddenObjectIds);
        HiddenGroupIds = hiddenGroupIds is null
            ? new HashSet<Guid>()
            : new HashSet<Guid>(hiddenGroupIds);
        AtmosphereOverride = atmosphereOverride;
    }

    public SessionSceneOverrides WithDoorState(Guid objectId, bool isOpen)
    {
        var copy = new Dictionary<Guid, bool>(DoorStates) { [objectId] = isOpen };
        return new(copy, LightStates, HiddenObjectIds, HiddenGroupIds, AtmosphereOverride);
    }

    public SessionSceneOverrides WithLightState(Guid targetId, bool isOn)
    {
        var copy = new Dictionary<Guid, bool>(LightStates) { [targetId] = isOn };
        return new(DoorStates, copy, HiddenObjectIds, HiddenGroupIds, AtmosphereOverride);
    }

    public SessionSceneOverrides WithObjectVisibility(Guid objectId, bool isVisible)
    {
        var copy = new HashSet<Guid>(HiddenObjectIds);
        if (isVisible)
        {
            copy.Remove(objectId);
        }
        else
        {
            copy.Add(objectId);
        }

        return new(DoorStates, LightStates, copy, HiddenGroupIds, AtmosphereOverride);
    }

    public SessionSceneOverrides WithGroupVisibility(Guid groupId, bool isVisible)
    {
        var copy = new HashSet<Guid>(HiddenGroupIds);
        if (isVisible)
        {
            copy.Remove(groupId);
        }
        else
        {
            copy.Add(groupId);
        }

        return new(DoorStates, LightStates, HiddenObjectIds, copy, AtmosphereOverride);
    }

    public SessionSceneOverrides ShowAllHidden() =>
        new(DoorStates, LightStates, new HashSet<Guid>(), new HashSet<Guid>(), AtmosphereOverride);

    public SessionSceneOverrides WithAtmosphereOverride(AtmosphereConfig? atmosphere) =>
        new(DoorStates, LightStates, HiddenObjectIds, HiddenGroupIds, atmosphere);

    public bool StructurallyEquals(SessionSceneOverrides? other)
    {
        if (other is null) return false;
        if (ReferenceEquals(this, other)) return true;

        return DictEquals(DoorStates, other.DoorStates) &&
               DictEquals(LightStates, other.LightStates) &&
               HiddenObjectIds.SetEquals(other.HiddenObjectIds) &&
               HiddenGroupIds.SetEquals(other.HiddenGroupIds) &&
               AtmosphereOverride == other.AtmosphereOverride;
    }

    private static bool DictEquals(IReadOnlyDictionary<Guid, bool> a, IReadOnlyDictionary<Guid, bool> b)
    {
        if (a.Count != b.Count) return false;
        foreach (var pair in a)
        {
            if (!b.TryGetValue(pair.Key, out var val) || val != pair.Value)
            {
                return false;
            }
        }

        return true;
    }
}
