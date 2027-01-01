namespace RpgForge.Domain.Scenes;

public readonly record struct Vec3Value(float X, float Y, float Z)
{
    public static readonly Vec3Value Zero = new(0.0f, 0.0f, 0.0f);

    public bool IsFinite => float.IsFinite(X) && float.IsFinite(Y) && float.IsFinite(Z);

    public Vec3Value Add(Vec3Value delta) => new(X + delta.X, Y + delta.Y, Z + delta.Z);
}
