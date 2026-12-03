#nullable enable

using System;
using System.IO;
using BlasterDuelRemastered.Core;
using Godot;

internal enum ShipArt
{
    Procedural, LightInterceptor, MediumFighter, AdvancedFighter,
    Heavy, Strike, Stealth, Experimental, ReferenceAdvanced, Vanguard
}

internal sealed class HdShipPreview
{
    private static readonly (string Name, string File)[] Art =
    [
        ("Procedural", ""),
        ("Light Interceptor", "light-interceptor.png"),
        ("Medium Fighter", "medium-fighter.png"),
        ("Advanced Fighter", "advanced-fighter.png"),
        ("Heavy Fighter", "heavy-fighter-atlas.png"),
        ("Strike Fighter", "strike-fighter-atlas.png"),
        ("Stealth Interceptor", "stealth-interceptor-atlas.png"),
        ("Experimental Fighter", "experimental-fighter-atlas.png"),
        ("Advanced Fighter", "advanced-fighter-atlas.png"),
        ("Vanguard Fighter", "vanguard-fighter-atlas.png")
    ];
    private static readonly Vector2 FrameSize = new(240, 180);
    private static readonly Vector2 PixelPivot = new(120, 104);
    internal static readonly Rect2 LocalRect = new(-PixelPivot, FrameSize);

    private readonly ImageTexture?[] _atlases = new ImageTexture?[Art.Length];
    private readonly HdEngineExhaust?[] _exhaust = new HdEngineExhaust?[Art.Length];
    private string? _singleAtlasLabel;
    internal float ReferenceScale { get; set; } = 1.29f;
    internal ShipArt Selected { get; private set; }
    internal bool IsReferenceFleet { get; private set; }
    internal ShipArt[]? LeagueArt { get; set; }
    internal int CycleLength => IsReferenceFleet ? 1 + Art.Length - (int)ShipArt.Heavy : (int)ShipArt.Heavy;
    internal int CycleIndex => Selected == ShipArt.Procedural || !IsReferenceFleet
        ? (int)Selected : (int)Selected - (int)ShipArt.Heavy + 1;
    internal ImageTexture? Atlas => AtlasFor(0);
    internal bool HasAtlas => Array.Exists(_atlases, atlas => atlas is not null);
    internal string Label => Selected == ShipArt.Procedural ? Art[0].Name :
        (Selected == ShipArt.LightInterceptor && _singleAtlasLabel is not null ? _singleAtlasLabel : Art[(int)Selected].Name) +
        (Atlas is null ? " (procedural fallback)" : "");

    internal void LoadSingle(string absolutePath, string label = "Single-atlas preview", bool selectOnLoad = false)
    {
        if (OS.IsDebugBuild())
        {
            _singleAtlasLabel = label;
            var atlas = LoadAtlas(absolutePath);
            _atlases[(int)ShipArt.LightInterceptor] = atlas;
            if (atlas is not null && label == "Heavy Fighter")
                _exhaust[(int)ShipArt.LightInterceptor] = HdEngineExhaust.Load(absolutePath, ShipArt.Heavy);
            if (selectOnLoad && atlas is not null)
                Selected = ShipArt.LightInterceptor;
        }
    }

    internal void LoadDesigns(string directory)
    {
        if (!OS.IsDebugBuild())
            return;
        for (var index = 1; index < (int)ShipArt.Heavy; index++)
            _atlases[index] = LoadAtlas(Path.Combine(directory, Art[index].File));
    }

    internal void LoadReferenceFleet(string directory, bool startWithHeavy, bool standalone = false)
    {
        if (!OS.IsDebugBuild() && !standalone)
            return;
        IsReferenceFleet = true;
        for (var index = (int)ShipArt.Heavy; index < Art.Length; index++)
        {
            var path = Path.Combine(directory, Art[index].File);
            _atlases[index] = LoadAtlas(path);
            if (_atlases[index] is not null)
                _exhaust[index] = HdEngineExhaust.Load(path, (ShipArt)index);
        }
        if (startWithHeavy && _atlases[(int)ShipArt.Heavy] is not null)
            Selected = ShipArt.Heavy;
    }

    internal ImageTexture? AtlasFor(int slot) => _atlases[(int)ArtFor(slot)];
    internal void ClearReferenceFleet()
    {
        Array.Clear(_atlases, (int)ShipArt.Heavy, _atlases.Length - (int)ShipArt.Heavy);
        Array.Clear(_exhaust, (int)ShipArt.Heavy, _exhaust.Length - (int)ShipArt.Heavy);
        IsReferenceFleet = false;
    }
    internal HdEngineExhaust? ExhaustFor(int slot) => _exhaust[(int)ArtFor(slot)];
    internal ImageTexture? AtlasFor(ShipArt art) => _atlases[(int)art];
    internal HdEngineExhaust? ExhaustFor(ShipArt art) => _exhaust[(int)art];
    internal static string NameOf(ShipArt art) => Art[(int)art].Name;

    private ShipArt ArtFor(int slot) => LeagueArt?[slot] ?? (slot == 0 ? Selected :
        IsReferenceFleet ? (ShipArt)((int)ShipArt.Heavy + slot) : ShipArt.Procedural);

    internal float ScaleFor(int slot) => ArtFor(slot) >= ShipArt.Heavy ||
        (slot == 0 && Selected == ShipArt.LightInterceptor && _singleAtlasLabel == "Heavy Fighter") ? ReferenceScale : 1f;

    private static ImageTexture? LoadAtlas(string absolutePath)
    {
        if (!Path.IsPathFullyQualified(absolutePath) || !File.Exists(absolutePath))
        {
            GD.PushWarning($"HD preview atlas '{absolutePath}' must be an existing absolute PNG path; using the procedural hull.");
            return null;
        }

        var relativeToProject = Path.GetRelativePath(ProjectSettings.GlobalizePath("res://"), absolutePath);
        if (!Path.IsPathRooted(relativeToProject) &&
            !relativeToProject.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
        {
            GD.PushWarning("HD preview PNG must be outside the Godot project; keeping the procedural hull.");
            return null;
        }

        using var image = new Image();
        if (image.LoadPngFromBuffer(Godot.FileAccess.GetFileAsBytes(absolutePath)) != Error.Ok ||
            image.GetSize() != new Vector2I(1240, 752) || image.GetFormat() != Image.Format.Rgba8)
        {
            GD.PushWarning($"HD preview atlas '{absolutePath}' must be a 1240 x 752 RGBA PNG; using the procedural hull.");
            return null;
        }

        return ImageTexture.CreateFromImage(image);
    }

    internal void Cycle()
    {
        var index = (CycleIndex + 1) % CycleLength;
        Selected = (ShipArt)(index == 0 || !IsReferenceFleet ? index : (int)ShipArt.Heavy + index - 1);
    }

    internal static Rect2 Region(int index) =>
        new(new Vector2(index % 5 * 248 + 4, index / 5 * 188 + 4), FrameSize);

    internal static Transform2D Transform(ShipSnapshot ship, ShipGeometry geometry, float artScale = 1) =>
        new(Mathf.DegToRad(ship.HeadingDegrees + 90), new Vector2(geometry.Width, geometry.Height) / FrameSize * artScale,
            0, new Vector2(ship.X + ShipGeometry.AnchorToPivotX, ship.Y + ShipGeometry.AnchorToPivotY));
}
