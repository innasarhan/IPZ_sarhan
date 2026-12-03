
using System;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using LiveQueueSystem.Models;

namespace LiveQueueSystem
{
    public partial class TicketWindow : Window
    {
        private readonly QueueTicket ticket;
        private readonly DispatcherTimer timer;

        private bool isUpdating = false;
        private bool isClosed = false;
        private bool notificationShown = false;

        public TicketWindow(QueueTicket ticket)
        {
            InitializeComponent();

            this.ticket = ticket;
            DataContext = ticket;

            timer = new DispatcherTimer();
            timer.Interval = TimeSpan.FromSeconds(2);
            timer.Tick += Timer_Tick;

            Closed += TicketWindow_Closed;

            timer.Start();
        }

        private async void Timer_Tick(
            object? sender, EventArgs e)
        {
            if (isUpdating || isClosed)
                return;

            isUpdating = true;

            try
            {
                int ticketNumber = ticket.TicketNumber;

                string response = await Task.Run(() =>
                    ServerClient.SendRequest(
                        "GET|" + ticketNumber));

                if (isClosed)
                    return;

                string[] parts = response.Split('|');

                if (parts.Length != 9 || parts[0] != "OK")
                    return;

                string previousStatus = ticket.QueueStatus;

                ticket.ServiceName = parts[2];
                ticket.QueueStatus = parts[3];

                if (DateTime.TryParseExact(
                    parts[4],
                    "yyyy-MM-dd HH:mm:ss",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out DateTime registrationTime))
                {
                    ticket.RegistrationTime = registrationTime;
                }

                ticket.FirstName = parts[5];
                ticket.LastName = parts[6];
                ticket.EmployeeName = parts[7];

                if (int.TryParse(parts[8], out int windowNumber))
                {
                    ticket.WindowNumber = windowNumber;
                }

                if (ticket.QueueStatus == "Відвідувача викликано"
                    && !notificationShown)
                {
                    notificationShown = true;

                    MessageBox.Show(
                        this,
                        $"Ваш талон №{ticket.TicketNumber:000} викликано!\n\n" +
                        $"Працівник: {ticket.EmployeeName}\n" +
                        $"Пройдіть до вікна №{ticket.WindowNumber}.",
                        "Вас викликано!",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }

                if (ticket.QueueStatus == "Обслуговування завершено")
                {
                    timer.Stop();

                    if (previousStatus != ticket.QueueStatus)
                    {
                        MessageBox.Show(
                            this,
                            "Ваше обслуговування завершено.\n" +
                            "Дякуємо за відвідування!",
                            "Обслуговування завершено",
                            MessageBoxButton.OK,
                            MessageBoxImage.Information);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    "Помилка оновлення талона: " + ex.Message);
            }
            finally
            {
                isUpdating = false;
            }
        }

        private void TicketWindow_Closed(
            object? sender, EventArgs e)
        {
            isClosed = true;
            timer.Stop();
            timer.Tick -= Timer_Tick;
        }

        private void CloseButton_Click(
            object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
