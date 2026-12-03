
using System;
using Microsoft.Data.Sqlite;

namespace LiveQueueServer
{
    public class Database
    {
        private const string ConnectionString =
            "Data Source=queue.db;Foreign Keys=True";

        private static SqliteConnection OpenConnection()
        {
            SqliteConnection connection =
                new SqliteConnection(ConnectionString);

            connection.Open();

            return connection;
        }

        private static string CurrentTime()
        {
            return DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        }

        public static void Initialize()
        {
            using SqliteConnection connection = OpenConnection();
            using var transaction = connection.BeginTransaction();

            string query = @"
                CREATE TABLE IF NOT EXISTS Visitors
                (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    FirstName TEXT NOT NULL,
                    LastName TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS Services
                (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Name TEXT NOT NULL UNIQUE,
                    Description TEXT,
                    IsActive INTEGER NOT NULL DEFAULT 1
                );

                CREATE TABLE IF NOT EXISTS Employees
                (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    FullName TEXT NOT NULL,
                    Position TEXT NOT NULL,
                    WindowNumber INTEGER NOT NULL UNIQUE
                );

                INSERT OR IGNORE INTO Services
                    (Name, Description)
                VALUES
                    ('Консультація', 'Надання консультацій'),
                    ('Отримання довідки', 'Видача довідок'),
                    ('Подання документів', 'Прийом документів');

                INSERT OR IGNORE INTO Employees
                    (FullName, Position, WindowNumber)
                VALUES
                    ('Іваненко Іван', 'Спеціаліст', 1),
                    ('Петренко Олена', 'Консультант', 2),
                    ('Коваль Андрій', 'Адміністратор', 3);
            ";

            using (var command = new SqliteCommand(
                query, connection, transaction))
            {
                command.ExecuteNonQuery();
            }

            bool oldStructure = false;

            using (var command = new SqliteCommand(
                "PRAGMA table_info(Tickets);",
                connection, transaction))
            using (var reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    if (reader.GetString(1) == "ServiceName")
                        oldStructure = true;
                }
            }

            if (oldStructure)
            {
                using var command = new SqliteCommand(
                    "ALTER TABLE Tickets RENAME TO Tickets_Legacy;",
                    connection, transaction);

                command.ExecuteNonQuery();
            }

            string createTickets = @"
                CREATE TABLE IF NOT EXISTS Tickets
                (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    VisitorId INTEGER,
                    ServiceId INTEGER NOT NULL,
                    EmployeeId INTEGER,
                    QueueStatus TEXT NOT NULL DEFAULT 'Очікує',
                    RegistrationTime TEXT NOT NULL,
                    CallTime TEXT,
                    CompletionTime TEXT,

                    FOREIGN KEY (VisitorId)
                        REFERENCES Visitors(Id),

                    FOREIGN KEY (ServiceId)
                        REFERENCES Services(Id),

                    FOREIGN KEY (EmployeeId)
                        REFERENCES Employees(Id)
                );
            ";

            using (var command = new SqliteCommand(
                createTickets, connection, transaction))
            {
                command.ExecuteNonQuery();
            }

            if (oldStructure)
            {
                string migration = @"
                    INSERT OR IGNORE INTO Services (Name)
                    SELECT DISTINCT ServiceName
                    FROM Tickets_Legacy;

                    INSERT INTO Tickets
                        (Id, ServiceId, QueueStatus, RegistrationTime)

                    SELECT
                        t.Id,
                        s.Id,
                        t.QueueStatus,
                        t.RegistrationTime

                    FROM Tickets_Legacy t

                    JOIN Services s
                        ON s.Name = t.ServiceName;

                    UPDATE sqlite_sequence
                    SET seq = MAX(seq, COALESCE(
                        (SELECT seq FROM sqlite_sequence
                         WHERE name = 'Tickets_Legacy'), 0))
                    WHERE name = 'Tickets';

                    DROP TABLE Tickets_Legacy;
                ";

                using var command = new SqliteCommand(
                    migration, connection, transaction);

                command.ExecuteNonQuery();
            }

            transaction.Commit();

            Console.WriteLine("Базу даних успішно підключено.");
            Console.WriteLine("Структуру бази даних перевірено.");
            Console.WriteLine("Попередні дані збережено.");
            Console.WriteLine("Шлях до бази даних: " +
                System.IO.Path.GetFullPath("queue.db"));
        }

        public static string GetServices()
        {
            using var connection = OpenConnection();

            string query = @"
                SELECT Name
                FROM Services
                WHERE IsActive = 1
                ORDER BY Id;
            ";

            using var command =
                new SqliteCommand(query, connection);

            using var reader = command.ExecuteReader();

            var services =
                new System.Collections.Generic.List<string>();

            while (reader.Read())
            {
                services.Add(reader.GetString(0));
            }

            return string.Join("|", services);
        }

        public static string GetEmployees()
        {
            using var connection = OpenConnection();

            string query = @"
                SELECT Id, FullName, WindowNumber
                FROM Employees
                ORDER BY Id;
            ";

            using var command =
                new SqliteCommand(query, connection);

            using var reader = command.ExecuteReader();

            var employees =
                new System.Collections.Generic.List<string>();

            while (reader.Read())
            {
                employees.Add(
                    $"{reader.GetInt32(0)};" +
                    $"{reader.GetString(1)};" +
                    $"{reader.GetInt32(2)}");
            }

            return string.Join("|", employees);
        }

        public static int AddTicket(
            string firstName,
            string lastName,
            string serviceName)
        {
            firstName = firstName.Trim();
            lastName = lastName.Trim();

            if (string.IsNullOrWhiteSpace(firstName) ||
                string.IsNullOrWhiteSpace(lastName))
            {
                throw new ArgumentException(
                    "Вкажіть ім'я та прізвище.");
            }

            using var connection = OpenConnection();
            using var transaction = connection.BeginTransaction();

            string serviceQuery = @"
                SELECT Id
                FROM Services
                WHERE Name = @name
                AND IsActive = 1;
            ";

            using var serviceCommand = new SqliteCommand(
                serviceQuery, connection, transaction);

            serviceCommand.Parameters.AddWithValue(
                "@name", serviceName);

            object? serviceResult =
                serviceCommand.ExecuteScalar();

            if (serviceResult == null)
            {
                throw new Exception(
                    "Послугу не знайдено.");
            }

            int serviceId =
                Convert.ToInt32(serviceResult);

            string visitorQuery = @"
                INSERT INTO Visitors
                    (FirstName, LastName)
                VALUES
                    (@firstName, @lastName)
                RETURNING Id;
            ";

            using var visitorCommand = new SqliteCommand(
                visitorQuery, connection, transaction);

            visitorCommand.Parameters.AddWithValue(
                "@firstName", firstName);

            visitorCommand.Parameters.AddWithValue(
                "@lastName", lastName);

            int visitorId = Convert.ToInt32(
                visitorCommand.ExecuteScalar());

            string ticketQuery = @"
                INSERT INTO Tickets
                (
                    VisitorId,
                    ServiceId,
                    QueueStatus,
                    RegistrationTime
                )
                VALUES
                (
                    @visitorId,
                    @serviceId,
                    'Очікує',
                    @time
                )
                RETURNING Id;
            ";

            using var ticketCommand = new SqliteCommand(
                ticketQuery, connection, transaction);

            ticketCommand.Parameters.AddWithValue(
                "@visitorId", visitorId);

            ticketCommand.Parameters.AddWithValue(
                "@serviceId", serviceId);

            ticketCommand.Parameters.AddWithValue(
                "@time", CurrentTime());

            int ticketId = Convert.ToInt32(
                ticketCommand.ExecuteScalar());

            transaction.Commit();

            return ticketId;
        }

        private const string TicketSelect = @"
            SELECT
                t.Id,
                s.Name,
                t.QueueStatus,
                t.RegistrationTime,
                COALESCE(v.FirstName, ''),
                COALESCE(v.LastName, ''),
                COALESCE(e.FullName, ''),
                COALESCE(e.WindowNumber, 0)

            FROM Tickets t

            JOIN Services s
                ON t.ServiceId = s.Id

            LEFT JOIN Visitors v
                ON t.VisitorId = v.Id

            LEFT JOIN Employees e
                ON t.EmployeeId = e.Id
        ";

        private static string ReadTicket(
            SqliteDataReader reader)
        {
            return
                $"{reader.GetInt32(0)}|" +
                $"{reader.GetString(1)}|" +
                $"{reader.GetString(2)}|" +
                $"{reader.GetString(3)}|" +
                $"{reader.GetString(4)}|" +
                $"{reader.GetString(5)}|" +
                $"{reader.GetString(6)}|" +
                $"{reader.GetInt32(7)}";
        }

        public static string GetTicket(int ticketId)
        {
            using var connection = OpenConnection();

            string query =
                TicketSelect + " WHERE t.Id = @id;";

            using var command =
                new SqliteCommand(query, connection);

            command.Parameters.AddWithValue(
                "@id", ticketId);

            using var reader = command.ExecuteReader();

            if (reader.Read())
                return ReadTicket(reader);

            return "Талон не знайдено";
        }

        public static string CallNextTicket(int employeeId)
        {
            using var connection = OpenConnection();

            string query = @"
                UPDATE Tickets

                SET
                    QueueStatus = 'Відвідувача викликано',
                    EmployeeId = @employeeId,
                    CallTime = @time

                WHERE Id =
                (
                    SELECT Id
                    FROM Tickets
                    WHERE QueueStatus = 'Очікує'
                    ORDER BY Id
                    LIMIT 1
                )

                AND EXISTS
                (
                    SELECT 1
                    FROM Employees
                    WHERE Id = @employeeId
                )

                AND NOT EXISTS
                (
                    SELECT 1
                    FROM Tickets
                    WHERE EmployeeId = @employeeId
                    AND QueueStatus = 'Відвідувача викликано'
                )

                RETURNING Id;
            ";

            using var command =
                new SqliteCommand(query, connection);

            command.Parameters.AddWithValue(
                "@employeeId", employeeId);

            command.Parameters.AddWithValue(
                "@time", CurrentTime());

            object? result = command.ExecuteScalar();

            if (result == null)
            {
                return
                    "Немає доступного талона для виклику";
            }

            return GetTicket(Convert.ToInt32(result));
        }

        public static string GetActiveTicket(int employeeId)
        {
            using var connection = OpenConnection();

            string query = TicketSelect + @"
                WHERE t.EmployeeId = @employeeId

                AND t.QueueStatus =
                    'Відвідувача викликано'

                ORDER BY t.Id

                LIMIT 1;
            ";

            using var command =
                new SqliteCommand(query, connection);

            command.Parameters.AddWithValue(
                "@employeeId", employeeId);

            using var reader = command.ExecuteReader();

            if (reader.Read())
                return ReadTicket(reader);

            return "Немає активного талона";
        }

        public static bool UpdateStatus(
            int ticketId,
            string newStatus)
        {
            using var connection = OpenConnection();

            string query = @"
                UPDATE Tickets

                SET
                    QueueStatus = @status,
                    CompletionTime = @time

                WHERE Id = @id

                AND QueueStatus =
                    'Відвідувача викликано';
            ";

            using var command =
                new SqliteCommand(query, connection);

            command.Parameters.AddWithValue(
                "@status", newStatus);

            command.Parameters.AddWithValue(
                "@time", CurrentTime());

            command.Parameters.AddWithValue(
                "@id", ticketId);

            return command.ExecuteNonQuery() > 0;
        }
    }
}
