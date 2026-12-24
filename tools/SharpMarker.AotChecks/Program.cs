using SharpMarker.AotChecks;

if ( args is ["--frame-budgets", var budgetFont] )
{
    return FrameBudgets.Verify( budgetFont );
}

if ( args is ["--contracts", var contractFont] )
{
    RenderingContracts.Verify( contractFont );
    TextContracts.Verify( contractFont );
    InteractionContracts.Verify( );
    SessionPersistenceContracts.Verify( );
    await ConfigurationContracts.Verify( );

    return 0;
}

Console.Error.WriteLine( "Usage: SharpMarker.AotChecks --contracts FONT | --frame-budgets FONT" );

return 2;
