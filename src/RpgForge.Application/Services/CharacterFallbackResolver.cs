using RpgForge.Application.Abstractions;
using RpgForge.Domain.Assets;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;

namespace RpgForge.Application.Services;

public static class CharacterFallbackResolver
{
    public static (CharacterAppearance Appearance, bool HadFallback, AppWarning? Warning) Resolve(
        CharacterAppearance appearance,
        IAssetCatalog catalog)
    {
        var hadFallback = false;

        // 1. SilhouetteId -> body_a
        var silhouetteId = appearance.SilhouetteId;
        var silhouettes = catalog.GetSilhouettes();
        if (silhouettes.Count > 0 && !silhouettes.Any(s => s.IsCompatibleWith(silhouetteId)))
        {
            silhouetteId = silhouettes.Any(s => s.IsCompatibleWith(BodySilhouetteId.BodyA))
                ? BodySilhouetteId.BodyA
                : silhouettes[0].CompatibleSilhouettes[0];
            hadFallback = true;
        }

        // 2. HeadId -> core.m1.head.classic
        var headId = ResolveHead(appearance.Face.HeadId, silhouetteId, catalog, ref hadFallback);

        // 3–6. Face layers (eyes, eyebrows, mouth, optional detail)
        var eyesId = ResolveFaceLayer(appearance.Face.EyesId, FaceLayerCategory.Eyes, FaceConfig.DefaultEyesId, catalog, ref hadFallback);
        var browsId = ResolveFaceLayer(appearance.Face.EyebrowsId, FaceLayerCategory.Eyebrows, FaceConfig.DefaultEyebrowsId, catalog, ref hadFallback);
        var mouthId = ResolveFaceLayer(appearance.Face.MouthId, FaceLayerCategory.Mouth, FaceConfig.DefaultMouthId, catalog, ref hadFallback);

        string? detailId = appearance.Face.DetailId;
        if (!string.IsNullOrWhiteSpace(detailId))
        {
            var detailDef = catalog.FindById(detailId);
            if (detailDef is null ||
                detailDef.Category != AssetCategory.FaceLayer ||
                !SlotNames.TryParseFaceLayerCategory(detailDef.Slot, out var detailCat) ||
                detailCat != FaceLayerCategory.Detail)
            {
                detailId = null;
                hadFallback = true;
            }
        }

        // 7–10. Four deformable segments
        var upperId = ResolveSegment(appearance.UpperPartId, ModularSlot.Upper, CharacterAppearance.DefaultUpperPartId, silhouetteId, catalog, ref hadFallback);
        var lowerId = ResolveSegment(appearance.LowerPartId, ModularSlot.Lower, CharacterAppearance.DefaultLowerPartId, silhouetteId, catalog, ref hadFallback);
        var handsId = ResolveSegment(appearance.HandsPartId, ModularSlot.Hands, CharacterAppearance.DefaultHandsPartId, silhouetteId, catalog, ref hadFallback);
        var feetId = ResolveSegment(appearance.FeetPartId, ModularSlot.Feet, CharacterAppearance.DefaultFeetPartId, silhouetteId, catalog, ref hadFallback);

        // 11. Five accessory slots (omit missing/incompatible, keep first ordinal per slot)
        var keptAccessories = new List<string>();
        var occupiedSlots = new HashSet<AccessorySlot>();
        foreach (var accId in appearance.ActiveAccessoryIds.OrderBy(id => id, StringComparer.Ordinal))
        {
            var def = catalog.FindById(accId);
            if (def is null ||
                def.Category != AssetCategory.CharacterAccessory ||
                !SlotNames.TryParseAccessorySlot(def.Slot, out var slot) ||
                !def.IsCompatibleWith(silhouetteId) ||
                !occupiedSlots.Add(slot))
            {
                hadFallback = true;
                continue;
            }

            keptAccessories.Add(def.Id);
        }

        if (!hadFallback)
        {
            return (appearance, false, null);
        }

        var faceRes = FaceConfig.Create(headId, eyesId, browsId, mouthId, detailId);
        var resolvedFace = faceRes.IsSuccess ? faceRes.Value! : FaceConfig.Default;

        var rebuilt = CharacterAppearance.Create(
            silhouetteId,
            appearance.HeightScale,
            resolvedFace,
            upperId,
            lowerId,
            handsId,
            feetId,
            keptAccessories,
            appearance.Colors);

        return rebuilt.IsSuccess
            ? (rebuilt.Value!, true, new AppWarning(WarningCode.MissingAssetFallbackApplied))
            : (CharacterAppearance.Default, true, new AppWarning(WarningCode.MissingAssetFallbackApplied));
    }

    private static string ResolveHead(string currentId, string silhouetteId, IAssetCatalog catalog, ref bool hadFallback)
    {
        var def = catalog.FindById(currentId);
        if (def is not null && def.Category == AssetCategory.CharacterHead && def.IsCompatibleWith(silhouetteId))
        {
            return def.Id;
        }

        var preferred = catalog.FindById(FaceConfig.DefaultHeadId);
        if (preferred is not null && preferred.Category == AssetCategory.CharacterHead && preferred.IsCompatibleWith(silhouetteId))
        {
            hadFallback = true;
            return preferred.Id;
        }

        var first = catalog.GetHeads(silhouetteId).FirstOrDefault();
        if (first is not null)
        {
            hadFallback = true;
            return first.Id;
        }

        return currentId;
    }

    private static string ResolveFaceLayer(
        string currentId,
        FaceLayerCategory category,
        string preferredDefaultId,
        IAssetCatalog catalog,
        ref bool hadFallback)
    {
        var def = catalog.FindById(currentId);
        if (def is not null &&
            def.Category == AssetCategory.FaceLayer &&
            SlotNames.TryParseFaceLayerCategory(def.Slot, out var parsed) &&
            parsed == category)
        {
            return def.Id;
        }

        var preferred = catalog.FindById(preferredDefaultId);
        if (preferred is not null &&
            preferred.Category == AssetCategory.FaceLayer &&
            SlotNames.TryParseFaceLayerCategory(preferred.Slot, out var prefCat) &&
            prefCat == category)
        {
            hadFallback = true;
            return preferred.Id;
        }

        var first = catalog.GetFaceLayers(category).FirstOrDefault();
        if (first is not null)
        {
            hadFallback = true;
            return first.Id;
        }

        return currentId;
    }

    private static string ResolveSegment(
        string currentId,
        ModularSlot slot,
        string preferredDefaultId,
        string silhouetteId,
        IAssetCatalog catalog,
        ref bool hadFallback)
    {
        var def = catalog.FindById(currentId);
        if (def is not null &&
            def.Category == AssetCategory.CharacterSegment &&
            SlotNames.TryParseModularSlot(def.Slot, out var parsed) &&
            parsed == slot &&
            def.IsCompatibleWith(silhouetteId))
        {
            return def.Id;
        }

        var preferred = catalog.FindById(preferredDefaultId);
        if (preferred is not null &&
            preferred.Category == AssetCategory.CharacterSegment &&
            SlotNames.TryParseModularSlot(preferred.Slot, out var prefSlot) &&
            prefSlot == slot &&
            preferred.IsCompatibleWith(silhouetteId))
        {
            hadFallback = true;
            return preferred.Id;
        }

        var first = catalog.GetSegments(slot, silhouetteId).FirstOrDefault();
        if (first is not null)
        {
            hadFallback = true;
            return first.Id;
        }

        return currentId;
    }
}
