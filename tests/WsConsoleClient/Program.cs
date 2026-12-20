using System.Net.WebSockets;
using System.Net.Http.Headers;
using System.Text;

if (args.Length < 3)
{
    Console.WriteLine("Usage: dotnet run -- ws://localhost:8080/ws JWT_TOKEN 4020-R1");
    return;
}
var uri = new Uri(args[0] + "?access_token=" + Uri.EscapeDataString(args[1]));
using var socket = new ClientWebSocket();
await socket.ConnectAsync(uri, CancellationToken.None);
var subscribe = Encoding.UTF8.GetBytes($"{{\"action\":\"subscribe\",\"resourceId\":\"{args[2]}\"}}");
await socket.SendAsync(subscribe, WebSocketMessageType.Text, true, CancellationToken.None);
Console.WriteLine("Connected. Waiting for subscription acknowledgement and resource events...");
var buffer = new byte[4096];
while (socket.State == WebSocketState.Open)
{
    var result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
    if (result.MessageType == WebSocketMessageType.Close) break;
    Console.WriteLine(Encoding.UTF8.GetString(buffer, 0, result.Count));
}
