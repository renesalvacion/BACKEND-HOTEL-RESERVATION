using System.Net.WebSockets;

namespace CRUD.Services
{
    public interface IWebSocketService
    {
        Task HandleWebSocketAsync(WebSocket webSocket, string token);
    }
}
