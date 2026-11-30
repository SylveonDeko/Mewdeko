namespace Mewdeko.Controllers.Common.Tickets;

/// <summary>
///     Request model for setting a custom ticket log or transcript message
/// </summary>
public class SetTicketMessageRequest
{
    /// <summary>
    ///     The message as plain text or embed JSON, or blank to go back to the built in embed.
    /// </summary>
    public string? Message { get; set; }
}
