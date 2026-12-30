namespace DucDang.Platform.Primitives.Domain;

/// <summary>
/// Marker contract for strongly-typed aggregate and entity identifiers wrapping a <see cref="Guid"/>.
/// </summary>
/// <remarks>
/// Implement as <c>public readonly record struct XxxId(Guid Value) : IStronglyTypedId</c> per Constitution B2.
/// </remarks>
public interface IStronglyTypedId
{
    /// <summary>Underlying primitive identifier value.</summary>
    Guid Value { get; }
}
