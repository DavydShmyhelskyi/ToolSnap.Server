using Domain.Models.Files;
using Domain.Models.Locations;
using Domain.Models.Tools;
using Domain.Models.Users;

namespace Domain.Models.WorkReports;

public static class WorkReportStatuses
{
    public const string Submitted = "submitted";
    public const string Accepted = "accepted";
    public const string NeedsInfo = "needs_info";

    public static bool IsReview(string? status) => status is Accepted or NeedsInfo;
}

/// <summary>
/// Фотозвіт працівника про виконану роботу на об'єкті. Компанія — через автора.
/// Фото окремі від фото розпізнавання інструментів і ШІ не надсилаються.
/// </summary>
public class WorkReport
{
    public const int MaxPhotos = 10;

    public Guid Id { get; private set; }
    public UserId UserId { get; private set; }
    public User? User { get; private set; }
    public LocationId LocationId { get; private set; }
    public Location? Location { get; private set; }

    /// <summary>Зміна, під час якої зроблено звіт (якщо модуль робочого часу її знає).</summary>
    public Guid? ShiftId { get; private set; }

    public DateTime OccurredAt { get; private set; }
    public string Note { get; private set; }
    public double? Latitude { get; private set; }
    public double? Longitude { get; private set; }

    public string Status { get; private set; }
    public UserId? ReviewedBy { get; private set; }
    public User? Reviewer { get; private set; }
    public DateTime? ReviewedAt { get; private set; }
    public DateTime CreatedAt { get; private set; }

    /// <summary>Коли автор востаннє редагував звіт.</summary>
    public DateTime? EditedAt { get; private set; }

    public void Edit(string note, DateTime at)
    {
        Note = note;
        EditedAt = at;
        // Змінений звіт адміністратор переглядає знову.
        Status = WorkReportStatuses.Submitted;
    }

    public ICollection<WorkReportPhoto> Photos { get; private set; } = [];
    public ICollection<WorkReportTool> Tools { get; private set; } = [];
    public ICollection<WorkReportComment> Comments { get; private set; } = [];

    private WorkReport(Guid id, UserId userId, LocationId locationId, Guid? shiftId, DateTime occurredAt,
        string note, double? latitude, double? longitude)
    {
        Id = id;
        UserId = userId;
        LocationId = locationId;
        ShiftId = shiftId;
        OccurredAt = occurredAt;
        Note = note;
        Latitude = latitude;
        Longitude = longitude;
        Status = WorkReportStatuses.Submitted;
        CreatedAt = DateTime.UtcNow;
    }

    public static WorkReport New(UserId userId, LocationId locationId, Guid? shiftId, DateTime occurredAt,
        string note, double? latitude, double? longitude) =>
        new(Guid.NewGuid(), userId, locationId, shiftId, occurredAt, note, latitude, longitude);

    public static string StoragePrefix(Guid reportId) => $"work-reports/{reportId}";

    public void AddPhoto(StoredFileId fileId) =>
        Photos.Add(WorkReportPhoto.New(Id, fileId, Photos.Count));

    public void AddTool(ToolId toolId)
    {
        if (Tools.All(t => t.ToolId != toolId))
            Tools.Add(new WorkReportTool(Id, toolId));
    }

    public void Review(string status, UserId reviewer, DateTime at)
    {
        Status = status;
        ReviewedBy = reviewer;
        ReviewedAt = at;
    }
}

public class WorkReportPhoto
{
    public Guid Id { get; private set; }
    public Guid ReportId { get; private set; }
    public WorkReport? Report { get; private set; }
    public StoredFileId FileId { get; private set; }
    public StoredFile? File { get; private set; }
    public int Position { get; private set; }

    /// <summary>Прибране фото не стирається.</summary>
    public DateTime? RemovedAt { get; private set; }

    public void Remove(DateTime at) => RemovedAt = at;

    private WorkReportPhoto(Guid id, Guid reportId, StoredFileId fileId, int position)
    {
        Id = id;
        ReportId = reportId;
        FileId = fileId;
        Position = position;
    }

    public static WorkReportPhoto New(Guid reportId, StoredFileId fileId, int position) =>
        new(Guid.NewGuid(), reportId, fileId, position);
}

/// <summary>Інструмент, яким працювали (зв'язок «багато до багатьох»).</summary>
public class WorkReportTool
{
    public Guid ReportId { get; private set; }
    public WorkReport? Report { get; private set; }
    public ToolId ToolId { get; private set; }
    public Tool? Tool { get; private set; }

    public WorkReportTool(Guid reportId, ToolId toolId)
    {
        ReportId = reportId;
        ToolId = toolId;
    }
}

public class WorkReportComment
{
    public const int MaxLength = 1000;

    public Guid Id { get; private set; }
    public Guid ReportId { get; private set; }
    public WorkReport? Report { get; private set; }
    public UserId AuthorId { get; private set; }
    public User? Author { get; private set; }
    public string Text { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private WorkReportComment(Guid id, Guid reportId, UserId authorId, string text, DateTime createdAt)
    {
        Id = id;
        ReportId = reportId;
        AuthorId = authorId;
        Text = text;
        CreatedAt = createdAt;
    }

    public static WorkReportComment New(Guid reportId, UserId authorId, string text) =>
        new(Guid.NewGuid(), reportId, authorId, text, DateTime.UtcNow);
}
