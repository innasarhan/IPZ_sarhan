
using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace LiveQueueServer
{
    internal class Program
    {
        private static readonly object databaseLock = new object();
        private static readonly object consoleLock = new object();

        static void Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.InputEncoding = Encoding.UTF8;

            TcpListener server = new TcpListener(
                IPAddress.Loopback, 5000);

            try
            {
                Database.Initialize();

                server.Start();

                Console.WriteLine("Сервер електронної черги запущено.");
                Console.WriteLine("IP: 127.0.0.1");
                Console.WriteLine("Порт: 5000");
                Console.WriteLine("Багатопотоковий режим роботи активовано.");
                Console.WriteLine("Автоматичне оновлення талонів підтримується.");
                Console.WriteLine("Очікування підключення клієнтів...");

                while (true)
                {
                    TcpClient client = server.AcceptTcpClient();

                    _ = Task.Run(() => HandleClient(client));
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Помилка сервера: " + ex.Message);
            }
            finally
            {
                server.Stop();
            }
        }

        private static void HandleClient(TcpClient client)
        {
            try
            {
                using (client)
                {
                    string clientAddress =
                        client.Client.RemoteEndPoint?.ToString()
                        ?? "Невідомий клієнт";

                    client.ReceiveTimeout = 5000;
                    client.SendTimeout = 5000;

                    using NetworkStream stream = client.GetStream();

                    using StreamReader reader =
                        new StreamReader(stream, Encoding.UTF8);

                    using StreamWriter writer =
                        new StreamWriter(stream, new UTF8Encoding(false));

                    writer.AutoFlush = true;

                    string? request = reader.ReadLine();

                    if (string.IsNullOrWhiteSpace(request))
                        return;

                    string response;

                    lock (databaseLock)
                    {
                        response = ProcessRequest(request);
                    }

                    writer.WriteLine(response);

                    // Не виводимо успішні періодичні запити GET.
                    // Помилки відображаємо для всіх команд.

                    bool isStatusRequest = request.StartsWith(
                        "GET|", StringComparison.Ordinal);

                    bool isError = response.StartsWith(
                        "ERROR|", StringComparison.Ordinal);

                    if (!isStatusRequest || isError)
                    {
                        lock (consoleLock)
                        {
                            Console.WriteLine(
                                "\nКлієнт підключився: " + clientAddress);

                            Console.WriteLine("Отримано: " + request);
                            Console.WriteLine("Відповідь: " + response);
                            Console.WriteLine("Запит клієнта оброблено.");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                lock (consoleLock)
                {
                    Console.WriteLine(
                        "Помилка клієнта: " + ex.Message);
                }
            }
        }

        static string ProcessRequest(string request)
        {
            try
            {
                string[] parts = request.Split('|');
                string command = parts[0];

                switch (command)
                {
                    case "GET_SERVICES":

                        if (parts.Length != 1)
                            return "ERROR|Неправильний формат команди";

                        return "OK|" + Database.GetServices();

                    case "GET_EMPLOYEES":

                        if (parts.Length != 1)
                            return "ERROR|Неправильний формат команди";

                        return "OK|" + Database.GetEmployees();

                    case "REGISTER":

                        if (parts.Length != 4)
                            return "ERROR|Неправильний формат реєстрації";

                        string firstName = parts[1].Trim();
                        string lastName = parts[2].Trim();
                        string serviceName = parts[3].Trim();

                        if (string.IsNullOrWhiteSpace(firstName))
                            return "ERROR|Введіть ім'я";

                        if (string.IsNullOrWhiteSpace(lastName))
                            return "ERROR|Введіть прізвище";

                        if (string.IsNullOrWhiteSpace(serviceName))
                            return "ERROR|Оберіть послугу";

                        int ticketId = Database.AddTicket(
                            firstName, lastName, serviceName);

                        return "OK|" + ticketId;

                    case "GET":

                        if (parts.Length != 2 ||
                            !int.TryParse(parts[1], out int id) ||
                            id <= 0)
                        {
                            return "ERROR|Неправильний номер талона";
                        }

                        string ticket = Database.GetTicket(id);

                        if (ticket == "Талон не знайдено")
                            return "ERROR|Талон не знайдено";

                        return "OK|" + ticket;

                    case "CALL_NEXT":

                        if (parts.Length != 2 ||
                            !int.TryParse(parts[1], out int employeeId) ||
                            employeeId <= 0)
                        {
                            return "ERROR|Неправильний номер працівника";
                        }

                        string nextTicket =
                            Database.CallNextTicket(employeeId);

                        if (nextTicket ==
                            "Немає доступного талона для виклику")
                        {
                            return "ERROR|" + nextTicket;
                        }

                        return "OK|" + nextTicket;

                    case "GET_ACTIVE":

                        if (parts.Length != 2 ||
                            !int.TryParse(parts[1], out int activeEmployeeId) ||
                            activeEmployeeId <= 0)
                        {
                            return "ERROR|Неправильний номер працівника";
                        }

                        string activeTicket =
                            Database.GetActiveTicket(activeEmployeeId);

                        if (activeTicket == "Немає активного талона")
                            return "EMPTY|" + activeTicket;

                        return "OK|" + activeTicket;

                    case "COMPLETE":

                        if (parts.Length != 2 ||
                            !int.TryParse(parts[1], out int completeId) ||
                            completeId <= 0)
                        {
                            return "ERROR|Неправильний номер талона";
                        }

                        string currentTicket =
                            Database.GetTicket(completeId);

                        if (currentTicket == "Талон не знайдено")
                            return "ERROR|Талон не знайдено";

                        string[] ticketData = currentTicket.Split('|');

                        if (ticketData.Length != 8 ||
                            ticketData[2] != "Відвідувача викликано")
                        {
                            return "ERROR|Спочатку потрібно викликати відвідувача";
                        }

                        bool completed = Database.UpdateStatus(
                            completeId,
                            "Обслуговування завершено");

                        if (completed)
                            return "OK|Обслуговування завершено";

                        return "ERROR|Не вдалося завершити обслуговування";

                    default:

                        return "ERROR|Невідома команда";
                }
            }
            catch (ArgumentException ex)
            {
                return "ERROR|" + ex.Message;
            }
            catch (Exception ex)
            {
                lock (consoleLock)
                {
                    Console.WriteLine(
                        "Помилка обробки запиту: " + ex.Message);
                }

                return "ERROR|Помилка обробки запиту";
            }
        }
    }
}

