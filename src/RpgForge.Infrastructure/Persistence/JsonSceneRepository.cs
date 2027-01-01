using System.Text.Json;
using System.Text.Json.Serialization;
using RpgForge.Application.Abstractions;
using RpgForge.Domain.Assets;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Scenes;

namespace RpgForge.Infrastructure.Persistence;

public sealed class JsonSceneRepository : ISceneRepository
{
    public const string ScenesFolderName = "scenes";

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
        "basePlane", "atmosphere", "floors", "objects", "groups", "lights"
    };

    private static readonly HashSet<string> BasePlaneAllowed = new(StringComparer.Ordinal)
    {
        "sizeMeters", "surface"
    };

    private static readonly HashSet<string> AtmosphereAllowed = new(StringComparer.Ordinal)
    {
        "preset", "skyTopColorHex", "skyHorizonColorHex", "ambientColorHex", "ambientEnergy",
        "sunColorHex", "sunEnergy", "sunPitchDeg", "sunYawDeg", "fogEnabled", "fogColorHex", "fogDensity"
    };

    private static readonly HashSet<string> FloorAllowed = new(StringComparer.Ordinal)
    {
        "id", "index", "name", "heightMeters"
    };

    private static readonly HashSet<string> Vec3Allowed = new(StringComparer.Ordinal) { "x", "y", "z" };
    private static readonly HashSet<string> TransformAllowed = new(StringComparer.Ordinal) { "position", "rotationYDeg", "scale" };
    private static readonly HashSet<string> InteractiveAllowed = new(StringComparer.Ordinal) { "defaultDoorOpen", "defaultLightOn" };
    private static readonly HashSet<string> EmissionAllowed = new(StringComparer.Ordinal)
    {
        "kind", "colorHex", "intensity", "rangeMeters", "spotAngleDeg", "castShadow", "isDefaultOn"
    };
    private static readonly HashSet<string> ObjectAllowed = new(StringComparer.Ordinal)
    {
        "id", "assetSource", "assetId", "label", "floorId", "groupId",
        "transform", "isVisibleInEditor", "interactiveState", "lightEmission"
    };
    private static readonly HashSet<string> GroupAllowed = new(StringComparer.Ordinal)
    {
        "id", "name", "floorId", "isVisibleInEditor"
    };
    private static readonly HashSet<string> LightAllowed = new(StringComparer.Ordinal)
    {
        "id", "label", "floorId", "position", "pitchDeg", "yawDeg", "emission", "isVisibleInEditor"
    };

    public Task<Result<SceneListResult>> ListAsync(string projectDirectory, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(projectDirectory))
        {
            return Task.FromResult(Result<SceneListResult>.Failure(ErrorCode.ProjectDirectoryInvalid));
        }

        var scenesDir = Path.Combine(Path.GetFullPath(projectDirectory), ScenesFolderName);
        if (!Directory.Exists(scenesDir))
        {
            return Task.FromResult(Result<SceneListResult>.Success(
                new SceneListResult(Array.Empty<SceneDocument>(), Array.Empty<AppWarning>())));
        }

        var loaded = new List<SceneDocument>();
        var corruptedCount = 0;

        foreach (var file in Directory.EnumerateFiles(scenesDir, "*.json", SearchOption.TopDirectoryOnly))
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var json = File.ReadAllText(file, AtomicFileWriter.Utf8NoBom);
                var parsed = DeserializeScene(json);
                if (!parsed.IsSuccess)
                {
                    corruptedCount++;
                    continue;
                }

                loaded.Add(parsed.Value!);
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
                WarningCode.SomeScenesCorrupted,
                new Dictionary<string, string> { ["count"] = corruptedCount.ToString() }));
        }

        return Task.FromResult(Result<SceneListResult>.Success(new SceneListResult(loaded, warnings)));
    }

    public Task<Result<SceneDocument>> LoadAsync(string projectDirectory, Guid sceneId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(projectDirectory))
        {
            return Task.FromResult(Result<SceneDocument>.Failure(ErrorCode.ProjectDirectoryInvalid));
        }

        if (sceneId == Guid.Empty)
        {
            return Task.FromResult(Result<SceneDocument>.Failure(ErrorCode.SceneNotFound));
        }

        var path = GetSceneFilePath(projectDirectory, sceneId);
        if (!File.Exists(path))
        {
            return Task.FromResult(Result<SceneDocument>.Failure(ErrorCode.SceneNotFound));
        }

        try
        {
            var json = File.ReadAllText(path, AtomicFileWriter.Utf8NoBom);
            return Task.FromResult(DeserializeScene(json));
        }
        catch (UnauthorizedAccessException)
        {
            return Task.FromResult(Result<SceneDocument>.Failure(ErrorCode.SaveFailedPermission));
        }
        catch (IOException)
        {
            return Task.FromResult(Result<SceneDocument>.Failure(ErrorCode.SceneFileCorrupted));
        }
    }

    public Task<Result> SaveAsync(string projectDirectory, SceneDocument document, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(projectDirectory))
        {
            return Task.FromResult(Result.Failure(ErrorCode.ProjectDirectoryInvalid));
        }

        try
        {
            var path = GetSceneFilePath(projectDirectory, document.Id);
            var json = SerializeScene(document);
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

    public Task<Result> DeleteAsync(string projectDirectory, Guid sceneId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(projectDirectory))
        {
            return Task.FromResult(Result.Failure(ErrorCode.ProjectDirectoryInvalid));
        }

        if (sceneId == Guid.Empty)
        {
            return Task.FromResult(Result.Failure(ErrorCode.SceneNotFound));
        }

        try
        {
            var path = GetSceneFilePath(projectDirectory, sceneId);
            if (!File.Exists(path))
            {
                return Task.FromResult(Result.Failure(ErrorCode.SceneNotFound));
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

    internal static string GetSceneFilePath(string projectDirectory, Guid sceneId) =>
        Path.Combine(Path.GetFullPath(projectDirectory), ScenesFolderName, $"{sceneId:D}.json");

    internal static string SerializeScene(SceneDocument doc)
    {
        var dto = new SceneDto
        {
            SchemaVersion = doc.SchemaVersion,
            Id = doc.Id,
            Name = doc.Name,
            CreatedAtUtc = doc.CreatedAtUtc.ToUniversalTime(),
            UpdatedAtUtc = doc.UpdatedAtUtc.ToUniversalTime(),
            BasePlane = new BasePlaneDto
            {
                SizeMeters = (int)doc.BasePlane.SizeMeters,
                Surface = doc.BasePlane.Surface.ToString()
            },
            Atmosphere = new AtmosphereDto
            {
                Preset = doc.Atmosphere.Preset.ToString(),
                SkyTopColorHex = doc.Atmosphere.SkyTopColorHex.Value,
                SkyHorizonColorHex = doc.Atmosphere.SkyHorizonColorHex.Value,
                AmbientColorHex = doc.Atmosphere.AmbientColorHex.Value,
                AmbientEnergy = doc.Atmosphere.AmbientEnergy,
                SunColorHex = doc.Atmosphere.SunColorHex.Value,
                SunEnergy = doc.Atmosphere.SunEnergy,
                SunPitchDeg = doc.Atmosphere.SunPitchDeg,
                SunYawDeg = doc.Atmosphere.SunYawDeg,
                FogEnabled = doc.Atmosphere.FogEnabled,
                FogColorHex = doc.Atmosphere.FogColorHex.Value,
                FogDensity = doc.Atmosphere.FogDensity
            },
            Floors = doc.Floors.Select(f => new FloorDto
            {
                Id = f.Id,
                Index = f.Index,
                Name = f.Name,
                HeightMeters = f.HeightMeters
            }).ToList(),
            Objects = doc.Objects.Select(o => new SceneObjectDto
            {
                Id = o.Id,
                AssetSource = o.AssetSource.ToString(),
                AssetId = o.AssetId,
                Label = o.Label,
                FloorId = o.FloorId,
                GroupId = o.GroupId,
                Transform = new TransformDto
                {
                    Position = new Vec3Dto { X = o.Transform.Position.X, Y = o.Transform.Position.Y, Z = o.Transform.Position.Z },
                    RotationYDeg = o.Transform.RotationYDeg,
                    Scale = o.Transform.Scale
                },
                IsVisibleInEditor = o.IsVisibleInEditor,
                InteractiveState = o.InteractiveState is null ? null : new InteractiveStateDto
                {
                    DefaultDoorOpen = o.InteractiveState.DefaultDoorOpen,
                    DefaultLightOn = o.InteractiveState.DefaultLightOn
                },
                LightEmission = o.LightEmission is null ? null : ToEmissionDto(o.LightEmission)
            }).ToList(),
            Groups = doc.Groups.Select(g => new GroupDto
            {
                Id = g.Id,
                Name = g.Name,
                FloorId = g.FloorId,
                IsVisibleInEditor = g.IsVisibleInEditor
            }).ToList(),
            Lights = doc.Lights.Select(l => new SceneLightDto
            {
                Id = l.Id,
                Label = l.Label,
                FloorId = l.FloorId,
                Position = new Vec3Dto { X = l.Position.X, Y = l.Position.Y, Z = l.Position.Z },
                PitchDeg = l.PitchDeg,
                YawDeg = l.YawDeg,
                Emission = ToEmissionDto(l.Emission),
                IsVisibleInEditor = l.IsVisibleInEditor
            }).ToList()
        };

        return JsonSerializer.Serialize(dto, SerializerOptions);
    }

    internal static Result<SceneDocument> DeserializeScene(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Disallow });
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !HasAllowedOnly(root, RootAllowed))
            {
                return Result<SceneDocument>.Failure(ErrorCode.SceneFileCorrupted, "root");
            }

            if (!root.TryGetProperty("schemaVersion", out var verProp) ||
                verProp.ValueKind != JsonValueKind.Number ||
                !verProp.TryGetInt32(out var version) ||
                version != SceneDocument.CurrentSchemaVersion)
            {
                return Result<SceneDocument>.Failure(ErrorCode.UnsupportedSchemaVersion);
            }

            if (!ValidateNestedProperties(root))
            {
                return Result<SceneDocument>.Failure(ErrorCode.SceneFileCorrupted, "unexpected_property");
            }

            var dto = root.Deserialize<SceneDto>(SerializerOptions);
            if (dto is null || dto.Id is null || dto.CreatedAtUtc is null || dto.UpdatedAtUtc is null ||
                dto.BasePlane is null || dto.Atmosphere is null || dto.Floors is null ||
                dto.Objects is null || dto.Groups is null || dto.Lights is null)
            {
                return Result<SceneDocument>.Failure(ErrorCode.SceneFileCorrupted, "missing_fields");
            }

            if (!Enum.IsDefined(typeof(BasePlaneSize), dto.BasePlane.SizeMeters) ||
                !Enum.TryParse<BasePlaneSurface>(dto.BasePlane.Surface, false, out var surface))
            {
                return Result<SceneDocument>.Failure(ErrorCode.SceneFileCorrupted, "basePlane");
            }

            var basePlaneRes = BasePlaneConfig.Create((BasePlaneSize)dto.BasePlane.SizeMeters, surface);
            if (!basePlaneRes.IsSuccess) return Result<SceneDocument>.Failure(ErrorCode.SceneFileCorrupted, "basePlane");

            var atmoRes = ParseAtmosphere(dto.Atmosphere);
            if (!atmoRes.IsSuccess) return Result<SceneDocument>.Failure(ErrorCode.SceneFileCorrupted, "atmosphere");

            var floors = new List<FloorDefinition>(dto.Floors.Count);
            foreach (var rawFloor in dto.Floors)
            {
                if (rawFloor?.Id is null) return Result<SceneDocument>.Failure(ErrorCode.SceneFileCorrupted, "floor");
                var fRes = FloorDefinition.Create(rawFloor.Id.Value, rawFloor.Index, rawFloor.Name, rawFloor.HeightMeters);
                if (!fRes.IsSuccess) return Result<SceneDocument>.Failure(ErrorCode.SceneFileCorrupted, "floor");
                floors.Add(fRes.Value!);
            }

            var groups = new List<SceneObjectGroup>(dto.Groups.Count);
            foreach (var rawGrp in dto.Groups)
            {
                if (rawGrp?.Id is null || rawGrp.FloorId is null || rawGrp.IsVisibleInEditor is null)
                    return Result<SceneDocument>.Failure(ErrorCode.SceneFileCorrupted, "group");
                var gRes = SceneObjectGroup.Create(rawGrp.Id.Value, rawGrp.Name, rawGrp.FloorId.Value, rawGrp.IsVisibleInEditor.Value);
                if (!gRes.IsSuccess) return Result<SceneDocument>.Failure(ErrorCode.SceneFileCorrupted, "group");
                groups.Add(gRes.Value!);
            }

            var objects = new List<SceneObject>(dto.Objects.Count);
            foreach (var rawObj in dto.Objects)
            {
                if (rawObj?.Id is null || rawObj.FloorId is null || rawObj.Transform?.Position is null || rawObj.IsVisibleInEditor is null)
                    return Result<SceneDocument>.Failure(ErrorCode.SceneFileCorrupted, "object");
                if (!Enum.TryParse<SceneAssetSource>(rawObj.AssetSource, false, out var src))
                    return Result<SceneDocument>.Failure(ErrorCode.SceneFileCorrupted, "assetSource");

                var trRes = SceneTransform.Create(
                    new Vec3Value(rawObj.Transform.Position.X, rawObj.Transform.Position.Y, rawObj.Transform.Position.Z),
                    rawObj.Transform.RotationYDeg,
                    rawObj.Transform.Scale);
                if (!trRes.IsSuccess) return Result<SceneDocument>.Failure(ErrorCode.SceneFileCorrupted, "transform");

                LightEmissionConfig? emission = null;
                if (rawObj.LightEmission is not null)
                {
                    var emRes = ParseEmission(rawObj.LightEmission);
                    if (!emRes.IsSuccess) return Result<SceneDocument>.Failure(ErrorCode.SceneFileCorrupted, "lightEmission");
                    emission = emRes.Value;
                }

                var interactive = rawObj.InteractiveState is null
                    ? null
                    : new ObjectInteractiveState(rawObj.InteractiveState.DefaultDoorOpen, rawObj.InteractiveState.DefaultLightOn);

                var objRes = SceneObject.Create(
                    rawObj.Id.Value, src, rawObj.AssetId, rawObj.Label, rawObj.FloorId.Value, rawObj.GroupId,
                    trRes.Value!, rawObj.IsVisibleInEditor.Value, interactive, emission);
                if (!objRes.IsSuccess) return Result<SceneDocument>.Failure(ErrorCode.SceneFileCorrupted, "object");
                objects.Add(objRes.Value!);
            }

            var lights = new List<SceneLight>(dto.Lights.Count);
            foreach (var rawLight in dto.Lights)
            {
                if (rawLight?.Id is null || rawLight.FloorId is null || rawLight.Position is null ||
                    rawLight.Emission is null || rawLight.IsVisibleInEditor is null)
                    return Result<SceneDocument>.Failure(ErrorCode.SceneFileCorrupted, "light");

                var emRes = ParseEmission(rawLight.Emission);
                if (!emRes.IsSuccess) return Result<SceneDocument>.Failure(ErrorCode.SceneFileCorrupted, "light.emission");

                var lightRes = SceneLight.Create(
                    rawLight.Id.Value,
                    rawLight.Label,
                    rawLight.FloorId.Value,
                    new Vec3Value(rawLight.Position.X, rawLight.Position.Y, rawLight.Position.Z),
                    rawLight.PitchDeg,
                    rawLight.YawDeg,
                    emRes.Value!,
                    rawLight.IsVisibleInEditor.Value);
                if (!lightRes.IsSuccess) return Result<SceneDocument>.Failure(ErrorCode.SceneFileCorrupted, "light");
                lights.Add(lightRes.Value!);
            }

            return SceneDocument.Create(
                dto.Id.Value,
                dto.Name,
                dto.CreatedAtUtc.Value,
                dto.UpdatedAtUtc.Value,
                basePlaneRes.Value!,
                atmoRes.Value!,
                floors,
                objects,
                groups,
                lights,
                dto.SchemaVersion);
        }
        catch (JsonException)
        {
            return Result<SceneDocument>.Failure(ErrorCode.SceneFileCorrupted);
        }
    }

    private static Result<AtmosphereConfig> ParseAtmosphere(AtmosphereDto dto)
    {
        if (!Enum.TryParse<AtmospherePreset>(dto.Preset, false, out var preset))
            return Result<AtmosphereConfig>.Failure(ErrorCode.SceneFileCorrupted, "preset");

        var skyTop = HexColor.Create(dto.SkyTopColorHex);
        var skyHor = HexColor.Create(dto.SkyHorizonColorHex);
        var amb = HexColor.Create(dto.AmbientColorHex);
        var sun = HexColor.Create(dto.SunColorHex);
        var fog = HexColor.Create(dto.FogColorHex);
        if (!skyTop.IsSuccess || !skyHor.IsSuccess || !amb.IsSuccess || !sun.IsSuccess || !fog.IsSuccess)
            return Result<AtmosphereConfig>.Failure(ErrorCode.SceneFileCorrupted, "atmosphere.colors");

        if (dto.SunYawDeg is < 0.0f or >= 360.0f)
            return Result<AtmosphereConfig>.Failure(ErrorCode.SceneFileCorrupted, "sunYawDeg");

        return AtmosphereConfig.Create(
            preset, skyTop.Value!, skyHor.Value!, amb.Value!, dto.AmbientEnergy,
            sun.Value!, dto.SunEnergy, dto.SunPitchDeg, dto.SunYawDeg,
            dto.FogEnabled, fog.Value!, dto.FogDensity);
    }

    private static Result<LightEmissionConfig> ParseEmission(LightEmissionDto dto)
    {
        if (!Enum.TryParse<SceneLightKind>(dto.Kind, false, out var kind))
            return Result<LightEmissionConfig>.Failure(ErrorCode.SceneFileCorrupted, "emission.kind");

        var hex = HexColor.Create(dto.ColorHex);
        if (!hex.IsSuccess) return Result<LightEmissionConfig>.Failure(ErrorCode.SceneFileCorrupted, "emission.color");

        return LightEmissionConfig.Create(kind, hex.Value!, dto.Intensity, dto.RangeMeters, dto.SpotAngleDeg, dto.CastShadow, dto.IsDefaultOn);
    }

    private static LightEmissionDto ToEmissionDto(LightEmissionConfig e) => new()
    {
        Kind = e.Kind.ToString(),
        ColorHex = e.ColorHex.Value,
        Intensity = e.Intensity,
        RangeMeters = e.RangeMeters,
        SpotAngleDeg = e.SpotAngleDeg,
        CastShadow = e.CastShadow,
        IsDefaultOn = e.IsDefaultOn
    };

    private static bool ValidateNestedProperties(JsonElement root)
    {
        if (root.TryGetProperty("basePlane", out var bp) && (bp.ValueKind != JsonValueKind.Object || !HasAllowedOnly(bp, BasePlaneAllowed)))
            return false;
        if (root.TryGetProperty("atmosphere", out var atmo) && (atmo.ValueKind != JsonValueKind.Object || !HasAllowedOnly(atmo, AtmosphereAllowed)))
            return false;

        if (root.TryGetProperty("floors", out var floors) && floors.ValueKind == JsonValueKind.Array)
        {
            foreach (var f in floors.EnumerateArray())
                if (f.ValueKind != JsonValueKind.Object || !HasAllowedOnly(f, FloorAllowed)) return false;
        }

        if (root.TryGetProperty("groups", out var groups) && groups.ValueKind == JsonValueKind.Array)
        {
            foreach (var g in groups.EnumerateArray())
                if (g.ValueKind != JsonValueKind.Object || !HasAllowedOnly(g, GroupAllowed)) return false;
        }

        if (root.TryGetProperty("objects", out var objs) && objs.ValueKind == JsonValueKind.Array)
        {
            foreach (var o in objs.EnumerateArray())
            {
                if (o.ValueKind != JsonValueKind.Object || !HasAllowedOnly(o, ObjectAllowed)) return false;
                if (o.TryGetProperty("transform", out var tr))
                {
                    if (tr.ValueKind != JsonValueKind.Object || !HasAllowedOnly(tr, TransformAllowed)) return false;
                    if (tr.TryGetProperty("position", out var pos) && (pos.ValueKind != JsonValueKind.Object || !HasAllowedOnly(pos, Vec3Allowed)))
                        return false;
                }
                if (o.TryGetProperty("interactiveState", out var ist) && ist.ValueKind != JsonValueKind.Null &&
                    (ist.ValueKind != JsonValueKind.Object || !HasAllowedOnly(ist, InteractiveAllowed)))
                    return false;
                if (o.TryGetProperty("lightEmission", out var le) && le.ValueKind != JsonValueKind.Null &&
                    (le.ValueKind != JsonValueKind.Object || !HasAllowedOnly(le, EmissionAllowed)))
                    return false;
            }
        }

        if (root.TryGetProperty("lights", out var lights) && lights.ValueKind == JsonValueKind.Array)
        {
            foreach (var l in lights.EnumerateArray())
            {
                if (l.ValueKind != JsonValueKind.Object || !HasAllowedOnly(l, LightAllowed)) return false;
                if (l.TryGetProperty("position", out var pos) && (pos.ValueKind != JsonValueKind.Object || !HasAllowedOnly(pos, Vec3Allowed)))
                    return false;
                if (l.TryGetProperty("emission", out var em) && (em.ValueKind != JsonValueKind.Object || !HasAllowedOnly(em, EmissionAllowed)))
                    return false;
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

    private sealed class SceneDto
    {
        public int SchemaVersion { get; set; }
        public Guid? Id { get; set; }
        public string? Name { get; set; }
        public DateTimeOffset? CreatedAtUtc { get; set; }
        public DateTimeOffset? UpdatedAtUtc { get; set; }
        public BasePlaneDto? BasePlane { get; set; }
        public AtmosphereDto? Atmosphere { get; set; }
        public List<FloorDto>? Floors { get; set; }
        public List<SceneObjectDto>? Objects { get; set; }
        public List<GroupDto>? Groups { get; set; }
        public List<SceneLightDto>? Lights { get; set; }
    }

    private sealed class BasePlaneDto
    {
        public int SizeMeters { get; set; }
        public string? Surface { get; set; }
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

    private sealed class FloorDto
    {
        public Guid? Id { get; set; }
        public int Index { get; set; }
        public string? Name { get; set; }
        public float HeightMeters { get; set; }
    }

    private sealed class Vec3Dto
    {
        public float X { get; set; }
        public float Y { get; set; }
        public float Z { get; set; }
    }

    private sealed class TransformDto
    {
        public Vec3Dto? Position { get; set; }
        public float RotationYDeg { get; set; }
        public float Scale { get; set; }
    }

    private sealed class InteractiveStateDto
    {
        public bool? DefaultDoorOpen { get; set; }
        public bool? DefaultLightOn { get; set; }
    }

    private sealed class LightEmissionDto
    {
        public string? Kind { get; set; }
        public string? ColorHex { get; set; }
        public float Intensity { get; set; }
        public float RangeMeters { get; set; }
        public float SpotAngleDeg { get; set; }
        public bool CastShadow { get; set; }
        public bool IsDefaultOn { get; set; }
    }

    private sealed class SceneObjectDto
    {
        public Guid? Id { get; set; }
        public string? AssetSource { get; set; }
        public string? AssetId { get; set; }
        public string? Label { get; set; }
        public Guid? FloorId { get; set; }
        public Guid? GroupId { get; set; }
        public TransformDto? Transform { get; set; }
        public bool? IsVisibleInEditor { get; set; }
        public InteractiveStateDto? InteractiveState { get; set; }
        public LightEmissionDto? LightEmission { get; set; }
    }

    private sealed class GroupDto
    {
        public Guid? Id { get; set; }
        public string? Name { get; set; }
        public Guid? FloorId { get; set; }
        public bool? IsVisibleInEditor { get; set; }
    }

    private sealed class SceneLightDto
    {
        public Guid? Id { get; set; }
        public string? Label { get; set; }
        public Guid? FloorId { get; set; }
        public Vec3Dto? Position { get; set; }
        public float PitchDeg { get; set; }
        public float YawDeg { get; set; }
        public LightEmissionDto? Emission { get; set; }
        public bool? IsVisibleInEditor { get; set; }
    }
}
