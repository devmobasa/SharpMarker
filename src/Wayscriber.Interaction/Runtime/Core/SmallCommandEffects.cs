using Wayscriber.Interaction.Input;
using Wayscriber.Interaction.Operations;
namespace Wayscriber.Interaction.Runtime.Core;

public sealed record OpenCaptureDirectory( OperationId Operation, string Directory ) : OperationRequest<OperationMessage>( Operation );
