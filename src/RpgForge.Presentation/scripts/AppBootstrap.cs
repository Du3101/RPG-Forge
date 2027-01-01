using Godot;
using RpgForge.Application.Abstractions;
using RpgForge.Application.Services;
using RpgForge.Domain.Common;
using RpgForge.Infrastructure.Assets;
using RpgForge.Infrastructure.Persistence;
using RpgForge.Infrastructure.System;

namespace RpgForge.Presentation;

public sealed class AppServices
{
    public required IProjectWorkspaceService Workspace { get; init; }
    public required IRecentProjectsStore RecentProjects { get; init; }
    public required IAssetCatalog? AssetCatalog { get; init; }
    public required AppError? StartupError { get; init; }
    public required string CorePackResourceRoot { get; init; }
}

public static class AppBootstrap
{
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
        var projectRepository = new JsonProjectRepository();
        var recentStore = new JsonRecentProjectsStore();

        var manifestDiskPath = ProjectSettings.GlobalizePath($"{CorePackResourceRoot}/pack.json");
        var catalogResult = JsonAssetCatalog.LoadFromFile(manifestDiskPath);

        if (!catalogResult.IsSuccess)
        {
            var fallbackService = new ProjectWorkspaceService(
                projectRepository,
                recentStore,
                new EmptyAssetCatalog(),
                clock,
                idGenerator);

            return new AppServices
            {
                Workspace = fallbackService,
                RecentProjects = recentStore,
                AssetCatalog = null,
                StartupError = catalogResult.Error,
                CorePackResourceRoot = CorePackResourceRoot
            };
        }

        var workspaceService = new ProjectWorkspaceService(
            projectRepository,
            recentStore,
            catalogResult.Value!,
            clock,
            idGenerator);

        return new AppServices
        {
            Workspace = workspaceService,
            RecentProjects = recentStore,
            AssetCatalog = catalogResult.Value!,
            StartupError = null,
            CorePackResourceRoot = CorePackResourceRoot
        };
    }

    private static void EnsureLocalizationLoaded()
    {
        // Godot imports translations.csv into translations.pt_BR.translation when imported.
        // If running before editor import, parse CSV fallback so UI stays 100% localized.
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
        public IReadOnlyList<RpgForge.Domain.Assets.AssetDefinition> GetSilhouettes() => [];
        public IReadOnlyList<RpgForge.Domain.Assets.AssetDefinition> GetSegments(RpgForge.Domain.Characters.ModularSlot slot, string silhouetteId) => [];
        public IReadOnlyList<RpgForge.Domain.Assets.AssetDefinition> GetAccessories(string silhouetteId) => [];
        public RpgForge.Domain.Assets.AssetDefinition? FindById(string assetId) => null;
        public string? ResolveModelPath(string assetId, string silhouetteId) => null;
    }
}
