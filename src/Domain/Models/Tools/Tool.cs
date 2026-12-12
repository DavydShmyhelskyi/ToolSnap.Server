using Domain.Models.ToolAssignments;
using Domain.Models.ToolInfo;
using Domain.Models.ToolPhotos;

namespace Domain.Models.Tools
{
    public class Tool : ITenantOwned
    {
        public ToolId Id { get; }
        public Guid CompanyId { get; set; }

        // Єдиний зв'язок із каталогом: тип і бренд читаються через Model
        // (ToolTypeId/BrandId прибрано — вони транзитивно залежали від ModelId).
        public ModelId ModelId { get; private set; }
        public string? SerialNumber { get; private set; }
        public ToolStatusId ToolStatusId { get; private set; }
        public decimal Price { get; private set; }
        public DateTime CreatedAt { get; }

        public const int NicknameLength = 60;
        public const int NicknameNoteLength = 300;

        /// <summary>Кличка, унікальна в компанії.</summary>
        public string? Nickname { get; private set; }

        /// <summary>Пояснення: за чим інструмент упізнати.</summary>
        public string? NicknameNote { get; private set; }

        /// <summary>Чи передавати кличку в запит розпізнавання.</summary>
        public bool NicknameInGemini { get; private set; }

        public void SetNickname(string? nickname, string? note, bool inGemini)
        {
            Nickname = nickname;
            NicknameNote = note;
            NicknameInGemini = nickname is not null && inGemini;
        }

        // navigation properties
        public ToolStatus? ToolStatus { get; private set; }
        public IEnumerable<ToolPhoto> ToolPhotos { get; private set; } = new List<ToolPhoto>();
        public Model? Model { get; private set; }
        public IEnumerable<ToolAssignment> ToolAssignments { get; private set; } = new List<ToolAssignment>();

        // Зручні проєкції для хендлерів і DTO: працюють лише коли Model підвантажено
        // (усі запити в ToolsQueries роблять Include(t => t.Model)).
        public ToolTypeId? ToolTypeId => Model?.ToolTypeId;
        public BrandId? BrandId => Model?.BrandId;

        private Tool(
            ToolId id,
            ModelId modelId,
            string? serialNumber,
            ToolStatusId toolStatusId,
            decimal price,
            DateTime createdAt)
        {
            Id = id;
            ModelId = modelId;
            SerialNumber = serialNumber;
            ToolStatusId = toolStatusId;
            Price = price;
            CreatedAt = createdAt;
        }

        public static Tool New(
            ModelId modelId,
            ToolStatusId toolStatusId,
            string? serialNumber = null,
            decimal price = 0)
        {
            return new Tool(
                ToolId.New(),
                modelId,
                serialNumber,
                toolStatusId,
                price,
                DateTime.UtcNow);
        }

        public void Update(
            ModelId modelId,
            string? serialNumber,
            decimal price)
        {
            ModelId = modelId;
            SerialNumber = serialNumber;
            Price = price;
        }

        public void ChangeStatus(ToolStatusId toolStatusId)
        {
            ToolStatusId = toolStatusId;
        }
    }
}
