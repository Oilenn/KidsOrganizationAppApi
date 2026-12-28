using System.ComponentModel.DataAnnotations;
namespace KidsOrganizationApp.Domain
{
    public class Child : IDomain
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

        private readonly List<Parent> _parents = [];
        public IReadOnlyCollection<Parent> Parents => _parents.AsReadOnly();
        public List<Document> Documents { get; private set; } = [];

        public const int MaxParents = 2;

        protected Child() { }

        public Child(
            FullName fullName,
            Contact contact,
            DateTime dateBirth,
            List<Parent> parents,
            List<Document> documents)
        {
            Contact = contact;
            FullName = fullName;

            UpdateFamily(dateBirth, parents);
            Documents.AddRange(documents);

            Id = Guid.NewGuid();
        }

        public void ChangeDateBirth(DateTime dateBirth) => UpdateFamily(dateBirth, [.. Parents]);

        public void AddParents(List<Parent> parents) => UpdateParents([.. Parents, .. parents]);

        public void AddParent(Parent parent) => UpdateParents([.. Parents, parent]);

        public void UpdateParents(List<Parent> parents) => UpdateFamily(DateBirth, parents);

        public void RemoveParent(Parent parent) => _parents.Remove(parent);

        public void UpdateFamily(DateTime dateBirth, List<Parent> parents)
        {
            if (dateBirth.Date == default || dateBirth.Date > DateTime.Today)
                throw new ValidationException("Укажите дату рождения не позднее сегодняшнего дня.");

            ArgumentNullException.ThrowIfNull(parents);
            if (parents.Any(parent => parent is null))
                throw new ValidationException("Список родителей содержит пустую запись.");

            if (parents.Count > MaxParents)
                throw new ValidationException("У ребёнка может быть не более двух родителей.");

            if (parents.DistinctBy(parent => parent.Id).Count() != parents.Count)
                throw new ValidationException("Родители не должны повторяться.");

            if (parents.Any(parent => parent.DateBirth.Date >= dateBirth.Date))
                throw new ValidationException("Родитель должен быть старше ребёнка.");

            DateBirth = dateBirth.Date;
            _parents.Clear();
            _parents.AddRange(parents);
        }
    }

    public enum MembershipStatus
    {
        Active = 0,
        Left = 1
    }
}
