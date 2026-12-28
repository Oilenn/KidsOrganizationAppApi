using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System;

namespace KidsOrganizationApp.Domain
{
    public class Event : IDomain
    {
        public Guid Id { get; private set; }
        public string Name { get; private set; } = string.Empty;
        public DateTime Date { get; private set; } = DateTime.MinValue;
        public List<Document> Documents { get; private set; } = new List<Document>();

        private const int MaxNameLength = 100;

        protected Event() { }

        public Event(string name, DateTime dateTime, List<Document> documents)
        {
            ChangeName(name);
            ChangeDate(dateTime);
            AddDocument(documents);

            Id = Guid.NewGuid();
        }

        public Event(string name, DateTime dateTime) : this(name, dateTime, []) { }

        public void ChangeDate(DateTime dateTime)
        {
            if (dateTime == default)
                throw new ValidationException("Укажите дату мероприятия.");

            Date = dateTime.Kind == DateTimeKind.Local
                ? dateTime.ToUniversalTime()
                : DateTime.SpecifyKind(dateTime, DateTimeKind.Utc);
        }

        public void AddDocument(List<Document> documents)
        {
            foreach (Document document in documents)
            {
                Documents.Add(document);
            }
        }

        public void ChangeName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ValidationException("Имя не может быть пустым!");

            name = name.Trim();

            if (name.Length > MaxNameLength)
                throw new ValidationException("Название мероприятия длиннее 100 символов.");

            Name = name;
        }
    }
}
