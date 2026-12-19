using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;

// Distinct executable names let the production collector do all grouping.
internal static class PreviewLab
{
    private static int Main(string[] args)
    {
        var listeners = new List<TcpListener>();
        var sockets = new List<IDisposable>();
        try {
            for (int i = 0; i < int.Parse(args[0]); i++) {
                var listener = new TcpListener(IPAddress.Loopback, 0);
                listener.Start();
                listeners.Add(listener);
                for (int j = 0; j < int.Parse(args[1]); j++) {
                    var client = new TcpClient();
                    sockets.Add(client);
                    client.Connect((IPEndPoint)listener.LocalEndpoint);
                    sockets.Add(listener.AcceptTcpClient());
                }
            }
            for (int i = 0; i < int.Parse(args[2]); i++)
                sockets.Add(new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)));
            for (int i = 0; i < 720 && !File.Exists("stop"); i++) Thread.Sleep(250);
            return 0;
        } catch (SocketException) {
            return 1;
        } finally {
            foreach (var socket in sockets) socket.Dispose();
            foreach (var listener in listeners) listener.Stop();
        }
    }
}
