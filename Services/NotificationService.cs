using CRUD.Data;
using CRUD.Hubs;
using CRUD.Model;
using Microsoft.AspNetCore.SignalR;

namespace CRUD.Services
{
    public class NotificationService : INotificationService
    {
        private readonly CrudDbContext _context;
        private readonly IHubContext<NotificationHub> _hub;

        public NotificationService(CrudDbContext context, IHubContext<NotificationHub> hub)
        {
            _context = context;
            _hub = hub;
        }

        public async Task NotifyUserAsync(int userId, string title, string message)
        {
            var notification = new Notification
            {
                UserId = userId,
                Title = title,
                Message = message
            };

            _context.Notifications.Add(notification);
            await _context.SaveChangesAsync();

            // This will only work if the client has joined the group User-{userId}
            await _hub.Clients.Group($"User-{userId}")
                .SendAsync("ReceiveNotification", new
                {
                    title,
                    message,
                    createdAt = notification.CreatedAt,
                    id = notification.Id
                });
        }

    }
}
