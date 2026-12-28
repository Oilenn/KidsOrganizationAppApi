using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System;

namespace KidsOrganizationApp.Domain
{
    public class Document : IDomain
    {
        public Guid Id { get; private set; }
        public DocumentType Type { get; private set; } = DocumentType.Unknown;
        public string Path { get; private set; } = string.Empty;

        protected Document() { }

        public Document(DocumentType documentType, string path)
        {
            Id = Guid.NewGuid();

            ChangeType(documentType);
            ChangePath(path);
        }

        public void ChangePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || path.Length > 500)
                throw new ValidationException("Некорректный путь документа.");
            Path = path;
        }

        public void ChangeType(DocumentType type)
        {
            if (type == DocumentType.Unknown || !Enum.IsDefined(type))
                throw new ValidationException("Неизвестный тип документа.");

            Type = type;
        }

        public enum DocumentType
        {
            Unknown = 0,
            Passport = 1,
            SNILS = 2,
            Diagnosis = 3,

            Letter = 4,
            Order = 5
        }
    }
}
