
using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace LiveQueueSystem.Models
{
    public class QueueTicket : INotifyPropertyChanged
    {
        private int ticketNumber;
        private string firstName = "";
        private string lastName = "";
        private string serviceName = "";
        private string queueStatus = "Очікує";
        private DateTime registrationTime;
        private string employeeName = "";
        private int windowNumber;

        public int TicketNumber
        {
            get => ticketNumber;
            set
            {
                ticketNumber = value;
                OnPropertyChanged();
            }
        }

        public string FirstName
        {
            get => firstName;
            set
            {
                firstName = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(VisitorName));
            }
        }

        public string LastName
        {
            get => lastName;
            set
            {
                lastName = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(VisitorName));
            }
        }

        public string VisitorName
        {
            get => $"{FirstName} {LastName}".Trim();
        }

        public string ServiceName
        {
            get => serviceName;
            set
            {
                serviceName = value;
                OnPropertyChanged();
            }
        }

        public string QueueStatus
        {
            get => queueStatus;
            set
            {
                queueStatus = value;
                OnPropertyChanged();
            }
        }

        public DateTime RegistrationTime
        {
            get => registrationTime;
            set
            {
                registrationTime = value;
                OnPropertyChanged();
            }
        }

        public string EmployeeName
        {
            get => employeeName;
            set
            {
                employeeName = value;
                OnPropertyChanged();
            }
        }

        public int WindowNumber
        {
            get => windowNumber;
            set
            {
                windowNumber = value;
                OnPropertyChanged();
            }
        }

        public event PropertyChangedEventHandler?
            PropertyChanged;

        protected void OnPropertyChanged(
            [CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(
                this,
                new PropertyChangedEventArgs(propertyName));
        }
    }
}

