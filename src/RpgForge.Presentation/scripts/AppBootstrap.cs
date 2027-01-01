using Godot;
using RpgForge.Application.Abstractions;
using RpgForge.Application.Services;
using RpgForge.Domain.Assets;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Infrastructure.Assets;
using RpgForge.Infrastructure.Persistence;
using RpgForge.Infrastructure.System;

namespace RpgForge.Presentation;

public sealed class AppServices
{
    public required IProjectWorkspaceService Workspace { get; init; }
    public required ICharacterRepository CharacterRepository { get; init; }
    public required ICharacterGalleryService Gallery { get; init; }
    public required ICharacterEditorService Editor { get; init; }
    public required ICharacterTransferService Transfer { get; init; }
    public required ISceneRepository SceneRepository { get; init; }
    public required ISceneGalleryService SceneGallery { get; init; }
    public required ISceneEditorService SceneEditor { get; init; }
    public required IDiceRollerService DiceRoller { get; init; }
    public required ISessionRepository SessionRepository { get; init; }
    public required ISessionGalleryService SessionGallery { get; init; }
    public required ISessionModeService SessionMode { get; init; }
    public required ICatalogFavoritesStore CatalogFavorites { get; init; }
    public required IGltfSecurityValidator GltfValidator { get; init; }
    public required IProjectImportRepository ImportRepository { get; init; }
    public required IProjectImportService ProjectImports { get; init; }
    public required IRecentProjectsStore RecentProjects { get; init; }
    public required IAssetCatalog? AssetCatalog { get; init; }
    public required AppError? StartupError { get; init; }
    public required string PacksResourceRoot { get; init; }
    public required string CorePackResourceRoot { get; init; }
}

public static class AppBootstrap
{
    public const string PacksResourceRoot = "res://assets/packs";
    public const string CorePackResourceRoot = "res://assets/packs/core-m0";
    private const string TranslationsCsvPath = "res://localization/translations.csv";
    private const string DefaultLocale = "pt_BR";

    public static AppServices Initialize()
    {
        EnsureLocalizationLoaded();
        TranslationServer.SetLocale(DefaultLocale);

        DisplayServer.WindowSetMinSize(new Vector2I(1280, 720));
        DisplayServer.WindowSetTitle(TranslationServer.Translate("app.display_name"));

        var clock = new SystemClock();
        var idGenerator = new GuidGenerator();
        var characterRepository = new JsonCharacterRepository();
        var migrationService = new ProjectMigrationService(characterRepository, clock);
        var projectRepository = new JsonProjectRepository(
            migrationService,
            () => TranslationServer.Translate("migration.m0_default_character_name"));
        var recentStore = new JsonRecentProjectsStore();

        var packsDiskPath = ResolvePacksDiskDirectory();
        var catalogResult = JsonAssetCatalog.LoadFromPacksDirectory(packsDiskPath);
        IAssetCatalog catalog = catalogResult.IsSuccess ? catalogResult.Value! : new EmptyAssetCatalog();

        var transferService = new JsonCharacterTransferService(characterRepository, catalog, clock, idGenerator);
        var workspaceService = new ProjectWorkspaceService(projectRepository, recentStore, clock, idGenerator);
        var galleryService = new CharacterGalleryService(workspaceService, characterRepository, clock, idGenerator, transferService);
        var editorService = new CharacterEditorService(workspaceService, projectRepository, characterRepository, catalog, clock);
        var sceneRepository = new JsonSceneRepository();
        var sceneGalleryService = new SceneGalleryService(
            workspaceService,
            sceneRepository,
            catalog,
            clock,
            idGenerator,
            TranslationServer.Translate("scenes.default_ground_floor"));
        var sceneEditorService = new SceneEditorService(
            workspaceService,
            projectRepository,
            sceneRepository,
            clock);
        var diceRandom = new CryptoDiceRandomSource();
        var diceRollerService = new DiceRollerService(diceRandom, clock, idGenerator);
        var sessionRepository = new JsonSessionRepository();
        var sessionGalleryService = new SessionGalleryService(
            workspaceService,
            sessionRepository,
            sceneRepository,
            clock,
            idGenerator);
        var sessionModeService = new SessionModeService(
            workspaceService,
            projectRepository,
            sessionRepository,
            diceRollerService,
            clock,
            idGenerator,
            charId => galleryService.CurrentSummaries.FirstOrDefault(c => c.Id == charId)?.Role);
        var catalogFavoritesStore = new JsonCatalogFavoritesStore();
        var gltfValidator = new GltfSecurityValidator();
        var importRepository = new JsonProjectImportRepository();
        var projectImportService = new ProjectImportService(
            workspaceService,
            gltfValidator,
            importRepository,
            clock,
            idGenerator,
            TranslationServer.Translate("character.imported_suffix"));

        return new AppServices
        {
            Workspace = workspaceService,
            CharacterRepository = characterRepository,
            Gallery = galleryService,
            Editor = editorService,
            Transfer = transferService,
            SceneRepository = sceneRepository,
            SceneGallery = sceneGalleryService,
            SceneEditor = sceneEditorService,
            DiceRoller = diceRollerService,
            SessionRepository = sessionRepository,
            SessionGallery = sessionGalleryService,
            SessionMode = sessionModeService,
            CatalogFavorites = catalogFavoritesStore,
            GltfValidator = gltfValidator,
            ImportRepository = importRepository,
            ProjectImports = projectImportService,
            RecentProjects = recentStore,
            AssetCatalog = catalogResult.IsSuccess ? catalogResult.Value! : null,
            StartupError = catalogResult.IsSuccess ? null : catalogResult.Error,
            PacksResourceRoot = PacksResourceRoot,
            CorePackResourceRoot = CorePackResourceRoot
        };
    }

    private static string ResolvePacksDiskDirectory()
    {
        var candidates = new List<string>
        {
            ProjectSettings.GlobalizePath(PacksResourceRoot)
        };

        var exeDir = Path.GetDirectoryName(OS.GetExecutablePath());
        if (!string.IsNullOrWhiteSpace(exeDir))
        {
            candidates.Add(Path.Combine(exeDir, "assets", "packs"));
        }

        if (!string.IsNullOrWhiteSpace(AppContext.BaseDirectory))
        {
            candidates.Add(Path.Combine(AppContext.BaseDirectory, "assets", "packs"));
        }

        foreach (var candidate in candidates)
        {
            if (Directory.Exists(candidate) &&
                Directory.EnumerateFiles(candidate, "pack.json", SearchOption.AllDirectories).Any())
            {
                return candidate;
            }
        }

        return candidates[0];
    }

    private static void EnsureLocalizationLoaded()
    {
        var probe = TranslationServer.Translate("app.display_name");
        if (!string.Equals(probe, "app.display_name", StringComparison.Ordinal))
        {
            return;
        }

        if (!global::Godot.FileAccess.FileExists(TranslationsCsvPath))
        {
            return;
        }

        using var file = global::Godot.FileAccess.Open(TranslationsCsvPath, global::Godot.FileAccess.ModeFlags.Read);
        if (file is null)
        {
            return;
        }

        var translation = new Translation { Locale = DefaultLocale };
        var isHeader = true;
        while (!file.EofReached())
        {
            var line = file.GetLine();
            if (isHeader)
            {
                isHeader = false;
                continue;
            }

            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var commaIndex = line.IndexOf(',');
            if (commaIndex <= 0)
            {
                continue;
            }

            var key = line[..commaIndex].Trim();
            var value = line[(commaIndex + 1)..].Trim();
            if (value.Length >= 2 && value.StartsWith('"') && value.EndsWith('"'))
            {
                value = value[1..^1].Replace("\"\"", "\"");
            }

            translation.AddMessage(key, value);
        }

        TranslationServer.AddTranslation(translation);
    }

    private sealed class EmptyAssetCatalog : IAssetCatalog
    {
        public IReadOnlyList<AssetDefinition> GetSilhouettes() => [];
        public IReadOnlyList<AssetDefinition> GetHeads(string silhouetteId) => [];
        public IReadOnlyList<AssetDefinition> GetFaceLayers(FaceLayerCategory category) => [];
        public IReadOnlyList<AssetDefinition> GetSegments(ModularSlot slot, string silhouetteId) => [];
        public IReadOnlyList<AssetDefinition> GetAccessories(string silhouetteId, AccessorySlot? slot = null) => [];
        public IReadOnlyList<AppearancePresetDefinition> GetPresets() => [];
        public IReadOnlyList<AssetDefinition> SearchAssets(AssetCategory? category = null, string? slot = null, string? silhouetteId = null, IReadOnlyCollection<string>? settingTags = null, string? query = null, Func<string, string>? labelResolver = null) => [];
        public AssetDefinition? FindById(string assetId) => null;
        public string? ResolveModelPath(string assetId, string silhouetteId) => null;
        public string? ResolveTexturePath(string assetId) => null;
        public string? ResolvePackRoot(string assetId) => null;
    }
}
