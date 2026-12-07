using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace FindFix.Hubs;

/// <summary>
/// Pushes job status changes to the customer and technician involved.
/// Connections are addressed by user id, so no groups are needed.
/// </summary>
[Authorize]
public class NotificationHub : Hub
{
}
