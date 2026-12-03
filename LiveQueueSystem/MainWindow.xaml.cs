
using System;
using System.Globalization;
using System.Windows;
using LiveQueueSystem.Models;

namespace LiveQueueSystem
{
    public partial class MainWindow : Window
    {
        private QueueTicket currentTicket;

        public MainWindow()
        {
            InitializeComponent();

            currentTicket = new QueueTicket
            {
                TicketNumber = 0,
                FirstName = "",
                LastName = "",
                ServiceName = "",
                QueueStatus = "Очікує реєстрації",
                RegistrationTime = DateTime.Now
            };

            DataContext = currentTicket;

            Loaded += MainWindow_Loaded;
        }

        private void MainWindow_Loaded(
            object sender, RoutedEventArgs e)
        {
            LoadServices();
        }

        private void LoadServices()
        {
            string response =
                ServerClient.SendRequest("GET_SERVICES");

            string[] parts = response.Split('|');

            ServiceComboBox.Items.Clear();

            if (parts[0] != "OK")
            {
                MessageBox.Show(
                    response,
                    "Помилка завантаження послуг",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);

                return;
            }

            for (int i = 1; i < parts.Length; i++)
            {
                if (!string.IsNullOrWhiteSpace(parts[i]))
                {
                    ServiceComboBox.Items.Add(parts[i]);
                }
            }

            if (ServiceComboBox.Items.Count > 0)
                ServiceComboBox.SelectedIndex = 0;
        }

        private void RegisterButton_Click(
            object sender, RoutedEventArgs e)
        {
            try
            {
                string firstName =
                    FirstNameTextBox.Text.Trim();

                string lastName =
                    LastNameTextBox.Text.Trim();

                if (string.IsNullOrWhiteSpace(firstName))
                {
                    MessageBox.Show(
                        "Будь ласка, введіть ім'я.",
                        "Помилка",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);

                    FirstNameTextBox.Focus();
                    return;
                }

                if (string.IsNullOrWhiteSpace(lastName))
                {
                    MessageBox.Show(
                        "Будь ласка, введіть прізвище.",
                        "Помилка",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);

                    LastNameTextBox.Focus();
                    return;
                }

                if (firstName.Contains('|') ||
                    lastName.Contains('|') ||
                    firstName.Contains('\n') ||
                    lastName.Contains('\n') ||
                    firstName.Contains('\r') ||
                    lastName.Contains('\r'))
                {
                    MessageBox.Show(
                        "Ім'я або прізвище містить недопустимі символи.",
                        "Помилка");

                    return;
                }

                if (ServiceComboBox.SelectedItem == null)
                {
                    LoadServices();

                    if (ServiceComboBox.SelectedItem == null)
                        return;

                    MessageBox.Show(
                        "Оберіть послугу та повторіть реєстрацію.",
                        "Інформація");

                    return;
                }

                string serviceName =
                    ServiceComboBox.SelectedItem.ToString() ?? "";

                string request =
                    $"REGISTER|{firstName}|{lastName}|{serviceName}";

                string response =
                    ServerClient.SendRequest(request);

                string[] parts = response.Split('|');

                if (parts.Length != 2 ||
                    parts[0] != "OK" ||
                    !int.TryParse(parts[1], out int ticketId))
                {
                    MessageBox.Show(
                        response,
                        "Помилка реєстрації",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);

                    return;
                }

                currentTicket = new QueueTicket
                {
                    TicketNumber = ticketId,
                    FirstName = firstName,
                    LastName = lastName,
                    ServiceName = serviceName,
                    QueueStatus = "Очікує",
                    RegistrationTime = DateTime.Now
                };

                DataContext = currentTicket;

                string ticketResponse =
                    ServerClient.SendRequest("GET|" + ticketId);

                string[] ticketData =
                    ticketResponse.Split('|');

                if (ticketData.Length == 9 &&
                    ticketData[0] == "OK")
                {
                    currentTicket.ServiceName = ticketData[2];
                    currentTicket.QueueStatus = ticketData[3];

                    if (DateTime.TryParseExact(
                        ticketData[4],
                        "yyyy-MM-dd HH:mm:ss",
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.None,
                        out DateTime registrationTime))
                    {
                        currentTicket.RegistrationTime =
                            registrationTime;
                    }

                    currentTicket.FirstName = ticketData[5];
                    currentTicket.LastName = ticketData[6];
                    currentTicket.EmployeeName = ticketData[7];

                    if (int.TryParse(
                        ticketData[8], out int windowNumber))
                    {
                        currentTicket.WindowNumber =
                            windowNumber;
                    }
                }
                else
                {
                    MessageBox.Show(
                        "Талон зареєстровано, але не вдалося " +
                        "отримати його повні дані із сервера.",
                        "Попередження",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                }

                TicketWindow ticketWindow =
                    new TicketWindow(currentTicket);

                ticketWindow.ShowDialog();

                FirstNameTextBox.Clear();
                LastNameTextBox.Clear();

                FirstNameTextBox.Focus();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Помилка під час реєстрації: " + ex.Message,
                    "Помилка",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private void EmployeeButton_Click(
            object sender, RoutedEventArgs e)
        {
            try
            {
                EmployeeWindow employeeWindow =
                    new EmployeeWindow(currentTicket);

                employeeWindow.ShowDialog();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Не вдалося відкрити панель працівника: " +
                    ex.Message,
                    "Помилка",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
    }
}

