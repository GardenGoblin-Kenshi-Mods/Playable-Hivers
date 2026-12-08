using System.Collections;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Meitou.Data.Characters;
using Meitou.Game.Rendering.Frame;
using Meitou.Simulation;

namespace PlayableHivers;

/// <summary>
/// Render-thread coordinator bridging <see cref="FogmenFeedBloodTracker"/> with Meitou's character draw list
/// and material uploader. Applies victim-coloured bloodspatter to feeding Fogmen via the native body/gear
/// blood shader and cleanly restores each <c>PartMaterial</c>'s original race blood colour when spatter fades
/// or the Mods-page toggle is turned Off.
/// </summary>
static class FogmenFeedBloodRuntime
{
    /// <summary>Matches <c>Meitou.Game.Host.HiddenHatLooks.KeyBit</c> (<c>1L &lt;&lt; 53</c>) for hatless portrait instances.</summary>
    const long HiddenHatKeyBit = 1L << 53;

    readonly record struct DrawColourRequest(Vector3 SpatterColour, float Intensity);

    sealed class OriginalMaterialColours(Vector4 bodyColour, Vector3 gearColour)
    {
        public Vector4 BodyColour { get; } = bodyColour;
        public Vector3 GearColour { get; } = gearColour;
    }

    sealed class RendererAccessor
    {
        public FieldInfo? AssetsField { get; }
        public FieldInfo? PartsField { get; }
        public FieldInfo? MaterialField { get; }
        public FieldInfo? BloodyField { get; }
        public FieldInfo? BloodFullField { get; }
        public FieldInfo? GearBloodField { get; }
        public FieldInfo? WornField { get; }
        public FieldInfo? Colour1Field { get; }
        public FieldInfo? GearColourField { get; }
        public FieldInfo? RecordEpochField { get; }
        public PropertyInfo? DrawsProperty { get; }

        public bool IsReady =>
            AssetsField is not null
            && PartsField is not null
            && MaterialField is not null
            && BloodyField is not null
            && BloodFullField is not null
            && GearBloodField is not null
            && WornField is not null
            && Colour1Field is not null
            && GearColourField is not null
            && RecordEpochField is not null
            && DrawsProperty is not null;

        public RendererAccessor()
        {
            var gameAssembly = typeof(CharacterDrawList).Assembly;
            var rendererType = gameAssembly.GetType("Meitou.Game.Rendering.Characters.CharacterRenderer");
            var assetType = gameAssembly.GetType("Meitou.Game.Rendering.Characters.CharacterAsset");
            var assetPartType = gameAssembly.GetType("Meitou.Game.Rendering.Characters.AssetPart");
            var materialType = gameAssembly.GetType("Meitou.Game.Rendering.Characters.PartMaterial");

            AssetsField = rendererType?.GetField("_assets", BindingFlags.Instance | BindingFlags.NonPublic);
            DrawsProperty = rendererType?.GetProperty("Draws", BindingFlags.Instance | BindingFlags.Public);
            PartsField = assetType?.GetField("Parts", BindingFlags.Instance | BindingFlags.Public);
            MaterialField = assetPartType?.GetField("Material", BindingFlags.Instance | BindingFlags.Public);
            BloodyField = materialType?.GetField("Bloody", BindingFlags.Instance | BindingFlags.Public);
            BloodFullField = materialType?.GetField("BloodFull", BindingFlags.Instance | BindingFlags.Public);
            GearBloodField = materialType?.GetField("GearBlood", BindingFlags.Instance | BindingFlags.Public);
            WornField = materialType?.GetField("Worn", BindingFlags.Instance | BindingFlags.Public);
            Colour1Field = materialType?.GetField("Colour1", BindingFlags.Instance | BindingFlags.Public);
            GearColourField = materialType?.GetField("GearColour", BindingFlags.Instance | BindingFlags.Public);
            RecordEpochField = materialType?.GetField("RecordEpoch", BindingFlags.Instance | BindingFlags.Public);
        }
    }

    static readonly RendererAccessor Accessor = new();

    // Render-thread-only caches (GameHost.Drawn and CharacterRenderer.WriteMaterials both run on the render thread).
    static readonly Dictionary<long, DrawColourRequest> ColourByDrawKey = [];
    static readonly Dictionary<CharacterAppearance, DrawColourRequest> DesiredByAppearance = new(ReferenceEqualityComparer.Instance);
    static readonly HashSet<CharacterAppearance> OverriddenAppearances = new(ReferenceEqualityComparer.Instance);
    static readonly List<CharacterAppearance> RestoreBuffer = [];
    static readonly ConditionalWeakTable<object, OriginalMaterialColours> OriginalColours = new();

    static SettingsBridge? _bridge;
    static FeedBloodSnapshot? _activeSnapshot;
    static Action<string>? _log;
    static bool _hasLoggedAccessorFailure;

    internal static void Bind(SettingsBridge bridge, Action<string>? log = null)
    {
        _bridge = bridge;
        _log = log;
        _activeSnapshot = null;
    }

    internal static void Reset()
    {
        _bridge = null;
        _log = null;
        _activeSnapshot = null;
        ResetRenderCachesForTests();
    }

    /// <summary>Updates host-thread bloodspatter snapshot cache from <see cref="Meitou.Modding.ModContext.AddFrame"/>.</summary>
    internal static void UpdateFromSnapshot(WorldSnapshot? snapshot) =>
        _activeSnapshot = snapshot?.Extra<FeedBloodSnapshot>();

    internal static bool IsEnabled => _bridge?.LiveDeadhiveFeedingBloodspatter() ?? false;

    internal static bool IsMaterialAccessorReady => Accessor.IsReady;

    internal static void ResetRenderCachesForTests()
    {
        ColourByDrawKey.Clear();
        DesiredByAppearance.Clear();
        OverriddenAppearances.Clear();
        RestoreBuffer.Clear();
    }

    internal static bool TryApplyDrawnBlood(CharacterSnapshot snapshot, ref CharacterInstance instance)
    {
        if (!IsEnabled || _activeSnapshot is not { } bloodSnapshot)
            return false;

        if (!bloodSnapshot.TryGet(snapshot.Id, out var spatter))
            return false;

        instance = instance with
        {
            Blood = FogmenFeedBloodTracker.MergeBloodAmounts(instance.Blood, spatter.BloodAmounts),
        };
        ColourByDrawKey[instance.Key] = new DrawColourRequest(spatter.Colour, spatter.Intensity);
        return true;
    }

    internal static void SyncMaterialsBeforeWrite(object renderer)
    {
        if (ColourByDrawKey.Count == 0 && OverriddenAppearances.Count == 0)
            return;

        if (!Accessor.IsReady)
        {
            if (!_hasLoggedAccessorFailure)
            {
                _hasLoggedAccessorFailure = true;
                _log?.Invoke("feeding bloodspatter material accessor unavailable; skipping body blood colour override");
            }

            ColourByDrawKey.Clear();
            OverriddenAppearances.Clear();
            return;
        }

        if (Accessor.DrawsProperty?.GetValue(renderer) is not CharacterDrawList draws
            || Accessor.AssetsField?.GetValue(renderer) is not IDictionary assets)
        {
            ColourByDrawKey.Clear();
            return;
        }

        DesiredByAppearance.Clear();
        if (IsEnabled && ColourByDrawKey.Count > 0)
        {
            foreach (var instance in draws.Items)
            {
                long baseKey = instance.Key & ~HiddenHatKeyBit;
                if (ColourByDrawKey.TryGetValue(instance.Key, out var exactRequest))
                    DesiredByAppearance[instance.Appearance] = exactRequest;
                else if (baseKey != instance.Key && ColourByDrawKey.TryGetValue(baseKey, out var hatlessRequest))
                    DesiredByAppearance[instance.Appearance] = hatlessRequest;
            }
        }

        // Restore any appearance whose feeding spatter faded, washed off, or was disabled.
        if (OverriddenAppearances.Count > 0)
        {
            RestoreBuffer.Clear();
            foreach (var appearance in OverriddenAppearances)
            {
                if (!DesiredByAppearance.ContainsKey(appearance))
                    RestoreBuffer.Add(appearance);
            }

            foreach (var appearance in RestoreBuffer)
            {
                if (assets.Contains(appearance) && assets[appearance] is { } asset)
                    ApplyOrRestoreAssetMaterials(asset, desired: null);

                OverriddenAppearances.Remove(appearance);
            }
        }

        // Apply active victim blood colours onto each spattered Fogman's body and worn-item materials.
        foreach (var (appearance, request) in DesiredByAppearance)
        {
            if (!assets.Contains(appearance) || assets[appearance] is not { } asset)
                continue;

            if (ApplyOrRestoreAssetMaterials(asset, request))
                OverriddenAppearances.Add(appearance);
        }

        ColourByDrawKey.Clear();
    }

    static bool ApplyOrRestoreAssetMaterials(object asset, DrawColourRequest? desired)
    {
        if (Accessor.PartsField?.GetValue(asset) is not IEnumerable parts)
            return false;

        bool hasTouchedMaterial = false;
        foreach (var part in parts)
        {
            if (part is null)
                continue;

            var material = Accessor.MaterialField?.GetValue(part);
            if (material is null)
                continue;

            bool isBodyBlood = Accessor.BloodyField?.GetValue(material) is true
                && Accessor.BloodFullField?.GetValue(material) is false;
            bool isWornGearBlood = Accessor.GearBloodField?.GetValue(material) is true
                && Accessor.WornField?.GetValue(material) is true;
            if (!isBodyBlood && !isWornGearBlood)
                continue;

            var original = GetOrSaveOriginalColours(material);
            bool isModified = false;

            if (isBodyBlood && Accessor.Colour1Field?.GetValue(material) is Vector4 currentBody)
            {
                Vector4 targetBody;
                if (desired is { } request)
                {
                    var nativeRgb = new Vector3(original.BodyColour.X, original.BodyColour.Y, original.BodyColour.Z);
                    var blended = FogmenFeedBloodTracker.BlendWithNativeColour(request.SpatterColour, nativeRgb, request.Intensity);
                    targetBody = new Vector4(blended, original.BodyColour.W);
                }
                else
                {
                    targetBody = original.BodyColour;
                }

                if (currentBody != targetBody)
                {
                    Accessor.Colour1Field.SetValue(material, targetBody);
                    isModified = true;
                }
            }

            if (isWornGearBlood && Accessor.GearColourField?.GetValue(material) is Vector3 currentGear)
            {
                Vector3 targetGear = desired is { } request
                    ? FogmenFeedBloodTracker.BlendWithNativeColour(request.SpatterColour, original.GearColour, request.Intensity)
                    : original.GearColour;

                if (currentGear != targetGear)
                {
                    Accessor.GearColourField.SetValue(material, targetGear);
                    isModified = true;
                }
            }

            if (isModified)
                Accessor.RecordEpochField?.SetValue(material, 0);

            hasTouchedMaterial = true;
        }

        return hasTouchedMaterial;
    }

    static OriginalMaterialColours GetOrSaveOriginalColours(object material)
    {
        if (OriginalColours.TryGetValue(material, out var saved))
            return saved;

        var bodyColour = Accessor.Colour1Field?.GetValue(material) is Vector4 body ? body : Vector4.Zero;
        var gearColour = Accessor.GearColourField?.GetValue(material) is Vector3 gear ? gear : Vector3.Zero;
        saved = new OriginalMaterialColours(bodyColour, gearColour);
        OriginalColours.AddOrUpdate(material, saved);
        return saved;
    }
}

/// <summary>
/// Postfix on <c>GameHost.Drawn</c> injecting per-part feeding bloodspatter amounts into rendered Fogmen
/// instances without touching simulation <see cref="Meitou.Simulation.Bodies.MedicalState"/>.
/// </summary>
[HarmonyPatch]
static class FogmenFeedBloodDrawnPatch
{
    internal static MethodInfo? TargetMethod()
    {
        var gameAssembly = typeof(CharacterDrawList).Assembly;
        Type[] parameterTypes =
        [
            typeof(CharacterSnapshot),
            typeof(CharacterAppearance),
            typeof(Vector3),
            typeof(float),
            typeof(IReadOnlyList<CharacterPose>),
            typeof(Quaternion?),
            typeof(BonePose),
            typeof(bool),
            typeof(bool),
        ];

        var feedType = gameAssembly.GetType("Meitou.Game.Host.WorldSync.CharacterFeed");
        if (feedType is not null && AccessTools.DeclaredMethod(feedType, "Drawn", parameterTypes) is { } feedMethod)
            return feedMethod;

        var hostType = gameAssembly.GetType("Meitou.Game.GameHost");
        return hostType is null ? null : AccessTools.DeclaredMethod(hostType, "Drawn", parameterTypes);
    }

    internal static bool Prepare() => TargetMethod() is not null;

    internal static void Postfix(CharacterSnapshot c, ref CharacterInstance __result) =>
        FogmenFeedBloodRuntime.TryApplyDrawnBlood(c, ref __result);
}

/// <summary>
/// Prefix on <c>CharacterRenderer.WriteMaterials</c> applying victim blood colours to spattered Fogmen's
/// body and worn-item materials (and restoring original race blood colours once faded or disabled).
/// </summary>
[HarmonyPatch]
static class FogmenFeedBloodMaterialsPatch
{
    internal static MethodInfo? TargetMethod()
    {
        var rendererType = typeof(CharacterDrawList).Assembly.GetType("Meitou.Game.Rendering.Characters.CharacterRenderer");
        return rendererType is null
            ? null
            : AccessTools.DeclaredMethod(rendererType, "WriteMaterials", [typeof(Vector3)]);
    }

    internal static bool Prepare() => TargetMethod() is not null;

    internal static void Prefix(object __instance) => FogmenFeedBloodRuntime.SyncMaterialsBeforeWrite(__instance);
}
