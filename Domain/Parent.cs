using System.ComponentModel.DataAnnotations;
namespace KidsOrganizationApp.Domain
{
    public class Parent : IDomain
    {
        public Guid Id { get; private set; }

        public FullName FullName { get; set; } = null!;
        public Contact Contact { get; set; } = null!;

        public DateTime DateBirth { get; private set; } = DateTime.MinValue;
        public MembershipStatus MembershipStatus
        {
            get;
            set => field = Enum.IsDefined(value) ? value : throw new ValidationException("Неизвестный статус участия.");
        }

        public List<Document> Documents { get; private set; } = [];

        public const int MinAge = 16;

        protected Parent() { }

        public Parent(
            FullName fullName,
            Contact contact,
            DateTime dateBirth,
            List<Document> documents)
        {
            FullName = fullName;
            Contact = contact;

            ChangeDateBirth(dateBirth);
            AddDocuments(documents);
            Id = Guid.NewGuid();
        }

        public void ChangeDateBirth(DateTime birth)
        {
            if (birth.Date == default)
                throw new ValidationException("Укажите дату рождения родителя.");

            if (birth.Date > DateTime.Today.AddYears(-MinAge))
                throw new ValidationException($"Родитель не может быть младше {MinAge} лет!");

            DateBirth = birth.Date;
        }

        public void AddDocument(Document document)
        {
            Documents.Add(document);
        }

        public void AddDocuments(List<Document> documents)
        {
            foreach (Document document in documents)
            {
                AddDocument(document);
            }
        }
    }
}
