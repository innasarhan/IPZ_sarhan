
using System;
using System.IO;
using System.Net.Sockets;
using System.Text;

namespace LiveQueueSystem
{
    public class ServerClient
    {
        private const string ServerAddress =
            "127.0.0.1";

        private const int ServerPort = 5000;

        public static string SendRequest(string request)
        {
            try
            {
                using TcpClient client = new TcpClient();

                client.ReceiveTimeout = 5000;
                client.SendTimeout = 5000;

                client.Connect(
                    ServerAddress, ServerPort);

                using NetworkStream stream =
                    client.GetStream();

                using StreamWriter writer =
                    new StreamWriter(
                        stream, new UTF8Encoding(false));

                using StreamReader reader =
                    new StreamReader(
                        stream, Encoding.UTF8);

                writer.AutoFlush = true;

                writer.WriteLine(request);

                string? response = reader.ReadLine();

                return response ??
                    "ERROR|Сервер не надіслав відповідь";
            }
            catch (Exception ex)
            {
                return "ERROR|Помилка підключення: "
                    + ex.Message;
            }
        }
    }
}
