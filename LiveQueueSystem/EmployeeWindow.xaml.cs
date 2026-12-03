
using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using LiveQueueSystem.Models;

namespace LiveQueueSystem
{
    public partial class EmployeeWindow : Window
    {
        private QueueTicket ticket = new QueueTicket();
        private QueueTicket visitorTicket;

        private class EmployeeItem
        {
            public int Id { get; set; }
            public string FullName { get; set; } = "";
            public int WindowNumber { get; set; }

            public override string ToString()
            {
                return FullName;
            }
        }

        public EmployeeWindow(QueueTicket currentTicket)
        {
            visitorTicket = currentTicket;

            InitializeComponent();

            LoadEmployees();
            UpdateInformation();
        }

        private void LoadEmployees()
        {
            string response =
                ServerClient.SendRequest("GET_EMPLOYEES");

            string[] parts = response.Split('|');

            if (parts[0] != "OK")
            {
                MessageBox.Show(
                    response,
                    "Помилка завантаження працівників");

                return;
            }

            EmployeeComboBox.Items.Clear();

            for (int i = 1; i < parts.Length; i++)
            {
                string[] employeeData = parts[i].Split(';');

                if (employeeData.Length == 3 &&
                    int.TryParse(employeeData[0], out int id) &&
                    int.TryParse(employeeData[2], out int window))
                {
                    EmployeeComboBox.Items.Add(
                        new EmployeeItem
                        {
                            Id = id,
                            FullName = employeeData[1],
                            WindowNumber = window
                        });
                }
            }

            if (EmployeeComboBox.Items.Count > 0)
                EmployeeComboBox.SelectedIndex = 0;
        }

        private void EmployeeComboBox_SelectionChanged(
            object sender, SelectionChangedEventArgs e)
        {
            if (EmployeeComboBox.SelectedItem
                is EmployeeItem employee)
            {
                WindowNumberText.Text =
                    "Вікно обслуговування: №" +
                    employee.WindowNumber;

                ticket = new QueueTicket();

                RestoreActiveTicket();
                UpdateInformation();
            }
        }

        private void RestoreActiveTicket()
        {
            if (EmployeeComboBox.SelectedItem
                is not EmployeeItem employee)
            {
                return;
            }

            string response = ServerClient.SendRequest(
                "GET_ACTIVE|" + employee.Id);

            if (response.StartsWith("EMPTY|"))
            {
                ticket = new QueueTicket();
                return;
            }

            if (!LoadTicket(response))
            {
                MessageBox.Show(
                    response,
                    "Помилка отримання активного талона");
            }
        }

        private bool LoadTicket(string response)
        {
            string[] parts = response.Split('|');

            if (parts.Length != 9 ||
                parts[0] != "OK" ||
                !int.TryParse(parts[1], out int ticketId))
            {
                return false;
            }

            ticket.TicketNumber = ticketId;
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

            SynchronizeVisitorTicket();

            return true;
        }

        private void SynchronizeVisitorTicket()
        {
            if (visitorTicket.TicketNumber ==
                ticket.TicketNumber &&
                ticket.TicketNumber > 0)
            {
                visitorTicket.QueueStatus = ticket.QueueStatus;
                visitorTicket.EmployeeName = ticket.EmployeeName;
                visitorTicket.WindowNumber = ticket.WindowNumber;
            }
        }

        private void UpdateInformation()
        {
            if (ticket.TicketNumber == 0)
            {
                TicketNumberText.Text = "—";
                VisitorNameText.Text = "—";
                ServiceText.Text = "Послуга: —";
                StatusText.Text = "Статус: очікує виклику";
            }
            else
            {
                TicketNumberText.Text =
                    ticket.TicketNumber.ToString("000");

                VisitorNameText.Text =
                    string.IsNullOrWhiteSpace(ticket.VisitorName)
                    ? "Не вказано"
                    : ticket.VisitorName;

                ServiceText.Text =
                    "Послуга: " + ticket.ServiceName;

                StatusText.Text =
                    "Статус: " + ticket.QueueStatus;
            }
        }

        private void CallNextButton_Click(
            object sender, RoutedEventArgs e)
        {
            try
            {
                if (EmployeeComboBox.SelectedItem
                    is not EmployeeItem employee)
                {
                    MessageBox.Show(
                        "Оберіть працівника.",
                        "Інформація");

                    return;
                }

                if (ticket.QueueStatus ==
                    "Відвідувача викликано")
                {
                    MessageBox.Show(
                        "Спочатку завершіть поточне обслуговування.",
                        "Інформація");

                    return;
                }

                string response = ServerClient.SendRequest(
                    "CALL_NEXT|" + employee.Id);

                if (!LoadTicket(response))
                {
                    RestoreActiveTicket();
                    UpdateInformation();

                    MessageBox.Show(
                        response,
                        "Інформація");

                    return;
                }

                UpdateInformation();

                MessageBox.Show(
                    $"Талон №{ticket.TicketNumber:000}\n" +
                    $"Відвідувач: {VisitorNameText.Text}\n" +
                    $"Послуга: {ticket.ServiceName}\n" +
                    $"Вікно обслуговування: №{ticket.WindowNumber}",
                    "Виклик відвідувача",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Помилка: " + ex.Message,
                    "Помилка");
            }
        }

        private void CompleteButton_Click(
            object sender, RoutedEventArgs e)
        {
            try
            {
                if (ticket.TicketNumber == 0 ||
                    ticket.QueueStatus !=
                    "Відвідувача викликано")
                {
                    MessageBox.Show(
                        "Немає викликаного відвідувача.",
                        "Інформація");

                    return;
                }

                string response = ServerClient.SendRequest(
                    "COMPLETE|" + ticket.TicketNumber);

                if (!response.StartsWith("OK|"))
                {
                    MessageBox.Show(
                        response,
                        "Помилка завершення");

                    return;
                }

                ticket.QueueStatus =
                    "Обслуговування завершено";

                SynchronizeVisitorTicket();
                UpdateInformation();

                MessageBox.Show(
                    "Обслуговування успішно завершено!",
                    "Успішно",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Помилка: " + ex.Message,
                    "Помилка");
            }
        }
    }
}
