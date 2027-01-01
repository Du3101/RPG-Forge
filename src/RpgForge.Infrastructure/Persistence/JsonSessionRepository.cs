using System.Text.Json;
using System.Text.Json.Serialization;
using RpgForge.Application.Abstractions;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Dice;
using RpgForge.Domain.Scenes;
using RpgForge.Domain.Sessions;

namespace RpgForge.Infrastructure.Persistence;

public sealed class JsonSessionRepository : ISessionRepository
{
    public const string SessionsFolderName = "sessions";

    internal static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false,
        Converters = { new JsonStringEnumConverter() }
    };

    private static readonly HashSet<string> RootAllowed = new(StringComparer.Ordinal)
    {
        "schemaVersion", "id", "name", "createdAtUtc", "updatedAtUtc",
        "activeSceneId", "lastKnownSceneName", "tokens", "sceneOverrides",
        "tacticalGrid", "hudDensityMode", "initiative", "diceHistory"
    };

    private static readonly HashSet<string> TokenAllowed = new(StringComparer.Ordinal)
    {
        "id", "sourceKind", "sourceId", "displayName", "floorId",
        "position", "rotationYDeg", "scale", "pose", "isVisible",
        "tintColorHex", "notes", "trackerBars", "conditions", "ownerActorId"
    };

    private static readonly HashSet<string> Vec3Allowed = new(StringComparer.Ordinal) { "x", "y", "z" };

    private static readonly HashSet<string> TrackerBarAllowed = new(StringComparer.Ordinal)
    {
        "id", "label", "currentValue", "maxValue", "showOnMap"
    };

    private static readonly HashSet<string> OverridesAllowed = new(StringComparer.Ordinal)
    {
        "doorStates", "lightStates", "hiddenObjectIds", "hiddenGroupIds", "atmosphereOverride"
    };

    private static readonly HashSet<string> AtmosphereAllowed = new(StringComparer.Ordinal)
    {
        "preset", "skyTopColorHex", "skyHorizonColorHex", "ambientColorHex", "ambientEnergy",
        "sunColorHex", "sunEnergy", "sunPitchDeg", "sunYawDeg", "fogEnabled", "fogColorHex", "fogDensity"
    };

    private static readonly HashSet<string> GridAllowed = new(StringComparer.Ordinal)
    {
        "isVisible", "cellSizeMeters", "opacity", "snapTokensToGrid"
    };

    private static readonly HashSet<string> InitiativeAllowed = new(StringComparer.Ordinal)
    {
        "roundNumber", "activeEntryId", "entries"
    };

    private static readonly HashSet<string> InitiativeEntryAllowed = new(StringComparer.Ordinal)
    {
        "id", "linkedTokenId", "displayName", "numericValue", "orderLabel"
    };

    private static readonly HashSet<string> DiceRollAllowed = new(StringComparer.Ordinal)
    {
        "id", "timestampUtc", "actorId", "rawExpression", "normalizedExpression",
        "label", "groups", "total", "breakdown"
    };

    private static readonly HashSet<string> DiceGroupAllowed = new(StringComparer.Ordinal)
    {
        "expressionFragment", "diceCount", "faces", "selectionMode",
        "selectionCount", "rolls", "subtotal"
    };

    private static readonly HashSet<string> DieRollAllowed = new(StringComparer.Ordinal)
    {
        "index", "value", "faces", "isKept", "isNaturalMin", "isNaturalMax"
    };

    public Task<Result<SessionListResult>> ListAsync(string projectDirectory, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(projectDirectory))
        {
            return Task.FromResult(Result<SessionListResult>.Failure(ErrorCode.ProjectDirectoryInvalid));
        }

        var sessionsDir = Path.Combine(Path.GetFullPath(projectDirectory), SessionsFolderName);
        if (!Directory.Exists(sessionsDir))
        {
            return Task.FromResult(Result<SessionListResult>.Success(
                new SessionListResult(Array.Empty<SessionSummary>(), Array.Empty<AppWarning>())));
        }

        var availableScenes = ReadAvailableSceneNames(projectDirectory);
        var loaded = new List<SessionSummary>();
        var corruptedCount = 0;

        foreach (var file in Directory.EnumerateFiles(sessionsDir, "*.json", SearchOption.TopDirectoryOnly))
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var json = File.ReadAllText(file, AtomicFileWriter.Utf8NoBom);
                var parsed = DeserializeSession(json);
                if (!parsed.IsSuccess)
                {
                    corruptedCount++;
                    continue;
                }

                loaded.Add(parsed.Value!.ToSummary(availableScenes));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                corruptedCount++;
            }
        }

        var warnings = new List<AppWarning>();
        if (corruptedCount > 0)
        {
            warnings.Add(new AppWarning(
                WarningCode.SomeSessionsCorrupted,
                new Dictionary<string, string> { ["count"] = corruptedCount.ToString() }));
        }

        var ordered = loaded
            .OrderByDescending(s => s.UpdatedAtUtc)
            .ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return Task.FromResult(Result<SessionListResult>.Success(new SessionListResult(ordered, warnings)));
    }

    public Task<Result<SessionDocument>> LoadAsync(string projectDirectory, Guid sessionId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(projectDirectory))
        {
            return Task.FromResult(Result<SessionDocument>.Failure(ErrorCode.ProjectDirectoryInvalid));
        }

        if (sessionId == Guid.Empty)
        {
            return Task.FromResult(Result<SessionDocument>.Failure(ErrorCode.SessionNotFound));
        }

        var path = GetSessionFilePath(projectDirectory, sessionId);
        if (!File.Exists(path))
        {
            return Task.FromResult(Result<SessionDocument>.Failure(ErrorCode.SessionNotFound));
        }

        try
        {
            var json = File.ReadAllText(path, AtomicFileWriter.Utf8NoBom);
            return Task.FromResult(DeserializeSession(json));
        }
        catch (UnauthorizedAccessException)
        {
            return Task.FromResult(Result<SessionDocument>.Failure(ErrorCode.SaveFailedPermission));
        }
        catch (IOException)
        {
            return Task.FromResult(Result<SessionDocument>.Failure(ErrorCode.SessionFileCorrupted));
        }
    }

    public Task<Result> SaveAsync(string projectDirectory, SessionDocument document, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(projectDirectory))
        {
            return Task.FromResult(Result.Failure(ErrorCode.ProjectDirectoryInvalid));
        }

        try
        {
            var path = GetSessionFilePath(projectDirectory, document.Id);
            var json = SerializeSession(document);
            return Task.FromResult(AtomicFileWriter.WriteTextAtomically(path, json, createBackup: true));
        }
        catch (UnauthorizedAccessException)
        {
            return Task.FromResult(Result.Failure(ErrorCode.SaveFailedPermission));
        }
        catch (IOException)
        {
            return Task.FromResult(Result.Failure(ErrorCode.SaveFailedIo));
        }
    }

    public Task<Result> DeleteAsync(string projectDirectory, Guid sessionId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(projectDirectory))
        {
            return Task.FromResult(Result.Failure(ErrorCode.ProjectDirectoryInvalid));
        }

        if (sessionId == Guid.Empty)
        {
            return Task.FromResult(Result.Failure(ErrorCode.SessionNotFound));
        }

        try
        {
            var path = GetSessionFilePath(projectDirectory, sessionId);
            if (!File.Exists(path))
            {
                return Task.FromResult(Result.Failure(ErrorCode.SessionNotFound));
            }

            if (File.GetAttributes(path).HasFlag(FileAttributes.ReadOnly))
            {
                return Task.FromResult(Result.Failure(ErrorCode.SaveFailedPermission));
            }

            File.Delete(path);
            var bakPath = $"{path}.bak";
            if (File.Exists(bakPath))
            {
                try
                {
                    var attrs = File.GetAttributes(bakPath);
                    if (attrs.HasFlag(FileAttributes.ReadOnly))
                    {
                        File.SetAttributes(bakPath, attrs & ~FileAttributes.ReadOnly);
                    }

                    File.Delete(bakPath);
                }
                catch
                {
                    // Best-effort cleanup.
                }
            }

            return Task.FromResult(Result.Success());
        }
        catch (UnauthorizedAccessException)
        {
            return Task.FromResult(Result.Failure(ErrorCode.SaveFailedPermission));
        }
        catch (IOException)
        {
            return Task.FromResult(Result.Failure(ErrorCode.SaveFailedIo));
        }
    }

    internal static string GetSessionFilePath(string projectDirectory, Guid sessionId) =>
        Path.Combine(Path.GetFullPath(projectDirectory), SessionsFolderName, $"{sessionId:D}.json");

    private static Dictionary<Guid, string> ReadAvailableSceneNames(string projectDirectory)
    {
        var result = new Dictionary<Guid, string>();
        var scenesDir = Path.Combine(Path.GetFullPath(projectDirectory), JsonSceneRepository.ScenesFolderName);
        if (!Directory.Exists(scenesDir))
        {
            return result;
        }

        foreach (var file in Directory.EnumerateFiles(scenesDir, "*.json", SearchOption.TopDirectoryOnly))
        {
            try
            {
                var json = File.ReadAllText(file, AtomicFileWriter.Utf8NoBom);
                var parsed = JsonSceneRepository.DeserializeScene(json);
                if (parsed.IsSuccess)
                {
                    result[parsed.Value!.Id] = parsed.Value.Name;
                }
            }
            catch
            {
                // Ignore corrupted scenes here; scene gallery surfaces them separately.
            }
        }

        return result;
    }

    internal static string SerializeSession(SessionDocument doc)
    {
        var dto = new SessionDto
        {
            SchemaVersion = doc.SchemaVersion,
            Id = doc.Id,
            Name = doc.Name,
            CreatedAtUtc = doc.CreatedAtUtc.ToUniversalTime(),
            UpdatedAtUtc = doc.UpdatedAtUtc.ToUniversalTime(),
            ActiveSceneId = doc.ActiveSceneId,
            LastKnownSceneName = doc.LastKnownSceneName,
            Tokens = doc.Tokens.Select(t => new TokenDto
            {
                Id = t.Id,
                SourceKind = t.SourceKind.ToString(),
                SourceId = t.SourceId,
                DisplayName = t.DisplayName,
                FloorId = t.FloorId,
                Position = new Vec3Dto { X = t.Position.X, Y = t.Position.Y, Z = t.Position.Z },
                RotationYDeg = t.RotationYDeg,
                Scale = t.Scale,
                Pose = t.Pose.ToString(),
                IsVisible = t.IsVisible,
                TintColorHex = t.TintColorHex?.Value,
                Notes = t.Notes,
                TrackerBars = t.TrackerBars.Select(b => new TrackerBarDto
                {
                    Id = b.Id,
                    Label = b.Label,
                    CurrentValue = b.CurrentValue,
                    MaxValue = b.MaxValue,
                    ShowOnMap = b.ShowOnMap
                }).ToList(),
                Conditions = t.Conditions.ToList(),
                OwnerActorId = t.OwnerActorId
            }).ToList(),
            SceneOverrides = new OverridesDto
            {
                DoorStates = doc.SceneOverrides.DoorStates.ToDictionary(kv => kv.Key.ToString("D"), kv => kv.Value),
                LightStates = doc.SceneOverrides.LightStates.ToDictionary(kv => kv.Key.ToString("D"), kv => kv.Value),
                HiddenObjectIds = doc.SceneOverrides.HiddenObjectIds.ToList(),
                HiddenGroupIds = doc.SceneOverrides.HiddenGroupIds.ToList(),
                AtmosphereOverride = doc.SceneOverrides.AtmosphereOverride is null ? null : ToAtmosphereDto(doc.SceneOverrides.AtmosphereOverride)
            },
            TacticalGrid = new TacticalGridDto
            {
                IsVisible = doc.TacticalGrid.IsVisible,
                CellSizeMeters = doc.TacticalGrid.CellSizeMeters,
                Opacity = doc.TacticalGrid.Opacity,
                SnapTokensToGrid = doc.TacticalGrid.SnapTokensToGrid
            },
            HudDensityMode = doc.HudDensityMode.ToString(),
            Initiative = new InitiativeDto
            {
                RoundNumber = doc.Initiative.RoundNumber,
                ActiveEntryId = doc.Initiative.ActiveEntryId,
                Entries = doc.Initiative.Entries.Select(e => new InitiativeEntryDto
                {
                    Id = e.Id,
                    LinkedTokenId = e.LinkedTokenId,
                    DisplayName = e.DisplayName,
                    NumericValue = e.NumericValue,
                    OrderLabel = e.OrderLabel
                }).ToList()
            },
            DiceHistory = doc.DiceHistory.Select(r => new DiceRollDto
            {
                Id = r.Id,
                TimestampUtc = r.TimestampUtc.ToUniversalTime(),
                ActorId = r.ActorId,
                RawExpression = r.RawExpression,
                NormalizedExpression = r.NormalizedExpression,
                Label = r.Label,
                Groups = r.Groups.Select(g => new DiceGroupDto
                {
                    ExpressionFragment = g.ExpressionFragment,
                    DiceCount = g.DiceCount,
                    Faces = g.Faces,
                    SelectionMode = g.SelectionMode.ToString(),
                    SelectionCount = g.SelectionCount,
                    Rolls = g.Rolls.Select(die => new DieRollDto
                    {
                        Index = die.Index,
                        Value = die.Value,
                        Faces = die.Faces,
                        IsKept = die.IsKept,
                        IsNaturalMin = die.IsNaturalMin,
                        IsNaturalMax = die.IsNaturalMax
                    }).ToList(),
                    Subtotal = g.Subtotal
                }).ToList(),
                Total = r.Total,
                Breakdown = r.Breakdown
            }).ToList()
        };

        return JsonSerializer.Serialize(dto, SerializerOptions);
    }

    internal static Result<SessionDocument> DeserializeSession(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Disallow });
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !HasAllowedOnly(root, RootAllowed))
            {
                return Result<SessionDocument>.Failure(ErrorCode.SessionFileCorrupted, "root");
            }

            if (!root.TryGetProperty("schemaVersion", out var verProp) ||
                verProp.ValueKind != JsonValueKind.Number ||
                !verProp.TryGetInt32(out var version) ||
                version != SessionDocument.CurrentSchemaVersion)
            {
                return Result<SessionDocument>.Failure(ErrorCode.UnsupportedSchemaVersion);
            }

            if (!ValidateNestedProperties(root))
            {
                return Result<SessionDocument>.Failure(ErrorCode.SessionFileCorrupted, "unexpected_property");
            }

            var dto = root.Deserialize<SessionDto>(SerializerOptions);
            if (dto is null || dto.Id is null || dto.CreatedAtUtc is null || dto.UpdatedAtUtc is null ||
                dto.ActiveSceneId is null || dto.Tokens is null || dto.SceneOverrides is null ||
                dto.TacticalGrid is null || dto.Initiative is null || dto.DiceHistory is null)
            {
                return Result<SessionDocument>.Failure(ErrorCode.SessionFileCorrupted, "missing_fields");
            }

            if (!Enum.TryParse<TokenHudDensityMode>(dto.HudDensityMode, false, out var hudDensity))
            {
                return Result<SessionDocument>.Failure(ErrorCode.SessionFileCorrupted, "hudDensityMode");
            }

            var tokens = new List<SessionToken>(dto.Tokens.Count);
            foreach (var raw in dto.Tokens)
            {
                if (raw?.Id is null || raw.FloorId is null || raw.Position is null || raw.IsVisible is null)
                    return Result<SessionDocument>.Failure(ErrorCode.SessionFileCorrupted, "token");
                if (!Enum.TryParse<SessionTokenSourceKind>(raw.SourceKind, false, out var srcKind))
                    return Result<SessionDocument>.Failure(ErrorCode.SessionFileCorrupted, "token.sourceKind");
                if (!Enum.TryParse<CharacterPose>(raw.Pose, false, out var pose))
                    return Result<SessionDocument>.Failure(ErrorCode.SessionFileCorrupted, "token.pose");

                HexColor? tint = null;
                if (!string.IsNullOrEmpty(raw.TintColorHex))
                {
                    var tintRes = HexColor.Create(raw.TintColorHex);
                    if (!tintRes.IsSuccess) return Result<SessionDocument>.Failure(ErrorCode.SessionFileCorrupted, "token.tintColorHex");
                    tint = tintRes.Value;
                }

                var bars = new List<TokenTrackerBar>();
                if (raw.TrackerBars is not null)
                {
                    foreach (var rb in raw.TrackerBars)
                    {
                        if (rb?.Id is null) return Result<SessionDocument>.Failure(ErrorCode.SessionFileCorrupted, "trackerBar");
                        var bRes = TokenTrackerBar.Create(rb.Id.Value, rb.Label, rb.CurrentValue, rb.MaxValue, rb.ShowOnMap);
                        if (!bRes.IsSuccess) return Result<SessionDocument>.Failure(ErrorCode.SessionFileCorrupted, "trackerBar");
                        bars.Add(bRes.Value!);
                    }
                }

                var tRes = SessionToken.Create(
                    raw.Id.Value,
                    srcKind,
                    raw.SourceId,
                    raw.DisplayName,
                    raw.FloorId.Value,
                    new Vec3Value(raw.Position.X, raw.Position.Y, raw.Position.Z),
                    raw.RotationYDeg,
                    raw.Scale,
                    pose,
                    raw.IsVisible.Value,
                    tint,
                    raw.Notes,
                    bars,
                    raw.Conditions,
                    raw.OwnerActorId);
                if (!tRes.IsSuccess) return Result<SessionDocument>.Failure(ErrorCode.SessionFileCorrupted, "token");
                tokens.Add(tRes.Value!);
            }

            var doorStates = new Dictionary<Guid, bool>();
            if (dto.SceneOverrides.DoorStates is not null)
            {
                foreach (var kv in dto.SceneOverrides.DoorStates)
                {
                    if (!Guid.TryParse(kv.Key, out var g)) return Result<SessionDocument>.Failure(ErrorCode.SessionFileCorrupted, "doorStates");
                    doorStates[g] = kv.Value;
                }
            }

            var lightStates = new Dictionary<Guid, bool>();
            if (dto.SceneOverrides.LightStates is not null)
            {
                foreach (var kv in dto.SceneOverrides.LightStates)
                {
                    if (!Guid.TryParse(kv.Key, out var g)) return Result<SessionDocument>.Failure(ErrorCode.SessionFileCorrupted, "lightStates");
                    lightStates[g] = kv.Value;
                }
            }

            AtmosphereConfig? atmoOverride = null;
            if (dto.SceneOverrides.AtmosphereOverride is not null)
            {
                var aRes = ParseAtmosphere(dto.SceneOverrides.AtmosphereOverride);
                if (!aRes.IsSuccess) return Result<SessionDocument>.Failure(ErrorCode.SessionFileCorrupted, "atmosphereOverride");
                atmoOverride = aRes.Value;
            }

            var overrides = new SessionSceneOverrides(
                doorStates,
                lightStates,
                dto.SceneOverrides.HiddenObjectIds?.ToHashSet(),
                dto.SceneOverrides.HiddenGroupIds?.ToHashSet(),
                atmoOverride);

            var gridRes = TacticalGridConfig.Create(
                dto.TacticalGrid.IsVisible,
                dto.TacticalGrid.CellSizeMeters,
                dto.TacticalGrid.Opacity,
                dto.TacticalGrid.SnapTokensToGrid);
            if (!gridRes.IsSuccess) return Result<SessionDocument>.Failure(gridRes.Error!);

            var entries = new List<InitiativeEntry>();
            if (dto.Initiative.Entries is not null)
            {
                foreach (var re in dto.Initiative.Entries)
                {
                    if (re?.Id is null) return Result<SessionDocument>.Failure(ErrorCode.SessionFileCorrupted, "initiative.entry");
                    var eRes = InitiativeEntry.Create(re.Id.Value, re.LinkedTokenId, re.DisplayName, re.NumericValue, re.OrderLabel);
                    if (!eRes.IsSuccess) return Result<SessionDocument>.Failure(ErrorCode.SessionFileCorrupted, "initiative.entry");
                    entries.Add(eRes.Value!);
                }
            }

            var initRes = InitiativeTrackerState.Create(dto.Initiative.RoundNumber, dto.Initiative.ActiveEntryId, entries);
            if (!initRes.IsSuccess) return Result<SessionDocument>.Failure(initRes.Error!);

            var diceHistory = new List<DiceRollResult>(dto.DiceHistory.Count);
            foreach (var rd in dto.DiceHistory)
            {
                if (rd?.Id is null || rd.TimestampUtc is null || rd.RawExpression is null || rd.NormalizedExpression is null || rd.Breakdown is null)
                    return Result<SessionDocument>.Failure(ErrorCode.SessionFileCorrupted, "diceHistory");

                var groups = new List<DiceGroupRollResult>();
                if (rd.Groups is not null)
                {
                    foreach (var rg in rd.Groups)
                    {
                        if (rg is null || rg.ExpressionFragment is null || !Enum.TryParse<DiceSelectionMode>(rg.SelectionMode, false, out var selMode))
                            return Result<SessionDocument>.Failure(ErrorCode.SessionFileCorrupted, "diceHistory.group");

                        var rolls = new List<IndividualDieRoll>();
                        if (rg.Rolls is not null)
                        {
                            foreach (var rr in rg.Rolls)
                            {
                                if (rr is null) return Result<SessionDocument>.Failure(ErrorCode.SessionFileCorrupted, "diceHistory.roll");
                                rolls.Add(new IndividualDieRoll(rr.Index, rr.Value, rr.Faces, rr.IsKept, rr.IsNaturalMin, rr.IsNaturalMax));
                            }
                        }

                        groups.Add(new DiceGroupRollResult(rg.ExpressionFragment, rg.DiceCount, rg.Faces, selMode, rg.SelectionCount, rolls, rg.Subtotal));
                    }
                }

                diceHistory.Add(new DiceRollResult(
                    rd.Id.Value,
                    rd.TimestampUtc.Value.ToUniversalTime(),
                    rd.ActorId,
                    rd.RawExpression,
                    rd.NormalizedExpression,
                    rd.Label,
                    groups,
                    rd.Total,
                    rd.Breakdown));
            }

            return SessionDocument.Create(
                dto.Id.Value,
                dto.Name,
                dto.CreatedAtUtc.Value,
                dto.UpdatedAtUtc.Value,
                dto.ActiveSceneId.Value,
                dto.LastKnownSceneName,
                tokens,
                overrides,
                gridRes.Value!,
                hudDensity,
                initRes.Value!,
                diceHistory,
                dto.SchemaVersion);
        }
        catch (JsonException)
        {
            return Result<SessionDocument>.Failure(ErrorCode.SessionFileCorrupted);
        }
    }

    private static AtmosphereDto ToAtmosphereDto(AtmosphereConfig a) => new()
    {
        Preset = a.Preset.ToString(),
        SkyTopColorHex = a.SkyTopColorHex.Value,
        SkyHorizonColorHex = a.SkyHorizonColorHex.Value,
        AmbientColorHex = a.AmbientColorHex.Value,
        AmbientEnergy = a.AmbientEnergy,
        SunColorHex = a.SunColorHex.Value,
        SunEnergy = a.SunEnergy,
        SunPitchDeg = a.SunPitchDeg,
        SunYawDeg = a.SunYawDeg,
        FogEnabled = a.FogEnabled,
        FogColorHex = a.FogColorHex.Value,
        FogDensity = a.FogDensity
    };

    private static Result<AtmosphereConfig> ParseAtmosphere(AtmosphereDto dto)
    {
        if (!Enum.TryParse<AtmospherePreset>(dto.Preset, false, out var preset))
            return Result<AtmosphereConfig>.Failure(ErrorCode.SessionFileCorrupted, "preset");

        var skyTop = HexColor.Create(dto.SkyTopColorHex);
        var skyHor = HexColor.Create(dto.SkyHorizonColorHex);
        var amb = HexColor.Create(dto.AmbientColorHex);
        var sun = HexColor.Create(dto.SunColorHex);
        var fog = HexColor.Create(dto.FogColorHex);
        if (!skyTop.IsSuccess || !skyHor.IsSuccess || !amb.IsSuccess || !sun.IsSuccess || !fog.IsSuccess)
            return Result<AtmosphereConfig>.Failure(ErrorCode.SessionFileCorrupted, "atmosphere.colors");

        return AtmosphereConfig.Create(
            preset, skyTop.Value!, skyHor.Value!, amb.Value!, dto.AmbientEnergy,
            sun.Value!, dto.SunEnergy, dto.SunPitchDeg, dto.SunYawDeg,
            dto.FogEnabled, fog.Value!, dto.FogDensity);
    }

    private static bool ValidateNestedProperties(JsonElement root)
    {
        if (root.TryGetProperty("tacticalGrid", out var grid) && (grid.ValueKind != JsonValueKind.Object || !HasAllowedOnly(grid, GridAllowed)))
            return false;

        if (root.TryGetProperty("sceneOverrides", out var ov))
        {
            if (ov.ValueKind != JsonValueKind.Object || !HasAllowedOnly(ov, OverridesAllowed)) return false;
            if (ov.TryGetProperty("atmosphereOverride", out var atmo) && atmo.ValueKind != JsonValueKind.Null &&
                (atmo.ValueKind != JsonValueKind.Object || !HasAllowedOnly(atmo, AtmosphereAllowed)))
                return false;
        }

        if (root.TryGetProperty("initiative", out var init))
        {
            if (init.ValueKind != JsonValueKind.Object || !HasAllowedOnly(init, InitiativeAllowed)) return false;
            if (init.TryGetProperty("entries", out var entries) && entries.ValueKind == JsonValueKind.Array)
            {
                foreach (var e in entries.EnumerateArray())
                    if (e.ValueKind != JsonValueKind.Object || !HasAllowedOnly(e, InitiativeEntryAllowed)) return false;
            }
        }

        if (root.TryGetProperty("tokens", out var tokens) && tokens.ValueKind == JsonValueKind.Array)
        {
            foreach (var t in tokens.EnumerateArray())
            {
                if (t.ValueKind != JsonValueKind.Object || !HasAllowedOnly(t, TokenAllowed)) return false;
                if (t.TryGetProperty("position", out var pos) && (pos.ValueKind != JsonValueKind.Object || !HasAllowedOnly(pos, Vec3Allowed)))
                    return false;
                if (t.TryGetProperty("trackerBars", out var bars) && bars.ValueKind == JsonValueKind.Array)
                {
                    foreach (var b in bars.EnumerateArray())
                        if (b.ValueKind != JsonValueKind.Object || !HasAllowedOnly(b, TrackerBarAllowed)) return false;
                }
            }
        }

        if (root.TryGetProperty("diceHistory", out var hist) && hist.ValueKind == JsonValueKind.Array)
        {
            foreach (var r in hist.EnumerateArray())
            {
                if (r.ValueKind != JsonValueKind.Object || !HasAllowedOnly(r, DiceRollAllowed)) return false;
                if (r.TryGetProperty("groups", out var groups) && groups.ValueKind == JsonValueKind.Array)
                {
                    foreach (var g in groups.EnumerateArray())
                    {
                        if (g.ValueKind != JsonValueKind.Object || !HasAllowedOnly(g, DiceGroupAllowed)) return false;
                        if (g.TryGetProperty("rolls", out var rolls) && rolls.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var d in rolls.EnumerateArray())
                                if (d.ValueKind != JsonValueKind.Object || !HasAllowedOnly(d, DieRollAllowed)) return false;
                        }
                    }
                }
            }
        }

        return true;
    }

    private static bool HasAllowedOnly(JsonElement obj, HashSet<string> allowed)
    {
        foreach (var prop in obj.EnumerateObject())
        {
            if (!allowed.Contains(prop.Name))
            {
                return false;
            }
        }

        return true;
    }

    private sealed class SessionDto
    {
        public int SchemaVersion { get; set; }
        public Guid? Id { get; set; }
        public string? Name { get; set; }
        public DateTimeOffset? CreatedAtUtc { get; set; }
        public DateTimeOffset? UpdatedAtUtc { get; set; }
        public Guid? ActiveSceneId { get; set; }
        public string? LastKnownSceneName { get; set; }
        public List<TokenDto>? Tokens { get; set; }
        public OverridesDto? SceneOverrides { get; set; }
        public TacticalGridDto? TacticalGrid { get; set; }
        public string? HudDensityMode { get; set; }
        public InitiativeDto? Initiative { get; set; }
        public List<DiceRollDto>? DiceHistory { get; set; }
    }

    private sealed class Vec3Dto
    {
        public float X { get; set; }
        public float Y { get; set; }
        public float Z { get; set; }
    }

    private sealed class TrackerBarDto
    {
        public Guid? Id { get; set; }
        public string? Label { get; set; }
        public int CurrentValue { get; set; }
        public int MaxValue { get; set; }
        public bool ShowOnMap { get; set; }
    }

    private sealed class TokenDto
    {
        public Guid? Id { get; set; }
        public string? SourceKind { get; set; }
        public string? SourceId { get; set; }
        public string? DisplayName { get; set; }
        public Guid? FloorId { get; set; }
        public Vec3Dto? Position { get; set; }
        public float RotationYDeg { get; set; }
        public float Scale { get; set; }
        public string? Pose { get; set; }
        public bool? IsVisible { get; set; }
        public string? TintColorHex { get; set; }
        public string? Notes { get; set; }
        public List<TrackerBarDto>? TrackerBars { get; set; }
        public List<string>? Conditions { get; set; }
        public Guid? OwnerActorId { get; set; }
    }

    private sealed class OverridesDto
    {
        public Dictionary<string, bool>? DoorStates { get; set; }
        public Dictionary<string, bool>? LightStates { get; set; }
        public List<Guid>? HiddenObjectIds { get; set; }
        public List<Guid>? HiddenGroupIds { get; set; }
        public AtmosphereDto? AtmosphereOverride { get; set; }
    }

    private sealed class AtmosphereDto
    {
        public string? Preset { get; set; }
        public string? SkyTopColorHex { get; set; }
        public string? SkyHorizonColorHex { get; set; }
        public string? AmbientColorHex { get; set; }
        public float AmbientEnergy { get; set; }
        public string? SunColorHex { get; set; }
        public float SunEnergy { get; set; }
        public float SunPitchDeg { get; set; }
        public float SunYawDeg { get; set; }
        public bool FogEnabled { get; set; }
        public string? FogColorHex { get; set; }
        public float FogDensity { get; set; }
    }

    private sealed class TacticalGridDto
    {
        public bool IsVisible { get; set; }
        public float CellSizeMeters { get; set; }
        public float Opacity { get; set; }
        public bool SnapTokensToGrid { get; set; }
    }

    private sealed class InitiativeDto
    {
        public int RoundNumber { get; set; }
        public Guid? ActiveEntryId { get; set; }
        public List<InitiativeEntryDto>? Entries { get; set; }
    }

    private sealed class InitiativeEntryDto
    {
        public Guid? Id { get; set; }
        public Guid? LinkedTokenId { get; set; }
        public string? DisplayName { get; set; }
        public int? NumericValue { get; set; }
        public string? OrderLabel { get; set; }
    }

    private sealed class DiceRollDto
    {
        public Guid? Id { get; set; }
        public DateTimeOffset? TimestampUtc { get; set; }
        public Guid? ActorId { get; set; }
        public string? RawExpression { get; set; }
        public string? NormalizedExpression { get; set; }
        public string? Label { get; set; }
        public List<DiceGroupDto>? Groups { get; set; }
        public long Total { get; set; }
        public string? Breakdown { get; set; }
    }

    private sealed class DiceGroupDto
    {
        public string? ExpressionFragment { get; set; }
        public int DiceCount { get; set; }
        public int Faces { get; set; }
        public string? SelectionMode { get; set; }
        public int SelectionCount { get; set; }
        public List<DieRollDto>? Rolls { get; set; }
        public long Subtotal { get; set; }
    }

    private sealed class DieRollDto
    {
        public int Index { get; set; }
        public int Value { get; set; }
        public int Faces { get; set; }
        public bool IsKept { get; set; }
        public bool IsNaturalMin { get; set; }
        public bool IsNaturalMax { get; set; }
    }
}
