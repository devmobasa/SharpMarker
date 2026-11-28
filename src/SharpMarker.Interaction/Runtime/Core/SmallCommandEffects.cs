using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;
namespace SharpMarker.Interaction.Runtime.Core;

public sealed record OpenCaptureDirectory( OperationId Operation, string Directory ) : OperationRequest<OperationMessage>( Operation );
