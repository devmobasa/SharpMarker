using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace SharpMarker.Foundation;

/// <summary>
/// A value or an expected failure, kept in typed fields so that neither case boxes. Read it with a switch that names <see cref="Ok{T}"/>,
/// <see cref="Err{TError}"/> and <c>null</c>, or return early with <see cref="TryGetOk"/>. <c>default</c> is neither case: it matches
/// <c>null</c>, and the compiler does not ask for that arm, so every switch names it. Cancellation and defects are never a failure here;
/// they stay exceptions.
/// </summary>
[Union]
public readonly struct Result<T, TError> : IUnion
{
    private const byte OkTag = 1;

    private const byte ErrTag = 2;

    private readonly byte _tag;

    private readonly T? _value;

    private readonly TError? _error;

    public Result( Ok<T> ok )
    {
        if ( !ok.IsMade )
        {
            throw new ArgumentException( "An empty Ok was used; make one with Result.Ok.", nameof( ok ) );
        }

        _tag = OkTag;
        _value = ok.Value;
    }

    public Result( Err<TError> err )
    {
        if ( !err.IsMade )
        {
            throw new ArgumentException( "An empty Err was used; make one with Result.Err.", nameof( err ) );
        }

        _tag = ErrTag;
        _error = err.Error;
    }

    public static implicit operator Result<T, TError>( Ok<T> ok ) => new( ok );

    public static implicit operator Result<T, TError>( Err<TError> err ) => new( err );

    /// <summary>False only for <c>default</c>; the compiler asks it for the <c>null</c> pattern.</summary>
    public bool HasValue => _tag != 0;

    /// <summary>The case as an object, for the compiler's union protocol. It boxes; code reads a result through a switch instead.</summary>
    [EditorBrowsable( EditorBrowsableState.Never )]
    public object? Value => _tag switch
    {
        OkTag => new Ok<T>( _value! ),
        ErrTag => new Err<TError>( _error! ),
        _ => null
    };

    /// <summary>The value, for a switch's <see cref="Ok{T}"/> arm. On any other case the output is <c>default</c>, which no result takes.</summary>
    public bool TryGetValue( out Ok<T> ok )
    {
        if ( _tag != OkTag )
        {
            ok = default;

            return false;
        }

        ok = new Ok<T>( _value! );

        return true;
    }

    /// <summary>The failure, for a switch's <see cref="Err{TError}"/> arm. On any other case the output is <c>default</c>, which no result takes.</summary>
    public bool TryGetValue( out Err<TError> err )
    {
        if ( _tag != ErrTag )
        {
            err = default;

            return false;
        }

        err = new Err<TError>( _error! );

        return true;
    }

    /// <summary>The value, or the failure to return at once. Throws for <c>default</c>, which no factory makes.</summary>
    public bool TryGetOk( [MaybeNullWhen( false )] out T value, [MaybeNullWhen( true )] out TError error )
    {
        if ( _tag == 0 )
        {
            throw new InvalidOperationException( "An empty Result was used." );
        }

        value = _value;
        error = _error;

        return _tag == OkTag;
    }
}
