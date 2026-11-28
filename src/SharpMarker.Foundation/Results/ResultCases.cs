namespace SharpMarker.Foundation;

/// <summary>The value of a <see cref="Result{T, TError}"/> that succeeded. <c>default</c> is not a case, and a result refuses it.</summary>
public readonly record struct Ok<T>( T Value )
{
    /// <summary>Made by the constructor rather than <c>default</c>; a payload that may be null stays allowed.</summary>
    internal bool IsMade { get; } = true;
}

/// <summary>The expected failure of a <see cref="Result{T, TError}"/>. <c>default</c> is not a case, and a result refuses it.</summary>
public readonly record struct Err<TError>( TError Error )
{
    /// <summary>Made by the constructor rather than <c>default</c>; a payload that may be null stays allowed.</summary>
    internal bool IsMade { get; } = true;
}

/// <summary>Makes the cases. Each converts to any result with its own type on its side, so a return names only that side.</summary>
public static class Result
{
    public static Ok<T> Ok<T>( T value ) => new( value );

    public static Err<TError> Err<TError>( TError error ) => new( error );
}
