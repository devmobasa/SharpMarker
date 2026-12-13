using System.Diagnostics.CodeAnalysis;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Operations;

/// <summary>
/// One operation's result on its way to the owner thread: the payload type its slot declares, a failure, or a notice. It owns
/// a disposable payload until a handler consumes it or an effect releases it, and disposes that payload at most once.
/// </summary>
public abstract class OperationCompletion : IDisposable
{
    private protected OperationCompletion( OperationFailure? failure, OperationMessage? notice )
    {
        Failure = failure;
        Notice = notice;
    }

    /// <summary>The payload type the worker produced. The owner refuses a completion whose type its slot does not declare.</summary>
    public abstract Type PayloadType { get; }

    public OperationFailure? Failure { get; }

    /// <summary>A notice in place of the payload, such as a chooser the user closed.</summary>
    public OperationMessage? Notice { get; }

    /// <summary>The failure or notice text; empty when the payload arrived.</summary>
    public string Text => Failure?.Text ?? Notice?.Text ?? "";

    public string Describe( UiText text ) => Failure?.Describe( text ) ?? Notice?.Describe( text ) ?? "";

    public static OperationCompletion<T> Of<T>( T value ) where T : notnull => value;

    /// <summary>This completion with its declared payload type; the caller checked the type against the slot first.</summary>
    internal OperationCompletion<T> As<T>( ) where T : notnull => this as OperationCompletion<T> ??
                                                                  throw new InvalidOperationException(
                                                                      $"A {PayloadType.Name} completion was handled as {typeof( T ).Name}" );

    public abstract void Dispose( );
}

/// <summary>A completion whose payload is a <typeparamref name="T"/>; workers return it, so a mismatched payload fails to compile.</summary>
public sealed class OperationCompletion<T> : OperationCompletion where T : notnull
{
    private readonly T? _value;

    private readonly bool _hasValue;

    private int _disposed;

    private OperationCompletion( T value ) : base( null, null )
    {
        _value = value;
        _hasValue = true;
    }

    private OperationCompletion( OperationFailure? failure, OperationMessage? notice ) : base( failure, notice )
    {
    }

    public override Type PayloadType => typeof( T );

    public bool TryGetValue( [MaybeNullWhen( false )] out T value )
    {
        value = _value;

        return _hasValue;
    }

    public static OperationCompletion<T> Failed( string text ) => new( new OperationFailure( text ), null );

    public static OperationCompletion<T> Failed( WorkerNoticeId kind ) => new( new OperationFailure( kind ), null );

    public static OperationCompletion<T> Failed( WorkerNotice notice ) => new( new OperationFailure( notice ), null );

    public static OperationCompletion<T> Noted( string text ) => new( null, new OperationMessage( text ) );

    public static OperationCompletion<T> Noted( WorkerNoticeId kind ) => new( null, new OperationMessage( kind ) );

    public static OperationCompletion<T> Noted( WorkerNotice notice ) => new( null, new OperationMessage( notice ) );

    public static OperationCompletion<T> Noted( OperationMessage notice ) => new( null, notice );

    public static implicit operator OperationCompletion<T>( T value ) => new( value );

    public static implicit operator OperationCompletion<T>( OperationFailure failure ) => new( failure, null );

    public override void Dispose( )
    {
        if ( Interlocked.Exchange( ref _disposed, 1 ) == 0 && _hasValue && _value is IDisposable owned )
        {
            owned.Dispose( );
        }
    }
}

/// <summary>An effect that starts an operation. Effects that start operations derive from <see cref="OperationRequest{T}"/>.</summary>
public abstract record OperationRequest( OperationId Operation ) : Effect
{
    /// <summary>The request waits for the user's choice of a file, region or session; its slot's row decides whether that unmaps.</summary>
    public virtual bool Choosing => false;

    /// <summary>A failure of this request's payload type, for a path that ends the operation without its worker.</summary>
    public abstract OperationCompletion Fail( string text );

    public abstract OperationCompletion Fail( WorkerNoticeId kind );

    public abstract OperationCompletion Fail( WorkerNotice notice );
}

/// <summary>An effect whose workers must return a <typeparamref name="T"/>, the payload its slot declares.</summary>
public abstract record OperationRequest<T>( OperationId Operation ) : OperationRequest( Operation ) where T : notnull
{
    public sealed override OperationCompletion<T> Fail( string text ) => OperationCompletion<T>.Failed( text );

    public sealed override OperationCompletion<T> Fail( WorkerNoticeId kind ) => OperationCompletion<T>.Failed( kind );

    public sealed override OperationCompletion<T> Fail( WorkerNotice notice ) => OperationCompletion<T>.Failed( notice );
}

/// <summary>Releases a completion the owner did not keep; the executor disposes its payload.</summary>
public sealed record ReleaseOperationResult( OperationCompletion Result ) : Effect;

/// <summary>A completion whose payload is not the type its slot declares; the executor logs and disposes it.</summary>
public sealed record RefusedOperationResult( OperationId Operation, OperationSlot Slot, OperationCompletion Result ) : Effect;

/// <summary>Why an operation did not produce its payload.</summary>
public sealed record OperationFailure( string Text )
{
    /// <summary>A confirmed file when a second destination failed.</summary>
    public string? SavedPath { get; init; }

    public WorkerNotice? Feedback { get; init; }

    public OperationFailure( WorkerNotice feedback ) : this( "" ) => Feedback = feedback;

    public OperationFailure( WorkerNoticeId kind ) : this( new FixedWorkerNotice( kind ) )
    {
    }

    public string Describe( UiText text ) => Feedback?.Format( text ) ?? Text;
}

/// <summary>A finished operation's notice; <paramref name="SavedPath"/> names a file it saved, for the saved toast.</summary>
public sealed record OperationMessage( string Text, bool Exit = false, string? SavedPath = null )
{
    public WorkerNotice? Feedback { get; init; }

    public OperationMessage( WorkerNotice feedback, bool exit = false, string? savedPath = null ) : this( "", exit, savedPath ) => Feedback = feedback;

    public OperationMessage( WorkerNoticeId kind, bool exit = false, string? savedPath = null ) : this( new FixedWorkerNotice( kind ), exit, savedPath )
    {
    }

    public string Describe( UiText text ) => Feedback?.Format( text ) ?? Text;
}
