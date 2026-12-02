namespace CDIP.Infrastructure.Messaging;

public static class RabbitMqTopology
{
    public const string ImportQueue =
        "cdip.import.requested";

    public const string Exchange = "";

    public const string RoutingKey = ImportQueue;

    public const string DeadLetterQueue =
    "cdip.import.dead";
}